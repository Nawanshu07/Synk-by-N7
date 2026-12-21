using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class App {
    readonly List<Link> connections=new List<Link>();
    Rule primary, editingSource, testRule;
    int pendingFrom;
    bool pendingFalse;
    string SourceTitle(Rule r) { return triggers[r.Trigger]; }
    string SourceDetail(Rule r) {
        switch(r.Trigger) {
            case 0: return r.Filter+" in "+System.IO.Path.GetFileName(r.Folder.TrimEnd('\\'));
            case 1: return r.Time;
            case 3: return r.Event.Priority?"Priority launch":"Synk starts";
            case 4: return r.Event.Priority?"Priority sign-in":"After login";
            case 5: return new[]{"Connect","Disconnect","Either"}[r.Event.Edge]+" · "+(r.Event.Match==0?"Any USB":EventSpec.DeviceLabel(r.Event.Device));
            case 6: return r.Event.Shortcut;
            case 7: return "Paired phone";
            default:return "When detected";
        }
    }
    Rule SourceAt(int id) { return id==0 ? primary : actions[id-1].Input; }
    bool HasFileInput() { return trigger==0 || actions.Any(s=>s.Input!=null && s.Input.Trigger==0); }
    void TestEntry(Rule r,int index) {
        var entry=r.Entries().ElementAt(index);
        var source=entry.Value;
        var signal=new Signal {Kind=source.Trigger,Device=source.Event.Device,
            Edge=source.Event.Edge==2 ? Math.Max(0,Choice("TestEdge").SelectedIndex):source.Event.Edge};
        if(source.Trigger==0 && r.PerFile()) {
            var dialog=new OpenFileDialog {Title="Choose a sample file for this test",InitialDirectory=source.Folder};
            if(dialog.ShowDialog(window)!=true) return;
            signal.FilePath=dialog.FileName;
        }
        ClosePanel(false);
        Execute(r,signal,entry.Key);
    }
    string[] Values(int kind) {
        if(kind==2) return triggers;
        if(kind==6) return new[]{"Connected","Disconnected"};
        if(kind==9) return new[]{"Weekday","Weekend"};
        return null;
    }
    string IfDetail(Step step) {
        var values=Values(step.Check);
        return values==null ? step.Value : values[int.Parse(step.Value)];
    }
    void EditIf(int index) {
        editing=index;
        var step=index<=actions.Count ? actions[index-1] : new Step {Check=0,Value=""};
        Choice("CheckType").SelectedIndex=step.Check;
        SetupCondition();
        if(Values(step.Check)!=null) Choice("CheckChoice").SelectedIndex=int.Parse(step.Value);
        else Box("Operand").Text=step.Value;
        conditionRows.Clear();
        Get<StackPanel>("Clauses").Children.Clear();
        if(step.Clauses!=null) foreach(var clause in step.Clauses) AddCondition(clause);
        Panel("If / Else","IfPanel");
    }
    void SetupCondition() {
        int k=Choice("CheckType").SelectedIndex;
        if(k<0) return;
        var values=Values(k);
        Show("OperandRow",values==null);
        Show("CheckChoice",values!=null);
        Show("BrowseOperand",k<=1 || k==5);
        Choice("CheckChoice").ItemsSource=values;
        if(values!=null) Choice("CheckChoice").SelectedIndex=0;
        Box("Operand").Clear();
        Get<TextBlock>("CheckHint").Text=new[]{
            "Check a local folder, even if the drive is currently unplugged.",
            "Check a local file at the moment this step runs.",
            "Check which type of trigger started this run.",
            "Match part of the incoming file name, ignoring case.",
            "Enter an extension such as .pdf. Other event types follow False.",
            "Enter a process name such as notepad.exe or browse for an executable.",
            "Non-USB events follow False.",
            "Use local 24-hour time, for example 18:00.",
            "Use local 24-hour time, for example 09:30.",
            "Uses the local day when this step runs."
        }[k];
    }
    Step ReadIf() {
        int k=Choice("CheckType").SelectedIndex;
        var step=new Step {Kind=Flow.If,Check=k,Value=Values(k)!=null ? Choice("CheckChoice").SelectedIndex.ToString():Box("Operand").Text.Trim()};
        step.Clauses=conditionRows.Select(row=>row()).ToList();
        Flow.CheckCondition(step);
        return step;
    }
    void InitBranches() {
        Click("AndCondition",()=>AddCondition(new Clause{Check=2}));
        Click("OrCondition",()=>AddCondition(new Clause{Check=2,Or=true}));
        Choice("CheckType").ItemsSource=Flow.Checks;
        Choice("CheckType").SelectionChanged+=delegate {SetupCondition();};
        Click("BrowseOperand",()=>{
            int k=Choice("CheckType").SelectedIndex;
            if(k==0) Browse("Operand");
            else if(PickFile("Operand",k==5?"Applications|*.exe":"All files|*.*") && k==5)
                Box("Operand").Text=System.IO.Path.GetFileName(Box("Operand").Text);
        });
        Click("AddStart",()=>{Anchor(Get<Button>("AddStart"));PickTrigger(trigger<0?0:actions.Count+1);});
        Click("AddIf",()=>{ pendingFrom=DefaultTail();pendingFalse=false;EditIf(actions.Count+1); });
        Click("AddStep",()=>{Anchor(Get<Button>("AddStep"));AppendMenu(DefaultTail(),false);});
        Choice("TestSource").SelectionChanged+=delegate {
            int n=Choice("TestSource").SelectedIndex;
            if(n<0) return;
            var r=testRule.Entries().ElementAt(n).Value;
            Show("TestEdge",r.Trigger==5 && r.Event.Edge==2);
        };
        Click("TestStart",()=>TestEntry(testRule,Choice("TestSource").SelectedIndex));
    }
    int DefaultTail() {
        if(trigger<0) return -1;
        for(int i=actions.Count;i>=0;i--)
            if(!Flow.IsIf(actions,i) && !connections.Any(l=>l.From==i)) return i;
        return -1;
    }
    void StoreNode(Step step) {
        if(editing<=actions.Count) {actions[editing-1]=step;return;}
        actions.Add(step);
        bool extra=step.Kind==Flow.Input;
        if(!extra && pendingFrom>=0) {
            Flow.Connect(actions,connections,pendingFrom,pendingFalse,editing);
        }
        var origin=positions[Math.Max(0,extra?0:pendingFrom)];
        var spot=new Location {X=extra?origin.X:origin.X+300,Y=origin.Y};
        if(extra) spot.Y+=150;
        else if(pendingFrom>=0 && Flow.IsIf(actions,pendingFrom)) spot.Y+=pendingFalse?75:-75;
        while(positions.Any(p=>Math.Abs(p.X-spot.X)<240 && Math.Abs(p.Y-spot.Y)<125)) spot.Y+=150;
        positions.Add(spot);
    }
    void RemoveNode(int id) {
        if(id==0) {
            int replacement=actions.FindIndex(s=>s.Kind==Flow.Input)+1;
            if(replacement==0) return;
            primary=SourceAt(replacement);trigger=primary.Trigger;
            positions[0]=positions[replacement];
            connections.RemoveAll(l=>l.From==0);
            foreach(var l in connections.Where(l=>l.From==replacement)) l.From=0;
            id=replacement;
        }
        var outputs=connections.Where(l=>l.From==id).ToList();
        if(!Flow.IsIf(actions,id)) {
            foreach(var link in connections.Where(l=>l.To==id).ToList())
                foreach(var next in outputs)
                    if(!connections.Any(l=>l.From==link.From && l.Otherwise==link.Otherwise && l.To==next.To))
                        connections.Add(new Link{From=link.From,Otherwise=link.Otherwise,To=next.To});
        }
        connections.RemoveAll(l=>l.From==id || l.To==id);
        foreach(var l in connections) {if(l.From>id) l.From--;if(l.To>id) l.To--;}
        actions.RemoveAt(id-1); positions.RemoveAt(id);
        Draw(false);FitGraph();
    }
    void BranchExample() {
        var r=Example(1);
        r.Name="Morning check-in";r.Enabled=false;
        r.Action=Flow.If;r.Check=2;r.Target="1";
        r.More=new List<Step>{
            new Step {Kind=Steps.Notify,Value="Time to plan your day."},
            new Step {Kind=Steps.Notify,Value="Welcome back!"},
            new Step {Kind=Flow.Input,Value="trigger",Input=Example(2).TriggerOnly()}
        };
        r.Links=new List<Link>{
            new Link{From=0,To=1},new Link{From=4,To=1},
            new Link{From=1,To=2},new Link{From=1,To=3,Otherwise=true}
        };
        list.SelectedIndex=-1;
        Edit(r,0);
        Arrange();
        Get<TextBlock>("Feedback").Text="Example draft · Test either trigger";
    }
    void ParallelExample() {
        var r=Example(1);
        r.Name="Parallel morning routine";r.Enabled=false;
        r.Action=Flow.If;r.Check=9;r.Target="0";
        r.Clauses=new List<Clause>{new Clause{Check=7,Value="12:00"}};
        r.More=new List<Step>{
            new Step{Kind=Steps.Wait,Value="3"},
            new Step{Kind=Steps.Notify,Value="Plan your day"},
            new Step{Kind=Steps.Notify,Value="Take a break"},
            new Step{Kind=Steps.Notify,Value="Stretch reminder"}
        };
        r.Links=new List<Link>{
            new Link{From=0,To=1},new Link{From=0,To=2},
            new Link{From=1,To=3},new Link{From=1,To=4,Otherwise=true},
            new Link{From=2,To=5}
        };
        list.SelectedIndex=-1;
        Edit(r,0);
        Arrange();
        Get<TextBlock>("Feedback").Text="Example draft · A decision and a timer start together";
    }
    void Arrange() {
        int[] depth=Flow.Levels(actions,connections);
        positions.Clear();
        var rank=new Dictionary<int,int>();
        for(int i=0;i<depth.Length;i++) {
            int d=depth[i],row;
            rank.TryGetValue(d,out row);
            positions.Add(new Location {X=d*300,Y=(row-(depth.Count(x=>x==d)-1)*.5)*150});
            rank[d]=row+1;
        }
        Draw(false); FitGraph();
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using Microsoft.Win32;

partial class App {
    readonly List<Step> actions = new List<Step>();
    readonly List<Location> positions = new List<Location>();
    int trigger = -1, editing;
    double zoom = 1, panX, panY;
    Canvas world, viewport;
    readonly string[] triggers = { "File event", "Daily schedule", "Unlock event", "App launch", "Windows sign-in", "USB device", "Shortcut", "Mobile trigger" };
    readonly string[] verbs = Steps.Titles;
    readonly string[] icons = { "\uE8F4", "\uE823", "\uE785", "\uE7E8", "\uE782", "\uEA8F", "\uE8F4", "\uECAA", "\uE88E", "\uE765", "\uE756","\uE943","\uE8A5","\uE8F4","\uE8C8","\uE77F","\uE916","\uE995","\uE8EA" };
    readonly string[] colors = { "#974018", "#7D470B", "#643789", "#006552", "#90411D", "#993428", "#974018", "#0C6751", "#854021", "#6E4390", "#0D6954","#845718","#994326","#775510","#125F52","#704497","#7D470B","#952F50","#066255" };
    static Brush Paint(string hex) { return (Brush)new BrushConverter().ConvertFromString(ThemeColor(hex)); }
    static TextBlock Label(string text, double size, string color) {
        return new TextBlock { Text=text, FontSize=size, Foreground=Paint(color), VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis };
    }
    TextBlock Icon(int id, double size) {
        var t = Label(id < 0 ? "\uE710" : icons[id],size,id < 0 ? "#8E4025" : colors[id]);
        t.FontFamily = new FontFamily("Segoe MDL2 Assets");
        t.HorizontalAlignment = HorizontalAlignment.Center;
        return t;
    }
    static void Fade(UIElement el) {
        if (SystemParameters.ClientAreaAnimation)
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(165)) { FillBehavior=FillBehavior.Stop });
    }
    void Option(int icon, string title, string hint, Action choose) {
        Row(icons[icon],title,choose,title=="Event trigger" ? "›" : "", hint);
    }
    void Panel(string title, string panel) {
        if (panel=="Picker") { DisplayMenu(title); return; }
        CloseMenu();
        Get<TextBlock>("Title").Text = title;
        foreach (var id in new[]{"WorkflowNamePanel","CombinePanel","TriggerPanel","ActionPanel","IfPanel","TestPanel"}) Show(id,id == panel);
        Show("Confirm",panel=="TriggerPanel" || panel=="ActionPanel" || panel=="IfPanel");
        Show("RemoveStep", editing > 0 && editing <= actions.Count);
        Show("Shade",true);
        Get<ScrollViewer>("SetupScroll").ScrollToTop();
        Show("RunNow",false);
        Get<Button>("Apply").Content="Done";
        if(panel=="ActionPanel") LayoutActions();
        Fade(Get<Border>("Sheet"));
        Get<Grid>("Shade").UpdateLayout();
        Get<Grid>("Shade").MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void OpenNode(int index) {
        if (nodes.Count>index) Anchor(nodes[index]);
        editing = index;
        Get<StackPanel>("Picker").Children.Clear();
        if (index==0 || (index<=actions.Count && Flow.IsInput(actions,index))) {
            PickTrigger(index);
        } else if(index<=actions.Count) {
            var step=actions[index-1];
            if(step.Kind==Flow.If) EditIf(index);
            else ConfigureAction(step.Kind,step.Value,step.Options);
        } else AppendMenu(DefaultTail(),false);
    }
    void PickTrigger(int index) {
            editing=index;
            editingSource=index==0 ? primary : index<=actions.Count ? actions[index-1].Input : null;
            Get<StackPanel>("Picker").Children.Clear();
            Option(1,"Time trigger","Run every day at a specific time", () => ConfigureTrigger(1));
            Option(0,"Event trigger","Files, unlock, USB or keyboard shortcut", () => {
                Get<StackPanel>("Picker").Children.Clear();
                Option(0,"File event","Watch a folder and match filenames", () => ConfigureTrigger(0));
                Option(2,"Windows unlocked","Run when your session unlocks", () => ConfigureTrigger(2));
                Option(8,"USB device","Connect or disconnect a device",()=>ConfigureTrigger(5));
                Option(9,"Keyboard shortcut","Register a global shortcut",()=>ConfigureTrigger(6));
                Line();
                Row("\uE7C8","Record event…",()=>{ ConfigureTrigger(5); BeginRecording(); });
                Panel("Choose an event","Picker");
            });
            Option(3,"Startup trigger","When you sign in to Windows or launch Synk", () => ConfigureTrigger(editingSource!=null && editingSource.Trigger==3 ? 3:4));
            Option(18,"Mobile trigger","Run this workflow from CMD on your paired phone",()=>ConfigureTrigger(7));
            Panel("What starts this workflow?", "Picker");
    }
    void AppendMenu(int source,bool otherwise) {
            editing=actions.Count+1;
            pendingFrom=source;pendingFalse=otherwise;
            Get<StackPanel>("Picker").Children.Clear();
            for(int i=0;i<verbs.Length;i++) {
                int kind=i;
                if(i==3 || i==5 || i==8) Line();
                Row(icons[ActionIcon(kind)],verbs[kind],()=>ConfigureAction(kind,kind==Steps.Wait ? "2":""),"",Steps.Tips[kind],
                    kind!=Steps.CopyIncoming || HasFileInput());
            }
            Line();
            Row("\uE8FD","If / Else…",()=>EditIf(actions.Count+1));
            Panel("What happens next?", "Picker");
    }
    string oldFolder, oldFilter, oldTime;
    void ConfigureTrigger(int kind) {
        oldFolder=Box("Folder").Text; oldFilter=Box("Filter").Text; oldTime=Box("Time").Text;
        var config=editingSource??Example(3);
        Box("Folder").Text=config.Folder; Box("Filter").Text=config.Filter; Box("Time").Text=config.Time;
        currentSpec=config.Event.Copy();
        PopulateBuilder();
        Choice("When").SelectedIndex = kind;
        Layout();
        Panel("Set up trigger","TriggerPanel");
    }
    int ActionIcon(int kind) { return kind<3 ? 5+kind : 7+kind; }
    void ConfigureAction(int kind,string value,StepOptions options=null) {
        ResetOptions();
        Choice("Then").SelectedIndex=kind;
        Box("Target").Text=value;
        LoadOptions(options);
        Layout();
        Panel("Set up action","ActionPanel");
        if(kind==Steps.App) Box("AppSearch").Focus();
        else if(!Box("Target").IsReadOnly) {
            Box("Target").Focus();
            Box("Target").CaretIndex=Box("Target").Text.Length;
        }
    }
    void ClosePanel(bool cancel) {
        if (cancel && Get<StackPanel>("TriggerPanel").IsVisible) {
            Box("Folder").Text=oldFolder; Box("Filter").Text=oldFilter; Box("Time").Text=oldTime;
        }
        StopRecording();
        Get<Button>("Apply").Content="Done";
        Show("Shade",false);
        Get<TextBlock>("Feedback").Text="";
    }
    void ApplyNode() {
        int previousLinks=connections.Count;
        if (Get<StackPanel>("IfPanel").IsVisible) {
            var decision=ReadIf();
            StoreNode(decision);
        } else if (Get<StackPanel>("TriggerPanel").IsVisible) {
            var kind=Choice("When").SelectedIndex;
            var sample=ReadFields();
            sample.Trigger=kind; sample.Action=0; sample.Target="check"; sample.Name="check";
            sample.Event=ReadBuilder();
            sample.ValidateTrigger();
            if(kind==6) engine.CheckShortcut(sample.Event,false);
            if(editing==0) { primary=sample.TriggerOnly();currentSpec=primary.Event;trigger=kind; }
            else StoreNode(new Step {Kind=Flow.Input,Value="trigger",Input=sample.TriggerOnly()});
        } else {
            var step=EditorStep();
            if(trigger<0) { RunOnce(step); return; }
            StoreNode(step);
        }
        ClosePanel(false);
        if(editing>0 && actions[editing-1].Kind==Flow.Input)
            Get<TextBlock>("Feedback").Text="Drag the output dot to an input.";
        else if(editing>0 && actions[editing-1].Kind==Flow.If)
            Get<TextBlock>("Feedback").Text="Click or drag True and False outputs.";
        Draw(true);
        FitGraph();
        if(editing==0 && trigger>=0 && actions.Count==0)
            Get<TextBlock>("Feedback").Text="Trigger added. Click + on the trigger to choose an action, then enable and save.";
        if(connections.Count>previousLinks) AnimateWire(connections.Last());
    }
    void LoadGraph(Rule r, bool blank) {
        primary=blank ? null : r.TriggerOnly();
        currentSpec=(r.Event??new EventSpec()).Copy();
        connections.Clear();
        trigger=blank ? -1 : r.Trigger;
        actions.Clear(); positions.Clear();
        if (!blank) {
            actions.Add(r.First().Copy());
            if (r.More!=null) actions.AddRange(r.More.Select(x=>x.Copy()));
            connections.AddRange((r.Links??Flow.Chain(actions.Count)).Select(x=>x.Copy()));
            if (r.Positions!=null) foreach(var pt in r.Positions) positions.Add(new Location { X=pt.X,Y=pt.Y });
        }
        Draw(false); FitGraph();
    }
    Rule Read() {
        if (trigger<0 || actions.Count==0) throw new Exception("Add a trigger and an action first.");
        var r=ReadFields();
        r.Event=primary.Event.Copy();r.Time=primary.Time;r.Folder=primary.Folder;r.Filter=primary.Filter;
        r.Links=connections.Select(x=>x.Copy()).ToList();r.Clauses=actions[0].Clauses;r.Check=actions[0].Check;r.InputRule=actions[0].Input;
        r.Trigger=trigger; r.Action=actions[0].Kind; r.Target=actions[0].Value; r.Options=actions[0].Options;
        r.More=actions.GetRange(1,actions.Count-1);
        r.Positions=positions.ConvertAll(pt=>new Location { X=pt.X,Y=pt.Y });
        return r;
    }
    void Transform() {
        world.RenderTransform=new MatrixTransform(zoom,0,0,zoom,panX,panY);
        Get<Button>("Fit").Content=Math.Round(zoom*100)+"%";
    }
    void Scale(double value,Point pivot) {
        value=Math.Max(.25,Math.Min(2,value));
        panX=pivot.X-(pivot.X-panX)*value/zoom;
        panY=pivot.Y-(pivot.Y-panY)*value/zoom;
        zoom=value; Transform();
    }
    Point Center() { return new Point(viewport.ActualWidth/2,viewport.ActualHeight/2); }
    void Put(UIElement el,double x,double y) {
        Canvas.SetLeft(el,x); Canvas.SetTop(el,y); world.Children.Add(el);
    }
    bool dragged;
    Point down; double originalX,originalY;
    void BeginDrag(MouseEventArgs e,int i) {
        dragged=false;down=e.GetPosition(viewport);
        originalX=positions[i].X;originalY=positions[i].Y;
    }
    void MoveDrag(MouseEventArgs e,int i) {
        if(e.LeftButton!=MouseButtonState.Pressed || !nodes[i].IsMouseCaptureWithin) return;
        var delta=e.GetPosition(viewport)-down;
        if(!dragged && delta.Length<5) return;
        dragged=true;
        positions[i].X=originalX+delta.X/zoom;positions[i].Y=originalY+delta.Y/zoom;
        Place();
    }
    void InitGraph() {
        world=Get<Canvas>("World");viewport=Get<Canvas>("Viewport");
        var host=(Grid)viewport.Parent;
        host.Children.Insert(0,new GraphDots(viewport,(SolidColorBrush)window.FindResource("CanvasBase"),
            (SolidColorBrush)window.FindResource("CanvasDot"),(SolidColorBrush)window.FindResource("TapOrange")));
        InitBranches();
        viewport.SizeChanged+=delegate {FitGraph();};
        window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && wireOwner!=null){CancelWire();e.Handled=true;}};
        viewport.MouseWheel+=(s,e)=>{if(Mouse.Captured==null) Scale(zoom*(e.Delta>0 ? 1.12:1/1.12),e.GetPosition(viewport));};
        Point grab=new Point();
        viewport.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==viewport){grab=e.GetPosition(viewport);viewport.CaptureMouse();}};
        viewport.MouseMove+=(s,e)=>{if(viewport.IsMouseCaptured){var pt=e.GetPosition(viewport);panX+=pt.X-grab.X;panY+=pt.Y-grab.Y;grab=pt;Transform();}};
        viewport.MouseLeftButtonUp+=delegate{if(viewport.IsMouseCaptured)viewport.ReleaseMouseCapture();};
        Click("Minus",()=>Scale(zoom/1.2,Center()));Click("Plus",()=>Scale(zoom*1.2,Center()));
        Click("Fit",FitGraph);Click("Arrange",Arrange);
        Click("Cancel",()=>ClosePanel(true));Click("Apply",ApplyNode);
        Click("RemoveStep",()=>{ClosePanel(false);RemoveNode(editing);});
    }
}

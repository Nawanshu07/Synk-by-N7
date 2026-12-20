using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class App {
    List<InstalledApp> catalog;
    bool loadingApps;
    string selectedApp;
    static string ActionDetail(Step s) {
        if(s.Kind==Steps.Wait) return s.Value+" seconds";
        if(s.Kind==Steps.Python || s.Kind==Steps.Sound || s.Kind==Steps.FileOpen ||
           (s.Kind==Steps.App && (s.Options==null || s.Options.AppId==null))) return System.IO.Path.GetFileName(s.Value);
        return s.Value;
    }
    void InitActions() {
        Choice("Then").ItemsSource=Steps.Titles;
        foreach(var id in new[]{"Target","Working","Interpreter"}) {
            var field=Box(id);
            field.TextChanged+=delegate {
                if(id=="Target" && !IsPath(Choice("Then").SelectedIndex)) {
                    field.ToolTip=null;
                    return;
                }
                field.ToolTip=field.Text;
                if(!field.IsKeyboardFocused) field.CaretIndex=field.Text.Length;
                field.Dispatcher.BeginInvoke(new Action(()=>{
                    if(!field.IsKeyboardFocused || field.CaretIndex==field.Text.Length) field.ScrollToHorizontalOffset(field.ExtentWidth);
                }));
            };
            field.LostKeyboardFocus+=delegate {
                if(id!="Target" || IsPath(Choice("Then").SelectedIndex)) field.ScrollToHorizontalOffset(field.ExtentWidth);
            };
        }
        window.SizeChanged+=delegate { Get<ListBox>("AppList").Height=window.ActualHeight<580 ? 91:158; };
        Choice("Then").SelectionChanged+=delegate {
            ResetOptions();
            Box("Target").Clear();
            LayoutActions();
        };
        Click("Command",QuickCommand);
        Click("RunNow",()=>RunOnce(EditorStep()));
        Click("ReloadApps",RefreshApps);
        Click("PickWorking",()=>Browse("Working"));
        Click("PickPython",()=>PickFile("Interpreter","Python executable|*.exe"));
        Click("PickTarget",PickTarget);
        Box("AppSearch").TextChanged+=delegate { FilterApps(); };
        Get<ListBox>("AppList").SelectionChanged+=delegate {
            var item=Get<ListBox>("AppList").SelectedItem as InstalledApp;
            if(item==null) return;
            selectedApp=item.Id;
            Box("Target").Text=item.Name;
            LayoutActions();
        };
    }
    static bool IsPath(int k) {
        return k==Steps.App||k==Steps.Folder||k==Steps.FileOpen||k==Steps.Sound||k==Steps.Python||k==Steps.Create||k==Steps.CopyIncoming;
    }
    void QuickCommand() {
        pendingFrom=DefaultTail();pendingFalse=false;
        editing=actions.Count+1;
        ConfigureAction(Steps.Command,"");
    }
    void ResetOptions() {
        Get<CheckBox>("SendPhone").IsChecked=false;
        selectedApp=null;
        Get<ListBox>("AppList").SelectedIndex=-1;
        Box("AppSearch").Clear();
        Box("Interpreter").Clear();
        Box("Args").Clear();
        Box("Working").Clear();
        Choice("WaitMode").SelectedIndex=0;
        Get<CheckBox>("Console").IsChecked=false;
    }
    void LoadOptions(StepOptions o) {
        Get<CheckBox>("SendPhone").IsChecked=o!=null && o.SendPhone;
        if(o==null) return;
        selectedApp=o.AppId;
        Box("Args").Text=o.Arguments;
        Box("Interpreter").Text=o.Interpreter;
        Box("Working").Text=o.WorkingDirectory;
        Get<CheckBox>("Console").IsChecked=o.ShowConsole;
        Choice("WaitMode").SelectedIndex=o.ContinueImmediately ? 1:0;
    }
    void LayoutActions() {
        int k=Choice("Then").SelectedIndex;
        if(k<0) return;
        bool process=k==Steps.Python || k==Steps.Command;
        bool editor=Get<StackPanel>("ActionPanel").Visibility==Visibility.Visible && Get<Grid>("Shade").Visibility==Visibility.Visible;
        Show("PythonOptions",k==Steps.Python);
        Show("SendPhone",k==Steps.Notify);
        Show("ProcessOptions",process);
        Show("AppPicker",k==Steps.App);
        Show("PickTarget",IsPath(k));
        Show("RunNow",editor && process && trigger>=0);
        if(editor) {
            Get<Button>("Apply").Content=trigger<0 ? "Run now" : editing>actions.Count ? "Add action":"Done";
            if(k==Steps.App && catalog==null) RefreshApps();
        }
        Get<Button>("PickTarget").Content=k==Steps.App?"Browse .exe":k==Steps.Python?"Browse .py":"Choose…";
        Box("Target").IsReadOnly=k==Steps.App && selectedApp!=null;
        Box("Target").TextWrapping=k==Steps.Command ? TextWrapping.Wrap : TextWrapping.NoWrap;

        Box("Target").MaxHeight=92;
        Box("Target").VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        Get<TextBlock>("TargetLabel").Text=Steps.Labels[k];
        Get<TextBlock>("ActionHint").Text=Steps.Tips[k];
    }
    Step EditorStep() {
        int k=Choice("Then").SelectedIndex;
        var s=new Step {Kind=k,Value=Box("Target").Text.Trim()};
        if(k==Steps.Notify && Get<CheckBox>("SendPhone").IsChecked==true) s.Options=new StepOptions { SendPhone=true };
        if(k==Steps.App && selectedApp!=null) s.Options=new StepOptions { AppId=selectedApp };
        if(k==Steps.Command || k==Steps.Python)
            s.Options=new StepOptions { WorkingDirectory=Box("Working").Text.Trim(),Interpreter=Box("Interpreter").Text.Trim(),
                Arguments=Box("Args").Text.Trim(), ShowConsole=Get<CheckBox>("Console").IsChecked==true, ContinueImmediately=Choice("WaitMode").SelectedIndex==1 };
        if(k==Steps.CopyIncoming && !HasFileInput()) throw new Exception("Choose a file event before adding this step.");
        Steps.Check(s);
        return s;
    }
    void RunOnce(Step step) {
        if(step.Kind==Steps.CopyIncoming) throw new Exception("Use Test flow to choose a sample file.");
        if (trigger<0) ClosePanel(false);
        else {
            Get<TextBlock>("ActionHint").Text="Started once. See Activity for the result. Add action to keep this step.";
        }
        Execute(new Rule {Name=Steps.Titles[step.Kind],Trigger=3,Action=step.Kind,Target=step.Value,Options=step.Options},new Signal { Kind=3 });
    }
    void TestFlow() {
        var r=Read();
        r.Validate();
        if(r.Entries().Count()>1 || r.HasTrigger(5)) {
            testRule=r;
            Choice("TestSource").ItemsSource=r.Entries().Select(entry=>SourceTitle(entry.Value)+" · "+SourceDetail(entry.Value)).ToList();
            Choice("TestSource").SelectedIndex=0;
            Panel("Test workflow","TestPanel");
        } else TestEntry(r,0);
    }
    bool PickFile(string field,string filter) {
        var dialog=new OpenFileDialog {Filter=filter,CheckFileExists=true};
        if(dialog.ShowDialog(window)!=true) return false;
        Box(field).Text=dialog.FileName;
        return true;
    }
    void PickTarget() {
        switch(Choice("Then").SelectedIndex) {
            case Steps.App:
                if(PickFile("Target","Applications|*.exe")) {
                    Get<ListBox>("AppList").SelectedIndex=-1;
                    selectedApp=null;
                    LayoutActions();
                }
                break;
            case Steps.Python: PickFile("Target","Python scripts|*.py");break;
            case Steps.Sound: PickFile("Target","Wave audio|*.wav");break;
            case Steps.FileOpen: PickFile("Target","All files|*.*");break;
            default: Browse("Target");break;
        }
    }
    void FilterApps() {
        string text=Box("AppSearch").Text.Trim();
        Show("SearchHint",text.Length==0);
        if(catalog==null) return;
        var matches=catalog.Where(a=>a.Name.IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
        var appList=Get<ListBox>("AppList");
        appList.ItemsSource=matches;
        if(matches.Count>0) appList.ScrollIntoView(matches[0]);
        Get<TextBlock>("AppCount").Text=matches.Count==0 ? "No matches. Try Browse .exe." : matches.Count==1 ? "1 match" : matches.Count+" apps · Select one to use it";
    }
    void RefreshApps() {
        if(loadingApps) return;
        loadingApps=true;
        Get<TextBlock>("AppCount").Text="Reading Windows apps…";
        var thread=new Thread(()=>{
            List<InstalledApp> found=null;
            try { found=InstalledApp.Catalog(); } catch(Exception) { /* Manual selection remains available. */ }
            window.Dispatcher.BeginInvoke(new Action(()=>{
                loadingApps=false;
                if(found==null) { Get<TextBlock>("AppCount").Text="Windows apps unavailable. Use Browse .exe.";return; }
                catalog=found;
                FilterApps();
            }));
        });
        thread.IsBackground=true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
}

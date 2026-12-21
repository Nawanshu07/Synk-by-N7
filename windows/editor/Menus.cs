using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

partial class App {
    List<Rule> templates;
    Store library;
    Rule pendingTemplate;
    readonly List<Rule> selection = new List<Rule>();
    Point anchor;
    void Anchor(FrameworkElement element) {
        var layer=Get<Canvas>("MenuLayer");
        var root=(UIElement)layer.Parent;
        anchor=element.IsMouseOver ? Mouse.GetPosition(root) :
            element.TranslatePoint(new Point(element.ActualWidth/2,Math.Min(element.ActualHeight,86)),root);
    }
    void CloseMenu() { Show("MenuLayer",false); }
    void BeginMenu() {
        Get<StackPanel>("Picker").Children.Clear();
        anchor=Mouse.GetPosition((UIElement)Get<Canvas>("MenuLayer").Parent);
    }
    void DisplayMenu(string title) {
        var layer=Get<Canvas>("MenuLayer");
        var flyout=Get<Border>("Flyout");
        Get<TextBlock>("MenuHeading").Text=title;
        Show("MenuLayer",true);
        layer.UpdateLayout();
        Canvas.SetLeft(flyout,Math.Max(8,Math.Min(anchor.X+4,layer.ActualWidth-flyout.ActualWidth-10)));
        Canvas.SetTop(flyout,Math.Max(8,Math.Min(anchor.Y+5,layer.ActualHeight-flyout.ActualHeight-10)));
        Fade(flyout);
        layer.Focusable=true;
        layer.Focus();
    }
    void Line() {
        Get<StackPanel>("Picker").Children.Add(new Border {Height=1, Background=Paint("#424242"),Margin=new Thickness(0,4,0,4)});
    }
    void Row(string glyph,string title,Action run,string hint="",string help="",bool enabled=true) {
        var row=new DockPanel();
        var icon=new TextBlock {FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=glyph,Width=25,FontSize=14,VerticalAlignment=VerticalAlignment.Center};
        row.Children.Add(icon);
        var shortcut=new TextBlock {Text=hint,Opacity=.75,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(shortcut,Dock.Right);
        row.Children.Add(shortcut);
        row.Children.Add(new TextBlock {Text=title,VerticalAlignment=VerticalAlignment.Center});
        var btn=new Button {Content=row,Style=(Style)window.FindResource("MenuRow"),IsEnabled=enabled};
        if(glyph=="\uE74D") btn.Foreground=Paint("#FF9A94");
        if (help!="") btn.ToolTip=help;
        System.Windows.Automation.AutomationProperties.SetName(btn,title);
        btn.Click+=delegate {
            CloseMenu();
            try { run(); } catch(Exception ex) { ShowError(ex,title); }
        };
        Get<StackPanel>("Picker").Children.Add(btn);
    }
    void NodeMenu(int index) {
        if(trigger<0 || index>actions.Count) { OpenNode(index); return; }
        BeginMenu();
        bool input=Flow.IsInput(actions,index),branch=Flow.IsIf(actions,index);
        Row("\uE70F",input?"Change trigger":branch?"Edit condition":"Edit action",()=>OpenNode(index));
        Row("\uE710",branch?"Add to True":connections.Any(l=>l.From==index)?"Add parallel action":"Add action",()=>AppendMenu(index,false));
        if(branch) Row("\uE710","Add to False",()=>AppendMenu(index,true));
        if(!input && !branch) Row("\uE8C8","Duplicate action",()=>{
            editing=actions.Count+1;pendingFrom=index;pendingFalse=false;
            StoreNode(actions[index-1].Copy()); Arrange();
            AnimateWire(connections.Last());
        });
        foreach(var edge in connections.Where(l=>l.From==index).ToArray()) {
            var link=edge;
            var dest=actions[link.To-1];
            string detail=dest.Kind==Flow.If?ConditionSummary(dest):ActionDetail(dest);
            Row("\uE74D","Disconnect "+(branch?(link.Otherwise?"False ":"True "):"")+"→ "+NodeTitle(link.To),()=>{
                Disconnect(link);
            },"",detail);
        }
        if(index>0 || actions.Any(s=>s.Kind==Flow.Input)) {
            Line();
            Row("\uE74D","Remove node",()=>RemoveNode(index));
        }
        DisplayMenu(input?SourceTitle(SourceAt(index)):branch?"If / Else":verbs[actions[index-1].Kind]);
    }
    void WorkflowMenu() {
        BeginMenu();
        Row("\uE710","New workflow…",()=>NameWorkflow(true,null),"Ctrl+N");
        Row("\uE70F","Rename workflow…",RenameCurrent,"F2");
        Row("\uE74E","Save flow",SaveWorkflow,"Ctrl+S","",actions.Count>0);
        Row("\uE8B7","Save as template…",()=>NameTemplate(Read()),"","",actions.Count>0);
        Line();
        Row("\uE756","Run command…",QuickCommand);
        Row("\uE8FD","Combine workflows…",CombinePanel);
        Row("\uE9A6","Arrange nodes",Arrange);
        Row("\uE9A7","Fit to view",FitGraph);
        DisplayMenu("Workflow");
    }
    bool creatingWorkflow;
    Rule renameSource;
    void RenameCurrent() { NameWorkflow(false,list.SelectedItem as Rule); }
    void NameWorkflow(bool create,Rule source) {
        creatingWorkflow=create;
        renameSource=source;
        var input=Box("WorkflowName");
        if(create) {
            string name="Untitled workflow";
            int suffix=2;
            while(rules.Any(r=>String.Equals(r.Name,name,StringComparison.OrdinalIgnoreCase)))
                name="Untitled workflow "+suffix++;
            input.Text=name;
        } else input.Text=source==list.SelectedItem?Box("RuleName").Text:source.Name;
        Show("FirstTriggerPanel",create);
        Choice("FirstTrigger").SelectedIndex=0;
        Get<Button>("ConfirmName").Content=create?"Create workflow":"Rename";
        Panel(create?"New workflow":"Rename workflow","WorkflowNamePanel");
        input.Focus();
        input.SelectAll();
    }
    void CommitName(Rule source,string value) {
        string name=value.Trim();
        if(name.Length==0) throw new Exception("Enter a workflow name.");
        // Persist just the name. Reloading the list here would lose pending graph edits.
        if(source!=null && source.Name!=name) {
            var previous=source.Name;
            source.Rename(name);
            try {store.Save(rules);}
            catch {source.Rename(previous);throw;}
        }
        if(source==list.SelectedItem) Box("RuleName").Text=name;
    }
    void InitWorkflowNames() {
        var first=Choice("FirstTrigger");
        int[] triggerIds={-1,7,1,6,0,5,2,3,4};
        string[] hints={"Start with a blank canvas and add a trigger later.",
            "Run from CMD on your paired phone. Add an action, enable the workflow and save it.",
            "Choose the time of day for this workflow.",
            "Record a key combination to run the workflow.",
            "Choose a folder and the filenames to watch.",
            "Select a device and choose connection or removal.",
            "Run after you unlock your Windows session.",
            "Run each time Synk opens.",
            "Start Synk and run the workflow when you sign in."};
        foreach(int kind in triggerIds) first.Items.Add(kind<0?"Choose later":triggers[kind]);
        first.SelectionChanged+=delegate {
            if(first.SelectedIndex<0)return;
            Get<TextBlock>("FirstHint").Text=hints[first.SelectedIndex];
            if(creatingWorkflow) Get<Button>("ConfirmName").Content=first.SelectedIndex==0?"Create workflow":"Set up trigger";
        };
        Click("New",()=>NameWorkflow(true,null));
        Click("RenameWorkflow",RenameCurrent);
        Click("CancelName",()=>ClosePanel(true));
        var field=Box("WorkflowName");
        var confirm=Get<Button>("ConfirmName");
        field.TextChanged+=delegate {confirm.IsEnabled=!String.IsNullOrWhiteSpace(field.Text);};
        field.PreviewKeyDown+=(s,e)=>{
            if(e.Key!=Key.Enter) return;
            e.Handled=true;
            if(confirm.IsEnabled) confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        Click("ConfirmName",()=>{
            string name=field.Text.Trim();
            if(name.Length==0) return;
            int firstKind=creatingWorkflow ? triggerIds[first.SelectedIndex] : -1;
            if(creatingWorkflow) Draft(3);
            CommitName(renameSource,name);
            ClosePanel(false);
            if(firstKind>=0) {
                editing=0; editingSource=null;
                ConfigureTrigger(firstKind);
                Get<Button>("Apply").Content="Add trigger";
                return;
            }
            if(renameSource!=null) Get<TextBlock>("Feedback").Text="Workflow renamed";
        });
        var title=Box("RuleName");
        string original="";
        title.GotKeyboardFocus+=delegate {original=title.Text;};
        title.PreviewKeyDown+=(s,e)=>{
            if(e.Key!=Key.Enter && e.Key!=Key.Escape) return;
            e.Handled=true;
            if(e.Key==Key.Escape) title.Text=original;
            else {
                try {
                    CommitName(list.SelectedItem as Rule,title.Text);
                    Get<TextBlock>("Feedback").Text=list.SelectedItem==null?"Draft renamed":"Workflow renamed";
                }
                catch(Exception ex) {ShowError(ex,"ConfirmName");return;}
            }
            Get<Button>("RenameWorkflow").Focus();
        };
    }
    void NameTemplate(Rule r) {
        pendingTemplate=r;
        Box("TemplateName").Text=r.Name;
        Panel("Save as template","NamePanel");
        Box("TemplateName").Focus();
        Box("TemplateName").SelectAll();
    }
    void SaveTemplate() {
        string name=Box("TemplateName").Text.Trim();
        if (name.Length==0) throw new Exception("Enter a template name.");
        var next=new List<Rule>(templates);
        int existing=next.FindIndex(t=>String.Equals(t.Name,name,StringComparison.OrdinalIgnoreCase));
        if(existing>=0 && !Prompt(window,"Replace template?","A template named “"+name+"” already exists. Replacing it will overwrite the saved version.",PromptKind.Replace)) return;
        pendingTemplate.Name=name;
        if(existing>=0) next[existing]=pendingTemplate; else next.Add(pendingTemplate);
        WriteLibrary(next);
        ClosePanel(false);
        Log("Template saved");
    }
    void WriteLibrary(List<Rule> next) {
        library.Save(next);
        templates=library.Load();
        RefreshLibrary();
    }
    void DeleteTemplate(Rule r) {
        var next=new List<Rule>(templates);
        next.Remove(r);
        WriteLibrary(next);
        Log("Template deleted");
    }
    void RefreshLibrary() {
        var panel=Get<StackPanel>("TemplateList");
        panel.Children.Clear();
        foreach (var item in templates) {
            Rule template=item;
            var row=new DockPanel();
            FrameworkElement art=Icon(TriggerIcon(template.Trigger),15);
            if(template.Trigger>=0 && template.Trigger<3) {
                var key=new[]{"FolderArt","ClockArt","LockArt"}[template.Trigger];
                art=new ContentControl {Width=19,Height=19,Content="glyph",ContentTemplate=(DataTemplate)window.FindResource(key)};
            }
            art.Margin=new Thickness(0,0,10,0);
            row.Children.Add(art);
            var nameLabel=Label(template.Name,14,"#F0F0F2");
            nameLabel.SetResourceReference(TextBlock.FontSizeProperty,"BodySize");
            row.Children.Add(nameLabel);
            var button=new Button { Style=(Style)window.FindResource("Nav"), Content=row, DataContext=template, ToolTip=template.Name+"  ·  Right-click for options" };
            System.Windows.Automation.AutomationProperties.SetName(button,template.Name);
            Action load=()=>{list.SelectedIndex=-1; Edit(template,0);};
            button.Click+=delegate { load(); };
            button.PreviewMouseRightButtonUp+=(s,e)=>{
                e.Handled=true;
                BeginMenu();
                Row("\uE8E5","Use template",load);
                Line();
                Row("\uE74D","Delete template…",()=>{
                    if(Prompt(window,"Delete template?","“"+template.Name+"” will be removed from Templates. Your saved workflows will stay intact.",PromptKind.Delete))
                        DeleteTemplate(template);
                });
                DisplayMenu(template.Name);
            };
            panel.Children.Add(button);
        }
    }
    void RestoreExamples() {
        var next=new List<Rule>(templates);
        for(int i=0;i<3;i++) {
            var starter=Example(i);
            if(!next.Exists(x=>String.Equals(x.Name,starter.Name,StringComparison.OrdinalIgnoreCase))) next.Add(starter);
        }
        WriteLibrary(next);
    }
    void CombinePanel() {
        selection.Clear();
        Choice("MergeMode").SelectedIndex=0;
        var panel=Get<StackPanel>("Sources");
        panel.Children.Clear();
        foreach(var item in rules) {
            Rule source=item;
            var btn=new Button {Style=(Style)window.FindResource("Nav"),DataContext=source,Margin=new Thickness(0,1,0,1)};
            btn.Click+=delegate {
                if(!selection.Remove(source)) selection.Add(source);
                RefreshSelection();
            };
            panel.Children.Add(btn);
        }
        RefreshSelection();
        Panel("Combine workflows","CombinePanel");
    }
    void RefreshSelection() {
        foreach(Button button in Get<StackPanel>("Sources").Children) {
            var r=(Rule)button.DataContext;
            int n=selection.IndexOf(r);
            button.Tag=n<0 ? null:"Selected";
            button.Content=Label((n<0 ? "＋" : (n+1).ToString())+"    "+r.Name+"   ·   "+triggers[r.Trigger],13,"#EEEEF0");
            button.ToolTip=r.Name;
        }
        bool graph=selection.Any(r=>!r.IsChain());
        if(graph) Choice("MergeMode").SelectedIndex=1;
        Choice("MergeMode").IsEnabled=!graph;
        Get<Button>("Merge").IsEnabled=selection.Count>=2;
        Get<TextBlock>("MergeHint").Text=rules.Count<2 ? "Save at least two workflows to combine them." :
            selection.Count==0 ? "Choose the workflow that starts the sequence." :
            selection.Count+" selected   ·   "+selection.Sum(r=>r.Sequence().Count(s=>s.Kind<Flow.If))+" actions";
    }
    void Combine() {
        if(selection.Count<2) return;
        var result=Rule.CombineGraphs(selection,Choice("MergeMode").SelectedIndex==1);
        list.SelectedIndex=-1;
        ClosePanel(false);
        Edit(result,0);
        Arrange();
        Get<TextBlock>("Feedback").Text="Draft only. Enable and save when ready.";
    }
    static Rule CopyWorkflow(Rule source) {
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
        return json.Deserialize<Rule>(json.Serialize(source));
    }
    void DuplicateWorkflow(Rule source) {
        int index=rules.IndexOf(source);
        if(index<0) return;
        var copy=CopyWorkflow(source);
        copy.Enabled=false;
        for(int i=1;;i++) {
            string suffix=i==1?" copy":" copy "+i;
            copy.Name=source.Name.Substring(0,Math.Min(64-suffix.Length,source.Name.Length)).TrimEnd()+suffix;
            if(!rules.Any(r=>String.Equals(r.Name,copy.Name,StringComparison.OrdinalIgnoreCase))) break;
        }
        var next=new List<Rule>(rules);
        next.Insert(index+1,copy);
        SaveLibrary(next,list.SelectedItem as Rule,true);
        list.ScrollIntoView(copy);
        Log("Duplicated as “"+copy.Name+"” · Disabled");
    }
    void InitMenus() {
        library=new Store(store.TemplatePath);
        templates=File.Exists(store.TemplatePath) ? library.Load() : new List<Rule>{Example(0),Example(1),Example(2)};
        RefreshLibrary();
        Click("Combine",CombinePanel);
        Click("Merge",Combine);
        Click("SaveTemplate",SaveTemplate);
        Click("Options",WorkflowMenu);
        Click("TemplateMenu",()=>{
            BeginMenu();
            Row("\uE74E","Save as template…",()=>NameTemplate(Read()),"","",actions.Count>0);
            Row("\uE777","Restore starter templates",RestoreExamples);
            Row("\uE8FD","Try If / Else example",BranchExample);
            Row("\uE8FD","Try parallel example",ParallelExample);
            DisplayMenu("Templates");
        });
        list.PreviewMouseRightButtonDown+=(s,e)=>{
            var item=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(item==null) return;
            e.Handled=true;
            var source=(Rule)item.Content;
            BeginMenu();
            Row("\uE70F","Rename workflow…",()=>NameWorkflow(false,source));
            Row("\uE8C8","Duplicate workflow",()=>DuplicateWorkflow(source),"","Copy the saved version as a disabled workflow");
            Row("\uE8B7","Save as template…",()=>NameTemplate(CopyWorkflow(source)));
            Row("\uE8FD","Combine with…",()=>{ CombinePanel(); selection.Add(source);RefreshSelection(); });
            Line();
            Row("\uE74D","Delete workflow…",()=>DeleteWorkflow(source));
            DisplayMenu(source.Name);
        };
        viewport.MouseRightButtonUp+=(s,e)=>{e.Handled=true; WorkflowMenu();};
        var layer=Get<Canvas>("MenuLayer");
        layer.MouseDown+=(s,e)=>{ if(e.OriginalSource==layer){CloseMenu();e.Handled=true;} };
        window.Deactivated+=delegate { CloseMenu(); };
    }
}

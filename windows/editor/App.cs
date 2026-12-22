using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using Forms = System.Windows.Forms;

partial class App {
    Window window;
    Forms.NotifyIcon tray;
    Store store = new Store(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutomationHub", "rules.json"));
    List<Rule> rules;
    EventEngine engine;
    bool paused, quitting;
    ListBox list;
    T Get<T>(string id) where T : class { return (T)window.FindName(id); }
    TextBox Box(string id) { return Get<TextBox>(id); }
    ComboBox Choice(string id) { return Get<ComboBox>(id); }
    void Show(string id, bool visible) { Get<UIElement>(id).Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }
    void Click(string id, Action action) {
        Get<Button>(id).Click += delegate {
            try { action(); } catch (Exception ex) { ShowError(ex,id); }
        };
    }
    void Log(string text) {
        var items = Get<ListBox>("History").Items;
        items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "    " + text);
        var feedback = Get<TextBlock>("Feedback");
        feedback.Text = text;
        feedback.ToolTip = text;
        if (items.Count > 60) items.RemoveAt(60);
    }
    System.Threading.CancellationTokenSource runs=new System.Threading.CancellationTokenSource();
    async void Execute(Rule rule,Signal signal,int start=0) {
        string outcome="Finished";
        try {
            bool trace=rule==list.SelectedItem || !rules.Contains(rule);
            await rule.RunAsync(signal,msg=>tray.ShowBalloonTip(4000,rule.Name,msg,Forms.ToolTipIcon.Info),runs.Token,start,edge=>{if(trace) Pulse(edge);});
            Log(rule.Name+"   ·   Workflow finished");
        } catch (OperationCanceledException) { outcome="Stopped"; Log(rule.Name+"   ·   Stopped"); }
        catch (Exception ex) { outcome="Failed. Check Activity on the PC."; Log(rule.Name+"   ·   "+ex.Message); }
        finally { if(signal.MobileRequest!=null) CompleteMobile(signal.MobileRequest,outcome); }
    }
    void CancelPending() {
        runs.Cancel();runs.Dispose();runs=new System.Threading.CancellationTokenSource();
    }
    void Stop() {
        engine.Reset();
    }
    void Restart() {
        Stop();
        if (!paused) foreach (var item in rules) {
            Rule r = item;
            if (!r.Enabled) continue;
            try {r.Validate();} catch(Exception ex) { Log(r.Name+"   ·   "+ex.Message);continue; }
            foreach(var entry in r.Entries()) {
                var source=entry.Value;
                // Coalesce bursts so copying a directory doesn't launch hundreds of apps.
                var clock = new System.Diagnostics.Stopwatch();
                try {
                    engine.Subscribe(source, signal=>{
                        if (source.Trigger==0 && !r.PerFile() && clock.IsRunning && clock.ElapsedMilliseconds < 3000) return;
                        clock.Restart();
                        Execute(r,signal,entry.Key);
                    }, msg => Log(r.Name + "   ·   " + msg));
                } catch (Exception ex) { Log(r.Name + "   ·   " + ex.Message); }
            }
        }
        RefreshMobile();
        Get<TextBlock>("Status").Text = paused ? "Paused" : engine.Count + " active";
        Get<Button>("Pause").Content = paused ? "\uE768" : "\uE769";
        Get<Button>("Pause").ToolTip = paused ? "Resume all rules" : "Pause all rules";
    }
    void Layout() {
        ShowBuilder();
        Show("Files", Choice("When").SelectedIndex == 0);
        Show("Daily", Choice("When").SelectedIndex == 1);
        LayoutActions();
        int trigger = Choice("When").SelectedIndex;
        Get<TextBlock>("Hint").Text = trigger == 0 ? "Use * to match all files. File-based actions run per matching event." :
            trigger == 1 ? "Enter local time in 24-hour format, for example 09:30." :
            trigger == 5 ? "Device identity can depend on the USB port. Same model matches the vendor and product ID." :
            trigger == 7 ? "Enable and save to allow your paired phone to run this workflow from CMD. Add Run command to run a fixed Windows command." :
            trigger == 6 ? "Use Ctrl, Alt or Win with a letter, number or function key. Shift is optional." :
            trigger == 3 ? "Runs when the app starts, manually or automatically. Opening the tray window does not count. Choose Windows sign-in to start with your PC." :
            trigger == 4 ? "Runs when you sign in to Windows after startup or a restart. Enable and save this workflow to launch Synk in the tray at sign-in." :
            "Runs when you unlock your Windows session.";
    }
    Rule Example(int index) {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var example = new Rule {
            Name = new[] { "PDF alert", "Daily reminder", "On unlock", "Untitled workflow" }[index],
            Folder = docs, Filter = index == 0 ? "*.pdf" : "*", Time = "09:00", Enabled = true,
            Trigger = index == 3 ? 0 : index, Action = index == 2 ? 1 : 0,
            Target = new[] { "A new PDF is in your folder.", "Time to plan your day.", docs, "" }[index]
        };
        return example;
    }
    void Draft(int index) {
        list.SelectedIndex = -1;
        Edit(Example(index),index);
    }
    void Edit(Rule r, int draftMode) {
        Show("Delete", draftMode < 0);
        Get<TextBlock>("Feedback").Text = "";


        Box("RuleName").Text = r.Name;
        Box("Folder").Text = r.Folder;
        Box("Filter").Text = r.Filter;
        Box("Time").Text = r.Time;
        Choice("When").SelectedIndex = r.Trigger;
        Choice("Then").SelectedIndex = r.Action<Steps.Titles.Length?r.Action:0;
        Box("Target").Text = r.Target;
        Get<CheckBox>("Enabled").IsChecked = r.Enabled;
        Layout();
        LoadGraph(r,draftMode==3);
    }
    Rule ReadFields() {
        return new Rule { Name=Box("RuleName").Text.Trim(), Folder=Box("Folder").Text.Trim(),
            Filter=Box("Filter").Text.Trim(), Time=Box("Time").Text.Trim(), Target=Box("Target").Text.Trim(),
            Trigger=Choice("When").SelectedIndex, Action=Choice("Then").SelectedIndex,
            Enabled=Get<CheckBox>("Enabled").IsChecked == true };
    }
    void SaveWorkflow() {
        var next=new List<Rule>(rules);
        var r=Read();
        if(String.IsNullOrWhiteSpace(r.Name)) throw new Exception("Enter a workflow name.");
        if(r.Enabled) {
            r.Validate();
            if(r.HasTrigger(7) && !Prompt(window,"Allow mobile trigger?",
                "Your paired phone can run all steps connected to this trigger, including commands, as your Windows user. Review the steps before enabling. Disable the workflow and save to revoke access.",PromptKind.Allow)) return;
            foreach(var pair in r.Entries()) if(pair.Value.Trigger==6) engine.CheckShortcut(pair.Value.Event,false);
        }
        if(list.SelectedIndex>=0) next[list.SelectedIndex]=r; else next.Add(r);
        SaveLibrary(next,r,false);
        Log("Workflow saved");
    }
    void DeleteWorkflow(Rule source) {
        if(source==null || !rules.Contains(source)) return;
        if(!Prompt(window,"Delete workflow?","“"+source.Name+"” will be permanently removed from your workflows.",PromptKind.Delete)) return;
        var next=new List<Rule>(rules);
        next.Remove(source);
        bool current=source==list.SelectedItem;
        SaveLibrary(next,current?null:list.SelectedItem as Rule,!current);
        Log("Workflow deleted");
    }
    bool refreshingList;
    void SaveLibrary(List<Rule> next,Rule selected,bool keepEditor) {
        var before=Startup.Mode(rules);
        var after=Startup.Mode(next);
        Startup.Change(before,after);
        try {store.Save(next);}
        catch {Startup.Change(after,before);throw;}
        bool subscriptionsChanged=!keepEditor || rules.Any(r=>r.Enabled && !next.Contains(r));
        rules=next;
        refreshingList=true;
        try {list.ItemsSource=rules;list.SelectedItem=selected;}
        finally {refreshingList=false;}
        if(!keepEditor) {
            if(selected==null) Draft(3);
            else Edit(selected,-1);
        }
        Show("Empty",rules.Count==0);
        if(subscriptionsChanged) Restart();
    }
    void Browse(string field) {
        using (var dialog = new Forms.FolderBrowserDialog()) {
            if (dialog.ShowDialog() == Forms.DialogResult.OK) Box(field).Text = dialog.SelectedPath;
        }
    }
    void Open() {
        window.Show();
        window.WindowState = WindowState.Normal;
        window.Activate();
    }
    void UpdateWindowFrame() {
        bool full=window.WindowState==WindowState.Maximized;
        var radius=System.Windows.Shell.WindowChrome.GetWindowChrome(window).CornerRadius;
        double inner=full?0:Math.Max(0,radius.TopLeft-1);
        Get<Border>("WindowFrame").CornerRadius=full?new CornerRadius(0):radius;
        Get<Border>("Sidebar").CornerRadius=new CornerRadius(0);
        var frame=Get<Border>("WindowFrame");
        if(frame.ActualWidth>0 && frame.ActualHeight>0) frame.Clip=new System.Windows.Media.RectangleGeometry(new Rect(0,0,frame.ActualWidth,frame.ActualHeight),full?0:radius.TopLeft,full?0:radius.TopLeft);
        Get<Button>("Maximize").Content=full?"\uE923":"\uE922";
    }
    void Start() {
#if !EDITOR_TESTS
        PrepareProfile();
#endif
        rules = store.Load();
        var app = new Application();
        InitTheme();
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            window = (Window)LoadThemedXaml(stream);
        window.FontFamily = new System.Windows.Media.FontFamily(new Uri("pack://application:,,,/"), "./assets/fonts/#Inter Text");
        var displayFace = new System.Windows.Media.FontFamily(new Uri("pack://application:,,,/"), "./assets/fonts/#Fraunces");
        Get<TextBox>("RuleName").FontFamily = displayFace;
        Get<TextBlock>("Title").FontFamily = displayFace;
        window.Icon = LoadLogo();
        Get<Image>("Brand").Source = LoadLogo("Wordmark");
        Click("Close", () => window.Hide());
        Click("Minimize", () => window.WindowState = WindowState.Minimized);
        Click("Maximize", () => window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        UpdateWindowFrame();
        window.StateChanged += delegate { UpdateWindowFrame(); };
        window.SizeChanged += delegate { UpdateWindowFrame(); };
        InitAppearance();
        InitBuilder();
        InitGraph();
        list = Get<ListBox>("Rules");
        list.ItemsSource = rules;
        list.SelectionChanged += delegate { if (!refreshingList && list.SelectedItem != null) Edit((Rule)list.SelectedItem, -1); };
        Box("Folder").TextChanged += delegate {
            var path = Box("Folder").Text.Trim().TrimEnd('\\');
            var name = path.Substring(path.LastIndexOf('\\') + 1);
            Get<TextBlock>("FolderName").Text = name.Length == 0 ? "Choose a folder" : name;
        };
        Choice("When").SelectionChanged += delegate { Layout(); };
        InitActions();
        InitWorkflowNames();
        InitMenus();
        var activity = Get<Popup>("ActivityPopup");
        Click("Activity", () => activity.IsOpen = !activity.IsOpen);
        window.PreviewKeyDown += (sender, e) => {
            if (phoneOpen) return;
            if (RecordKey(e)) return;
            if (Get<Canvas>("MenuLayer").IsVisible) {
                if(e.Key==Key.Escape) CloseMenu();
                else if(e.Key==Key.Down || e.Key==Key.Up) {
                    var focus=Keyboard.FocusedElement as UIElement;
                    if(focus!=null) focus.MoveFocus(new TraversalRequest(e.Key==Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
                } else return;
                e.Handled=true;return;
            }
            if (Get<Grid>("Shade").IsVisible) {
                if (e.Key==Key.Escape) { ClosePanel(true); e.Handled=true; }
                return;
            }
            if (e.Key == Key.Escape && activity.IsOpen) { activity.IsOpen = false; e.Handled = true; }
            if(e.Key==Key.F2 && Keyboard.Modifiers==ModifierKeys.None) {
                e.Handled=true;
                RenameCurrent();
                return;
            }
            if (Keyboard.Modifiers != ModifierKeys.Control || (e.Key != Key.S && e.Key != Key.N)) return;
            if (e.Key==Key.S && !Get<Button>("Save").IsEnabled) return;
            Get<Button>(e.Key == Key.S ? "Save" : "New").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            e.Handled = true;
        };
        Click("Save", SaveWorkflow);
        Click("Delete", () => DeleteWorkflow(list.SelectedItem as Rule));
        Click("Pause", delegate { paused = !paused; if(paused) CancelPending(); Restart(); });
        Click("Test",TestFlow);
        Click("PickFolder", () => Browse("Folder"));
        Show("Empty", rules.Count == 0);
        if (rules.Count > 0) list.SelectedIndex = 0; else Draft(3);
        using (tray = new Forms.NotifyIcon()) {
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray.Text = "Synk";
            tray.ContextMenu = new Forms.ContextMenu();
            tray.ContextMenu.MenuItems.Add("Open Synk", delegate { Open(); });
            tray.ContextMenu.MenuItems.Add("Exit", delegate { quitting = true; window.Close(); });
            tray.DoubleClick += delegate { Open(); };
            tray.Visible = !smoke;
            window.Closing += (s,e) => { if (!quitting) { e.Cancel = true; window.Hide(); } };
            Get<ListBox>("History").Items.Add("Closing the window keeps rules running. Use the tray menu to exit.");
            engine=new EventEngine(window);
            Restart();
            bool login=Array.IndexOf(Environment.GetCommandLineArgs(),"--sign-in")>=0;
            window.Loaded += delegate {
                if (login) window.Hide();
#if !EDITOR_TESTS
                StartConnection();
#endif
                engine.PublishStartup(login);
            };
            try { app.Run(window); } finally { StopConnection();StopRecording();runs.Cancel();engine.Dispose(); }
        }
    }
    [STAThread]
    static void Main() {
        if(smoke) { try { new App().Start(); } catch(Exception e){Console.Error.WriteLine(e); Environment.ExitCode=9;} return; }
        bool first;
        using (var mutex = new System.Threading.Mutex(true, @"Local\AutomationWorkflowHub47831", out first)) {
            if (!first) { Prompt(null,"Synk is already running","Double-click the Synk icon in the system tray to open the editor.",PromptKind.Information); return; }
            try { new App().Start(); } catch (Exception ex) { Prompt(null,"Couldn’t start Synk",ex.Message,PromptKind.Warning,ex.ToString()); }
        }
        if(restartForTheme) System.Diagnostics.Process.Start(Assembly.GetExecutingAssembly().Location);
    }
}

using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

class Tests {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    static void UsbDisconnect(Window w,string path) {
        var bytes=System.Text.Encoding.Unicode.GetBytes(path+"\0");
        var block=Marshal.AllocHGlobal(bytes.Length+28);
        try {
            Marshal.WriteInt32(block,bytes.Length+28);
            Marshal.WriteInt32(block,4,5);
            Marshal.Copy(new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED").ToByteArray(),0,IntPtr.Add(block,12),16);
            Marshal.Copy(bytes,0,IntPtr.Add(block,28),bytes.Length);
            SendMessage(new WindowInteropHelper(w).Handle,0x219,new IntPtr(0x8004),block);
        } finally { Marshal.FreeHGlobal(block); }
        w.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
    }
    static void Check(bool ok, string label) {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }
    static System.Windows.Shapes.Path[] WireEffects(Canvas world) {
        return world.Children.OfType<System.Windows.Shapes.Path>().Where(p=>Canvas.GetZIndex(p)==1).ToArray();
    }
    static void Capture(FrameworkElement w, string name) {
        w.UpdateLayout();
        if (Environment.GetEnvironmentVariable("TRIGGER_PREVIEW") == "1") {
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(w);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using (var file = File.Create("build/" + name + ".png")) encoder.Save(file);
        }
    }
    static async System.Threading.Tasks.Task CheckActions(Window w,App app,string dir,Action<string> click) {
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var none=System.Threading.CancellationToken.None;
        Action<int> add=kind=>{
            int index=((System.Collections.Generic.List<Step>)typeof(App).GetField("actions",flags).GetValue(app)).Count+1;
            typeof(App).GetMethod("OpenNode",flags).Invoke(app,new object[]{index});
            var picker=(StackPanel)w.FindName("Picker");
            ((Border)w.FindName("Flyout")).BeginAnimation(UIElement.OpacityProperty,null);
            if(kind==2) Capture(w,"actions");
            foreach(object item in picker.Children) {
                var b=item as Button;
                if(b!=null && System.Windows.Automation.AutomationProperties.GetName(b)==Steps.Titles[kind]) {
                    b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;
                }
            }
            throw new Exception("Missing action");
        };
        Func<Rule> read=()=>(Rule)typeof(App).GetMethod("Read",flags).Invoke(app,null);
        Func<string,TextBox> box=id=>(TextBox)w.FindName(id);
        w.Width=1060;w.Height=686;
        w.UpdateLayout();
        add(2);
        var apps=(ListBox)w.FindName("AppList");
        for(int i=0;i<60 && apps.Items.Count==0;i++) await System.Threading.Tasks.Task.Delay(100);
        Check(apps.Items.Count>0,"installed app enumeration ("+apps.Items.Count+")");
        int total=apps.Items.Count;
        var first=(InstalledApp)apps.Items[0];
        foreach(InstalledApp a in apps.Items) if(a.Name=="Calculator") first=a;
        box("AppSearch").Text=first.Name.ToLowerInvariant();
        Check(apps.Items.Count>0 && apps.Items.Count<total,"search installed apps");
        apps.SelectedItem=first;
        InstalledApp.Resolve(first.Id,false);
        Check(box("Target").IsReadOnly && box("Target").Text==first.Name,"resolve installed app ID without launching");
        Capture(w,"apps");
        w.Width=w.MinWidth;w.Height=w.MinHeight;
        Capture(w,"apps-compact");
        w.Width=1060;w.Height=686;
        click("Apply");
        var selected=read();
        Check(selected.More[selected.More.Count-1].Options.AppId==first.Id,"app picker round trip");
        Steps.Check(new Step {Kind=Steps.App,Value=System.Reflection.Assembly.GetExecutingAssembly().Location});
        var work=Directory.CreateDirectory(Path.Combine(dir,"work folder")).FullName;
        var script=Path.Combine(work,"test script.py");
        var output=Path.Combine(work,"result.txt");
        var incoming=Path.Combine(dir,"file & spaces.txt");
        File.WriteAllText(incoming,"sample");
        File.WriteAllText(script,"import os, pathlib, sys\npathlib.Path('result.txt').write_text(sys.argv[1]+'|'+os.environ['TRIGGERN7_FILE'],encoding='utf-8')\n");
        add(Steps.Python);
        box("Target").Text=script;box("Target").CaretIndex=script.Length;
        box("Args").Text="\"argument with spaces\"";
        box("Working").Text=work;
        await System.Threading.Tasks.Task.Delay(200);
        Capture(w,"script");
        click("Apply");
        var saved=new Store(Path.Combine(dir,"action-settings.json"));
        saved.Save(new System.Collections.Generic.List<Rule>{read()});
        var chain=saved.Load()[0];
        var python=chain.More[chain.More.Count-1];
        Check(python.Options.WorkingDirectory==work && python.Options.Arguments.Contains("spaces"),"Python settings persistence");
        var signal=new Signal{Kind=0,FilePath=incoming};
        await Steps.Execute(python,signal,msg=>{},none);
        Check(File.ReadAllText(output)=="argument with spaces|"+incoming,"Python script, arguments and file event");
        // Both scripts must start before either can finish.
        string rendezvous=Path.Combine(work,"pair.py");
        File.WriteAllText(rendezvous,"from pathlib import Path\nimport sys, time\nPath(sys.argv[1]).touch()\nfor _ in range(200):\n    if Path(sys.argv[2]).exists(): break\n    time.sleep(.025)\nelse: sys.exit(9)\n");
        var pair=new Rule{Name="Two scripts",Trigger=3,Action=Steps.Python,Target=rendezvous,
            Options=new StepOptions{WorkingDirectory=work,Arguments="one two"},
            More=new List<Step>{new Step{Kind=Steps.Python,Value=rendezvous,Options=new StepOptions{WorkingDirectory=work,Arguments="two one"}}},
            Links=new List<Link>{new Link{From=0,To=1},new Link{From=0,To=2}}};
        await pair.RunAsync(new Signal{Kind=3},msg=>{},none);
        Check(File.Exists(Path.Combine(work,"one")) && File.Exists(Path.Combine(work,"two")),"Python branches run concurrently");
        click("Command");
        box("Target").Text="py \""+script+"\" console";
        box("Working").Text=work;
        click("Apply");
        var graph=read();
        var command=graph.More[graph.More.Count-1];
        await Steps.Execute(command,signal,msg=>{},none);
        Check(File.ReadAllText(output)=="console|"+incoming,"toolbar command launches Python");
        var fail=new Rule{Name="failure",Trigger=3,Action=Steps.Command,Target="exit /b 7",
            More=new System.Collections.Generic.List<Step>{new Step {Kind=0,Value="should not run"}}};
        bool continued=false,failed=false;
        try {await fail.RunAsync(signal,msg=>continued=true,none);}
        catch(Exception ex) {failed=ex.Message.Contains("code 7");}
        Check(failed && !continued,"command failure stops remaining actions");
        var backup=Path.Combine(work,"copies");
        await Steps.Execute(new Step{Kind=Steps.Create,Value=backup},signal,msg=>{},none);
        var copy=new Step{Kind=Steps.CopyIncoming,Value=backup};
        await Steps.Execute(copy,signal,msg=>{},none);
        await Steps.Execute(copy,signal,msg=>{},none);
        Check(File.ReadAllText(Path.Combine(backup,"file & spaces (1).txt"))=="sample","copy without overwriting");
        var inbox=Directory.CreateDirectory(Path.Combine(work,"watch")).FullName;
        var eventRule=new Rule {Trigger=0,Folder=inbox,Filter="*.txt",Name="Archive",Action=Steps.CopyIncoming,Target=backup,Enabled=true};
        var events=(EventEngine)typeof(App).GetField("engine",flags).GetValue(app);
        var arrived=new System.Threading.Tasks.TaskCompletionSource<string>();
        events.Subscribe(eventRule,data=>arrived.TrySetResult(data.FilePath),message=>arrived.TrySetException(new Exception(message)));
        var sample=Path.Combine(inbox,"incoming.txt");
        File.WriteAllText(sample,"arrival test");
        await System.Threading.Tasks.Task.WhenAny(arrived.Task,System.Threading.Tasks.Task.Delay(3000));
        Check(arrived.Task.IsCompleted && arrived.Task.Result==sample,"real file event forwards path");
        await eventRule.RunAsync(new Signal {Kind=0,FilePath=arrived.Task.Result},msg=>{},none);
        Check(File.ReadAllText(Path.Combine(backup,"incoming.txt"))=="arrival test","incoming file copied");
        eventRule.Target=inbox;
        bool rejected=false;
        try { eventRule.Validate(); } catch(Exception) {rejected=true;}
        Check(rejected,"reject copying into watched folder");
        var delay=Steps.Execute(new Step{Kind=Steps.Wait,Value="1"},signal,msg=>{},none);
        Check(!delay.IsCompleted,"nonblocking delay");
        await delay;
        if(Environment.GetEnvironmentVariable("TRIGGER_CHECK_LAUNCH")=="1") {
            var calculator=new Step {Kind=Steps.App,Value=first.Name,Options=new StepOptions {AppId=first.Id}};
            Check(first.Id=="Microsoft.WindowsCalculator_8wekyb3d8bbwe!App","Calculator app ID");
            await Steps.Execute(calculator,signal,msg=>{},none);
        }
        click("New");
        var firstTrigger=(ComboBox)w.FindName("FirstTrigger");
        Check(firstTrigger.Items.Count==9,"all trigger choices available at creation");
        firstTrigger.SelectedIndex=1;
        click("ConfirmName");
        Check(((ComboBox)w.FindName("When")).SelectedIndex==7,"new workflow opens mobile trigger configuration");
        click("Apply");
        click("New");click("ConfirmName");click("Command");
        box("Target").Text="echo Synk";
        await System.Threading.Tasks.Task.Delay(200);
        Capture(w,"command");
        Check(((Button)w.FindName("Apply")).Content.ToString()=="Run now","standalone command");
        click("Cancel");
    }
    static async System.Threading.Tasks.Task CheckGraph(Window w,App app,string dir,Action<string> click) {
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        Func<string,object[],object> call=(name,args)=>typeof(App).GetMethod(name,flags).Invoke(app,args);
        Func<Rule> read=()=>(Rule)call("Read",null);
        Action<int> pick=n=>((Button)((StackPanel)w.FindName("Picker")).Children[n]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<int,bool,string> append=(from,otherwise,text)=>{
            call("AppendMenu",new object[]{from,otherwise});pick(0);
            ((TextBox)w.FindName("Target")).Text=text;
            click("Apply");
        };
        Action<int,bool,int> connect=(from,otherwise,to)=>call("FinishWire",new object[]{from,otherwise,to});
        var none=System.Threading.CancellationToken.None;
        click("New");
        var draftName=(TextBox)w.FindName("WorkflowName");
        draftName.Text="  ";
        Check(draftName.IsVisible && !((Button)w.FindName("ConfirmName")).IsEnabled,"new workflow prompt rejects empty names");
        draftName.Text="  Morning check-in  ";
        await Task.Delay(200);
        Capture(w,"workflow-name");
        click("ConfirmName");
        Check(((TextBox)w.FindName("RuleName")).Text=="Morning check-in","new workflow uses chosen name");
        call("OpenNode",new object[]{0});pick(0);click("Apply");
        click("AddIf");
        ((ComboBox)w.FindName("CheckType")).SelectedIndex=2;
        ((ComboBox)w.FindName("CheckChoice")).SelectedIndex=1;
        click("Apply");
        append(1,false,"Daily briefing");
        append(1,true,"Welcome back");
        click("AddStart");pick(1);pick(1);click("Apply");
        bool rejected=false;
        try {read().Validate();} catch(Exception) {rejected=true;}
        Check(rejected,"disconnected trigger rejected");
        connect(4,false,1);
        click("Arrange");
        await System.Threading.Tasks.Task.Delay(200);
        var viewport=(Canvas)w.FindName("Viewport");
        var world=(Canvas)w.FindName("World");
        var port=(Point)call("Pin",new object[]{4,false,false});
        var hit=viewport.InputHitTest(world.TranslatePoint(port,viewport));
        Check(hit is Border || hit is TextBlock,"output port hit testing");
        var dest=(Point)call("Pin",new object[]{1,true,false});
        Check((int)call("InputNear",new object[]{dest,4})==1,"snap to shared input");
        Capture(w,"branches");
        var r=read();
        r.Validate();
        Check(r.Entries().Count()==2 && r.Links.Count==4,"two triggers and two branches");
        string output="";
        await r.RunAsync(new Signal{Kind=1},text=>output+=text,none);
        Check(output=="Daily briefing","only true path runs");
        output="";
        await r.RunAsync(new Signal{Kind=2},text=>output+=text,none,4);
        Check(output=="Welcome back","second trigger follows false path");
        connect(2,false,1);
        Check(read().Links.Count==4 && ((TextBlock)w.FindName("Feedback")).Text.Contains("loop"),"cycle rejected without changing links");
        append(2,false,"Shared step");
        connect(3,false,5);
        var saved=new Store(Path.Combine(dir,"graph.json"));
        saved.Save(new System.Collections.Generic.List<Rule>{read()});
        var loaded=saved.Load()[0];
        loaded.Validate();
        output="";
        await loaded.RunAsync(new Signal{Kind=2},text=>output+=text,none,4);
        Check(output=="Welcome backShared step","branch joins and graph reload");
        var combined=Rule.CombineGraphs(new System.Collections.Generic.List<Rule>{loaded,r},true);
        combined.Validate();
        Check(combined.Entries().Count()==4 && combined.Links.Count==10,"merge preserves topology");
        var single=read();
        single.Links.RemoveAll(l=>l.From==1 && l.Otherwise);
        single.Links.Add(new Link{From=5,To=3});
        single.Links.RemoveAll(l=>l.From==3);
        output="";
        await single.RunAsync(new Signal{Kind=2},text=>output+=text,none,4);
        Check(output=="","open branch terminates");
        var now=DateTime.Now;
        Check(Flow.Evaluate(new Step{Check=0,Value=dir},new Signal(),now) && !Flow.Evaluate(new Step{Check=0,Value=Path.Combine(dir,"none")},new Signal(),now),"folder checks");
        Check(Flow.Evaluate(new Step{Check=4,Value=".PDF"},new Signal{FilePath="note.pdf"},now),"file extension condition");
        Check(Flow.Evaluate(new Step{Check=6,Value="1"},new Signal{Kind=5,Edge=1},now),"USB edge condition");
        click("Test");
        Check(((ComboBox)w.FindName("TestSource")).Items.Count==2,"test flow trigger selection");
        click("Cancel");
        click("Arrange");await System.Threading.Tasks.Task.Delay(100);
        Capture(w,"joined");
        click("TemplateMenu");pick(2);
        var example=read();example.Validate();
        Check(!example.Enabled && example.Entries().Count()==2,"branch example stays disabled");
        Capture(w,"example");
        var bus=(EventEngine)typeof(App).GetField("engine",flags).GetValue(app);
        bus.Reset();
        output="";
        foreach(var entry in example.Entries()) {
            var input=entry;
            bus.Subscribe(entry.Value,sig=>example.RunAsync(sig,text=>output+=text,none,input.Key).GetAwaiter().GetResult(),err=>{throw new Exception(err);});
        }
        bus.Publish(new Signal {Kind=2});
        Check(output=="Welcome back!","event engine routes extra trigger independently");
        bus.Publish(new Signal {Kind=1,Source=example});
        Check(output=="Welcome back!Time to plan your day.","event engine routes main trigger independently");
        bus.Reset();
        click("TemplateMenu");pick(3);
        var demo=read();demo.Validate();
        Check(!demo.Enabled && demo.Links.Count(l=>l.From==0)==2,"disabled parallel example");
        await Task.Delay(200);
        Capture(w,"parallel");
        var dots=((Grid)viewport.Parent).Children.OfType<GraphDots>().Single();
        var at=new Point(187,143);
        var hitBefore=viewport.InputHitTest(at);
        dots.React(at,true);
        await Task.Delay(110);
        var drawing=System.Windows.Media.VisualTreeHelper.GetDrawing(dots);
        Check(!dots.IsHitTestVisible && viewport.InputHitTest(at)==hitBefore,"animated dots leave mouse targets intact");
        if(SystemParameters.ClientAreaAnimation) {
            Check(drawing!=null && !drawing.Bounds.IsEmpty && drawing.Bounds.Width<330,"dot animation stays local");
            Capture(w,"orange-motion");
            await Task.Delay(550);
            drawing=System.Windows.Media.VisualTreeHelper.GetDrawing(dots);
            Check(drawing==null || drawing.Bounds.IsEmpty,"grid returns to idle");
        }
        call("OpenNode",new object[]{1});
        click("OrCondition");
        click("AndCondition");
        var rows=((StackPanel)w.FindName("Clauses")).Children;
        Check(rows.Count==3,"add AND and OR rows");
        ((Button)((DockPanel)((StackPanel)rows[2]).Children[0]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(220);
        Capture(w,"conditions");
        click("Apply");
        saved.Save(new List<Rule>{read()});
        var mixed=saved.Load()[0];
        Check(mixed.Clauses.Count==2 && !mixed.Clauses[0].Or && mixed.Clauses[1].Or,"save multiple checks and remove a row");
        call("Edit",new object[]{mixed,0});
        call("OpenNode",new object[]{1});
        click("Apply");
        var check=read().First();
        var morning=new DateTime(2026,1,5,9,0,0);
        Check(Flow.Evaluate(check,new Signal{Kind=1},morning) &&
            !Flow.Evaluate(check,new Signal{Kind=1},morning.AddHours(5)) &&
            Flow.Evaluate(check,new Signal{Kind=0},morning.AddHours(5)),"(weekday AND before noon) OR file event after reopening");
        check.Clauses.Reverse();
        Check(Flow.Evaluate(check,new Signal{Kind=1},morning.AddHours(5)) &&
            !Flow.Evaluate(check,new Signal{Kind=0},morning.AddDays(5).AddHours(5)),"AND takes precedence over OR");
        connect(0,false,2);
        Check(read().Links.Count==5 && ((TextBlock)w.FindName("Feedback")).Text.Contains("already"),"duplicate wire preserves siblings");
        var before=read();
        var moved=before.Links.First(l=>l.To==2);
        try {Flow.Connect(before.Sequence().ToList(),before.Links,0,false,1,moved);} catch(Exception) {}
        Check(before.Links.Contains(moved) && before.Links.Count==5,"invalid reroute keeps the original wire");
        append(1,false,"More");
        append(1,true,"Another");
        Check(read().Links.Count(l=>l.From==1 && l.Otherwise)==2 &&
            read().Links.Count(l=>l.From==1 && !l.Otherwise)==2,"both condition outputs support parallel actions");
        var parallel=new Rule {Name="Parallel",Trigger=2,Action=Steps.Wait,Target="1",
            More=new List<Step>{new Step{Kind=Steps.Wait,Value="1"},new Step{Kind=Steps.Notify,Value="fast"},
                new Step{Kind=Steps.Notify,Value="joined"}},
            Links=new List<Link>{new Link{From=0,To=1},new Link{From=0,To=2},new Link{From=0,To=3},
                new Link{From=1,To=4},new Link{From=2,To=4},new Link{From=3,To=4}}};
        output="";
        var traced=new List<Link>();
        var running=parallel.RunAsync(new Signal{Kind=2},msg=>output+=msg,none,0,traced.Add);
        Check(output=="fast" && !running.IsCompleted && traced.Count==3,"two timers in flight while a third branch finishes");
        await running;
        Check(output=="fastjoined" && traced.Count==6,"shared action runs once after all active branches finish");
        parallel.Action=Steps.Command;parallel.Target="exit /b 1";
        parallel.More[0]=new Step{Kind=Steps.Notify,Value="ok"};
        output="";
        bool failed=false;
        try {await parallel.RunAsync(new Signal{Kind=2},msg=>output+=msg,none);}catch(Exception){failed=true;}
        Check(failed && output=="okfast","failure blocks dependent join and leaves siblings running");
        if(Environment.GetEnvironmentVariable("TRIGGER_MOUSE_TEST")=="1") {
            call("ParallelExample",null);
            await CheckMouse(w,world,call,read,click);
        }
        var frame=(Border)w.FindName("WindowFrame");
        Check(frame.CornerRadius.TopLeft==18 && ((Border)w.FindName("Sidebar")).CornerRadius.TopLeft==17 && HasRoundedCorners(w),"restored window has rounded native corners");
        click("Maximize");
        await Task.Delay(260);
        Check(w.WindowState==WindowState.Maximized && frame.CornerRadius.TopLeft==0 && !HasRoundedCorners(w),"maximized window fills its corners");
        click("Maximize");
        await Task.Delay(260);
        Check(w.WindowState==WindowState.Normal && HasRoundedCorners(w),"rounded native corners return after restore");
        var legacy=new Rule {Name="Legacy",Trigger=2,Action=0,Target="Original",More=new System.Collections.Generic.List<Step>{new Step{Kind=0,Value=" next"}}};
        call("Edit",new object[]{legacy,0});
        output="";
        await read().RunAsync(new Signal{Kind=2},t=>output+=t,none);
        Check(output=="Original next","legacy chain loads into graph");
    }
    [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr window,IntPtr region);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr region,int x,int y);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    static bool HasRoundedCorners(Window w) {
        var region=CreateRectRgn(0,0,0,0);
        try {
            return GetWindowRgn(new WindowInteropHelper(w).Handle,region)!=0 &&
                !PtInRegion(region,0,0) && PtInRegion(region,30,0) && PtInRegion(region,0,30);
        } finally {DeleteObject(region);}
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
    static async Task CheckMouse(Window w,Canvas world,Func<string,object[],object> call,Func<Rule> read,Action<string> click) {
        var old=System.Windows.Forms.Cursor.Position;
        var handle=new WindowInteropHelper(w).Handle;
        Action<Point> move=point=>{
            if(GetForegroundWindow()!=handle)
                throw new Exception("Mouse test requires the active test window");
            if(!new Rect(w.RenderSize).Contains(world.TranslatePoint(point,w)))
                throw new Exception("Mouse test point outside window: "+world.TranslatePoint(point,w)+" size "+w.RenderSize);
            Point screen=world.PointToScreen(point);
            System.Windows.Forms.Cursor.Position=new System.Drawing.Point((int)Math.Round(screen.X),(int)Math.Round(screen.Y));
        };
        Action inspect=null;
        Func<Point,Point,Task> drag=async (a,b)=>{
            move(a);await Task.Delay(80);
            move(a);
            mouse_event(2,0,0,0,UIntPtr.Zero);
            try {
                await Task.Delay(60);
                for(int i=1;i<=6;i++){move(a+(b-a)*(i/6.0));await Task.Delay(30);}
                if(inspect!=null) inspect();
            } finally {mouse_event(4,0,0,0,UIntPtr.Zero);}
            await Task.Delay(100);
        };
        try {
            for(int i=0;i<8 && GetForegroundWindow()!=handle;i++) {
                w.Activate();
                await Task.Delay(200);
            }
            click("Minus");
            await Task.Delay(220);
            Func<int,bool,Point> pin=(id,input)=>(Point)call("Pin",new object[]{id,input,false});
            var wait=pin(2,false);
            inspect=()=>{
                var line=world.Children.OfType<System.Windows.Shapes.Path>().Single(path=>Canvas.GetZIndex(path)==3);
                var bounds=line.Data.Bounds;
                bool inward=bounds.Left<wait.X-1;
                Capture(w,inward?"inward-drag":"short-drag");
                bounds.Inflate(.1,.1);
                Check(bounds.Width<22 && bounds.Height<22 && bounds.Contains(wait),
                    (inward?"inward":"outward")+" wire drag stays near the output without a loop ("+bounds+")");
            };
            await drag(wait,wait+new Vector(11,-12));
            await drag(wait,wait+new Vector(-14,-12));
            inspect=null;
            Check(read().Links.Count==5 && !world.Children.OfType<System.Windows.Shapes.Path>().Any(path=>Canvas.GetZIndex(path)==3),
                "releasing over the source removes the preview and keeps the original graph");
            Point blank=new Point(20,155);
            await drag(pin(2,true),blank);
            Check(read().Links.Count==4 && read().Links.Any(l=>l.From==0 && l.To==1),"mouse detaches only one input at reduced zoom");
            if(SystemParameters.ClientAreaAnimation) {
                var retiring=WireEffects(world).Single();
                Check(!retiring.IsHitTestVisible && retiring.StrokeDashOffset>0 && retiring.Opacity<1 && retiring.Data.Bounds.Width>80,"detached wire retracts along its original route without intercepting clicks");
                Capture(w,"detach");
            }
            await drag(pin(0,false),pin(2,true)+new Vector(70,0));
            Check(read().Links.Count(l=>l.From==0)==2,"mouse adds a parallel path by dropping on a card");
            if(SystemParameters.ClientAreaAnimation) {
                var incoming=WireEffects(world).Single();
                Check(!incoming.IsHitTestVisible && incoming.StrokeDashOffset<incoming.StrokeDashArray[0],"new wire animates toward the input");
                Capture(w,"attach");
                await Task.Delay(320);
                Check(WireEffects(world).Length==0,"temporary strokes removed after animations");
            }
            var middle=pin(0,false)+(pin(2,true)-pin(0,false))*.5;
            await drag(middle,pin(5,true));
            Check(read().Links.Any(l=>l.From==0 && l.To==5) && !read().Links.Any(l=>l.To==2),"mouse reroutes one wire from its midpoint");
            if(SystemParameters.ClientAreaAnimation)
                Check(WireEffects(world).Length==2,"reroute animates both the previous and the new path");
            await drag(pin(2,true),pin(0,false));
            Check(read().Links.Any(l=>l.From==0 && l.To==2),"mouse can wire backwards from a free input");
            await drag(pin(2,true),pin(1,false));
            Check(read().Links.Any(l=>l.From==1 && l.To==2),"dragging a connected input to a different output changes its source");
            await drag(pin(2,true),pin(0,false));
            await drag(middle,blank);
            Check(!read().Links.Any(l=>l.To==2),"mouse detaches a wire on blank canvas");
            var card=pin(2,true)+new Vector(75,0);
            await drag(card,card+new Vector(-20,35));
            Check(Math.Abs(read().Positions[2].Y-110)<3 && !((Grid)w.FindName("Shade")).IsVisible,"moving a card keeps its editor closed");
        } finally {System.Windows.Forms.Cursor.Position=old;}
    }
    static void CheckStartup(EventEngine bus,string dir) {
        var login=new Rule{Name="Normal",Trigger=4,Enabled=true,Target="A"};
        var fast=new Rule{Name="First",Trigger=4,Enabled=true,Target="B",Event=new EventSpec{Priority=true}};
        var app=new Rule{Name="Manual",Trigger=3,Enabled=true,Target="C"};
        var appFast=new Rule{Name="Quick",Trigger=3,Enabled=true,Target="D",Event=new EventSpec{Priority=true}};
        Check(login.AtStartup(true) && !login.AtStartup(false),"sign-in only");
        var starts=new List<Rule>{login,app,fast,appFast};
        var log=new List<string>();
        bus.Reset();
        foreach(var item in starts) bus.Subscribe(item,sig=>log.Add(sig.Source.Name),msg=>{throw new Exception(msg);});
        bus.PublishStartup(false);
        Check(String.Join(",",log)=="Quick,Manual","manual startup runs only app triggers in priority order");
        log.Clear();
        bus.PublishStartup(true);
        Check(String.Join(",",log)=="Quick,First,Manual,Normal","sign-in dispatches priority entries first, once each");
        log.Clear();
        fast.Event.Days=(DateTime.Now.DayOfWeek==DayOfWeek.Saturday || DateTime.Now.DayOfWeek==DayOfWeek.Sunday)?1:2;
        bus.PublishStartup(true);
        Check(!log.Contains("First"),"priority still respects event restrictions");
        bus.Reset();
        var combined=Rule.CombineGraphs(new List<Rule>{app,fast},true);
        combined.Enabled=true;
        var saved=new Store(Path.Combine(dir,"priority.json"));
        saved.Save(new List<Rule>{combined});
        Check(Startup.Mode(saved.Load())==StartupMode.Priority,"secondary sign-in priority survives combine and reload");
        fast.Enabled=false;
        Check(Startup.Mode(starts)==StartupMode.Normal,"disabled priority falls back to normal sign-in");
        login.Enabled=false;
        Check(Startup.Mode(starts)==StartupMode.Off,"app-launch priority never registers login");
        if(Environment.GetEnvironmentVariable("TRIGGER_VALIDATE_STARTUP")=="1") {
            var xml=Startup.ValidateTask();
            Check(xml.Contains("<LogonTrigger>") && !xml.Contains("<Delay>") && xml.Contains("--sign-in") &&
                xml.Contains("LeastPrivilege") && xml.Contains("InteractiveToken") &&
                xml.Contains("<DisallowStartIfOnBatteries>false") && xml.Contains("<ExecutionTimeLimit>PT0S"),
                "Windows validates current-user task without registration");
        }
    }
    static void CheckPrompts(Window w,App app,Store store,Action<string> click) {
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var shade=(Border)w.FindName("PromptShade");
        bool confirmDelete=false;
        Action<string,string,Action> review=(name,button,open)=>{
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
            bool inspected=false;
            Exception error=null;
            tick.Tick+=delegate {
                tick.Stop();
                var dialog=w.OwnedWindows.OfType<Window>().FirstOrDefault(x=>x.IsVisible);
                if(dialog==null) return;
                try {
                    var cancel=(Button)dialog.FindName("CancelPrompt");
                    var accept=(Button)dialog.FindName("Accept");
                    Check(dialog.WindowStyle==WindowStyle.None && shade.IsVisible && dialog.Icon!=null &&
                        dialog.FontFamily==w.FontFamily && accept.Content.ToString()==button,name+" styled modal with action label");
                    Check(button=="OK"?accept.IsDefault && !cancel.IsVisible:cancel.IsDefault && cancel.IsVisible &&
                        !accept.IsDefault,name+" safe default");
                    Capture(dialog,name);
                    if(name=="index-alert") {
                        var details=(Expander)dialog.FindName("Details");
                        Check(details.IsVisible && !details.IsExpanded && ((TextBox)dialog.FindName("Diagnostic")).Text.Contains("index"),
                            "technical error text available on demand");
                        details.IsExpanded=true;
                        Capture(dialog,"index-details");
                    }
                    var command=button=="OK" || confirmDelete?accept:cancel;
                    command.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    inspected=true;
                } catch(Exception ex) {error=ex;}
                finally {if(dialog.IsVisible) dialog.Close();}
            };
            tick.Start();
            try {open();} finally {tick.Stop();}
            if(error!=null) throw error;
            Check(inspected && !shade.IsVisible,name+" dismissed cleanly");
        };
        var list=(ListBox)w.FindName("Rules");
        list.SelectedIndex=0;
        int count=store.Load().Count;
        var title=(TextBox)w.FindName("RuleName");
        var entry=(TextBox)w.FindName("WorkflowName");
        var selected=(Rule)list.SelectedItem;
        var pending=(List<Step>)typeof(App).GetField("actions",flags).GetValue(app);
        var original=selected.Target;
        pending[0].Value="unsaved edit";
        click("New");
        Check(entry.IsVisible && entry.SelectionLength==entry.Text.Length,"new workflow selects its suggested name");
        click("CancelName");
        Check(list.SelectedIndex==0 && pending[0].Value=="unsaved edit","cancel new keeps open workflow edits");
        click("RenameWorkflow");
        Check(entry.IsVisible && entry.Text==selected.Name,"pencil edits current name");
        entry.Text="  PDF archive  ";
        click("ConfirmName");
        Check(title.Text=="PDF archive" && selected.DisplayName==title.Text && store.Load()[0].Name==title.Text,
            "rename updates header, sidebar and disk");
        Check(pending[0].Value=="unsaved edit" && store.Load()[0].Target==original,"renaming leaves unsaved actions alone");
        Func<int,Button[]> rightClick=index=>{
            list.ScrollIntoView(list.Items[index]);
            w.UpdateLayout();
            var other=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(index);
            other.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                Environment.TickCount,System.Windows.Input.MouseButton.Right){RoutedEvent=System.Windows.Input.Mouse.PreviewMouseDownEvent});
            var menu=(StackPanel)w.FindName("Picker");
            return menu.Children.OfType<Button>().ToArray();
        };
        var choices=rightClick(1);
        Check(choices[0].IsVisible && choices.Select(b=>System.Windows.Automation.AutomationProperties.GetName(b))
            .SequenceEqual(new[]{"Rename workflow…","Duplicate workflow","Save as template…","Combine with…","Delete workflow…"}),
            "workflow menu contains rename, duplicate, template, combine and delete");
        ((Border)w.FindName("Flyout")).BeginAnimation(UIElement.OpacityProperty,null);
        Capture(w,"workflow-menu");
        choices[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(entry.IsVisible && entry.Text==((Rule)list.Items[1]).Name,"right-click rename targets clicked workflow");
        entry.Text="Second workflow";
        click("ConfirmName");
        Check(store.Load()[1].Name==entry.Text && title.Text=="PDF archive" && list.SelectedIndex==0,
            "sidebar rename preserves open workflow");
        Action<int,int> choose=(index,option)=>rightClick(index)[option].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        choose(1,1);
        choose(1,1);
        var copies=store.Load();
        Check(copies.Count==count+2 && copies[2].Name=="Second workflow copy 2" &&
            copies[3].Name=="Second workflow copy" && !copies[2].Enabled && !copies[3].Enabled,
            "duplicate creates distinct disabled copies next to the clicked workflow");
        Check(list.SelectedItem==selected && pending[0].Value=="unsaved edit","duplicate keeps the current draft");
        var clone=(Rule)list.Items[2];
        var source=(Rule)list.Items[1];
        Check(clone.Trigger==source.Trigger && clone.Target==source.Target && clone.Links.Count==source.Links.Count &&
            clone.Links!=source.Links && clone.Event!=source.Event && clone.Positions[0]!=source.Positions[0],
            "duplicate has independent nodes, links and trigger settings");
        review("cancel-delete-copy","Delete",()=>choose(2,4));
        Check(store.Load().Count==count+2,"cancel sidebar deletion preserves copy");
        confirmDelete=true;
        review("delete-copy","Delete",()=>choose(2,4));
        Check(store.Load().Count==count+1 && store.Load()[2].Name=="Second workflow copy" &&
            list.SelectedItem==selected && pending[0].Value=="unsaved edit","delete targets only the clicked copy and preserves edits");
        review("delete-copy-again","Delete",()=>choose(2,4));
        confirmDelete=false;
        click("Options");
        var rename=((StackPanel)w.FindName("Picker")).Children.OfType<Button>().First(b=>
            System.Windows.Automation.AutomationProperties.GetName(b)=="Rename workflow…");
        rename.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        entry.Text="Discard this name";
        click("CancelName");
        Check(title.Text=="PDF archive" && store.Load()[0].Name==title.Text,"cancel rename preserves previous name");
        review("delete-alert","Delete",()=>click("Delete"));
        Check(store.Load().Count==count && list.SelectedIndex==0,"cancel preserves workflow");
        var first=(Rule)((Button)((StackPanel)w.FindName("TemplateList")).Children[0]).DataContext;
        typeof(App).GetMethod("NameTemplate",flags).Invoke(app,new object[]{store.Load()[0]});
        var field=(TextBox)w.FindName("TemplateName");
        field.Text="";
        review("validation-alert","OK",()=>click("SaveTemplate"));
        Check(field.IsVisible,"validation leaves editor open");
        field.Text=first.Name;
        string before=File.ReadAllText(store.TemplatePath);
        review("replace-alert","Replace",()=>click("SaveTemplate"));
        Check(field.IsVisible && File.ReadAllText(store.TemplatePath)==before,"cancel preserves template");
        click("Cancel");
        review("index-alert","OK",()=>typeof(App).GetMethod("ShowError",flags).Invoke(app,
            new object[]{new ArgumentOutOfRangeException("index"),"Apply"}));
    }
    [STAThread]
    static int Main() {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
        var app = new App();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var store = new Store(Path.Combine(dir, "rules.json"));
        typeof(App).GetField("store", flags).SetValue(app, store);
        var timer = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(500) };
        int step = 0, result = 1;
        timer.Tick += async delegate {
            var w = Application.Current.MainWindow;
            Action<string> click = id => ((Button)w.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var log = ((ListBox)w.FindName("History")).Items;
            try {
                switch (step++) {
                    case 0:
                        System.Windows.Media.GlyphTypeface glyph;
                        var face = new System.Windows.Media.Typeface(w.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                        Check(face.TryGetGlyphTypeface(out glyph) && glyph.FontUri.ToString().Contains("assets/fonts/"), "embedded Inter font");
                        Capture(w,"preview");
                        var sidebar=(ColumnDefinition)w.FindName("SidebarColumn");
                        var grip=(GridSplitter)w.FindName("SidebarGrip");
                        var typePopup=(System.Windows.Controls.Primitives.Popup)w.FindName("FontPopup");
                        Check(sidebar.ActualWidth==246 && grip.IsVisible,"resizable sidebar with default width");
                        grip.RaiseEvent(new System.Windows.Controls.Primitives.DragStartedEventArgs(0,0));
                        grip.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(114,0));
                        grip.RaiseEvent(new System.Windows.Controls.Primitives.DragCompletedEventArgs(114,0,false));
                        w.UpdateLayout();
                        Check(sidebar.ActualWidth==360,"dragging the grip resizes the sidebar");
                        click("Typography");
                        Check(typePopup.IsOpen,"font picker opens");
                        ((Button)((StackPanel)w.FindName("FontChoices")).Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ((Button)((System.Windows.Controls.Primitives.UniformGrid)w.FindName("SizeChoices")).Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Check(w.FontFamily.Source=="Segoe UI" && w.FontSize==15,"font and text size switch");
                        var prefs=File.ReadAllText(Path.Combine(dir,"appearance.json"));
                        Check(prefs.Contains("360") && prefs.Contains("Segoe UI"),"appearance saved to profile");
                        var preferencesField=typeof(App).GetField("appearance",flags);
                        preferencesField.SetValue(app,new App.Appearance());
                        typeof(App).GetMethod("LoadAppearance",flags).Invoke(app,null);
                        var restored=(App.Appearance)preferencesField.GetValue(app);
                        Check(restored.Size==2 && restored.Family=="Segoe UI" && restored.Width==360,"reload saved typography and width");
                        Capture(w,"wide-sidebar");
                        Capture((FrameworkElement)typePopup.Child,"type-picker");
                        w.Width=w.MinWidth;w.UpdateLayout();
                        Capture(w,"narrow-sidebar");
                        Check(sidebar.ActualWidth<=w.MinWidth-510,"protect canvas width");
                        w.Width=1060;w.UpdateLayout();
                        Check(sidebar.ActualWidth==360,"restore preferred width");
                        click("ResetType");
                        typePopup.IsOpen=false;
                        typeof(App).GetMethod("ResetWidth",flags).Invoke(app,null);
                        w.UpdateLayout();
                        Check(w.FontFamily.Source.Contains("Inter") && sidebar.ActualWidth==246,"restore default appearance");
                        Action<int> node = n => {
                            var nodes=(System.Collections.Generic.List<FrameworkElement>)typeof(App).GetField("nodes",flags).GetValue(app);
                            var b=(Button)nodes[n];
                            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        };
                        Action<int> pick=n=>((Button)((StackPanel)w.FindName("Picker")).Children[n]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        node(0);
                        var picker=(StackPanel)w.FindName("Picker");
                        Check(picker.Children.Count==4,"four trigger categories including mobile");
                        ((Border)w.FindName("Flyout")).BeginAnimation(UIElement.OpacityProperty,null);
                        Capture(w,"picker");
                        pick(1);
                        var bus=(EventEngine)typeof(App).GetField("engine",flags).GetValue(app);
                        string device=@"\\?\USB#VID_1234&PID_9876#SERIAL1#{A5DCBF10-6530-11D2-901F-00C04FB951ED}";
                        var connected=EventEngine.Devices();
                        Check(Array.TrueForAll(connected,path=>EventSpec.Model(path)!=""),"Windows USB enumeration ("+connected.Length+" interfaces)");
                        pick(5);
                        Check(bus.Recording!=null,"recorder subscribes to Windows USB events");
                        UsbDisconnect(w,device);
                        Check(bus.Recording==null && ((ComboBox)w.FindName("UsbEdge")).SelectedIndex==1,"recorder stops after one disconnect");
                        ((Border)w.FindName("Sheet")).BeginAnimation(UIElement.OpacityProperty,null);
                        Capture(w,"usb");
                        click("Apply");
                        var spec=((EventSpec)typeof(App).GetField("currentSpec",flags).GetValue(app)).Copy();
                        int events=0;
                        var usbRule=new Rule {Trigger=5,Event=spec,Name="USB",Target="test",Enabled=true};
                        bus.Subscribe(usbRule,signal=>events++,msg=>{throw new Exception(msg);});
                        bus.Publish(new Signal {Kind=5,Device=device,Edge=0});
                        bus.Publish(new Signal {Kind=5,Device=device+"other",Edge=1});
                        Check(events==0,"ignore wrong device and edge");
                        bus.Publish(new Signal {Kind=5,Device=device,Edge=1});
                        Check(events==1,"specific USB removal");
                        spec.Match=2;
                        bus.Publish(new Signal {Kind=5,Device=device.Replace("SERIAL1","SERIAL2"),Edge=1});
                        Check(events==2,"same USB model");
                        spec.Match=0;spec.Edge=2;
                        bus.Publish(new Signal {Kind=5,Device="other",Edge=0});
                        Check(events==3,"any USB and either edge");
                        spec.Limited=true;spec.From="22:00";spec.Until="06:00";spec.Days=1;
                        Check(spec.Allowed(new DateTime(2025,1,6,23,0,0)) && !spec.Allowed(new DateTime(2025,1,6,6,0,0)) && !spec.Allowed(new DateTime(2025,1,5,23,0,0)),"overnight and weekday conditions");
                        bus.Reset();
                        node(0);pick(1);pick(3);click("Record");
                        bus.Publish(new Signal {Kind=6,Chord=7*256+135});
                        click("Apply");
                        var hot=(EventSpec)typeof(App).GetField("currentSpec",flags).GetValue(app);
                        Check(hot.Shortcut=="Ctrl + Alt + Shift + F24","shortcut recorder");
                        var hotRule=new Rule { Trigger=6,Event=hot,Name="Test key",Target="test",Enabled=true };
                        int count=0;
                        bus.Subscribe(hotRule,signal=>count++,msg=>{});
                        bus.Subscribe(new Rule{Trigger=6,Event=hot,Name="Second",Target="test"},signal=>count++,msg=>{});
                        SendMessage(new WindowInteropHelper(w).Handle,0x312,new IntPtr(0x4100),new IntPtr((135<<16)|7));
                        w.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
                        Check(count==2,"shared Windows hotkey registration");
                        bus.Reset();
                        bus.CheckShortcut(hot,false);
                        bus.Publish(new Signal {Kind=6,Chord=hot.Chord});
                        Check(count==2,"unregister on reset");
                        var eventStore=new Store(Path.Combine(dir,"events.json"));
                        eventStore.Save(new System.Collections.Generic.List<Rule>{hotRule,usbRule});
                        Check(eventStore.Load()[0].Event.Chord==hot.Chord && eventStore.Load()[1].Event.Device==device,"persist event settings");
                        node(0);pick(1);pick(5);click("Cancel");
                        Check(bus.Recording==null,"recorder cancellation");
                        node(0);pick(2);
                        var when=(ComboBox)w.FindName("When");
                        var priority=(CheckBox)w.FindName("StartupPriority");
                        Check(when.SelectedIndex==4 && priority.IsVisible && priority.IsChecked==false,"new startup defaults to Windows sign-in with priority off");
                        priority.IsChecked=true;
                        click("Apply");
                        node(0);pick(2);
                        Check(when.SelectedIndex==4 && priority.IsChecked==true,"priority retained on reopen");
                        ((Border)w.FindName("Sheet")).BeginAnimation(UIElement.OpacityProperty,null);
                        Capture(w,"startup-priority");
                        when.SelectedIndex=3;
                        click("Apply");
                        node(0);pick(2);
                        Check(when.SelectedIndex==3 && priority.IsChecked==true,"app launch remains distinct when editing");
                        click("Cancel");
                        CheckStartup(bus,dir);
                        node(0);pick(1);pick(1);click("Apply");
                        node(0);pick(0);click("Apply");
                        click("AddStep");pick(0);
                        ((TextBox)w.FindName("Target")).Text="First";
                        click("Apply");
                        click("AddStep");pick(0);
                        ((TextBox)w.FindName("Target")).Text="Second";
                        click("Apply");
                        var canvas=(Canvas)w.FindName("World");
                        var motion=WireEffects(canvas);
                        Check(SystemParameters.ClientAreaAnimation?
                            motion.Length==1 && motion[0].Data.Bounds.Height==0 && motion[0].StrokeDashArray[0]>20:
                            motion.Length==0,"straight wire added without an empty geometry error");
                        foreach(UIElement el in canvas.Children) el.BeginAnimation(UIElement.OpacityProperty,null);
                        Capture(w,"graph");
                        var flow=(Rule)typeof(App).GetMethod("Read",flags).Invoke(app,null);
                        string messages="";
                        flow.RunAsync(new Signal(),msg=>messages+=msg,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                        Check(messages=="FirstSecond" && flow.Trigger==1,"time trigger and two actions in order");
                        var temp=new Store(Path.Combine(dir,"chain.json"));
                        temp.Save(new System.Collections.Generic.List<Rule> {flow});
                        Check(temp.Load()[0].More[0].Value=="Second" && temp.Load()[0].Positions.Count==3,"graph persistence");
                        node(1);click("RemoveStep");
                        Check(((Rule)typeof(App).GetMethod("Read",flags).Invoke(app,null)).Target=="Second","remove and reconnect");
                        Action<int> template=n=>((Button)((StackPanel)w.FindName("TemplateList")).Children[n]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        click("TemplateMenu");pick(0);
                        ((TextBox)w.FindName("TemplateName")).Text="Test copy";
                        click("SaveTemplate");
                        var library=new Store(store.TemplatePath);
                        Check(library.Load().Count==4,"save reusable template");
                        template(3);
                        Check(((TextBox)w.FindName("RuleName")).Text=="Test copy","load custom template");
                        var firstTemplate=(Rule)((Button)((StackPanel)w.FindName("TemplateList")).Children[0]).DataContext;
                        typeof(App).GetMethod("DeleteTemplate",flags).Invoke(app,new object[]{firstTemplate});
                        Check(library.Load().Count==3,"delete starter template");
                        click("TemplateMenu");pick(1);
                        Check(library.Load().Count==4,"restore starters");
                        template(1);
                        Check(((ComboBox)w.FindName("Then")).SelectedIndex == 1,"unlock template");
                        Capture(w,"unlock");
                        template(0);
                        Check(((TextBox)w.FindName("Time")).Text == "09:00","reminder template");
                        click("New");click("ConfirmName");
                        Check(!File.Exists(Path.Combine(dir, "rules.json")), "templates remain inactive");
                        template(3);
                        click("Activity");
                        var popup = (System.Windows.Controls.Primitives.Popup)w.FindName("ActivityPopup");
                        Check(popup.IsOpen, "open activity");
                        popup.IsOpen = false;
                        node(0);pick(1);pick(0);
                        var choice = (ComboBox)w.FindName("When");
                        choice.SelectedIndex = 1; w.UpdateLayout();
                        Check(((FrameworkElement)w.FindName("Daily")).IsVisible, "daily controls");
                        choice.SelectedIndex = 0;
                        w.Width = w.MinWidth;
                        w.Height = w.MinHeight;
                        w.UpdateLayout();
                        Check(((FrameworkElement)w.FindName("Folder")).ActualWidth > 60, "compact editor");

                        ((TextBox)w.FindName("Folder")).Text = dir;
                        click("Apply");
                        click("Save");
                        var rule = store.Load()[0];
                        Check(rule.Filter == "*.pdf" && rule.Enabled, "UI save and JSON reload");
                        Check(rule.Next(new DateTime(2026,1,1,10,0,0)) == new DateTime(2026,1,2,9,0,0), "next day");
                        File.WriteAllText(Path.Combine(dir,"ignore.txt"),"");
                        return;
                    case 1:
                        Capture(w,"compact");
                        Check(((TextBlock)w.FindName("FolderName")).Text == Path.GetFileName(dir), "compact folder name");
                        click("Minus");click("Fit");click("Arrange");
                        Check(((Canvas)w.FindName("World")).Children.OfType<Button>().Count()==2 && ((Canvas)w.FindName("World")).Children.OfType<Border>().Count()==3,"two cards and three ports");
                        Check(log.Count == 4,"filter");
                        File.WriteAllText(Path.Combine(dir,"match.pdf"),"");
                        File.WriteAllText(Path.Combine(dir,"other.pdf"),"");
                        return;
                    case 2:
                        Check(log.Count == 5 && log[0].ToString().Contains("Workflow finished"),"file trigger and burst grouping");
                        click("Pause");
                        Check(((TextBlock)w.FindName("Status")).Text == "Paused","pause");
                        File.WriteAllText(Path.Combine(dir,"paused.pdf"),"");
                        return;
                    case 3:
                        Check(log.Count == 5,"silent while paused");
                        click("Pause");
                        File.Move(Path.Combine(dir,"ignore.txt"),Path.Combine(dir,"renamed.pdf"));
                        return;
                    default:
                        Check(log.Count == 6,"resume and rename");
                        ((CheckBox)w.FindName("Enabled")).IsChecked = false;
                        click("Save");
                        Check(!store.Load()[0].Enabled && ((TextBlock)w.FindName("Status")).Text == "0 active","disable and resave");
                        click("New");click("ConfirmName");((Button)((StackPanel)w.FindName("TemplateList")).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ((CheckBox)w.FindName("Enabled")).IsChecked=false;
                        click("Save");
                        click("Combine");
                        Action<int> source=n=>((Button)((StackPanel)w.FindName("Sources")).Children[n]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        source(1);source(0);
                        click("Merge");
                        var draft=(Rule)typeof(App).GetMethod("Read",flags).Invoke(app,null);
                        Check(!draft.Enabled && draft.Trigger==1 && draft.More.Count==1 && draft.More[0].Value==store.Load()[0].Target,"combined draft uses selection order");
                        click("Save");
                        Check(store.Load().Count==3 && store.Load()[0].More.Count==0,"combined save preserves originals");
                        timer.Stop();
                        await CheckActions(w,app,dir,click);
                        await CheckGraph(w,app,dir,click);
                        CheckPrompts(w,app,store,click);
                        await app.CheckMobileBridge(dir);
                        result = 0;
                        break;
                }
            } catch(Exception e) { Console.WriteLine(e); }
            timer.Stop();
            typeof(App).GetField("quitting", flags).SetValue(app, true);
            w.Close();
        };
        timer.Start();
        typeof(App).GetMethod("Start", flags).Invoke(app, null);
        Directory.Delete(dir,true);
        return result;
    }
}

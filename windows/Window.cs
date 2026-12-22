using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.2.0")]
[assembly: System.Reflection.AssemblyCompany("N7")]
[assembly: System.Reflection.AssemblyTitle("Synk")]
[assembly: System.Reflection.AssemblyProduct("Synk")]
[assembly: System.Reflection.AssemblyDescription("Synk desktop workflow editor")]

partial class App {
    static readonly bool smoke=Array.IndexOf(Environment.GetCommandLineArgs(),"--smoke-test")>=0;
    static readonly string profile=smoke ? Path.Combine(Path.GetTempPath(),"Synk-QA-"+Guid.NewGuid().ToString("N")) :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AutomationHub");
    static readonly string runtime=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");
    static Task<Uri> connected;
    Process hub;
    WebView2CompositionControl view;
    bool phoneOpen, imported;
    void PrepareProfile() {
        if(smoke) {store=new Store(Path.Combine(profile,"rules.json"));return;}
        var legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TriggerN7");
        var source=new Store(Path.Combine(legacy,"rules.json"));
        if(File.Exists(Path.Combine(profile,"rules.json")) || !Directory.Exists(legacy)) return;
        var existing=source.Load();
        foreach(var rule in existing) rule.Enabled=false;
        store.Save(existing);
        imported=existing.Count>0;
    }
    async Task<Uri> Connect() {
        var info=new ProcessStartInfo(Path.Combine(runtime,"node.exe"),"hub.cjs"){
            WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true
        };
        foreach(string key in new[]{"NODE_OPTIONS","NODE_PATH","SYNK_TEST_DIR"}) info.EnvironmentVariables.Remove(key);
#if EDITOR_TESTS
        info.EnvironmentVariables["SYNK_TEST_DIR"]=store.DirectoryPath;
#else
        if(smoke) info.EnvironmentVariables["SYNK_TEST_DIR"]=profile;
#endif
        hub=Process.Start(info);
        hub.BeginErrorReadLine();
        var line=hub.StandardOutput.ReadLineAsync();
        Uri uri;
        if(await Task.WhenAny(line,Task.Delay(12000))!=line || !Uri.TryCreate(await line,UriKind.Absolute,out uri)
            || uri.Scheme!="http" || uri.Host!="127.0.0.1" || (!info.EnvironmentVariables.ContainsKey("SYNK_TEST_DIR") && uri.Port!=47831) || !uri.Fragment.StartsWith("#pc="))
            throw new Exception("Could not start the phone workspace. Check port 47831 and restart Synk.");
        ReadMobile();
        return uri;
    }
    public static async Task SendPhone(string text,CancellationToken token) {
        var uri=await connected;
        using(var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})) {
            client.Timeout=TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",uri.Fragment.Substring(4));
            using(var body=new StringContent(new JavaScriptSerializer().Serialize(new {text=text}))) {
                body.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                using(var response=await client.PostAsync(new Uri(uri,"/api/desktop-notify"),body,token))
                    if(!response.IsSuccessStatusCode) throw new Exception("Check phone pairing and keep the message under 1,800 characters.");
            }
        }
    }
    void StopConnection() {
        if(view!=null) view.Dispose();
        if(hub==null) return;
        try {if(!hub.HasExited){hub.StandardInput.Close();hub.WaitForExit(2000);}} finally {hub.Dispose();}
    }
    void StartConnection() {
        if(imported) Log("Imported Windows workflows are disabled. Review and enable them individually.");
        connected=Connect();
        Click("PhoneWorkspace",()=>{
            if(phoneOpen && !devicesOnly) SharedAction("devices");
            else OpenPhone(true);
        });
        Click("SharedCommands",()=>SharedAction("cmd"));
        Click("SharedHelp",()=>SharedAction("help"));
        Click("SharedWorkspace",()=>OpenPhone(false));
        Get<Grid>("Connected").MouseDown+=(sender,args)=>{
            if(args.OriginalSource==Get<Grid>("Connected")) {CloseShared();}
        };
        Click("BackToEditor",()=>{CloseShared();});

        if(smoke) {
            window.ShowInTaskbar=false;
            window.Opacity=0;
            Environment.ExitCode=5;
            OpenPhone(true);
        }
    }
    bool devicesOnly;
    void SharedAction(string action) {
        if(phoneOpen && !devicesOnly && view!=null && view.CoreWebView2!=null)
            view.CoreWebView2.PostWebMessageAsString(action);
    }
    int switchId;
    bool ready, loading;
    void SwitchToolbar(bool shared) {
        Show("SharedHeader",shared);
        Show("SharedActions",shared);
        Show("LocalActions",!shared);
    }
    void Transition(bool opening) {
        var overlay=Get<Grid>("Connected");
        var id=switchId;
        double start=overlay.Opacity;
        overlay.BeginAnimation(UIElement.OpacityProperty,null);
        overlay.Opacity=opening ? 1 : 0;
        overlay.IsHitTestVisible=opening;
        if(!SystemParameters.ClientAreaAnimation || start==overlay.Opacity) {
            if(!opening) Show("Connected",false);
            return;
        }
        var fade=new DoubleAnimation(start,overlay.Opacity,TimeSpan.FromMilliseconds(opening?240:190)) {
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
        };
        fade.Completed+=delegate { if(id==switchId && !opening) Show("Connected",false); };
        overlay.BeginAnimation(UIElement.OpacityProperty,fade);
    }
    void RevealEditor() {
        loading=false;
        ready=true;
        if(!phoneOpen) return;
        SwitchToolbar(!devicesOnly);
        Transition(true);
    }
    void CloseShared() {
        ++switchId;
        phoneOpen=false;
        SwitchToolbar(false);
        Transition(false);
    }
    async void WaitForEditor(CoreWebView2 core,int id) {
        try {
            for(int i=0;i<120 && id==switchId;i++) {
                var drawn=await core.ExecuteScriptAsync("!!document.querySelector('[data-synk-ready],.welcome .primary')");
                if(id!=switchId) return;
                if(drawn=="true") {
                    await Task.Delay(35);
                    if(id==switchId) RevealEditor();
                    return;
                }
                await Task.Delay(50);
            }
            if(id==switchId) RevealEditor();
        } catch(InvalidOperationException) { }
    }
    async void OpenPhone(bool devices) {
        if(loading) return;
        ++switchId;
        bool cached=ready && devicesOnly==devices && !devices;
        devicesOnly=devices;
        var panel=Get<DockPanel>("SharedPanel");
        panel.MaxWidth=devices?510:double.PositiveInfinity;
        panel.MaxHeight=devices?690:double.PositiveInfinity;
        panel.Margin=new Thickness(devices?24:0);
        var overlay=Get<Grid>("Connected");
        overlay.Margin=new Thickness(0,devices?0:58,0,0);
        overlay.BeginAnimation(UIElement.OpacityProperty,null);
        overlay.Opacity=0;
        overlay.IsHitTestVisible=false;
        phoneOpen=true;
        Show("Connected",true);
        if(cached) {
            RevealEditor();
            return;
        }
        ready=false;
        loading=true;
        if(view!=null && view.CoreWebView2!=null) {
            var target=await connected;
            view.CoreWebView2.Navigate(target.GetLeftPart(UriPartial.Authority)+"/index.html"+target.Fragment+(devices?"&panel=devices":""));
            return;
        }
        try {
            view=new WebView2CompositionControl {DefaultBackgroundColor=darkTheme?System.Drawing.Color.FromArgb(23,22,25):System.Drawing.Color.FromArgb(255,252,248)};
            Get<Grid>("PhoneHost").Children.Add(view);
            var uri=await connected;
            var prefix=uri.GetLeftPart(UriPartial.Authority)+"/";
            CoreWebView2Environment.SetLoaderDllFolderPath(runtime);
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(profile,"WebView"));
            await view.EnsureCoreWebView2Async(env);
            var core=view.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsWebMessageEnabled=true;
            core.WebMessageReceived+=(sender,args)=>{
                if(!phoneOpen || !args.Source.StartsWith(prefix,StringComparison.Ordinal)) return;
                string action=args.TryGetWebMessageAsString();
                if(action=="close-devices" && devicesOnly) {CloseShared();}
                if(action!="browse-script" || devicesOnly) return;
                window.Dispatcher.BeginInvoke(new Action(()=>{
                    if(!phoneOpen || devicesOnly || !core.Source.StartsWith(prefix,StringComparison.Ordinal)) return;
                    var picker=new Microsoft.Win32.OpenFileDialog {
                        Title="Choose a Windows script",Filter="Windows scripts (*.cmd;*.bat)|*.cmd;*.bat",
                        CheckFileExists=true,Multiselect=false
                    };
                    if(picker.ShowDialog(window)==true && phoneOpen && core.Source.StartsWith(prefix,StringComparison.Ordinal))
                        core.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new {type="script-file",path=picker.FileName}));
                }));
            };
            core.NavigationStarting+=(s,e)=>{if(!e.Uri.StartsWith(prefix,StringComparison.Ordinal)) e.Cancel=true;};
            core.NewWindowRequested+=(s,e)=>{
                e.Handled=true;
                if(!e.IsUserInitiated) return;
                if(e.Uri==prefix+"#internet-setup") {
                    Process.Start(new ProcessStartInfo("https://tailscale.com/download/windows"){UseShellExecute=true});
                    return;
                }
                if(e.Uri==prefix+"#ssh-setup") {
                    Process.Start(new ProcessStartInfo("https://learn.microsoft.com/windows-server/administration/openssh/openssh_install_firstuse"){UseShellExecute=true});
                    return;
                }
                if(e.Uri!=prefix+"#android-installer") return;
                string apk=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Android","Synk-Android.apk");
                if(File.Exists(apk)) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+apk+"\"");
                else MessageBox.Show("Use Synk-Android.apk from the release or reinstall Synk.","Synk");
            };
            core.NavigationCompleted+=(s,e)=>{
                if(e.IsSuccess) {
                    ApplyWebType();
                    WaitForEditor(core,switchId);
                } else {
                    loading=false;
                    CloseShared();
                    Log("Could not open the shared workspace.");
                }
            };
            core.Navigate(uri.AbsoluteUri+(devicesOnly?"&panel=devices":""));
            if(smoke) {
                for(int i=0;i<40;i++) {
                    await Task.Delay(250);
                    if(ready && await core.ExecuteScriptAsync("!!document.querySelector('.device-only') && document.body.innerText.includes('Show Android installer')")=="true") {
                        Environment.ExitCode=0;
                        break;
                    }
                }
                if(Environment.ExitCode==0) {
                    foreach(bool devicesTest in new[]{false,true}) {
                        OpenPhone(devicesTest);
                        Environment.ExitCode=8;
                        for(int i=0;i<40;i++) {
                            await Task.Delay(250);
                            if(ready && await core.ExecuteScriptAsync(devicesTest?"!!document.querySelector('.device-only dialog[open]')":"!!document.querySelector('.studio .node')")=="true") {
                                Environment.ExitCode=0;
                                break;
                            }
                        }
                        if(Environment.ExitCode!=0) break;
                        if(!devicesTest) {
                            if(!Get<StackPanel>("SharedHeader").IsVisible || Get<StackPanel>("LocalActions").IsVisible ||
                               await core.ExecuteScriptAsync("!!document.querySelector('.shared-native .shelf') && !document.querySelector('.shelf svg, .studio header nav')")!="true") { Environment.ExitCode=9; break; }
                            await Task.Delay(300);
                            await core.ExecuteScriptAsync("window.synkTestSwitch=true");
                            CloseShared();
                            await Task.Delay(230);
                            OpenPhone(false);
                            await Task.Delay(300);
                            if(overlay.Opacity!=1 || await core.ExecuteScriptAsync("window.synkTestSwitch===true")!="true") {Environment.ExitCode=11;break;}
                            Get<Button>("PhoneWorkspace").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            for(int i=0;i<15;i++) {
                                await Task.Delay(100);
                                if(await core.ExecuteScriptAsync("!!document.querySelector('dialog[open][aria-label=Devices]')")=="true") break;
                                if(i==14) Environment.ExitCode=10;
                            }
                            if(Environment.ExitCode!=0) break;
                        }
                    }
                }
                Get<Button>("BackToEditor").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(phoneOpen || !Get<StackPanel>("LocalActions").IsVisible || Get<Image>("Brand").Source==null) Environment.ExitCode=6;
            }
        } catch(Exception ex) {
            if(view!=null){ Get<Grid>("PhoneHost").Children.Remove(view); view.Dispose(); view=null; }
            loading=false;
            CloseShared();
            Log("Could not open the shared workspace. "+ex.Message);
            if(smoke) {Console.Error.WriteLine(ex);Environment.ExitCode=7;}
        } finally { if(smoke){quitting=true;window.Close();} }
    }
}

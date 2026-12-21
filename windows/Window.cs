using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.3.0.16")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.3.0-beta.16")]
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
    WebView2 view;
    bool phoneOpen, imported;
    void PrepareProfile() {
        if(smoke) {store=new Store(Path.Combine(profile,"rules.json"));return;}
        var legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TriggerN7");
        var source=new Store(Path.Combine(legacy,"rules.json"));
        if(File.Exists(Path.Combine(profile,"rules.json")) || !Directory.Exists(legacy)) return;
        var existing=source.Load();
        foreach(var rule in existing) rule.Enabled=false;
        if(!File.Exists(store.TemplatePath) && File.Exists(source.TemplatePath))
            new Store(store.TemplatePath).Save(new Store(source.TemplatePath).Load());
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
        info.EnvironmentVariables["SYNK_TEST_DIR"]=Path.GetDirectoryName(store.TemplatePath);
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
        Click("PhoneWorkspace",OpenPhone);
        Click("BackToEditor",()=>{phoneOpen=false;Show("Connected",false);});
        foreach(var name in new[]{"Minimize","Maximize","Close"}) {
            var id=name=="Minimize"?"PhoneMin":name=="Maximize"?"PhoneMax":"PhoneHide";
            Click(id,()=>Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
        }
        if(smoke) {
            window.ShowInTaskbar=false;
            window.Opacity=0;
            Environment.ExitCode=5;
            OpenPhone();
        }
    }
    async void OpenPhone() {
        phoneOpen=true;
        Show("Connected",true);
        if(view!=null) return;
        try {
            view=new WebView2 {DefaultBackgroundColor=System.Drawing.Color.FromArgb(29,29,32)};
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
            core.Settings.IsWebMessageEnabled=false;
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
            core.NavigationCompleted+=(s,e)=>{if(e.IsSuccess) ApplyWebType();};
            core.Navigate(uri.AbsoluteUri+"&panel=devices");
            if(smoke) {
                for(int i=0;i<40;i++) {
                    await Task.Delay(250);
                    if(await core.ExecuteScriptAsync("!!document.querySelector('.node') && document.body.innerText.includes('Show Android installer')")=="true") {
                        Environment.ExitCode=0;
                        break;
                    }
                }
                Get<Button>("BackToEditor").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(phoneOpen || Get<Image>("Brand").Source==null) Environment.ExitCode=6;
            }
        } catch(Exception ex) {
            if(view!=null){ Get<Grid>("PhoneHost").Children.Remove(view); view.Dispose(); view=null; }
            Get<TextBlock>("PhoneLoading").Text=ex.Message;
            if(smoke) {Console.Error.WriteLine(ex);Environment.ExitCode=7;}
        } finally { if(smoke){quitting=true;window.Close();} }
    }
}

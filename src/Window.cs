using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.2.0-beta.1")]
[assembly: System.Reflection.AssemblyCompany("N7")]
[assembly: System.Reflection.AssemblyTitle("Synk")]
[assembly: System.Reflection.AssemblyProduct("Synk")]
[assembly: System.Reflection.AssemblyDescription("Synk desktop workflow editor")]
static class Launcher {
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [STAThread]
    static void Main(string[] args) {
        SetProcessDPIAware();
        bool first;
        using (var singleton = new Mutex(true, "Local\\AutomationWorkflowHub47831", out first)) {
            if (!first) { MessageBox.Show("The hub is already running.", "Synk"); return; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            RunApp(args.Length==1 && args[0]=="--smoke-test");
        }
    }
    static void RunApp(bool test) {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AutomationHub");
        string runtime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
        using (var window=new Form()) using (var hub=new Process()) {
            window.Text="Synk";
            window.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            window.BackColor=Color.FromArgb(29,29,32);
            window.StartPosition=FormStartPosition.CenterScreen;
            window.ClientSize=new Size(Math.Min(Screen.PrimaryScreen.WorkingArea.Width-46,1380),Math.Min(Screen.PrimaryScreen.WorkingArea.Height-88,850));
            window.MinimumSize=new Size(800,560);
            if(test){ window.ShowInTaskbar=false; window.Opacity=0; }
            hub.StartInfo=new ProcessStartInfo(Path.Combine(runtime,"node.exe"),"hub.cjs") {
                WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true
            };
            hub.StartInfo.EnvironmentVariables.Remove("NODE_OPTIONS");
            hub.StartInfo.EnvironmentVariables.Remove("NODE_PATH");
            hub.Start();
            try {
                var view=new WebView2 {Dock=DockStyle.Fill,DefaultBackgroundColor=window.BackColor};
                window.Controls.Add(view);
                window.Shown+=async (sender,ev)=>{
                    try {
                        var url=await hub.StandardOutput.ReadLineAsync();
                        const string prefix="http://127.0.0.1:47831/";
                        if(url==null||!url.StartsWith(prefix+"#pc=")) throw new Exception("Cannot start the local hub. Check that port 47831 is available. "+await hub.StandardError.ReadToEndAsync());
                        CoreWebView2Environment.SetLoaderDllFolderPath(runtime);
                        var env=await CoreWebView2Environment.CreateAsync(null, Path.Combine(folder,"WebView"));
                        await view.EnsureCoreWebView2Async(env);
                        var core=view.CoreWebView2;
                        core.Settings.AreDevToolsEnabled=false;
                        core.Settings.AreDefaultContextMenusEnabled=false;
                        core.Settings.IsStatusBarEnabled=false;
                        core.Settings.IsWebMessageEnabled=false;
                        core.NewWindowRequested+=(s,e)=>e.Handled=true;
                        core.NavigationStarting+=(s,e)=>{if(!e.Uri.StartsWith(prefix,StringComparison.Ordinal))e.Cancel=true;};
                        if(test)core.NavigationCompleted+=async (s,e)=>{
                            await System.Threading.Tasks.Task.Delay(1800);
                            var ready=await core.ExecuteScriptAsync("!!document.querySelector('.node')");
                            if(ready!="true")Environment.ExitCode=2;
                            using(var stream=File.Create(Path.Combine(folder,"smoke.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
                            window.Close();
                        };
                        core.Navigate(url);
                    } catch(Exception e) {
                        if(test){Console.Error.WriteLine(e);Environment.ExitCode=1;}
                        else MessageBox.Show(e.Message,"Synk");
                        window.Close();
                    }
                };
                Application.Run(window);
            } finally {
                if(!hub.HasExited){hub.StandardInput.Close();hub.WaitForExit(2000);}
            }
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public class StepOptions {
    public string AppId, WorkingDirectory, Interpreter, Arguments;
    public bool ContinueImmediately, ShowConsole, SendPhone;
    public StepOptions Copy() { return (StepOptions)MemberwiseClone(); }
}

// App IDs are provided by the Windows shell. Store apps need not expose an exe.
public sealed class InstalledApp {
    public string Id, Name;
    public override string ToString() { return Name; }

    static void Release(object obj) {
        if (obj!=null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
    }
    public static List<InstalledApp> Catalog() {
        dynamic shell=null, folder=null, items=null;
        var result=new List<InstalledApp>();
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            folder=shell.NameSpace("shell:AppsFolder");
            items=folder.Items();
            int count=items.Count;
            for(int i=0;i<count;i++) {
                dynamic item=null;
                try {
                    item=items.Item(i);
                    if (item==null) continue;
                    string name=item.Name, id=item.Path;
                    if(!String.IsNullOrWhiteSpace(id) && !String.IsNullOrWhiteSpace(name))
                        result.Add(new InstalledApp {Id=id,Name=name});
                } catch(COMException) { /* Entry disappeared during enumeration. */ }
                finally { Release(item); }
            }
        } finally { Release(items);Release(folder);Release(shell); }
        return result.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    public static void Resolve(string id,bool launch) {
        dynamic shell=null, folder=null, item=null;
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            folder=shell.NameSpace("shell:AppsFolder");
            item=folder.ParseName(id);
            if(item==null || !String.Equals((string)item.Path,id,StringComparison.OrdinalIgnoreCase))
                throw new Exception("This app is unavailable. Refresh the list and choose it again.");
            if(launch) item.InvokeVerb();
        } finally { Release(item);Release(folder);Release(shell); }
    }
}

public static class Steps {
    public const int Notify=0, Folder=1, App=2, Command=3, Python=4, FileOpen=5, Create=6,
        CopyIncoming=7, Clipboard=8, Wait=9, Sound=10;
    public static readonly string[] Titles = {"Notification","Open folder","Launch app","Run command","Run Python script",
        "Open file","Create folder","Copy incoming file","Copy text","Wait","Play sound"};
    public static readonly string[] Labels = {"Message","Folder","Application","Command","Python file","File","New folder","Destination","Text","Seconds","WAV file"};
    public static readonly string[] Tips = {
        "Use {name}, {file}, {date} or {time} to include event details.",
        "Open a local folder in File Explorer.",
        "Search installed apps or browse for a portable .exe.",
        "Windows Command Prompt · Example: python \"A:\\Scripts\\backup.py\". Only use commands you trust.",
        "Choose a .py file. Leave Python empty to use the default installation.",
        "Open a local document with its default application.",
        "Creates missing folders. Use {date} for a daily folder.",
        "Copies each matching file into an existing folder. Duplicate names get a number.",
        "Replace the clipboard with text. Use {name}, {file}, {date} or {time}.",
        "Pause this branch for 1 to 86,400 seconds.",
        "Play a local .wav file before continuing."
    };

    static string Daily(string path) { return path.Replace("{date}",DateTime.Now.ToString("yyyy-MM-dd")); }
    public static void Check(Step s) {
        if(s.Kind<0 || s.Kind>=Titles.Length || String.IsNullOrWhiteSpace(s.Value)) throw new Exception("Enter an action value.");
        var o=s.Options??new StepOptions();
        string value=s.Value;
        switch(s.Kind) {
            case Notify: case Clipboard: return;
            case Wait:
                int seconds;
                if(!Int32.TryParse(value,out seconds)||seconds<1||seconds>86400) throw new Exception(Tips[Wait]);
                return;
            case Command: case Python:
                if (!String.IsNullOrWhiteSpace(o.WorkingDirectory)) CheckFolder(o.WorkingDirectory);
                if (s.Kind==Command) return;
                if (!String.IsNullOrWhiteSpace(o.Interpreter)) CheckFile(o.Interpreter,".exe");
                CheckFile(value,".py");
                return;
            case Folder: case CopyIncoming: CheckFolder(value);return;
            case App:
                if(String.IsNullOrEmpty(o.AppId)) CheckFile(value,".exe");
                return;
            case Create: Rule.Local(Daily(value));Path.GetFullPath(Daily(value));return;
            case FileOpen: CheckFile(value,null);return;
            case Sound: CheckFile(value,".wav");return;
        }
    }
    static void CheckFolder(string path) {
        Rule.Local(path);
        if(!Directory.Exists(path)) throw new Exception("Choose an existing local folder.");
    }
    static void CheckFile(string path,string extension) {
        Rule.Local(path);
        if(!File.Exists(path) || (extension!=null && !path.EndsWith(extension,StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Choose an existing local "+extension+" file.");
    }
    public static string DefaultPython() {
        var launcher=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"py.exe");
        if(File.Exists(launcher)) return launcher;
        foreach(string dir in Environment.GetEnvironmentVariable("PATH").Split(';')) {
            if(dir.IndexOf("WindowsApps",StringComparison.OrdinalIgnoreCase)>=0 || dir.Length<3 || dir[1]!=':') continue;
            var python=Path.Combine(dir,"python.exe");
            if(File.Exists(python)) return python;
        }
        throw new Exception("Select python.exe in the Python field.");
    }
    static async Task ProcessStep(Step step,Signal signal,CancellationToken token) {
        var o=step.Options??new StepOptions();
        bool py=step.Kind==Python;
        string exe=py ? (String.IsNullOrEmpty(o.Interpreter) ? DefaultPython():o.Interpreter) : Path.Combine(Environment.SystemDirectory,"cmd.exe");
        string args=py ? "\""+step.Value+"\" "+o.Arguments : "/d /s /c \""+step.Value+"\"";
        var info=new ProcessStartInfo(exe,args) {UseShellExecute=false,CreateNoWindow=!o.ShowConsole,
            WorkingDirectory=!String.IsNullOrEmpty(o.WorkingDirectory)?o.WorkingDirectory:
                py?Path.GetDirectoryName(step.Value):Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)};
        // Pass event data separately. Never splice incoming filenames into a command.
        info.EnvironmentVariables["TRIGGERN7_FILE"]=signal.FilePath??"";
        info.EnvironmentVariables["TRIGGERN7_USB"]=signal.Device??"";
        info.EnvironmentVariables["TRIGGERN7_EDGE"]=signal.Kind==5 ? (signal.Edge==0?"connected":"disconnected"):"";
        using(var process=new Process {StartInfo=info}) {
            var ended=new TaskCompletionSource<bool>();
            if(!o.ContinueImmediately) {
                process.EnableRaisingEvents=true;
                process.Exited+=delegate {ended.TrySetResult(true);};
            }
            process.Start();
            if(o.ContinueImmediately) return;
            using(token.Register(()=>ended.TrySetCanceled())) await ended.Task;
            if(process.ExitCode!=0) throw new Exception(Titles[step.Kind]+" exited with code "+process.ExitCode+".");
        }
    }
    static async Task CopyFile(string from,string dest,CancellationToken token) {
        if(String.IsNullOrEmpty(from)) throw new Exception("This action needs a file event.");
        for(int attempt=0;;attempt++) {
            token.ThrowIfCancellationRequested();
            FileStream input=null;
            try { input=File.Open(from,FileMode.Open,FileAccess.Read,FileShare.Read); }
            catch(IOException) { if(attempt>=20) throw; }
            if(input==null) {await Task.Delay(500,token);continue;}
            using(input) {
                for(int suffix=0;suffix<10000;suffix++) {
                    string path=Path.Combine(dest,suffix==0?Path.GetFileName(from):
                        Path.GetFileNameWithoutExtension(from)+" ("+suffix+")"+Path.GetExtension(from));
                    FileStream output;
                    try { output=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None); }
                    catch(IOException) {if(File.Exists(path)) continue;throw;}
                    using(output) {await input.CopyToAsync(output);}
                    return;
                }
                throw new IOException("Too many files with the same name.");
            }
        }
    }
    public static async Task Execute(Step s,Signal signal,Action<string> notify,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        string value=s.Value;
        switch(s.Kind) {
            case Notify: case Clipboard:
                var file=signal.FilePath??"";
                var text=Daily(value).Replace("{time}",DateTime.Now.ToString("HH:mm:ss"))
                    .Replace("{name}",Path.GetFileName(file)).Replace("{file}",file);
                if(s.Kind==Notify) { notify(text); if(s.Options!=null && s.Options.SendPhone) await global::App.SendPhone(text,token); } else System.Windows.Clipboard.SetText(text);
                break;
            case Folder:
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+value+"\"");break;
            case App:
                if(s.Options!=null && !String.IsNullOrEmpty(s.Options.AppId)) InstalledApp.Resolve(s.Options.AppId,true);
                else Process.Start(new ProcessStartInfo(value) {UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(value)});
                break;
            case Command:case Python: await ProcessStep(s,signal,token);break;
            case FileOpen: Process.Start(new ProcessStartInfo(value) {UseShellExecute=true});break;
            case Create: await Task.Run(()=>Directory.CreateDirectory(Daily(value)),token);break;
            case CopyIncoming: await Task.Run(()=>CopyFile(signal.FilePath,value,token),token);break;
            case Wait: await Task.Delay(Int32.Parse(value)*1000,token);break;
            case Sound: await Task.Run(()=>{using(var player=new System.Media.SoundPlayer(value)) player.PlaySync();},token);break;
        }
    }
}

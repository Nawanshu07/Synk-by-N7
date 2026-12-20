using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class Clause {
    public bool Or;
    public int Check;
    public string Value;
    public Clause Copy() { return (Clause)MemberwiseClone(); }
    public Step AsStep() { return new Step {Kind=Flow.If, Check=Check, Value=Value}; }
}
public class Step {
    public List<Clause> Clauses;
    public int Kind,Check;
    public Rule Input;
    public string Value;
    public StepOptions Options;
    public Step Copy() { return new Step { Kind=Kind,Check=Check, Clauses=Clauses==null ? null:Clauses.Select(c=>c.Copy()).ToList(), Input=Input==null?null:Input.TriggerOnly(), Value=Value, Options=Options==null ? null:Options.Copy() }; }
}
public class Location {
    public double X, Y;
}
public partial class Rule : System.ComponentModel.INotifyPropertyChanged {
    public EventSpec Event=new EventSpec();
    public StepOptions Options;
    public List<Step> More;
    public Step First() {return new Step {Kind=Action,Value=Target,Clauses=Clauses,Options=Options,Check=Check,Input=InputRule};}
    public IEnumerable<Step> Sequence() {
        yield return First();
        if(More!=null) foreach(var s in More) yield return s;
    }
    public bool NeedsFile() {
        foreach(var s in Sequence()) if(s.Kind==Steps.CopyIncoming) return true;
        return false;
    }
    public bool PerFile() {
        foreach(var s in Sequence()) if(s.Kind==Flow.If || s.Kind==Steps.CopyIncoming || s.Kind==Steps.Command || s.Kind==Steps.Python ||
            s.Value.Contains("{file}") || s.Value.Contains("{name}")) return true;
        return false;
    }
    public List<Location> Positions;
    public bool AtStartup(bool signIn) {
        return Enabled && (Trigger == 3 || (Trigger == 4 && signIn));
    }
    public string Name, Folder, Filter, Time, Target;
    public int Trigger, Action;
    public bool Enabled;
    public string DisplayName { get { return Name; } }
    public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    public void Rename(string value) {
        Name=value;
        var changed=PropertyChanged;
        if(changed!=null) changed(this,new System.ComponentModel.PropertyChangedEventArgs("DisplayName"));
    }
    public bool IsOn { get { return Enabled; } }
    public override string ToString() { return (Enabled ? "●   " : "○   ") + Name; }

    public DateTime Next(DateTime now) {
        var time = DateTime.ParseExact(Time, "HH:mm", CultureInfo.InvariantCulture);
        var due = now.Date + time.TimeOfDay;
        return due > now ? due : due.AddDays(1);
    }
    internal static void Local(string path) {
        if (String.IsNullOrEmpty(path) || path.Length < 3 || path[1] != ':' || path[2] != '\\'
            || new DriveInfo(path.Substring(0, 1)).DriveType == DriveType.Network)
            throw new Exception("Choose a local drive path.");
    }
    public void ValidateTrigger() {
        if (String.IsNullOrWhiteSpace(Name))
            throw new Exception("Enter a rule name and an action value.");
        if (Trigger < 0 || Trigger > 6) throw new Exception("Unknown rule type.");
        Event.Validate(Trigger);
        if (Trigger == 0) {
            Local(Folder);
            if (!Directory.Exists(Folder)) throw new Exception("Choose an existing folder to watch.");
            if (String.IsNullOrWhiteSpace(Filter) || Filter.IndexOfAny("\\/:<>|\"".ToCharArray()) >= 0)
                throw new Exception("Use a filename pattern such as *.pdf");
        }
        if (Trigger == 1) Next(DateTime.Now);
    }
}

public class Store {
    readonly string path;
    public string TemplatePath { get { return Path.Combine(Path.GetDirectoryName(path),"templates.json"); } }
    public Store(string file) { path = file; }
    public List<Rule> Load() {
        return File.Exists(path) ? new JavaScriptSerializer().Deserialize<List<Rule>>(File.ReadAllText(path)) : new List<Rule>();
    }
    public void Save(List<Rule> rules) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path + ".new", new JavaScriptSerializer().Serialize(rules));
        if (File.Exists(path)) File.Replace(path + ".new", path, path + ".bak");
        else File.Move(path + ".new", path);
    }
}

public sealed class Listener : IDisposable {
    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    readonly Rule rule;
    readonly Action<string> fire;
    readonly Action<string> error;
    FileSystemWatcher watcher;
    DispatcherTimer timer;
    bool disposed;

    public Listener(Rule r, Action<string> run, Action<string> fail) {
        rule = r; fire = run; error = fail;
        r.Validate();
        try {
            if (r.Trigger == 0) {
                watcher = new FileSystemWatcher(r.Folder, r.Filter);
                watcher.NotifyFilter = NotifyFilters.FileName;
                watcher.Created += Arrived;
                watcher.Renamed += Arrived;
                watcher.Error += delegate(object s, ErrorEventArgs e) { Post(() => error(e.GetException().Message)); };
                watcher.EnableRaisingEvents = true;
            } else if (r.Trigger == 1) {
                timer = new DispatcherTimer();
                timer.Tick += delegate { timer.Stop(); Schedule(); fire(null); };
                Schedule();
            } else if (r.Trigger == 2) SystemEvents.SessionSwitch += Changed;
        } catch { Dispose(); throw; }
    }
    void Schedule() {
        var now = DateTime.Now;
        timer.Interval = rule.Next(now) - now + TimeSpan.FromMilliseconds(100);
        timer.Start();
    }
    void Post(Action callback) { ui.BeginInvoke(new Action(() => { if (!disposed) callback(); })); }
    void Changed(object sender, SessionSwitchEventArgs e) {
        if (e.Reason == SessionSwitchReason.SessionUnlock) Post(()=>fire(null));
    }
    void Arrived(object sender, FileSystemEventArgs e) {
        if (File.Exists(e.FullPath)) Post(()=>fire(e.FullPath));
    }
    public void Dispose() {
        disposed = true;
        if (watcher != null) watcher.Dispose();
        if (timer != null) timer.Stop();
        if (rule.Trigger == 2) SystemEvents.SessionSwitch -= Changed;
    }
}

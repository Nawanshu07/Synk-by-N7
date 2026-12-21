using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

public class Link {
    public int From,To;
    public bool Otherwise;
    public Link Copy() { return (Link)MemberwiseClone(); }
}

public static class Flow {
    public const int If=11, Input=12;
    public static readonly string[] Checks={"Folder exists","File exists","Trigger type is","File name contains",
        "File extension is","App is running","USB change is","Local time is before","Local time is after","Today is"};
    public static bool IsInput(List<Step> steps,int i) { return i==0 || steps[i-1].Kind==Input; }
    public static bool IsIf(List<Step> steps,int i) { return i>0 && steps[i-1].Kind==If; }
    public static void CheckCondition(Step step) {
        if(step.Check<0 || step.Check>=Checks.Length || String.IsNullOrWhiteSpace(step.Value))
            throw new Exception("Choose a condition and a value.");
        if(step.Clauses!=null) foreach(var clause in step.Clauses) CheckCondition(clause.AsStep());
        int limit=step.Check==2?8:(step.Check==6 || step.Check==9)?2:0;
        int value;
        if(limit>0 && (!int.TryParse(step.Value,out value) || value<0 || value>=limit))
            throw new Exception("Choose an expected value for "+Checks[step.Check]+".");
        if(step.Check<=1) { Rule.Local(step.Value);Path.GetFullPath(step.Value); }
        if(step.Check==7 || step.Check==8) DateTime.ParseExact(step.Value,"HH:mm",System.Globalization.CultureInfo.InvariantCulture);
        if(step.Check==5 && step.Value.IndexOfAny(Path.GetInvalidFileNameChars())>=0) throw new Exception("Use the process name, for example notepad.exe.");
    }
    public static bool Evaluate(Step check,Signal signal,DateTime now) {
        // A disjunction of conjunctions: A OR B AND C means A OR (B AND C).
        bool group=EvaluateOne(check,signal,now);
        if(check.Clauses!=null) foreach(var clause in check.Clauses) {
            if(clause.Or && group) return true;
            if(clause.Or || group) group=EvaluateOne(clause.AsStep(),signal,now);
        }
        return group;
    }
    static bool EvaluateOne(Step check,Signal signal,DateTime now) {
        string v=check.Value;
        switch(check.Check) {
            case 0: return Directory.Exists(v);
            case 1: return File.Exists(v);
            case 2: return signal.Kind.ToString()==v;
            case 3: return !String.IsNullOrEmpty(signal.FilePath) && Path.GetFileName(signal.FilePath).IndexOf(v,StringComparison.OrdinalIgnoreCase)>=0;
            case 4: return !String.IsNullOrEmpty(signal.FilePath) && String.Equals(Path.GetExtension(signal.FilePath),"."+v.TrimStart('.'),StringComparison.OrdinalIgnoreCase);
            case 5:
                var found=Process.GetProcessesByName(v.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?v.Substring(0,v.Length-4):v);
                foreach(var process in found) process.Dispose();
                return found.Length>0;
            case 6: return signal.Kind==5 && signal.Edge.ToString()==v;
            case 7: case 8:
                var t=DateTime.ParseExact(v,"HH:mm",System.Globalization.CultureInfo.InvariantCulture).TimeOfDay;
                return check.Check==7 ? now.TimeOfDay<t : now.TimeOfDay>t;
            case 9: return (now.DayOfWeek==DayOfWeek.Saturday || now.DayOfWeek==DayOfWeek.Sunday)==(v=="1");
            default: throw new Exception("Unknown condition.");
        }
    }
    public static List<Link> Chain(int count) {
        return Enumerable.Range(0,count).Select(i=>new Link{From=i,To=i+1}).ToList();
    }
    // Kahn's algorithm also yields the longest distance from a source for auto-layout.
    public static int[] Levels(List<Step> steps,List<Link> links) {
        int n=steps.Count+1;
        var incoming=new int[n];var levels=new int[n];
        var ports=new HashSet<Tuple<int,bool,int>>();
        foreach(var l in links) {
            if(l.From<0 || l.From>=n || l.To<=0 || l.To>=n || IsInput(steps,l.To))
                throw new Exception("Connect to an action or an If input.");
            if(l.Otherwise && !IsIf(steps,l.From)) throw new Exception("Only If has a False output.");
            if(!ports.Add(Tuple.Create(l.From,l.Otherwise,l.To))) throw new Exception("These nodes are already connected.");
            incoming[l.To]++;
        }
        var queue=new Queue<int>(Enumerable.Range(0,n).Where(i=>incoming[i]==0));
        var outgoing=links.ToLookup(l=>l.From);
        int visited=0;
        while(queue.Count>0) {
            int i=queue.Dequeue(); visited++;
            foreach(var edge in outgoing[i]) {
                levels[edge.To]=Math.Max(levels[edge.To],levels[i]+1);
                if(--incoming[edge.To]==0) queue.Enqueue(edge.To);
            }
        }
        if(visited!=n) throw new Exception("That connection would create a loop.");
        return levels;
    }
    public static void Connect(List<Step> steps,List<Link> links,int from,bool otherwise,int to,Link replace=null) {
        var next=links.Where(l=>l!=replace).ToList();
        next.Add(new Link{From=from,Otherwise=otherwise,To=to});
        Levels(steps,next);
        links.Clear();links.AddRange(next);
    }
}

public partial class Rule {
    public List<Link> Links;
    public int Check;
    public List<Clause> Clauses;
    public Rule InputRule;
    public Rule TriggerOnly() {
        return new Rule { Name=Name, Trigger=Trigger, Folder=Folder,Filter=Filter,Time=Time,
            Enabled=true,Event=Event.Copy(),Action=0,Target="trigger" };
    }
    public IEnumerable<KeyValuePair<int,Rule>> Entries() {
        yield return new KeyValuePair<int,Rule>(0,this);
        int i=0;
        foreach(var s in Sequence()) {
            i++;
            if(s.Kind==Flow.Input) yield return new KeyValuePair<int,Rule>(i,s.Input);
        }
    }
    public bool HasTrigger(int type) { return Entries().Any(pair=>pair.Value.Trigger==type); }
    public bool IsChain() {
        if(Sequence().Any(s=>s.Kind>=Flow.If)) return false;
        if(Links==null) return true;
        return Links.Count==Sequence().Count() && Links.All(l=>l.To==l.From+1 && !l.Otherwise);
    }
    public static Rule CombineGraphs(List<Rule> selected,bool keep) {
        var first=selected[0];
        Rule result=first.TriggerOnly();
        result.Name="Combined workflow"; result.Enabled=false;
        var steps=new List<Step>();
        result.Links=new List<Link>();
        foreach(var r in selected) {
            if(keep && steps.Count>0) steps.Add(new Step { Kind=Flow.Input,Input=r.TriggerOnly(),Value="trigger" });
            int offset=steps.Count;
            var add=r.Sequence().Select(s=>s.Copy()).ToList();
            if(!keep && !r.IsChain()) throw new Exception("Use Keep each graph for branching or rewired workflows.");
            foreach(var edge in r.Links??Flow.Chain(add.Count)) result.Links.Add(new Link {
                From=offset+edge.From,To=offset+edge.To,Otherwise=edge.Otherwise });
            steps.AddRange(add);
        }
        var start=steps[0];
        result.Action=start.Kind;result.Target=start.Value;result.Options=start.Options;
        result.Clauses=start.Clauses;result.Check=start.Check;result.InputRule=start.Input;
        result.More=steps.Skip(1).ToList();
        return result;
    }
    public void Validate() {
        if(String.IsNullOrWhiteSpace(Name)) throw new Exception("Enter a workflow name.");
        ValidateTrigger();
        var steps=Sequence().ToList();
        var edges=Links??Flow.Chain(steps.Count);
        bool branched=steps.Any(s=>s.Kind>=Flow.If);
        int[] depth=Flow.Levels(steps,edges);
        for(int i=0;i<=steps.Count;i++) {
            if(Flow.IsInput(steps,i)) {
                if(!edges.Any(e=>e.From==i)) throw new Exception("Connect each trigger to a step before saving.");
                if(i>0) steps[i-1].Input.ValidateTrigger();
            } else {
                if(depth[i]==0) throw new Exception("Connect or remove unused nodes before saving.");
                var s=steps[i-1];
                if(s.Kind==Flow.If) {
                    Flow.CheckCondition(s);
                    if(!edges.Any(e=>e.From==i)) throw new Exception("Connect at least one If output.");
                } else {
                    if(!branched) Steps.Check(s);
                    else if(s.Kind<0 || s.Kind>=Steps.Titles.Length || String.IsNullOrWhiteSpace(s.Value))
                        throw new Exception("Incomplete action.");
                    if(s.Kind==Steps.CopyIncoming) {
                        if(!HasTrigger(0)) throw new Exception("Copy incoming file needs a file trigger.");
                        foreach(var entry in Entries().Where(pair=>pair.Value.Trigger==0))
                            if(String.Equals(Path.GetFullPath(entry.Value.Folder).TrimEnd('\\'),Path.GetFullPath(s.Value).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
                                throw new Exception("Choose a destination outside the watched folder.");
                    }
                }
            }
        }
    }
    public async Task RunAsync(Signal signal,Action<string> notify,CancellationToken token,int start=0,Action<Link> trace=null) {
        Validate();
        var steps=Sequence().ToList();
        var edges=Links??Flow.Chain(steps.Count);
        int[] levels=Flow.Levels(steps,edges);
        var incoming=edges.ToLookup(l=>l.To);
        // Each task completes with its selected port, or -1 when this run skips it.
        // Tasks wait only on their own predecessors, never on unrelated branches.
        var jobs=new Task<int>[steps.Count+1];
        foreach(int i in Enumerable.Range(0,jobs.Length).OrderBy(n=>levels[n])) {
            if(Flow.IsInput(steps,i)) jobs[i]=Task.FromResult(i==start ? 0 : -1);
            else jobs[i]=RunNode(steps[i-1],incoming[i].ToArray(),jobs,signal,notify,token,trace);
        }
        await Task.WhenAll(jobs);
    }

    static async Task<int> RunNode(Step step,Link[] incoming,Task<int>[] jobs,Signal signal,
        Action<string> notify,CancellationToken token,Action<Link> trace) {
        int[] states=await Task.WhenAll(incoming.Select(link=>jobs[link.From]));
        token.ThrowIfCancellationRequested();
        bool active=false;
        for(int i=0;i<incoming.Length;i++) {
            if(states[i]!=(incoming[i].Otherwise ? 1:0)) continue;
            active=true;
            if(trace!=null) trace(incoming[i]);
        }
        if(!active) return -1;
        if(step.Kind==Flow.If) return Flow.Evaluate(step,signal,DateTime.Now) ? 0:1;
        Steps.Check(step);
        await Steps.Execute(step,signal,notify,token);
        return 0;
    }
}

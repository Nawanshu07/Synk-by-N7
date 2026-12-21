using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

partial class App {
    // Ephemeral identifiers prevent old phone buttons from running an edited workflow.
    readonly Dictionary<string,Action<string>> mobileActions=new Dictionary<string,Action<string>>();
    bool bridgeReady;
    string runningMobile;
    void WriteBridge(object packet) {
        if(!bridgeReady) return;
        try {
            string json=new JavaScriptSerializer().Serialize(packet);
            hub.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(json)));
            hub.StandardInput.Flush();
        } catch(IOException){bridgeReady=false;Log("Mobile connection closed. Restart Synk.");}
    }
    void RefreshMobile() {
        mobileActions.Clear();
        var available=new List<object>();
        if(!paused) foreach(var rule in rules) {
            if(!rule.Enabled || !rule.HasTrigger(7)) continue;
            try {rule.Validate();} catch {continue;}
            foreach(var entry in rule.Entries()) {
                if(entry.Value.Trigger!=7) continue;
                var input=entry.Value;
                int index=entry.Key;
                string id=Guid.NewGuid().ToString("N");
                string key;
                using(var sha=System.Security.Cryptography.SHA256.Create())
                    key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(index+"|"+new JavaScriptSerializer().Serialize(rule)))).Replace("-","");
                var nodes=new List<string>{"Mobile trigger"};
                foreach(var step in rule.Sequence())
                    nodes.Add(step.Kind==Flow.If?"If / Else":step.Kind==Flow.Input?"Other trigger":Steps.Titles[step.Kind]);
                available.Add(new {id=id,key=key,name=rule.Name+(index==0?"":" · "+index),nodes=nodes,links=rule.Links??Flow.Chain(nodes.Count-1),start=index});
                mobileActions.Add(id,request=>{
                    if(paused || !rule.Enabled || !rules.Contains(rule) || !input.Event.Allowed(DateTime.Now)) {
                        CompleteMobile(request,"Not available at this time.");return;
                    }
                    runningMobile=request;
                    Log(rule.Name+"   ·   Started from paired phone");
                    Execute(rule,new Signal{Kind=7,Source=input,MobileRequest=request},index);
                });
            }
        }
        WriteBridge(new {available=available});
    }
    void CompleteMobile(string request,string status) {
        if(runningMobile==request) runningMobile=null;
        WriteBridge(new {request=request,status=status});
    }
    async void ReadMobile() {
        bridgeReady=true;
        RefreshMobile();
        try {
            string line;
            while((line=await hub.StandardOutput.ReadLineAsync())!=null) {
                var fields=line.Split(' ');
                if(fields.Length!=3 || fields[0]!="mobile") continue;
                Action<string> run;
                if(runningMobile==null && mobileActions.TryGetValue(fields[1],out run)) run(fields[2]);
                else CompleteMobile(fields[2],"Unavailable. Refresh CMD and try again.");
            }
        } catch(IOException) {} catch(InvalidOperationException) {}
        finally {bridgeReady=false;}
    }
}

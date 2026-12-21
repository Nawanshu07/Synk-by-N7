#if EDITOR_TESTS
using System;
using System.Net.Http;
using System.Threading.Tasks;
using System.IO;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Linq;
partial class App {
    static async Task<Dictionary<string,object>> PostTest(Uri uri,string key,string action,object payload) {
        var json=new JavaScriptSerializer();
        using(var client=new HttpClient(new HttpClientHandler{UseProxy=false}))
        using(var body=new StringContent(json.Serialize(payload))) {
            body.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
            using(var reply=await client.PostAsync(new Uri(uri,"/api/"+action),body)) {
                reply.EnsureSuccessStatusCode();
                return json.Deserialize<Dictionary<string,object>>(await reply.Content.ReadAsStringAsync());
            }
        }
    }
    public async Task CheckMobileBridge(string dir) {
        var path=Path.Combine(dir,"mobile.txt");
        rules=new List<Rule>{new Rule{Name="Mobile test",Enabled=true,Trigger=7,Action=Steps.Command,Target="echo paired>mobile.txt",Options=new StepOptions{WorkingDirectory=dir}}};
        paused=false;
        var url=await Connect();
        var invite=await PostTest(url,url.Fragment.Substring(4),"invite",new {url="https://test.example.ts.net"});
        var answer=await PostTest(url,"test","pair",new {code=new Uri((string)invite["link"]).Fragment.Substring(6)});
        var token=(string)answer["token"];
        var id=mobileActions.Keys.Single();
        await PostTest(url,token,"mobile",new {id=id});
        for(int i=0;i<60;i++) {
            await Task.Delay(100);
            var state=await PostTest(url,token,"state",new {});
            var run=(Dictionary<string,object>)state["mobileRun"];
            if((string)run["status"]=="Finished" && File.ReadAllText(path).Trim()=="paired") {
                paused=true;RefreshMobile();
                if(mobileActions.Count!=0) throw new Exception("Pause failed");
                Console.WriteLine("PASS paired phone triggered fixed CMD step via desktop bridge");
                StopConnection();hub=null;return;
            }
        }
        throw new Exception("Desktop command did not complete");
    }
}
#endif

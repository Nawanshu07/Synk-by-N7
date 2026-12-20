using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using Microsoft.Win32;

enum StartupMode { Off, Normal, Priority }

static class Startup {
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Marker="Synk.WindowsSignIn";
    const int InteractiveToken=3,LogonTrigger=9,ExecuteAction=0,ValidateOnly=1,Create=2,Update=4;
    static string Executable { get {return Assembly.GetExecutingAssembly().Location;} }

    public static StartupMode Mode(IEnumerable<Rule> rules) {
        var mode=StartupMode.Off;
        foreach(var rule in rules.Where(r=>r.Enabled))
            foreach(var entry in rule.Entries()) {
                if(entry.Value.Trigger!=4) continue;
                if(entry.Value.Event.Priority) return StartupMode.Priority;
                mode=StartupMode.Normal;
            }
        return mode;
    }
    static void SetRun(bool enable) {
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
            if(enable) key.SetValue("Synk","\""+Executable+"\" --sign-in");
            else key.DeleteValue("Synk",false);
        }
    }
    static dynamic Definition(dynamic scheduler,string user) {
        var task=scheduler.NewTask(0);
        task.RegistrationInfo.Source=Marker;
        task.RegistrationInfo.Description="Start Synk for priority workflows when you sign in.";
        task.Principal.UserId=user;
        task.Principal.LogonType=InteractiveToken;
        task.Principal.RunLevel=0;
        task.Settings.DisallowStartIfOnBatteries=false;
        task.Settings.StopIfGoingOnBatteries=false;
        task.Settings.ExecutionTimeLimit="PT0S";
        var trigger=task.Triggers.Create(LogonTrigger);
        trigger.UserId=user;
        trigger.Enabled=true;
        var action=task.Actions.Create(ExecuteAction);
        action.Path=Executable;
        action.Arguments="--sign-in";
        return task;
    }
    static dynamic Scheduler() {
        dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
        service.Connect();
        return service;
    }
    static string CurrentUser() {
        using(var identity=WindowsIdentity.GetCurrent()) return identity.User.Value;
    }
    static dynamic FindTask(dynamic folder,string name) {
        try {return folder.GetTask(name);}
        catch(FileNotFoundException) {return null;}
        catch(System.Runtime.InteropServices.COMException ex) {
            if(ex.ErrorCode==unchecked((int)0x80070002)) return null;
            throw;
        }
    }
    static void SetTask(bool enable) {
        var user=CurrentUser();
        string name="Synk at sign-in "+user;
        var scheduler=Scheduler();
        var folder=scheduler.GetFolder("\\");
        var existing=FindTask(folder,name);
        if(existing!=null && existing.Definition.RegistrationInfo.Source!=Marker)
            throw new Exception("A different task already uses the Synk sign-in name.");
        if(!enable) {
            if(existing!=null) folder.DeleteTask(name,0);
            return;
        }
        var task=Definition(scheduler,user);
        folder.RegisterTaskDefinition(name,task,existing==null?Create:Update,user,null,InteractiveToken,null);
    }
    // Ask Windows to validate the definition without installing or running a task.
    internal static string ValidateTask() {
        var user=CurrentUser();
        var scheduler=Scheduler();
        var task=Definition(scheduler,user);
        var folder=scheduler.GetFolder("\\");
        var name="Synk validation "+Guid.NewGuid();
        folder.RegisterTaskDefinition(name,task,ValidateOnly,user,null,InteractiveToken,null);
        if(FindTask(folder,name)!=null) throw new Exception("Validation unexpectedly registered a task.");
        return task.XmlText;
    }
    public static void Change(StartupMode before,StartupMode after) {
        if(before==after) return;
        // Establish the replacement before removing the previous launch method.
        if(after==StartupMode.Priority) SetTask(true);
        else if(after==StartupMode.Normal) SetRun(true);
        try {
            if(before==StartupMode.Priority) SetTask(false);
            else if(before==StartupMode.Normal) SetRun(false);
        } catch {
            if(after==StartupMode.Priority) SetTask(false);
            else if(after==StartupMode.Normal) SetRun(false);
            throw;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

public sealed class EventSpec {
    public string Device;
    public int Match; // 0 any, 1 device instance, 2 model
    public int Edge; // 0 connected, 1 disconnected, 2 either
    public int Modifiers, VirtualKey;
    public bool Limited,Priority;
    public string From="09:00", Until="18:00";
    public int Days; // 0 all, 1 weekdays, 2 weekends
    public EventSpec Copy() { return (EventSpec)MemberwiseClone(); }
    public int Chord { get { return Modifiers*256+VirtualKey; } }
    public string Shortcut {
        get { return VirtualKey==0 ? "No shortcut set" :
            ((Modifiers&2)!=0 ? "Ctrl + ":"")+((Modifiers&1)!=0 ? "Alt + ":"")+
            ((Modifiers&4)!=0 ? "Shift + ":"")+((Modifiers&8)!=0 ? "Win + ":"")+
            (VirtualKey>=48 && VirtualKey<=57 ? ((char)VirtualKey).ToString() : KeyInterop.KeyFromVirtualKey(VirtualKey).ToString()); }
    }
    public static string Model(string id) {
        return (id??"").Split('#').ElementAtOrDefault(1) ?? "";
    }
    public static string DeviceLabel(string id) {
        string model=Model(id);
        string instance=(id??"").Split('#').ElementAtOrDefault(2) ?? "";
        return model.Replace("VID_","").Replace("&PID_",":")+"  ·  "+instance;
    }
    public static bool ValidKey(int mods,int vk) {
        return mods>0 && mods<16 && (mods&11)!=0 &&
            ((vk>=65 && vk<=90)||(vk>=48 && vk<=57)||(vk>=112 && vk<=135));
    }
    static TimeSpan Parse(string value) {
        TimeSpan t;
        if (!TimeSpan.TryParseExact(value,@"hh\:mm",null,out t)) throw new Exception("Use 24-hour times, for example 08:30.");
        return t;
    }
    public void Validate(int kind) {
        if (kind==5 && (Match<0 || Match>2 || Edge<0 || Edge>2 || (Match!=0 && Model(Device)=="")))
            throw new Exception("Choose a USB device or select Any device.");
        if (kind==6 && !ValidKey(Modifiers,VirtualKey)) throw new Exception("Record a shortcut first.");
        if (Limited && Parse(From)==Parse(Until)) throw new Exception("Choose different start and end times.");
    }
    public bool Allowed(DateTime now) {
        bool weekend=now.DayOfWeek==DayOfWeek.Saturday || now.DayOfWeek==DayOfWeek.Sunday;
        if ((Days==1 && weekend)||(Days==2 && !weekend)) return false;
        if(!Limited) return true;
        var start=Parse(From);var end=Parse(Until);var t=now.TimeOfDay;
        return start<end ? t>=start && t<end : t>=start || t<end;
    }
    public bool Matches(Signal signal) {
        if(signal.Kind==6) return Chord==signal.Chord;
        if(signal.Kind!=5) return true;
        if(Edge!=2 && Edge!=signal.Edge) return false;
        if(Match==0) return true;
        return Match==1 ? String.Equals(Device,signal.Device,StringComparison.OrdinalIgnoreCase) :
            String.Equals(Model(Device),Model(signal.Device),StringComparison.OrdinalIgnoreCase);
    }
}
public sealed class Signal {
    public int Kind,Edge,Chord;
    public string Device;
    public string MobileRequest;
    public Rule Source;
    public string FilePath;
}

// Windows delivers USB device interface changes and registered shortcuts to one window.
public sealed class EventEngine : IDisposable {
    const int Hotkey=0x312, DeviceChange=0x219, Arrival=0x8000, Removal=0x8004;
    static Guid usb=new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED");
    [StructLayout(LayoutKind.Sequential)]
    struct Filter { public int Size,Type,Reserved; public Guid Class; public int Padding; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr RegisterDeviceNotification(IntPtr window,ref Filter filter,int flags);
    [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr handle);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,int modifiers,int key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out int size,ref Guid guid,string id,int flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid guid,string id,[Out] char[] buffer,int size,int flags);
    public static string[] Devices() {
        for(int attempt=0;attempt<3;attempt++) {
            int size;
            if(CM_Get_Device_Interface_List_SizeW(out size,ref usb,null,0)!=0) break;
            var buffer=new char[size];
            if(CM_Get_Device_Interface_ListW(ref usb,null,buffer,size,0)==0)
                return new string(buffer).ToUpperInvariant().Split(new char[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
        }
        throw new Exception("Windows could not list connected USB devices.");
    }
    readonly IntPtr hwnd;
    readonly HwndSource source;
    readonly Dictionary<int,int> keys=new Dictionary<int,int>();
    readonly Dictionary<Rule,Action<Signal>> subscriptions=new Dictionary<Rule,Action<Signal>>();
    readonly List<Listener> listeners=new List<Listener>();
    IntPtr token;
    int generation;
    public Action<Signal> Recording;
    public int Count { get {return subscriptions.Count;} }
    public EventEngine(Window window) {
        hwnd=new WindowInteropHelper(window).EnsureHandle();
        source=HwndSource.FromHwnd(hwnd);
        source.AddHook(Message);
    }
    public void WatchUsb() {
        if(token!=IntPtr.Zero) return;
        var f=new Filter { Size=Marshal.SizeOf(typeof(Filter)),Type=5,Class=usb };
        token=RegisterDeviceNotification(hwnd,ref f,0);
        if(token==IntPtr.Zero) throw new Exception("Windows could not register USB notifications.");
    }
    public void CheckShortcut(EventSpec spec,bool keep) {
        spec.Validate(6);
        if(keys.ContainsKey(spec.Chord)) return;
        int id=0x4100+keys.Count;
        if(!RegisterHotKey(hwnd,id,spec.Modifiers|0x4000,spec.VirtualKey))
            throw new Exception(spec.Shortcut+" is already in use or reserved by Windows.");
        if(keep) keys.Add(spec.Chord,id); else UnregisterHotKey(hwnd,id);
    }
    public void Subscribe(Rule rule,Action<Signal> run,Action<string> error) {
        rule.ValidateTrigger();
        if(rule.Trigger==5) WatchUsb();
        if(rule.Trigger==6) CheckShortcut(rule.Event,true);
        if(rule.Trigger<3) listeners.Add(new Listener(rule,path=>Publish(new Signal {Kind=rule.Trigger,Source=rule,FilePath=path}),error));
        subscriptions.Add(rule,run);
    }
    public void PublishStartup(bool signIn) {
        // Keep app-launch and sign-in semantics independent of the Windows launch method.
        var startup=subscriptions.Where(pair=>pair.Key.AtStartup(signIn))
            .OrderByDescending(pair=>pair.Key.Event.Priority).ThenBy(pair=>pair.Key.Trigger).ToArray();
        var now=DateTime.Now;
        foreach(var pair in startup)
            if(pair.Key.Event.Allowed(now)) pair.Value(new Signal{Kind=pair.Key.Trigger,Source=pair.Key});
    }
    public void Publish(Signal signal) {
        if (Recording!=null && (signal.Kind==5 || signal.Kind==6)) { Recording(signal);return; }
        foreach(var pair in subscriptions.ToArray()) {
            Rule r=pair.Key;
            if(signal.Kind!=r.Trigger || (signal.Source!=null && signal.Source!=r)) continue;
            if(r.Event.Allowed(DateTime.Now) && r.Event.Matches(signal)) pair.Value(signal);
        }
    }
    IntPtr Message(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
        Signal signal=null;
        if(msg==Hotkey) {
            int chord=((int)(lp.ToInt64()&15)<<8)+(int)((lp.ToInt64()>>16)&255);
            int id;
            if(keys.TryGetValue(chord,out id) && id==wp.ToInt32()) {
                handled=true;signal=new Signal { Kind=6, Chord=chord };
            }
        } else if(msg==DeviceChange && token!=IntPtr.Zero && lp!=IntPtr.Zero &&
            (wp.ToInt64()==Arrival || wp.ToInt64()==Removal) && Marshal.ReadInt32(lp,4)==5) {
            int length=Marshal.ReadInt32(lp);
            if(length>=30 && length<=65536 && (Guid)Marshal.PtrToStructure(IntPtr.Add(lp,12),typeof(Guid))==usb) {
                string path=Marshal.PtrToStringUni(IntPtr.Add(lp,28),(length-28)/2).Split('\0')[0];
                signal=new Signal { Kind=5,Edge=wp.ToInt64()==Arrival ? 0:1,Device=path.ToUpperInvariant() };
            }
        }
        int snapshot=generation;
        if(signal!=null) source.Dispatcher.BeginInvoke(new Action(()=>{ if(snapshot==generation) Publish(signal); }));
        return IntPtr.Zero;
    }
    public void EndRecording() {
        Recording=null;
        if(token!=IntPtr.Zero && !subscriptions.Keys.Any(r=>r.Trigger==5)) {
            UnregisterDeviceNotification(token);token=IntPtr.Zero;
        }
    }
    public void Reset() {
        generation++;
        foreach(var listener in listeners) listener.Dispose();
        listeners.Clear();subscriptions.Clear();
        foreach(int id in keys.Values) UnregisterHotKey(hwnd,id);
        keys.Clear();EndRecording();
    }
    public void Dispose() { Reset();source.RemoveHook(Message); }
}

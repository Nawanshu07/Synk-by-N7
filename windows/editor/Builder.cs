using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

partial class App {
    EventSpec currentSpec=new EventSpec(), draftSpec=new EventSpec();
    readonly DispatcherTimer timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(30) };
    static int TriggerIcon(int kind) { return kind==7 ? 18 : kind>=5 ? kind+3 : kind; }
    string DescribeEvent() {
        if(trigger==7) return "Paired phone";
        if(trigger==6) return currentSpec.Shortcut;
        if(trigger!=5) return "When detected";
        return new[]{"Connect","Disconnect","Either"}[currentSpec.Edge]+" · "+
            (currentSpec.Match==0 ? "Any USB" : currentSpec.Match==1 ? EventSpec.DeviceLabel(currentSpec.Device) : EventSpec.Model(currentSpec.Device));
    }
    void InitBuilder() {
        Choice("UsbMatch").SelectionChanged+=delegate {
            bool specific=Choice("UsbMatch").SelectedIndex>0;
            Show("DeviceRow",specific);
            if(specific && Choice("Devices").Items.Count==0) RefreshDevices(draftSpec.Device);
        };
        Choice("When").SelectionChanged+=delegate { if(timeout.IsEnabled) StopRecording(); };
        Click("RefreshUsb",()=>RefreshDevices(DeviceSelection()));
        Click("Record",()=>{ if(timeout.IsEnabled) StopRecording(); else BeginRecording(); });
        Get<CheckBox>("Limit").Checked+=delegate {Show("Range",true);};
        Get<CheckBox>("Limit").Unchecked+=delegate {Show("Range",false);};
        timeout.Tick+=delegate { StopRecording(); StatusText("Recording timed out. Try again."); };
        window.Deactivated+=delegate { if(timeout.IsEnabled) StopRecording(); };
        window.IsVisibleChanged+=delegate { if(!window.IsVisible && timeout.IsEnabled) StopRecording(); };
    }
    void StatusText(string text) { Get<TextBlock>("RecordStatus").Text=text; }
    void ShowBuilder() {
        int kind=Choice("When").SelectedIndex;
        Show("StartupOptions",kind==3 || kind==4);
        Get<TextBlock>("PriorityHint").Text=kind==4?
            "Start Synk at sign-in with no added delay using Task Scheduler. Run priority workflows first.":
            "Run before other workflows when the app starts. This does not enable Windows startup.";
        Show("UsbOptions",kind==5);
        Show("KeyOptions",kind==6);
        Show("CaptureBox",kind==5||kind==6);
        Show("LimitRow",kind!=1);
        Show("Range",Get<CheckBox>("Limit").IsChecked==true);
        Show("DeviceRow",Choice("UsbMatch").SelectedIndex>0);
    }
    string DeviceSelection() {
        var item=Choice("Devices").SelectedItem as ComboBoxItem;
        return item==null ? null : (string)item.Tag;
    }
    void RefreshDevices(string selected) {
        var combo=Choice("Devices");
        combo.Items.Clear();
        string[] paths;
        try { paths=EventEngine.Devices(); }
        catch(Exception ex) { StatusText(ex.Message); paths=new string[0]; }
        foreach(var id in paths) {
            var item=new ComboBoxItem {Content=EventSpec.DeviceLabel(id),Tag=id,ToolTip=id};
            combo.Items.Add(item);
            if(String.Equals(id,selected,StringComparison.OrdinalIgnoreCase)) combo.SelectedItem=item;
        }
        if(combo.SelectedItem==null && !String.IsNullOrEmpty(selected)) {
            var item=new ComboBoxItem {Content="Offline · "+EventSpec.DeviceLabel(selected),Tag=selected,ToolTip=selected};
            combo.Items.Add(item);
            combo.SelectedItem=item;
        }
    }
    void PopulateBuilder() {
        draftSpec=currentSpec.Copy();
        StatusText("");
        Choice("UsbEdge").SelectedIndex=draftSpec.Edge;
        Choice("UsbMatch").SelectedIndex=draftSpec.Match;
        Choice("Devices").Items.Clear();
        if(draftSpec.Match>0) RefreshDevices(draftSpec.Device);
        Choice("Days").SelectedIndex=draftSpec.Days;
        Get<CheckBox>("Limit").IsChecked=draftSpec.Limited;
        Get<CheckBox>("StartupPriority").IsChecked=draftSpec.Priority;
        Box("From").Text=draftSpec.From;
        Box("Until").Text=draftSpec.Until;
        Get<TextBlock>("Chord").Text=draftSpec.Shortcut;
    }
    EventSpec ReadBuilder() {
        int kind=Choice("When").SelectedIndex;
        var spec=new EventSpec { Days=Choice("Days").SelectedIndex,
            Priority=(kind==3 || kind==4) && Get<CheckBox>("StartupPriority").IsChecked==true,
            Limited=kind!=1 && Get<CheckBox>("Limit").IsChecked==true,
            From=Box("From").Text.Trim(), Until=Box("Until").Text.Trim() };
        if(kind==5) {
            spec.Match=Choice("UsbMatch").SelectedIndex;
            spec.Edge=Choice("UsbEdge").SelectedIndex;
            if(spec.Match>0) spec.Device=DeviceSelection();
        }
        if(kind==6) { spec.Modifiers=draftSpec.Modifiers;spec.VirtualKey=draftSpec.VirtualKey; }
        return spec;
    }
    void BeginRecording() {
        engine.WatchUsb();
        engine.Recording=ReceiveCapture;
        timeout.Start();
        Get<Button>("Apply").IsEnabled=false;
        Get<Button>("Record").Content="Stop recording";
        Get<Button>("Record").Focus();
        StatusText("Listening for 30 seconds. Connect or remove a USB device, or press a shortcut here. Esc stops.");
    }
    void StopRecording() {
        if(!timeout.IsEnabled) return;
        timeout.Stop();
        engine.EndRecording();
        Get<Button>("Record").Content="Record event";
        Get<Button>("Apply").IsEnabled=true;
        StatusText("");
    }
    void ReceiveCapture(Signal signal) {
        if(!timeout.IsEnabled) return;
        StopRecording();
        if(signal.Kind==5) {
            Choice("When").SelectedIndex=5;
            Choice("UsbEdge").SelectedIndex=signal.Edge;
            draftSpec.Device=signal.Device;
            Choice("UsbMatch").SelectedIndex=1;
            RefreshDevices(signal.Device);
            StatusText((signal.Edge==0 ? "Connected · ":"Disconnected · ")+EventSpec.DeviceLabel(signal.Device));
        } else {
            Choice("When").SelectedIndex=6;
            draftSpec.Modifiers=signal.Chord>>8;
            draftSpec.VirtualKey=signal.Chord&255;
            Get<TextBlock>("Chord").Text=draftSpec.Shortcut;
            StatusText("Captured. Choose Done to use this shortcut.");
        }
    }
    bool RecordKey(KeyEventArgs args) {
        if(!timeout.IsEnabled) return false;
        args.Handled=true;
        Key k=args.Key==Key.System ? args.SystemKey:args.Key;
        if(k==Key.Escape) { StopRecording();return true; }
        if(args.IsRepeat || k==Key.LeftCtrl || k==Key.RightCtrl || k==Key.LeftAlt || k==Key.RightAlt ||
            k==Key.LeftShift || k==Key.RightShift || k==Key.LWin || k==Key.RWin) return true;
        int vk=KeyInterop.VirtualKeyFromKey(k), mods=(int)Keyboard.Modifiers;
        if(EventSpec.ValidKey(mods,vk)) ReceiveCapture(new Signal { Kind=6, Chord=mods*256+vk });
        else StatusText("Hold Ctrl, Alt or Win and press a letter, number or function key.");
        return true;
    }
}

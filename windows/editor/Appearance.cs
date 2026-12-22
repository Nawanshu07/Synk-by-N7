using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Web.Script.Serialization;

partial class App {
    const int DefaultSidebar=246;
    static readonly string[] families={"Inter","Segoe UI","Calibri","Trebuchet MS","Verdana","Georgia"};
    static readonly string[] sizes={"Small","Default","Large"};
    public class Appearance {
        public int Width=DefaultSidebar;
        public int Size=1;
        public string Family="Inter";
        public string Theme="System";
    }
    Appearance appearance=new Appearance();
    FontFamily inter;
    string appearanceFile;
    ColumnDefinition sidebarColumn;
    Popup fontPopup;

    void InitAppearance() {
        inter=window.FontFamily;
        sidebarColumn=Get<ColumnDefinition>("SidebarColumn");
        fontPopup=Get<Popup>("FontPopup");
#if EDITOR_TESTS
        appearanceFile=Path.Combine(store.DirectoryPath,"appearance.json");
#else
        appearanceFile=Path.Combine(profile,"appearance.json");
#endif
        LoadAppearance();
        var theme=Get<ComboBox>("ThemeChoice");
        theme.SelectedIndex=Array.IndexOf(themeNames,appearance.Theme);
        if(theme.SelectedIndex<0) theme.SelectedIndex=0;
        Click("ApplyTheme",()=>{
            string selected=themeNames[theme.SelectedIndex<0?0:theme.SelectedIndex];
            if(selected==appearance.Theme) return;
            if(!Prompt(window,"Apply appearance?","Synk will restart. Save your workflow edits before changing the theme.",PromptKind.Allow)) return;
            appearance.Theme=selected; SaveAppearance(); restartForTheme=true; quitting=true; window.Close();
        });
        var grip=Get<GridSplitter>("SidebarGrip");
        grip.DragCompleted+=(s,e)=>{if(!e.Canceled) RememberWidth();};
        grip.PreviewMouseDoubleClick+=(s,e)=>{e.Handled=true;ResetWidth();};
        grip.KeyDown+=(s,e)=>{
            if(e.Key==Key.Home){ResetWidth();e.Handled=true;}
        };
        grip.KeyUp+=(s,e)=>{if(e.Key==Key.Left || e.Key==Key.Right) RememberWidth();};
        window.SizeChanged+=delegate {FitSidebar();};
        Get<Border>("Sidebar").SizeChanged+=delegate {CompactToolbar();if(phoneOpen)ApplyWebType();};
        Click("Typography",()=>{
            fontPopup.IsOpen=true;
            Get<StackPanel>("FontChoices").Children[Array.IndexOf(families,appearance.Family)].Focus();
        });
        fontPopup.Child.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){fontPopup.IsOpen=false;Get<Button>("Typography").Focus();e.Handled=true;}
        };
        Click("ResetType",()=>{appearance.Family="Inter";appearance.Size=1;UpdateType(true);});
        foreach(string family in families) {
            var row=new DockPanel();
            var tick=Label("\uE73E",12,"#01554A");
            tick.FontFamily=new FontFamily("Segoe MDL2 Assets");
            DockPanel.SetDock(tick,Dock.Right);
            row.Children.Add(tick);
            var sample=Label(family,16,"#23231F");
            sample.FontFamily=Face(family);
            row.Children.Add(sample);
            var option=new Button {Style=(Style)window.FindResource("Nav"),Content=row,Tag=family,Height=37};
            System.Windows.Automation.AutomationProperties.SetName(option,family);
            option.Click+=delegate {appearance.Family=family;UpdateType(true);};
            Get<StackPanel>("FontChoices").Children.Add(option);
        }
        foreach(string size in sizes) {
            var button=new Button {Content=size,Tag=size,Margin=new Thickness(2),Padding=new Thickness(4,8,4,8),FontSize=13};
            button.Click+=delegate {appearance.Size=Array.IndexOf(sizes,size);UpdateType(true);};
            Get<UniformGrid>("SizeChoices").Children.Add(button);
        }
        sidebarColumn.Width=new GridLength(appearance.Width);
        UpdateType(false);
        FitSidebar();
    }
    FontFamily Face(string name) {return name=="Inter"?inter:new FontFamily(name);}
    void LoadAppearance() {
        try {
            if(!File.Exists(appearanceFile)) return;
            var saved=new JavaScriptSerializer().Deserialize<Appearance>(File.ReadAllText(appearanceFile));
            if(saved==null) return;
            if(Array.IndexOf(themeNames,saved.Theme)<0) saved.Theme="System";
            saved.Width=Math.Max(202,Math.Min(440,saved.Width));
            saved.Size=Math.Max(0,Math.Min(2,saved.Size));
            if(Array.IndexOf(families,saved.Family)<0) saved.Family="Inter";
            appearance=saved;
        } catch(Exception) { appearance=new Appearance(); }
    }
    void SaveAppearance() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(appearanceFile));
            File.WriteAllText(appearanceFile+".new",new JavaScriptSerializer().Serialize(appearance));
            if(File.Exists(appearanceFile)) File.Replace(appearanceFile+".new",appearanceFile,null);
            else File.Move(appearanceFile+".new",appearanceFile);
        } catch(IOException){Log("Could not save appearance settings.");}
          catch(UnauthorizedAccessException){Log("Could not save appearance settings.");}
    }
    void RememberWidth() {
        appearance.Width=(int)Math.Round(sidebarColumn.Width.Value);
        SaveAppearance();
        ApplyWebType();
    }
    void ResetWidth() {
        sidebarColumn.Width=new GridLength(DefaultSidebar);
        RememberWidth();
    }
    void FitSidebar() {
        var width=window.ActualWidth>0?window.ActualWidth:window.Width;
        sidebarColumn.MaxWidth=Math.Max(202,Math.Min(440,width-510));
        CompactToolbar();
    }
    void CompactToolbar() {
        var wide=window.ActualWidth-sidebarColumn.ActualWidth>=740;
        Show("SharedHelp",window.ActualWidth-sidebarColumn.ActualWidth>=590);
        Show("RunCaption",wide);
        Show("ActivityCaption",wide);
        Get<Button>("Combine").Content=wide?"Combine workflows":"Combine";
        int shortcutWidth=appearance.Size==2?258:232;
        if(appearance.Family=="Verdana" || appearance.Family=="Georgia") shortcutWidth+=20;
        Show("NewShortcut",sidebarColumn.ActualWidth>=shortcutWidth);
    }
    void UpdateType(bool save) {
        double delta=appearance.Size-1;
        window.FontFamily=Face(appearance.Family);
        window.FontSize=14+delta;
        window.Resources["BodySize"]=14+delta;
        window.Resources["TitleSize"]=28+2*delta;
        window.Resources["DetailSize"]=12.5+delta;
        window.Resources["NodeSize"]=14.5+delta;
        foreach(Button b in Get<StackPanel>("FontChoices").Children) {
            bool selected=(string)b.Tag==appearance.Family;
            b.Background=selected?Paint("#EAD5FF"):Brushes.Transparent;
            ((DockPanel)b.Content).Children[0].Visibility=selected?Visibility.Visible:Visibility.Hidden;
        }
        foreach(Button b in Get<UniformGrid>("SizeChoices").Children) {
            bool selected=(string)b.Tag==sizes[appearance.Size];
            b.Background=Paint(selected?"#F48E71":"#EEECE0");
            b.Foreground=Paint(selected?"#24150F":"#23231F");
            b.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
        }
        CompactToolbar();
        if(save){SaveAppearance();ApplyWebType();}
    }
    async void ApplyWebType() {
        if(view==null || view.CoreWebView2==null) return;
        try {
            // Values are restricted to the installed font choices and bounded dimensions above.
            await view.CoreWebView2.ExecuteScriptAsync(
                "window.synkNativeTheme="+new JavaScriptSerializer().Serialize(darkTheme ? "dark" : "light")+";window.dispatchEvent(new Event(\'synk-native-theme\'));"+
                "document.documentElement.style.fontFamily='\""+appearance.Family+"\", sans-serif';"+
                "document.documentElement.style.fontSize='"+(13+appearance.Size)+"px';"+
                "document.documentElement.style.setProperty('--synk-sidebar','"+(int)sidebarColumn.ActualWidth+"px');");
        } catch(InvalidOperationException) { } // The editor may have closed during navigation.
    }
}

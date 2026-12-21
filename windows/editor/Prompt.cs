using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

partial class App {
    enum PromptKind { Warning, Information, Delete, Replace, Allow }

    static BitmapImage LoadLogo() {
        var logo=new BitmapImage();
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Logo")) {
            logo.BeginInit();
            logo.CacheOption=BitmapCacheOption.OnLoad;
            logo.StreamSource=stream;
            logo.EndInit();
        }
        logo.Freeze();
        return logo;
    }

    void ShowError(Exception error,string action) {
        string title;
        switch(action) {
            case "Save": title="Couldn’t save workflow"; break;
            case "ConfirmName": title="Couldn’t rename workflow"; break;
            case "SaveTemplate": title="Couldn’t save template"; break;
            case "Test": case "TestStart": title="Couldn’t test workflow"; break;
            case "Apply": title="Check your settings"; break;
            default: title="Couldn’t complete this action"; break;
        }
        bool indexError=error is ArgumentOutOfRangeException || error is IndexOutOfRangeException;
        if(indexError) title="Couldn’t complete this action";
        Prompt(window,title,indexError?"Synk couldn’t find an item it needed. Please try again.":error.Message,
            PromptKind.Warning,indexError?error.Message:null);
    }

    static bool Prompt(Window owner,string title,string message,PromptKind kind,string details=null) {
        Window dialog;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Prompt.xaml"))
            dialog=(Window)XamlReader.Load(stream);
        bool confirm=kind==PromptKind.Delete || kind==PromptKind.Replace || kind==PromptKind.Allow;
        bool owned=owner!=null && owner.IsVisible;
        if(owned) {
            dialog.Owner=owner;
            dialog.WindowStartupLocation=WindowStartupLocation.CenterOwner;
        } else dialog.ShowInTaskbar=true;
        dialog.Title=title+" · Synk";
        dialog.FontFamily=owner!=null?owner.FontFamily:new FontFamily(new Uri("pack://application:,,,/"),"./assets/fonts/#Inter Text");
        dialog.Icon=((Image)dialog.FindName("Logo")).Source=owned?owner.Icon:LoadLogo();
        ((TextBlock)dialog.FindName("Heading")).Text=title;
        ((TextBlock)dialog.FindName("Message")).Text=message;
        if(!String.IsNullOrEmpty(details)) {
            ((Expander)dialog.FindName("Details")).Visibility=Visibility.Visible;
            ((TextBox)dialog.FindName("Diagnostic")).Text=details;
        }
        var accept=(Button)dialog.FindName("Accept");
        var cancel=(Button)dialog.FindName("CancelPrompt");
        var badge=(Border)dialog.FindName("Badge");
        var symbol=(System.Windows.Shapes.Path)dialog.FindName("Symbol");
        if(kind==PromptKind.Delete) {
            accept.Background=Paint("#CD4046");
            accept.Foreground=Brushes.White;
            badge.Background=Paint("#ED5659");
            symbol.Stroke=Brushes.White;
            symbol.StrokeThickness=1.45;
            symbol.Data=Geometry.Parse("M1,3.5 H13 M5,3 V1.3 H9 V3 M3,4 L3.7,12.6 H10.3 L11,4 M5.7,6 V10 M8.3,6 V10");
        } else if(kind==PromptKind.Information) badge.Visibility=Visibility.Collapsed;
        accept.Content=kind==PromptKind.Allow?"Allow and save":confirm?(kind==PromptKind.Delete?"Delete":"Replace"):"OK";
        if(!confirm) {
            cancel.Visibility=Visibility.Collapsed;
            cancel.IsDefault=cancel.IsCancel=false;
            accept.IsDefault=true;
            accept.Margin=new Thickness(0);
        }
        accept.Click+=delegate {dialog.DialogResult=true;};
        cancel.Click+=delegate {dialog.DialogResult=false;};
        dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;dialog.DialogResult=false;}};
        var surface=(Grid)dialog.FindName("Surface");
        dialog.Loaded+=delegate {
            (confirm?cancel:accept).Focus();
            if(!SystemParameters.ClientAreaAnimation) return;
            Fade(surface);
            var shift=new TranslateTransform();
            surface.RenderTransform=shift;
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(6,0,TimeSpan.FromMilliseconds(165)) {
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        };
        var shade=owned?owner.FindName("PromptShade") as Border:null;
        if(shade!=null) shade.Visibility=Visibility.Visible;
        try {return dialog.ShowDialog()==true;}
        finally {if(shade!=null) shade.Visibility=Visibility.Collapsed;}
    }
}

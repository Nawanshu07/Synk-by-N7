using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Markup;
using Microsoft.Win32;
using System.Web.Script.Serialization;

partial class App {
    static readonly string[] themeNames={"System","Light","Dark"};
    static bool darkTheme, restartForTheme;
    static readonly Dictionary<string,string> lightColors=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"#597265","#8A799F"},
        {"#B14725","#775294"},
        {"#566755","#84708D"},
        {"#A94124","#7143B6"},
        {"#8E4025","#794426"},
        {"#FFFEEF","#FFFCF8"},
        {"#F5F5E9","#F6F2EF"},
        {"#D7D7C8","#E1D9D5"},
        {"#23231F","#292624"},
        {"#585953","#68605E"},
        {"#51544E","#615C65"},
        {"#B0B3A9","#BDB4BD"},
        {"#AEB6A7","#BDB4BD"},
        {"#EAD5FF","#EEE4FF"},
        {"#FFDCCF","#FFE6D5"},
        {"#FFD8C9","#FFE6D5"},
        {"#EDDEFF","#F0E6FF"},
        {"#C8EADD","#DFD6FA"},
        {"#EEECE0","#F2EDE9"},
        {"#DDEFE5","#EEE5FC"},
        {"#DFEDE6","#EFE7FB"},
        {"#FFF9EF","#FFF7F0"},
        {"#FFFAEF","#FFF7F0"},
        {"#435F52","#C9C1CF"},
        {"#753D31","#D9A785"},
        {"#6F537E","#B897DC"},
        {"#F48E71","#D4B9FF"},
        {"#24150F","#24172F"},
        {"#1D312E","#DAD0DC"},
        {"#BADCD0","#CFC5D8"},
        {"#0F191A","#2C2733"},
        {"#064E48","#7143B6"},
        {"#01554A","#7143B6"},
        {"#212521","#292624"},
        {"#FFA98D","#E1CCFF"},
        {"#312E2B","#D1C7D4"},
        {"#6A3B8F","#7143B6"},
        {"#9A411B","#8B4825"},
        {"#C24C30","#7143B6"},
    };
    static readonly Dictionary<string,string> darkColors=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"#597265","#A793BD"},
        {"#B14725","#D0AEFF"},
        {"#566755","#B6A2CA"},
        {"#A94124","#C9ADFF"},
        {"#8E4025","#FFC9A4"},
        {"#FFFEEF","#171619"},
        {"#FFFFFF","#242227"},
        {"#F5F5E9","#131216"},
        {"#D7D7C8","#403A46"},
        {"#23231F","#FFFCF8"},
        {"#585953","#C2B9C6"},
        {"#51544E","#C5BFCC"},
        {"#B0B3A9","#574F61"},
        {"#AEB6A7","#574F61"},
        {"#EAD5FF","#463559"},
        {"#FFDCCF","#402D2B"},
        {"#FFD8C9","#402D2B"},
        {"#EDDEFF","#382B48"},
        {"#C8EADD","#34314B"},
        {"#EEECE0","#302D34"},
        {"#DDEFE5","#392E46"},
        {"#DFEDE6","#3A3247"},
        {"#FFF9EF","#302D34"},
        {"#FFFAEF","#302D34"},
        {"#853812","#F6AF8D"},
        {"#993428","#EE9A8C"},
        {"#7D470B","#EAC27B"},
        {"#90411D","#EAB08A"},
        {"#0C6751","#9ADCC3"},
        {"#854021","#E7B38A"},
        {"#6E4390","#D9B8F7"},
        {"#974018","#F7A784"},
        {"#8D3E37","#F3A79C"},
        {"#993A28","#F3A79C"},
        {"#006552","#9ADCC3"},
        {"#643789","#D6B8F7"},
        {"#0D6954","#9ADCC3"},
        {"#753D31","#906754"},
        {"#435F52","#554D61"},
        {"#6F537E","#906FB7"},
        {"#F48E71","#C9ADFF"},
        {"#24150F","#22172D"},
        {"#1D312E","#403A46"},
        {"#FFDF9C","#594927"},
        {"#BADCD0","#CFC5D8"},
        {"#0F191A","#322B39"},
        {"#064E48","#C7A6FF"},
        {"#01554A","#C7A6FF"},
        {"#212521","#FFFCF8"},
        {"#29252E","#262626"},
        {"#413A4A","#494949"},
        {"#FFA98D","#E1CCFF"},
        {"#312E2B","#52485E"},
        {"#6A3B8F","#DCC1FF"},
        {"#9A411B","#FFBD91"},
        {"#C24C30","#C7A6FF"},
        {"#A13728","#FF9F91"},
        {"#845718","#FFCE88"},
        {"#994326","#FFB094"},
        {"#775510","#FFCE88"},
        {"#125F52","#ABE0C8"},
        {"#704497","#D5B3FF"},
        {"#952F50","#FFABC6"},
        {"#066255","#ABE0C8"},
    };
    void InitTheme() {
        string file;
#if EDITOR_TESTS
        file=Path.Combine(store.DirectoryPath,"appearance.json");
#else
        file=Path.Combine(profile,"appearance.json");
#endif
        string mode="System";
        try {
            if(File.Exists(file)){
                var saved=new JavaScriptSerializer().Deserialize<Appearance>(File.ReadAllText(file));
                if(saved!=null) mode=saved.Theme;
            }
        } catch(Exception) {}
        darkTheme=mode=="Dark" || (mode=="System" && Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0);
    }
    static string ThemeColor(string hex) {
        string value;
        if((darkTheme ? darkColors : lightColors).TryGetValue(hex,out value)) return value;
        return hex;
    }
    static object LoadThemedXaml(Stream stream) {
        using(var reader=new StreamReader(stream)){
            string markup=reader.ReadToEnd();
            markup=Regex.Replace(markup,"(?<key>[A-Za-z.]+)=\"(?<color>#[0-9a-fA-F]{6})\"",m=>{
                string key=m.Groups["key"].Value, original=m.Groups["color"].Value;
                if((key.EndsWith("Foreground") || key=="Value" && m.Index>0 && markup.Substring(Math.Max(0,m.Index-45),Math.Min(m.Index,45)).Contains("Foreground")) && original.Equals("#FFFEEF",StringComparison.OrdinalIgnoreCase)) return m.Value;
                return key+"=\""+ThemeColor(original)+"\"";
            });
            return XamlReader.Parse(markup);
        }
    }
}

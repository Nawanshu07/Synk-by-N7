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
    static readonly Dictionary<string,string> darkColors=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"#FFFEEF","#202724"},{"#FFFFFF","#29322E"},{"#F5F5E9","#181F1C"},{"#D7D7C8","#3C4B44"},
        {"#23231F","#F5F4E7"},{"#585953","#BFCBC3"},{"#51544E","#BFCBC3"},{"#B0B3A9","#516259"},
        {"#AEB6A7","#526559"},{"#EAD5FF","#4F3A64"},{"#FFDCCF","#51382F"},{"#FFD8C9","#53382F"},
        {"#EDDEFF","#49395B"},{"#C8EADD","#26483C"},{"#EEECE0","#333D36"},{"#DDEFE5","#30453B"},
        {"#DFEDE6","#30453B"},{"#FFF9EF","#333D36"},{"#FFFAEF","#333D36"},{"#853812","#F6AF8D"},
        {"#993428","#EE9A8C"},{"#7D470B","#EAC27B"},{"#90411D","#EAB08A"},{"#0C6751","#9ADCC3"},{"#854021","#E7B38A"},{"#6E4390","#D9B8F7"},{"#974018","#F7A784"},{"#8D3E37","#F3A79C"},{"#993A28","#F3A79C"},{"#006552","#9ADCC3"},
        {"#643789","#D6B8F7"},{"#0D6954","#9ADCC3"},{"#753D31","#B47F64"},{"#435F52","#6B9783"},
        {"#6F537E","#9B81B2"},{"#F48E71","#A34930"},{"#24150F","#FFF4E5"},{"#1D312E","#344940"},
        {"#FFDF9C","#594927"},{"#BADCD0","#BADCD0"},{"#0F191A","#34443B"}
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
        if(darkTheme && darkColors.TryGetValue(hex,out value)) return value;
        return hex;
    }
    static object LoadThemedXaml(Stream stream) {
        using(var reader=new StreamReader(stream)){
            string markup=reader.ReadToEnd();
            if(darkTheme) markup=Regex.Replace(markup,"(?<key>[A-Za-z.]+)=\"(?<color>#[0-9a-fA-F]{6})\"",m=>{
                string key=m.Groups["key"].Value, original=m.Groups["color"].Value;
                if((key.EndsWith("Foreground") || key=="Value" && m.Index>0 && markup.Substring(Math.Max(0,m.Index-45),Math.Min(m.Index,45)).Contains("Foreground")) && original.Equals("#FFFEEF",StringComparison.OrdinalIgnoreCase)) return m.Value;
                return key+"=\""+ThemeColor(original)+"\"";
            });
            return XamlReader.Parse(markup);
        }
    }
}

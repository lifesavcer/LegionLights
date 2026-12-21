// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle("LegionLights")]
[assembly: AssemblyProduct("LegionLights")]
[assembly: AssemblyDescription("Four-zone keyboard lighting for the Lenovo Legion 5 16IRX9")]
[assembly: AssemblyVersion("2.4.0.0")]
[assembly: AssemblyFileVersion("2.4.0.0")]

static class Ui {
    public static bool Arabic;
    public static string T(string en,string ar){return Arabic?ar:en;}

    // Keep language separate: switching during a preview must not save the preview itself.
    public static bool IsArabic(string saved,string system){
        if(saved=="ar")return true;
        if(saved=="en")return false;
        return String.Equals(system,"ar",StringComparison.OrdinalIgnoreCase);
    }
    public static void Load(string root){
        string saved="";
        try{saved=File.ReadAllText(Path.Combine(root,"language.txt")).Trim();}
        catch(IOException){}catch(UnauthorizedAccessException){}
        Arabic=IsArabic(saved,CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    }
    public static bool Toggle(string root){
        Arabic=!Arabic;
        try{File.WriteAllText(Path.Combine(root,"language.txt"),Arabic?"ar":"en");return true;}
        catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace InkAssistant {
public static class ThemeRecovery {
    const string ColorsKey=@"Control Panel\Colors";
    const string Personalize=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static string StandardAero {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Resources\Themes\Aero\Aero.msstyles");}}
    public static string StandardAeroTheme {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Resources\Themes\aero.theme");}}
    public static string AeroLite {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Resources\Themes\Aero\AeroLite.msstyles");}}
    public static string HighContrastWhiteTheme {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Resources\Ease of Access Themes\hcwhite.theme");}}
    delegate bool WindowCallback(IntPtr window,IntPtr parameter);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr parameter);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,WindowCallback callback,IntPtr parameter);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr window,uint message,IntPtr wparam,IntPtr lparam);
    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr window,IntPtr rectangle,IntPtr region,uint flags);
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern IntPtr OpenThemeData(IntPtr window,string classList);
    [DllImport("uxtheme.dll")] static extern int CloseThemeData(IntPtr theme);
    [DllImport("uxtheme.dll")] static extern int GetThemeColor(IntPtr theme,int partId,int stateId,int propId,out uint color);

    public static uint ReadDesktopColor() {
        using(var key=Registry.CurrentUser.OpenSubKey(ColorsKey)) {
            string value=key==null?"":Convert.ToString(key.GetValue("Background",""));
            string[] parts=value.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            int r,g,b;
            if(parts.Length==3 && Int32.TryParse(parts[0],out r) && Int32.TryParse(parts[1],out g) && Int32.TryParse(parts[2],out b) &&
                r>=0 && r<=255 && g>=0 && g<=255 && b>=0 && b<=255)return (uint)(r|(g<<8)|(b<<16));
        }
        return unchecked((uint)Native.Colors()[1]);
    }
    public static void WriteDesktopColor(uint color) {
        using(var key=Registry.CurrentUser.CreateSubKey(ColorsKey))
            key.SetValue("Background",(color&255)+" "+((color>>8)&255)+" "+((color>>16)&255),RegistryValueKind.String);
        int[] colors=Native.Colors();colors[1]=unchecked((int)color);Native.Colors(colors);
    }
    public static void WaitForThemeToSettle() {
        var clock=Stopwatch.StartNew();string previous=null;int stable=0;
        do {
            uint flags;string scheme;Native.GetHighContrast(out flags,out scheme);
            string stamp=(flags&0x1D)+"|"+scheme+"|"+String.Join(",",Native.Colors().Where((c,i)=>i!=25));
            foreach(string name in new[]{"AppsUseLightTheme","SystemUsesLightTheme","EnableTransparency"}) {
                var value=WindowsPlatform.ReadReg(Personalize,name);stamp+="|"+value.Exists+":"+value.Value;
            }
            stable=stamp==previous?stable+1:0;previous=stamp;
            if(stable>=2)return;
            Thread.Sleep(15);
        }while(clock.ElapsedMilliseconds<3500);
        throw new InvalidOperationException("Windows 主题仍在切换，请稍后重试；恢复备份已保留。");
    }
    public static bool IsManagedCache(RegValue value) {
        return value!=null && ((value.Key==@"Software\Microsoft\Windows\CurrentVersion\Themes\HighContrast" && value.Name=="Pre-High Contrast Scheme") ||
            (value.Key==@"Control Panel\Accessibility\HighContrast" && value.Name=="High Contrast Scheme"));
    }
    public static bool SameReg(RegValue expected,RegValue actual) {
        return expected!=null && actual!=null && expected.Exists==actual.Exists &&
            (!expected.Exists || (expected.Kind==actual.Kind && expected.Value==actual.Value));
    }
    public static string CurrentVisualStyle() {
        using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\ThemeManager"))
            return key==null?"":Environment.ExpandEnvironmentVariables(Convert.ToString(key.GetValue("DllName","")));
    }
    public static string CurrentThemeFile() {
        using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes"))
            return key==null?"":Environment.ExpandEnvironmentVariables(Convert.ToString(key.GetValue("CurrentTheme","")));
    }
    public static bool SameStyle(string a,string b) {
        return String.Equals(Environment.ExpandEnvironmentVariables(a??""),Environment.ExpandEnvironmentVariables(b??""),StringComparison.OrdinalIgnoreCase);
    }
    public static bool IsStandardAeroTheme(string file) {
        if(String.IsNullOrEmpty(file) || !file.EndsWith(".theme",StringComparison.OrdinalIgnoreCase) || !File.Exists(file))return false;
        string text=File.ReadAllText(file);
        var section=Regex.Match(text,@"(?ims)^\s*\[VisualStyles\]\s*\r?\n(?<body>.*?)(?=^\s*\[|\z)");
        var path=Regex.Match(section.Groups["body"].Value,@"(?im)^\s*Path\s*=\s*(?<path>[^\r\n]+)");
        string expanded=Environment.ExpandEnvironmentVariables(path.Groups["path"].Value.Trim()).Replace("%ResourceDir%",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Resources"));
        return path.Success && SameStyle(expanded,StandardAero);
    }
    public static bool IsHighContrastWhiteTheme(string file) {
        if(String.IsNullOrEmpty(file) || !file.EndsWith(".theme",StringComparison.OrdinalIgnoreCase) || !File.Exists(file))return false;
        string text=File.ReadAllText(file);
        var section=Regex.Match(text,@"(?ims)^\s*\[VisualStyles\]\s*\r?\n(?<body>.*?)(?=^\s*\[|\z)");
        var path=Regex.Match(section.Groups["body"].Value,@"(?im)^\s*Path\s*=\s*(?<path>[^\r\n]+)");
        var hc=Regex.Match(section.Groups["body"].Value,@"(?im)^\s*HighContrast\s*=\s*(?<hc>[^\r\n]+)");
        string expanded=Environment.ExpandEnvironmentVariables(path.Groups["path"].Value.Trim()).Replace("%ResourceDir%",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Resources"));
        return path.Success && hc.Success && hc.Groups["hc"].Value.Trim()=="4" && SameStyle(expanded,AeroLite);
    }
    public static bool TryReadClockTextColor(out int color) {
        color=0;
        IntPtr theme=OpenThemeData(IntPtr.Zero,"TrayNotify::Clock");
        if(theme==IntPtr.Zero)return false;
        try {
            uint value;
            // CLP_TIME=1, CLS_NORMAL=1, TMT_TEXTCOLOR=3803
            if(GetThemeColor(theme,1,1,3803,out value)!=0)return false;
            color=unchecked((int)(value&0xFFFFFF));
            return true;
        }finally{CloseThemeData(theme);}
    }
    public static bool IsTrayClockReadableOnWhite() {
        int color;
        return !TryReadClockTextColor(out color) || Contrast(0xFFFFFF,color)>=3.0;
    }
    public static void EnsureHighContrastWhiteVisualStyle() {
        uint flags;string scheme;Native.GetHighContrast(out flags,out scheme);
        if((flags&1)!=0 && SameStyle(CurrentVisualStyle(),AeroLite) && IsTrayClockReadableOnWhite())return;
        string file=HighContrastWhiteTheme;
        if(!IsHighContrastWhiteTheme(file))
            throw new InvalidOperationException("找不到经过核对的系统高对比白色主题（AeroLite），恢复备份已保留。");
        SilentTheme.ApplyHighContrast(file);
        var timer=Stopwatch.StartNew();
        while((!SameStyle(CurrentVisualStyle(),AeroLite) || (ReadHcFlags()&1)==0) && timer.ElapsedMilliseconds<10000)Thread.Sleep(10);
        if(!SameStyle(CurrentVisualStyle(),AeroLite))
            throw new InvalidOperationException("Windows 尚未加载高对比白色视觉样式（AeroLite），恢复备份已保留。");
        WaitForThemeToSettle();
        if(!IsTrayClockReadableOnWhite())
            throw new InvalidOperationException("高对比白色任务栏时钟文字对比度不足，恢复备份已保留。");
    }
    static uint ReadHcFlags(){uint f;string s;Native.GetHighContrast(out f,out s);return f;}
    static readonly HashSet<string> FailedAeroThemes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public static void RestoreVisualStyle(string expected,string themeFile) {
        // Legacy backups have no style field. New backups retain a verified,
        // immutable normal-theme file rather than Windows' mutable Custom.theme.
        if(String.IsNullOrEmpty(expected) || SameStyle(CurrentVisualStyle(),expected))return;
        if(!SameStyle(expected,StandardAero))return;
        ApplyStandardAero(themeFile);
    }
    public static void EnsureCompatibleNormalTheme(string themeFile) {
        uint flags;string scheme;Native.GetHighContrast(out flags,out scheme);
        if((flags&1)!=0)return;
        string active=CurrentVisualStyle();
        var apps=WindowsPlatform.ReadReg(Personalize,"AppsUseLightTheme");
        if(active.EndsWith("AeroLite.msstyles",StringComparison.OrdinalIgnoreCase) && apps.Exists && apps.Value=="0")ApplyStandardAero(themeFile);
    }
    internal static void ApplyStandardAero(string themeFile) {
        string effectiveTheme=IsStandardAeroTheme(themeFile) ? themeFile : StandardAeroTheme;
        if(!IsStandardAeroTheme(effectiveTheme))throw new InvalidOperationException("普通屏仍使用 AeroLite，且系统标准 Aero 主题文件不可用。");
        var desired=WindowsDark.Names.Select(name=>WindowsPlatform.ReadReg(Personalize,name)).ToArray();
        var background=new Snapshot{Wallpaper=Native.Wallpaper(),HasDesktopBackground=true,DesktopBackground=Native.DesktopBackground()};
        BackgroundPreservation.Protect(background,effectiveTheme);
        var backgroundType=WindowsPlatform.ReadReg(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers","BackgroundType");
        // Never ShellExecute a .theme file here: its file association opens
        // Windows Personalization, even when the process requests Hidden.
        try {
            string fullTarget=Path.GetFullPath(effectiveTheme);
            string fallback=Path.GetFullPath(StandardAeroTheme);
            if(FailedAeroThemes.Contains(fullTarget) && !String.Equals(fullTarget,fallback,StringComparison.OrdinalIgnoreCase) && IsStandardAeroTheme(fallback)) {
                SilentTheme.Apply(fallback);
            }else {
                try { SilentTheme.Apply(fullTarget); }
                catch {
                    if(String.Equals(fullTarget,fallback,StringComparison.OrdinalIgnoreCase) || !IsStandardAeroTheme(fallback))throw;
                    FailedAeroThemes.Add(fullTarget);
                    SilentTheme.Apply(fallback);
                }
            }
            var timer=Stopwatch.StartNew();
            while((!SameStyle(CurrentVisualStyle(),StandardAero) || (ReadHcFlags()&1)!=0) && timer.ElapsedMilliseconds<10000)Thread.Sleep(10);
            if(!SameStyle(CurrentVisualStyle(),StandardAero))throw new InvalidOperationException("Windows 尚未加载标准 Aero 视觉样式，恢复备份已保留。");
            WaitForThemeToSettle();
        }finally {
            BackgroundPreservation.RestoreWallpaper(background);
            if(Native.DesktopBackground()!=background.DesktopBackground)Native.DesktopBackground(background.DesktopBackground);
            if(ReadDesktopColor()!=background.DesktopBackground)WriteDesktopColor(background.DesktopBackground);
            WindowsPlatform.WriteReg(backgroundType);
            foreach(var value in desired)WindowsPlatform.WriteReg(value);
            Native.Broadcast();
        }
    }
    static double Channel(int value) {double c=value/255.0;return c<=0.04045?c/12.92:Math.Pow((c+0.055)/1.055,2.4);}
    static double Luminance(int color) {return 0.2126*Channel(color&255)+0.7152*Channel((color>>8)&255)+0.0722*Channel((color>>16)&255);}
    public static double Contrast(int a,int b) {double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05);}
    public static int[] RestoredColors(Snapshot snapshot) {
        var colors=(int[])snapshot.Colors.Clone();
        if((snapshot.HcFlags&1)!=0)return colors;
        // A backup taken while a previous theme was half-restored may already
        // contain unreadable text. Repair only low-contrast foregrounds.
        int[,] pairs={{5,8},{4,7},{15,18},{24,23},{13,14}};
        for(int i=0;i<pairs.GetLength(0);i++) {
            int background=pairs[i,0],text=pairs[i,1];
            if(Contrast(colors[background],colors[text])<3.0)
                colors[text]=Contrast(colors[background],0)>=Contrast(colors[background],0xFFFFFF)?0:0xFFFFFF;
        }
        return colors;
    }
    public static string Mismatch(Snapshot expected,Snapshot actual) {
        if(((expected.HcFlags^actual.HcFlags)&0x1D)!=0)return "高对比开关或快捷键设置";
        if((expected.HcFlags&1)!=0 && expected.Scheme!=actual.Scheme)return "高对比配色";
        if((expected.HcFlags&1)==0 && !String.IsNullOrEmpty(expected.VisualStyle) && !SameStyle(expected.VisualStyle,actual.VisualStyle))return "普通屏视觉样式";
        if(expected.Animation!=actual.Animation)return "窗口动画";
        if(!CursorAppearance.Same(expected.CursorRegistry,actual.CursorRegistry))return "鼠标指针";
        if(!InkFontRendering.Same(expected.InkFont,actual.InkFont))return "字体平滑";
        if(!BackgroundPreservation.WallpaperMatches(expected,actual.Wallpaper))return "壁纸内容";
        if(expected.HasDesktopBackground && expected.DesktopBackground!=actual.DesktopBackground)return "桌面底色";
        if(expected.DesktopLabels!=null && expected.DesktopLabels.Available && !DesktopLabelColors.Same(actual.DesktopLabels,expected.DesktopLabels))return "桌面文字";
        foreach(var effect in expected.Effects) {
            var now=actual.Effects.FirstOrDefault(e=>e.Get==effect.Get);
            if(now==null || now.Value!=effect.Value)return "动画选项 "+effect.Name;
        }
        foreach(var value in expected.Registry) {
            // The inactive contrast scheme and the Windows-managed return-theme
            // cache do not determine the visible normal-mode theme.
            if((expected.HcFlags&1)==0 && IsManagedCache(value))continue;
            var now=actual.Registry.FirstOrDefault(v=>v.Key==value.Key && v.Name==value.Name);
            if(!SameReg(value,now))return "个性化选项 "+value.Name;
        }
        int[] colors=RestoredColors(expected);
        for(int i=0;i<colors.Length;i++)if(i!=25 && colors[i]!=actual.Colors[i])return "系统配色 "+i;
        return null;
    }
    public static void RefreshExplorer() {
        Native.Broadcast();
        var processes=Process.GetProcessesByName("explorer");
        var ids=new HashSet<uint>(processes.Select(p=>(uint)p.Id));
        foreach(var process in processes)process.Dispose();
        EnumWindows((window,parameter)=>{
            uint id;GetWindowThreadProcessId(window,out id);if(!ids.Contains(id))return true;
            // Only refresh File Explorer folder frames, not Explorer's desktop
            // ListView: WM_THEMECHANGED resets its separately restored text
            // background to CLR_NONE after restoration has already verified it.
            var name=new System.Text.StringBuilder(256);GetClassName(window,name,name.Capacity);
            if(name.ToString()!="CabinetWClass" && name.ToString()!="ExploreWClass")return true;
            PostMessage(window,0x031A,IntPtr.Zero,IntPtr.Zero);
            EnumChildWindows(window,(child,p)=>{PostMessage(child,0x031A,IntPtr.Zero,IntPtr.Zero);return true;},IntPtr.Zero);
            RedrawWindow(window,IntPtr.Zero,IntPtr.Zero,0x0485);
            return true;
        },IntPtr.Zero);
    }
}
}

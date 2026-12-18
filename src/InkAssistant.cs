// Windows 10 / .NET Framework 4.x. No network, driver, or administrator access.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("EInkDock")]
[assembly: System.Reflection.AssemblyDescription("Windows 11/10 E-Ink Monitor Auto-Docking & LCD Eye-Care Control Center")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]

namespace InkAssistant {
public class RegValue {
    public string Key, Name, Kind, Value;
    public bool Exists;
}
public class Effect {
    public uint Get, Set;
    public int Value;
    public string Name;
}
public class Snapshot {
    public int Version = 1;
    public string User, Created, Scheme, Wallpaper;
    public string VisualStyle, NormalThemeFile;
    public string WallpaperBackup;
    public uint HcFlags;
    public int Animation;
    public int[] Colors;
    public bool HasDesktopBackground;
    public uint DesktopBackground;
    public DesktopLabelState DesktopLabels;
    public List<Effect> Effects = new List<Effect>();
    public List<RegValue> Registry = new List<RegValue>();
    public List<RegValue> CursorRegistry;
    public ScaleSnapshot InkScaling;
    public GammaSnapshot InkGamma;
    public FontSnapshot InkFont;
}
public class Preferences {
    public int Version = 1;
    public bool Auto = false;
    public bool WarmNormal = true;
    public bool DarkNormal = true;
    public bool CrispInkFont = true;
    public int WarmStrength = 56;
    public int InkScale = 150;
    public string Profile = "Light";
    public string TextContrast = "Off";
    public string ContrastTextLevel = "";
    public string LightTextLevel = "";
    public string MonitorToken = MonitorMatch.AutoToken;
    public string NormalThemeFile = "";
    public string EyeCarePreset = "Off";
    public int EyeCareDim = 0;
    public bool EyeCareHwBrightness = true;
    public int EyeCareBrightness = 65;
    public bool EyeCareSchedule = false;
    public string EyeCareScheduleMode = "Standard";
    public bool FastSwitch = true;
    public string Language = I18n.Auto;
    public string ActiveTextContrast(string profile) {
        if(profile=="Light")return InkAssistant.TextContrast.Allowed(LightTextLevel)?LightTextLevel:"Strong";
        if(InkAssistant.TextContrast.Allowed(ContrastTextLevel))return ContrastTextLevel;
        return InkAssistant.TextContrast.Allowed(TextContrast)?TextContrast:"Off";
    }
    public void SetActiveTextContrast(string profile,string level) {
        if(profile=="Light")LightTextLevel=level;
        else ContrastTextLevel=level;
        TextContrast=level;
    }
}
public class MonitorInfo {
    public string Name, Id, Device;
}
public class MonitorScan {
    public bool Valid, Connected;
    public string Description, Detail;
}
public class InkState {
    public bool Valid, Matches;
    public string Detail;
}
public class DesktopLabelState {
    public bool Available;
    public uint TextColor, TextBackground;
    public bool HasShadowStyle;
    public uint ShadowStyle;
}
// Explorer's desktop ListView keeps its own colors. COLOR_WINDOWTEXT alone is
// not a reliable desktop-label setting. Only target the real Explorer desktop;
// never enumerate or recolor ordinary File Explorer folder windows.
public static class DesktopLabelColors {
    public const uint ShadowText=0x00800000;
    delegate bool EnumProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",SetLastError=true)]
    static extern IntPtr Send(IntPtr h,uint message,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr h,IntPtr rect,bool erase);
    static string ClassName(IntPtr h){var s=new StringBuilder(256);GetClassName(h,s,s.Capacity);return s.ToString();}
    static IntPtr Desktop() {
        IntPtr result=IntPtr.Zero;
        EnumWindows((h,p)=>{
            string cls=ClassName(h);if(cls!="Progman"&&cls!="WorkerW")return true;
            IntPtr view=FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null);
            if(view==IntPtr.Zero)return true;
            IntPtr list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
            if(list==IntPtr.Zero)return true;
            uint pid;GetWindowThreadProcessId(list,out pid);
            try{using(var process=System.Diagnostics.Process.GetProcessById((int)pid)){
                if(!String.Equals(process.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase))return true;
            }}catch{return true;}
            result=list;return false;
        },IntPtr.Zero);
        return result;
    }
    static uint Message(IntPtr h,uint msg,uint color) {
        IntPtr result;
        if(Send(h,msg,IntPtr.Zero,new IntPtr(unchecked((int)color)),2,750,out result)==IntPtr.Zero)
            throw new InvalidOperationException("桌面暂时未响应字色设置；请稍后重试。");
        return unchecked((uint)result.ToInt64());
    }
    public static DesktopLabelState Read() {
        IntPtr h=Desktop();
        return h==IntPtr.Zero?new DesktopLabelState():new DesktopLabelState{Available=true,TextColor=Message(h,0x1023,0),TextBackground=Message(h,0x1025,0),HasShadowStyle=true,ShadowStyle=Message(h,0x1037,0)&ShadowText};
    }
    public static bool Same(DesktopLabelState a,DesktopLabelState b) {
        return a!=null && b!=null && a.Available==b.Available && (!a.Available || (a.TextColor==b.TextColor && a.TextBackground==b.TextBackground && (!b.HasShadowStyle || (a.HasShadowStyle && a.ShadowStyle==b.ShadowStyle))));
    }
    public static bool Apply(DesktopLabelState desired) {
        if(desired==null || !desired.Available)return false;
        IntPtr h=Desktop();if(h==IntPtr.Zero)return false;
        bool changed=false;
        if(desired.HasShadowStyle && (Message(h,0x1037,0)&ShadowText)!=desired.ShadowStyle) {
            // The mask changes only shadow-text drawing, NOT grid, positions,
            // selection, auto-arrange, checkboxes, or any other ListView style.
            IntPtr previous;
            if(Send(h,0x1036,new IntPtr(ShadowText),new IntPtr(desired.ShadowStyle),2,750,out previous)==IntPtr.Zero)
                throw new InvalidOperationException("桌面阴影文字模式未响应，原设置已保留。");
            changed=true;
        }
        if(Message(h,0x1023,0)!=desired.TextColor) {
            if(Message(h,0x1024,desired.TextColor)==0)throw new InvalidOperationException("系统未接受桌面文字颜色。");
            changed=true;
        }
        if(Message(h,0x1025,0)!=desired.TextBackground) {
            if(Message(h,0x1026,desired.TextBackground)==0)throw new InvalidOperationException("系统未接受桌面文字背景。");
            changed=true;
        }
        if(changed)InvalidateRect(h,IntPtr.Zero,true);
        return Message(h,0x1023,0)==desired.TextColor && Message(h,0x1025,0)==desired.TextBackground &&
            (!desired.HasShadowStyle || (Message(h,0x1037,0)&ShadowText)==desired.ShadowStyle);
    }
    public static bool Eligible(string profile,uint flags,uint background) {
        return profile=="Contrast" && (flags&1)!=0 && background==0xFFFFFF;
    }
    public static DesktopLabelState Ink {get{return new DesktopLabelState{Available=true,TextColor=0,TextBackground=0xFFFFFF,HasShadowStyle=true,ShadowStyle=0};}}
}
public static class XmlStore {
    public static T Read<T>(string path) {
        using (var r = new StreamReader(path, Encoding.UTF8)) {
            return (T)new XmlSerializer(typeof(T)).Deserialize(r);
        }
    }
    public static void Write<T>(string path, T value) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + ".tmp";
        using (var w = new StreamWriter(temp, false, new UTF8Encoding(true))) {
            new XmlSerializer(typeof(T)).Serialize(w, value);
        }
        if (File.Exists(path)) File.Replace(temp, path, path + ".previous");
        else File.Move(temp, path);
    }
}
public static class Native {
    [StructLayout(LayoutKind.Sequential)]
    struct DesktopRect { public int Left,Top,Right,Bottom; }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [return:MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        [return:MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        DesktopRect GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
    }
    public static uint DesktopBackground() {
        object obj=null;
        try{obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));return ((IDesktopWallpaper)obj).GetBackgroundColor();}
        catch(COMException ex){if(ex.ErrorCode!=unchecked((int)0x80040154))throw;return ThemeRecovery.ReadDesktopColor();}
        finally{if(obj!=null)Marshal.FinalReleaseComObject(obj);}
    }
    public static void DesktopBackground(uint color) {
        object obj=null;
        try{obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));((IDesktopWallpaper)obj).SetBackgroundColor(color);}
        catch(COMException ex){if(ex.ErrorCode!=unchecked((int)0x80040154))throw;ThemeRecovery.WriteDesktopColor(color);}
        finally{if(obj!=null)Marshal.FinalReleaseComObject(obj);}
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct DisplayDevice {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string DeviceString;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string DeviceKey;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct HighContrast { public uint Size, Flags; public IntPtr Scheme; }
    [StructLayout(LayoutKind.Sequential)]
    struct AnimationInfo { public uint Size; public int Animate; }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice dd, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    static extern bool SpiInt(uint action, uint param, ref int value, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    static extern bool SpiPtr(uint action, uint param, IntPtr value, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    static extern bool SpiHc(uint action, uint param, ref HighContrast value, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
    static extern bool SpiAnimation(uint action, uint param, ref AnimationInfo value, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool SpiString(uint action, uint param, StringBuilder value, uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool SpiSetString(uint action, uint param, string value, uint flags);
    [DllImport("user32.dll")] static extern uint GetSysColor(int index);
    [DllImport("user32.dll", SetLastError=true)] static extern bool SetSysColors(int count, int[] indices, int[] colors);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr SendMessageTimeout(IntPtr window, uint msg, IntPtr wp, string lp, uint flags, uint timeout, out IntPtr result);
    [DllImport("shlwapi.dll", CharSet=CharSet.Unicode)]
    static extern int SHLoadIndirectString(string source, StringBuilder output, uint count, IntPtr reserved);
    public static void Check(bool ok, string action) {
        if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error(), action);
    }
    public static int GetInt(uint action) {
        int value=0; Check(SpiInt(action, 0, ref value, 0), "读取外观设置"); return value;
    }
    public static void SetInt(uint action, int value) {
        // Write with SPIF_UPDATEINIFILE (1); caller's coalesced async Broadcast notifies apps once.
        Check(SpiPtr(action, 0, new IntPtr(value), 1), "设置外观效果");
    }
    public static void GetHighContrast(out uint flags, out string scheme) {
        var hc = new HighContrast(); hc.Size=(uint)Marshal.SizeOf(hc);
        Check(SpiHc(0x42, hc.Size, ref hc, 0), "读取高对比设置");
        flags=hc.Flags;
        // Windows 10 user32 returns a cached, system-owned scheme pointer here.
        // Copy the text without freeing that pointer. LocalFree caused repeatable
        // 0xC0000374 heap corruption on the SECOND query on the target machine.
        // Only memory explicitly allocated by this program is freed below.
        scheme=hc.Scheme==IntPtr.Zero ? "" : Marshal.PtrToStringUni(hc.Scheme);
    }
    public static void SetHighContrast(uint flags, string scheme) {
        uint currentFlags;string currentScheme;GetHighContrast(out currentFlags,out currentScheme);
        bool themeChange=(currentFlags&1)!=(flags&1) || ((flags&1)!=0 && currentScheme!=scheme);
        var hc=new HighContrast(); hc.Size=(uint)Marshal.SizeOf(hc);
        hc.Flags=flags & ~0x1000u;
        if(!themeChange)hc.Flags|=0x1000u;
        IntPtr ownedScheme=Marshal.StringToHGlobalUni(scheme ?? "");
        hc.Scheme=ownedScheme;
        try { Check(SpiHc(0x43, hc.Size, ref hc, 3), "切换高对比模式"); }
        finally { Marshal.FreeHGlobal(ownedScheme); }
    }
    public static string WhiteScheme() {
        var buffer=new StringBuilder(512);
        string resource="@"+Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"themeui.dll")+",-2104";
        if(SHLoadIndirectString(resource,buffer,512,IntPtr.Zero)!=0 || buffer.Length==0)
            throw new InvalidOperationException("无法读取系统的白色高对比主题。请先使用浅色阅读模式。");
        return buffer.ToString();
    }
    public static int Animation() {
        var a=new AnimationInfo(); a.Size=(uint)Marshal.SizeOf(a);
        Check(SpiAnimation(0x48,a.Size,ref a,0),"读取窗口动画"); return a.Animate;
    }
    public static void Animation(int value) {
        var a=new AnimationInfo(); a.Size=(uint)Marshal.SizeOf(a); a.Animate=value;
        // Write with SPIF_UPDATEINIFILE (1); caller's coalesced async Broadcast notifies apps once.
        Check(SpiAnimation(0x49,a.Size,ref a,1),"设置窗口动画");
    }
    public static string Wallpaper() {
        var s=new StringBuilder(32768); Check(SpiString(0x73,32768,s,0),"读取壁纸"); return s.ToString();
    }
    public static void Wallpaper(string value) {
        string target=value??"";
        if(String.IsNullOrEmpty(target)) {
            object obj=null;
            try{obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));((IDesktopWallpaper)obj).SetWallpaper(null,"");}
            catch{}
            finally{if(obj!=null)Marshal.FinalReleaseComObject(obj);}
        }
        Check(SpiSetString(0x14,0,target,3),"恢复壁纸");
    }
    public static int[] Colors() {
        var result=new int[31]; for(int i=0;i<31;i++) result[i]=(int)GetSysColor(i); return result;
    }
    public static void Colors(int[] values) {
        // Index 25 is reserved; do not send it back to Windows.
        int[] indices=Enumerable.Range(0,31).Where(i=>i!=25).ToArray();
        Check(SetSysColors(indices.Length,indices,indices.Select(i=>values[i]).ToArray()),"设置界面颜色");
    }
    public static void WhiteDesktop() {
        // SetSysColors alone does NOT update Explorer's persisted background;
        // use the shell's public API so the shell can recompute label contrast.
        if(DesktopBackground()!=0xFFFFFF) DesktopBackground(0xFFFFFF);
        Check(SetSysColors(1,new int[]{1},new int[]{0xFFFFFF}),"设置桌面底色");
    }
    public static void InkColors() {
        var colors=Colors();
        int[] white={0,1,3,4,5,10,11,12,15,20,22,24,28,30};
        int[] black={2,6,7,8,13,16,18,19,21,23,26,27,29};
        foreach(int i in white) colors[i]=0xFFFFFF;
        foreach(int i in black) colors[i]=0;
        colors[9]=0xFFFFFF; colors[14]=0xFFFFFF; colors[17]=0x303030;
        Colors(colors);
    }
    static readonly object broadcastLock=new object();
    static int broadcastState;
    static readonly ManualResetEventSlim broadcastIdle=new ManualResetEventSlim(true);
    public static void Broadcast() {
        // Coalesce repeated theme broadcasts onto a background thread so slow
        // top-level windows cannot stall mode switching, while keeping the
        // marshaled string alive for SendMessageTimeout.
        bool spawn=false;
        lock(broadcastLock) {
            if(broadcastState==0){broadcastState=1;broadcastIdle.Reset();spawn=true;}
            else broadcastState=2;
        }
        if(!spawn)return;
        ThreadPool.QueueUserWorkItem(_=>{
            while(true) {
                try {
                    IntPtr result;
                    SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,"ImmersiveColorSet",2,200,out result);
                }catch{}
                lock(broadcastLock) {
                    if(broadcastState==2){broadcastState=1;continue;}
                    broadcastState=0;broadcastIdle.Set();break;
                }
            }
        });
    }
    public static bool WaitBroadcast(int timeoutMs) {
        return broadcastIdle.Wait(timeoutMs);
    }
    public static List<MonitorInfo> Monitors() {
        var result=new List<MonitorInfo>();
        for(uint a=0;a<32;a++) {
            var adapter=new DisplayDevice(); adapter.Size=Marshal.SizeOf(adapter);
            if(!EnumDisplayDevices(null,a,ref adapter,0)) break;
            if((adapter.Flags & 1)==0 || (adapter.Flags & 8)!=0) continue;
            for(uint m=0;m<32;m++) {
                var monitor=new DisplayDevice(); monitor.Size=Marshal.SizeOf(monitor);
                if(!EnumDisplayDevices(adapter.DeviceName,m,ref monitor,0)) break;
                if((monitor.Flags & 1)==0) continue;
                result.Add(new MonitorInfo {Name=monitor.DeviceString,Id=monitor.DeviceId,Device=adapter.DeviceName});
            }
        }
        return result;
    }
}
public interface IPlatform {
    Snapshot Capture();
    void Apply(string profile, Snapshot original);
    void Restore(Snapshot original);
    void VerifyRestored(Snapshot original);
    MonitorScan Scan(string token);
}
public interface IDesktopLabelPlatform {void RefreshDesktopLabels(string profile,Snapshot original);}
public interface IThemeRefreshPlatform {void RefreshTheme();}
public interface IInkStatePlatform {InkState ReadInkState(string profile);}
public interface INormalThemePlatform {void EnsureNormalTheme(string file);}
public class WindowsPlatform : IPlatform, IDesktopLabelPlatform, IThemeRefreshPlatform, INormalThemePlatform, IInkStatePlatform {
    public string NormalThemeFile="";
    public string MonitorToken=MonitorMatch.AutoToken;
    public int InkScale=150;
    public string TextContrastLevel="Off";
    public bool CrispInkFont=true;
    const string Personalize=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    static readonly uint[] EffectGets={0x1042,0x1002,0x1004,0x1006,0x1012,0x1014,0x1016,0x1018,0x101A,0x1024};
    public static string CurrentUser { get { return WindowsIdentity.GetCurrent().User.Value; } }
    public static RegValue ReadReg(string path,string name) {
        var value=new RegValue {Key=path,Name=name};
        using(var key=Registry.CurrentUser.OpenSubKey(path)) {
            value.Exists=key!=null && key.GetValueNames().Contains(name);
            if(value.Exists) {
                value.Kind=key.GetValueKind(name).ToString();
                object raw=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                value.Value=Convert.ToString(raw,System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        return value;
    }
    public static void WriteReg(RegValue v) {
        using(var key=Registry.CurrentUser.CreateSubKey(v.Key)) {
            if(!v.Exists) { key.DeleteValue(v.Name,false); return; }
            var kind=(RegistryValueKind)Enum.Parse(typeof(RegistryValueKind),v.Kind);
            object data=v.Value;
            if(kind==RegistryValueKind.DWord) data=Int32.Parse(v.Value);
            else if(kind==RegistryValueKind.QWord) data=Int64.Parse(v.Value);
            key.SetValue(v.Name,data,kind);
        }
    }
    static void SetDword(string key,string name,int value) {
        WriteReg(new RegValue{Key=key,Name=name,Exists=true,Kind="DWord",Value=value.ToString()});
    }
    public Snapshot Capture() {
        return CaptureInternal(true);
    }
    Snapshot CaptureForVerify() {
        // Skip DisplayConfig scaling and GDI Gamma DC probing during restore-verify polling;
        // ThemeRecovery.Mismatch only validates theme, colors, wallpaper, labels, cursors, font and effects.
        return CaptureInternal(false);
    }
    Snapshot CaptureInternal(bool includeMonitorHw) {
        var s=new Snapshot{User=CurrentUser,Created=DateTime.Now.ToString("s")};
        Native.GetHighContrast(out s.HcFlags,out s.Scheme);
        s.Animation=Native.Animation(); s.Colors=Native.Colors(); s.Wallpaper=Native.Wallpaper();
        s.VisualStyle=ThemeRecovery.CurrentVisualStyle();
        s.NormalThemeFile=ThemeRecovery.IsStandardAeroTheme(NormalThemeFile)?NormalThemeFile:(ThemeRecovery.IsStandardAeroTheme(ThemeRecovery.CurrentThemeFile())?ThemeRecovery.CurrentThemeFile():ThemeRecovery.StandardAeroTheme);
        s.DesktopBackground=Native.DesktopBackground();s.HasDesktopBackground=true;
        s.DesktopLabels=DesktopLabelColors.Read();
        s.CursorRegistry=CursorAppearance.Capture();
        if(includeMonitorHw) {
            s.InkScaling=Scaling.Capture(MonitorToken);
            s.InkGamma=TextContrast.Capture(MonitorToken);
        }
        s.InkFont=InkFontRendering.Capture();
        foreach(uint g in EffectGets) s.Effects.Add(new Effect {Get=g,Set=g+1,Value=Native.GetInt(g),Name=g.ToString("X")});
        foreach(string n in new[]{"AppsUseLightTheme","SystemUsesLightTheme","EnableTransparency"}) s.Registry.Add(ReadReg(Personalize,n));
        // Preserve the pre-HC theme cache as well as the user's chosen HC scheme.
        s.Registry.Add(ReadReg(@"Software\Microsoft\Windows\CurrentVersion\Themes\HighContrast","Pre-High Contrast Scheme"));
        s.Registry.Add(ReadReg(@"Control Panel\Accessibility\HighContrast","High Contrast Scheme"));
        s.Registry.Add(ReadReg(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers","BackgroundType"));
        return s;
    }
    public void Apply(string profile,Snapshot original) {
        uint flags; string scheme; Native.GetHighContrast(out flags,out scheme);
        if(profile=="Contrast") {
            string white=Native.WhiteScheme();
            bool alreadyReady=(flags&1)!=0 && scheme==white && ThemeRecovery.SameStyle(ThemeRecovery.CurrentVisualStyle(),ThemeRecovery.AeroLite) && ThemeRecovery.IsTrayClockReadableOnWhite();
            if(!alreadyReady) {
                // Single-pass switch: apply hcwhite.theme (AeroLite + HC=4) directly instead of
                // triggering SPI_SETHIGHCONTRAST first and then reloading AeroLite a second time.
                try {
                    ThemeRecovery.EnsureHighContrastWhiteVisualStyle();
                } catch {
                    Native.SetHighContrast(flags|1,white);
                    ThemeRecovery.WaitForThemeToSettle();
                    if(!ThemeRecovery.SameStyle(ThemeRecovery.CurrentVisualStyle(),ThemeRecovery.AeroLite) || !ThemeRecovery.IsTrayClockReadableOnWhite())
                        ThemeRecovery.EnsureHighContrastWhiteVisualStyle();
                }
                Native.GetHighContrast(out flags,out scheme);
                if((flags&1)==0 || scheme!=white) {
                    Native.SetHighContrast(flags|1,white);
                    ThemeRecovery.WaitForThemeToSettle();
                }
            }
        }else if((flags & 1)!=0){
            if(original!=null && ThemeRecovery.SameStyle(original.VisualStyle,ThemeRecovery.StandardAero)) {
                ThemeRecovery.RestoreVisualStyle(original.VisualStyle,original.NormalThemeFile);
                Native.GetHighContrast(out flags,out scheme);
                if((flags&1)!=0){Native.SetHighContrast(flags & ~1u,scheme);ThemeRecovery.WaitForThemeToSettle();}
            }else {
                Native.SetHighContrast(flags & ~1u,scheme);
                ThemeRecovery.WaitForThemeToSettle();
            }
        }
        // HC owns its own light/dark preferences. Do not fight the theme service
        // or require those unrelated preferences to stay at ordinary-light values.
        if(profile=="Light") {
            SetDword(Personalize,"AppsUseLightTheme",1);
            SetDword(Personalize,"SystemUsesLightTheme",1);
            SetDword(Personalize,"EnableTransparency",0);
        }
        foreach(var effect in original.Effects) if(Native.GetInt(effect.Get)!=0) Native.SetInt(effect.Set,0);
        if(Native.Animation()!=0) Native.Animation(0);
        Native.WhiteDesktop();
        if(profile=="Contrast") Native.InkColors();
        if(CrispInkFont) InkFontRendering.ApplyInk(original.InkFont);
        Native.Broadcast();
        RefreshDesktopLabels(profile,original);
        CursorAppearance.ApplyBlack(original.CursorRegistry);
        Native.GetHighContrast(out flags,out scheme);
        if(((flags&1)!=0)!=(profile=="Contrast")) throw new InvalidOperationException("系统未接受主题切换。");
        if(profile=="Contrast" && (Native.Colors()[5]!=0xFFFFFF || Native.Colors()[8]!=0))
            throw new InvalidOperationException("系统未接受白底黑字配色。");
        if(profile=="Contrast" && (!ThemeRecovery.SameStyle(ThemeRecovery.CurrentVisualStyle(),ThemeRecovery.AeroLite) || !ThemeRecovery.IsTrayClockReadableOnWhite()))
            throw new InvalidOperationException("高对比白色视觉样式或任务栏时钟配色未生效，已保留原设置以便恢复。");
        if(Native.DesktopBackground()!=0xFFFFFF || Native.Colors()[1]!=0xFFFFFF)
            throw new InvalidOperationException("桌面底色未同步成功，已保留原设置以便恢复。");
        foreach(var effect in original.Effects) if(Native.GetInt(effect.Get)!=0) throw new InvalidOperationException("动画设置未生效。");
        if(Native.Animation()!=0) throw new InvalidOperationException("窗口动画设置未生效。");
        if(profile=="Light") foreach(string n in new[]{"AppsUseLightTheme","SystemUsesLightTheme","EnableTransparency"}) {
            string expected=n=="EnableTransparency"?"0":"1";
            if(ReadReg(Personalize,n).Value!=expected) throw new InvalidOperationException("浅色设置未生效。");
        }
        if(original.InkScaling!=null)ApplyInkScaling();
        if(original.InkGamma!=null)ApplyInkTextContrast(original);
    }
    public void ApplyInkScaling() {
        if(Scaling.Capture(MonitorToken)==null)return;
        string message;if(!Scaling.Apply(InkScale,MonitorToken,out message))throw new IOException(message);
    }
    public void ApplyInkTextContrast(Snapshot original) {
        if(original==null || original.InkGamma==null)return;
        string message;if(!TextContrast.Apply(TextContrastLevel,original.InkGamma,MonitorToken,out message))throw new IOException(message);
    }
    public void RefreshDesktopLabels(string profile,Snapshot original) {
        // Never turn a normal dark desktop into black-on-dark text. The original
        // snapshot must include desktop colors before we make any label writes.
        if(profile!="Contrast" || original==null || original.DesktopLabels==null || !original.DesktopLabels.Available)return;
        uint flags;string scheme;Native.GetHighContrast(out flags,out scheme);
        if(!DesktopLabelColors.Eligible(profile,flags,Native.DesktopBackground()))return;
        if(!DesktopLabelColors.Read().Available)return; // Explorer may be restarting.
        if(!DesktopLabelColors.Apply(DesktopLabelColors.Ink))
            throw new InvalidOperationException("桌面黑字尚未生效；原字色备份已保留。");
    }
    public void Restore(Snapshot s) {
        var errors=new List<string>();
        Action<Action> attempt=work=>{try{work();}catch(Exception ex){errors.Add(ex.Message);}};
        attempt(()=>{
            uint flags;string scheme;Native.GetHighContrast(out flags,out scheme);
            bool needStandardAero=(s.HcFlags&1)==0 && !String.IsNullOrEmpty(s.VisualStyle) && ThemeRecovery.SameStyle(s.VisualStyle,ThemeRecovery.StandardAero) &&
                (!ThemeRecovery.SameStyle(ThemeRecovery.CurrentVisualStyle(),s.VisualStyle) || (flags&1)!=0);
            if(needStandardAero) {
                // Single-pass restore: switch directly back to verified Standard Aero theme
                // so Windows exits High Contrast and reloads Aero.msstyles in ONE transition.
                ThemeRecovery.RestoreVisualStyle(s.VisualStyle,s.NormalThemeFile);
                Native.GetHighContrast(out flags,out scheme);
            }
            bool modeChanged=(flags&1)!=(s.HcFlags&1);
            if(modeChanged || ((s.HcFlags&1)!=0 && scheme!=s.Scheme) || ((flags^s.HcFlags)&0x1D)!=0) {
                Native.SetHighContrast(s.HcFlags,s.Scheme);
                if(modeChanged || ((s.HcFlags&1)!=0 && scheme!=s.Scheme))ThemeRecovery.WaitForThemeToSettle();
            }
        });
        attempt(()=>{if((s.HcFlags&1)==0)ThemeRecovery.RestoreVisualStyle(s.VisualStyle,s.NormalThemeFile);});
        // Old snapshots did not change/persist this setting, so only restore it
        // when it has actually been captured. Restore it BEFORE session colors.
        if(s.HasDesktopBackground) attempt(()=>{if(Native.DesktopBackground()!=s.DesktopBackground)Native.DesktopBackground(s.DesktopBackground);});
        foreach(var r in s.Registry) {
            // Windows maintains the normal-theme return cache itself. An old cache
            // path is not a user preference and must not replace a newer theme.
            if((s.HcFlags&1)==0 && r.Name=="Pre-High Contrast Scheme")continue;
            var saved=r;attempt(()=>WriteReg(saved));
        }
        foreach(var e in s.Effects) {var saved=e;attempt(()=>{if(Native.GetInt(saved.Get)!=saved.Value)Native.SetInt(saved.Set,saved.Value);});}
        attempt(()=>{if(Native.Animation()!=s.Animation)Native.Animation(s.Animation);});
        int[] expectedColors=ThemeRecovery.RestoredColors(s);
        attempt(()=>{if(!Native.Colors().SequenceEqual(expectedColors))Native.Colors(expectedColors);});
        attempt(()=>BackgroundPreservation.RestoreWallpaper(s));
        attempt(()=>CursorAppearance.Restore(s.CursorRegistry));
        attempt(()=>Scaling.Restore(s.InkScaling,MonitorToken));
        attempt(()=>TextContrast.Restore(s.InkGamma,MonitorToken));
        attempt(()=>InkFontRendering.Restore(s.InkFont));
        Native.Broadcast();
        if(s.DesktopLabels!=null && s.DesktopLabels.Available) {
            try{DesktopLabelColors.Apply(s.DesktopLabels);}catch{}
        }
        if(errors.Count>0) throw new InvalidOperationException(String.Join("\n",errors));
    }
    public void VerifyRestored(Snapshot s) {
        string mismatch=null;int stable=0;var deadline=System.Diagnostics.Stopwatch.StartNew();
        do {
            Snapshot now=CaptureForVerify();mismatch=ThemeRecovery.Mismatch(s,now);
            if(mismatch==null){if(++stable>=2)return;}
            else {
                stable=0;
                if((s.HcFlags&1)==0)ThemeRecovery.RestoreVisualStyle(s.VisualStyle,s.NormalThemeFile);
                if(s.HasDesktopBackground && now.DesktopBackground!=s.DesktopBackground)Native.DesktopBackground(s.DesktopBackground);
                // The theme service can finish writing personalization values after
                // SPI_SETHIGHCONTRAST returns. Reapply only values owned by this tool.
                foreach(var expected in s.Registry) {
                    if(ThemeRecovery.IsManagedCache(expected) && (s.HcFlags&1)==0)continue;
                    var actual=now.Registry.FirstOrDefault(x=>x.Key==expected.Key && x.Name==expected.Name);
                    if(!ThemeRecovery.SameReg(expected,actual))WriteReg(expected);
                }
                int[] colors=ThemeRecovery.RestoredColors(s);
                if(!now.Colors.SequenceEqual(colors))Native.Colors(colors);
                if(!BackgroundPreservation.WallpaperMatches(s,now.Wallpaper))BackgroundPreservation.RestoreWallpaper(s);
                if(!CursorAppearance.Same(s.CursorRegistry,now.CursorRegistry))CursorAppearance.Restore(s.CursorRegistry);
                if(!InkFontRendering.Same(s.InkFont,now.InkFont))InkFontRendering.Restore(s.InkFont);
                if(s.DesktopLabels!=null && s.DesktopLabels.Available && !DesktopLabelColors.Same(now.DesktopLabels,s.DesktopLabels)) {
                    try{DesktopLabelColors.Apply(s.DesktopLabels);}catch{}
                }
            }
            Thread.Sleep(20);
        }while(deadline.ElapsedMilliseconds<6000);
        throw new InvalidOperationException("恢复未完成："+(mismatch??"主题仍在切换")+"。备份已保留。");
    }
    public void RefreshTheme(){ThemeRecovery.RefreshExplorer();}
    public void EnsureNormalTheme(string file){NormalThemeFile=file??"";ThemeRecovery.EnsureCompatibleNormalTheme(NormalThemeFile);}
    public InkState ReadInkState(string profile) {
        try {
            uint flags;string scheme;Native.GetHighContrast(out flags,out scheme);
            int[] colors=Native.Colors();bool matches=Native.DesktopBackground()==0xFFFFFF && colors[1]==0xFFFFFF && CursorAppearance.IsBlack();
            int clockColor;bool hasClock=ThemeRecovery.TryReadClockTextColor(out clockColor);
            if(profile=="Contrast")matches=matches && (flags&1)!=0 && scheme==Native.WhiteScheme() && colors[5]==0xFFFFFF && colors[8]==0 &&
                ThemeRecovery.SameStyle(ThemeRecovery.CurrentVisualStyle(),ThemeRecovery.AeroLite) && ThemeRecovery.IsTrayClockReadableOnWhite();
            else if(profile=="Light") {
                matches=matches && (flags&1)==0;
                foreach(string name in new[]{"AppsUseLightTheme","SystemUsesLightTheme","EnableTransparency"}) {
                    var value=ReadReg(Personalize,name);matches=matches && value.Exists && value.Value==(name=="EnableTransparency"?"0":"1");
                }
            }else return new InkState{Valid=false,Detail="Unknown ink profile"};
            return new InkState{Valid=true,Matches=matches,Detail="HC="+(flags&1)+", scheme="+scheme+", style="+Path.GetFileName(ThemeRecovery.CurrentVisualStyle())+", clock="+(hasClock?clockColor.ToString("X6"):"none")+", window="+colors[5].ToString("X6")+", text="+colors[8].ToString("X6")+", desktop="+colors[1].ToString("X6")};
        }catch(Exception error){return new InkState{Valid=false,Detail=error.GetType().Name+": "+error.Message};}
    }
    public MonitorScan Scan(string token) {
        try {
            var list=Native.Monitors();
            var matched=list.FirstOrDefault(m=>MonitorMatch.Matches(m.Id+" "+m.Name,token));
            bool found=matched!=null;
            string model=found?MonitorMatch.ExtractModelCode(matched.Id):"";
            string desc=found
                ? (String.IsNullOrEmpty(model)?I18n.T("monitor.connected"):I18n.T("monitor.connected")+" ("+model+")")
                : (list.Count>0?I18n.T("monitor.disconnected"):I18n.T("monitor.unknown"));
            return new MonitorScan{Valid=list.Count>0,Connected=found,Detail=String.Join("; ",list.Select(m=>m.Device+"="+m.Id)),
                Description=desc};
        }catch(Exception error){return new MonitorScan{Valid=false,Description=I18n.T("monitor.unknown"),Detail=error.GetType().Name+": "+error.Message};}
    }
}
// A failed/empty monitor read never counts as a disconnection.
public class Debouncer {
    bool? candidate; int count;long since,last;
    readonly long connectMs,disconnectMs;
    readonly int connectSamples,disconnectSamples;
    public Debouncer(long connectMs=800,int connectSamples=2,long disconnectMs=3000,int disconnectSamples=3) {
        this.connectMs=connectMs;this.connectSamples=connectSamples;
        this.disconnectMs=disconnectMs;this.disconnectSamples=disconnectSamples;
    }
    public static long Now {get{return (long)(System.Diagnostics.Stopwatch.GetTimestamp()*1000.0/System.Diagnostics.Stopwatch.Frequency);}}
    public void Reset(){candidate=null;count=0;since=last=0;}
    public bool IsTransitioning(bool currentlyActive){return candidate.HasValue && candidate.Value!=currentlyActive;}
    public bool? Push(MonitorScan scan){return Push(scan,Now);}
    public bool? Push(MonitorScan scan,long now) {
        if(!scan.Valid){Reset();return null;}
        // A sleep/UI gap is not evidence of continuous disconnection.
        if(candidate!=scan.Connected || now<last || (candidate.HasValue && now-last>5000)){candidate=scan.Connected;count=1;since=now;}else count++;
        last=now;long required=scan.Connected?connectMs:disconnectMs;
        int needed=scan.Connected?connectSamples:disconnectSamples;
        return count>=needed && now-since>=required ? candidate : null;
    }
}
public class Engine {
    public Preferences Config;
    public Snapshot Original;
    public string ActiveProfile="";
    readonly string folder, recovery;
    readonly IPlatform platform;
    readonly NightLightLink night;
    readonly DarkLink dark;
    readonly IWarmthPlatform warmth;
    readonly EyeCareController eyeCare;
    int? appliedStrength;
    bool? modeIntent;
    readonly Func<long> clock;
    long? driftSince,lastRepair,repairWindow,lastLabelWarning,lastEyeCareEval;
    int repairCount;
    string lastScanStamp,lastInkReadError,lastEyeCareErr;
    public string NightStatus {get{return !Config.WarmNormal ? "暖色联动已关闭" : night==null || !night.LastRequested.HasValue ? "暖色联动：等待模式确认" : night.LastRequested.Value ? "夜间模式请求：开启（正常模式）" : "夜间模式请求：关闭（墨水屏模式）";}}
    public bool Active {get{return Original!=null;}}
    public EyeCarePlan ActiveEyeCarePlan {get{return EyeCarePlan.Compute(Config,DateTime.Now);}}
    public string EyeCareError {get{return eyeCare!=null?eyeCare.LastError:"";}}
    public string DescribeHardwareBrightness(){return eyeCare!=null?eyeCare.DescribeHardware(Config.MonitorToken):"硬件亮度联动未启用";}
    public Engine(string folder,IPlatform platform,NightLightLink night=null,DarkLink dark=null,IWarmthPlatform warmth=null,Func<long> clock=null,EyeCareController eyeCare=null) {
        this.clock=clock??(()=>Debouncer.Now);
        this.folder=folder;this.platform=platform;this.night=night;this.dark=dark;this.warmth=warmth;this.eyeCare=eyeCare;recovery=Path.Combine(folder,"恢复备份.xml");
        string prefs=Path.Combine(folder,"偏好.xml");
        Config=File.Exists(prefs)?XmlStore.Read<Preferences>(prefs):new Preferences();
        if(String.IsNullOrEmpty(Config.TextContrast))Config.TextContrast="Off";
        if(!TextContrast.Allowed(Config.ContrastTextLevel))Config.ContrastTextLevel=TextContrast.Allowed(Config.TextContrast)?Config.TextContrast:"Off";
        if(!TextContrast.Allowed(Config.LightTextLevel))Config.LightTextLevel="Strong";
        if(String.IsNullOrEmpty(Config.EyeCarePreset))Config.EyeCarePreset="Off";
        if(String.IsNullOrEmpty(Config.EyeCareScheduleMode))Config.EyeCareScheduleMode="Standard";
        if(String.IsNullOrWhiteSpace(Config.MonitorToken))Config.MonitorToken=MonitorMatch.AutoToken;
        if(String.IsNullOrWhiteSpace(Config.Language) || !I18n.Allowed(Config.Language))Config.Language=I18n.Auto;
        I18n.SetLanguage(Config.Language);
        var windowsPlatform=platform as WindowsPlatform;if(windowsPlatform!=null){windowsPlatform.NormalThemeFile=Config.NormalThemeFile??"";windowsPlatform.MonitorToken=Config.MonitorToken;windowsPlatform.InkScale=Config.InkScale;windowsPlatform.TextContrastLevel=Config.ActiveTextContrast(Config.Profile);windowsPlatform.CrispInkFont=Config.CrispInkFont;}
        if(Config.Version!=1 || Config.WarmStrength<0 || Config.WarmStrength>100 || !Scaling.Allowed(Config.InkScale) || !TextContrast.Allowed(Config.ActiveTextContrast(Config.Profile)) || (Config.Profile!="Light" && Config.Profile!="Contrast") || String.IsNullOrWhiteSpace(Config.MonitorToken)
            || !EyeCarePreset.Allowed(Config.EyeCarePreset) || Config.EyeCareDim<0 || Config.EyeCareDim>EyeCarePreset.MaxDimPercent || Config.EyeCareBrightness<EyeCarePreset.MinHardwareBrightness || Config.EyeCareBrightness>EyeCarePreset.MaxHardwareBrightness || !EyeCareSchedule.Allowed(Config.EyeCareScheduleMode))
            throw new InvalidOperationException("偏好文件不兼容或已损坏。请保留状态文件夹并联系检查。");
        if(File.Exists(recovery)) {
            Original=XmlStore.Read<Snapshot>(recovery);
            if(Original.Version!=1 || Original.User!=WindowsPlatform.CurrentUser || Original.Colors==null || Original.Colors.Length!=31 || Original.Effects.Count!=10)
                throw new InvalidOperationException("恢复备份不属于当前用户，或文件不完整；已停止修改设置。");
            var inkPlatform=platform as IInkStatePlatform;
            if(inkPlatform!=null) {
                var state=inkPlatform.ReadInkState(Config.Profile);
                if(state.Valid && state.Matches){ActiveProfile=Config.Profile;modeIntent=true;Log("接续已核实的墨水屏模式："+ActiveProfile);}
                else Log("已有恢复点，实际墨水屏状态未确认："+state.Detail);
            }
        }
    }
    public void Save(){var windows=platform as WindowsPlatform;if(windows!=null){windows.InkScale=Config.InkScale;windows.TextContrastLevel=Config.ActiveTextContrast(Config.Profile);windows.CrispInkFont=Config.CrispInkFont;}XmlStore.Write(Path.Combine(folder,"偏好.xml"),Config);}
    public void LogStartup(){Log("启动："+typeof(Engine).Assembly.GetName().Version+"；PID="+System.Diagnostics.Process.GetCurrentProcess().Id+"；自动="+Config.Auto+"；恢复点="+Active+"；已核实配色="+ActiveProfile);}
    public void SetAuto(bool enabled,string reason){Config.Auto=enabled;Save();Log("自动切换="+enabled+"；原因："+reason);}
    public void Log(string message) {
        try {Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"运行记录.txt"),DateTime.Now.ToString("s")+" "+message+Environment.NewLine,Encoding.UTF8);}catch{}
    }
    public void Enable(string profile) {
        var scalePlatform=platform as WindowsPlatform;
        if(Active && scalePlatform!=null) {
            bool updated=false;
            if(Original.InkScaling==null){Original.InkScaling=Scaling.Capture(Config.MonitorToken);if(Original.InkScaling!=null)updated=true;}
            if(Original.InkGamma==null){Original.InkGamma=TextContrast.Capture(Config.MonitorToken);if(Original.InkGamma!=null)updated=true;}
            if(Original.InkFont==null || !Original.InkFont.Available){Original.InkFont=InkFontRendering.Capture();if(Original.InkFont.Available)updated=true;}
            if(updated)XmlStore.Write(recovery,Original);
        }
        if(scalePlatform!=null){scalePlatform.InkScale=Config.InkScale;scalePlatform.TextContrastLevel=Config.ActiveTextContrast(profile);scalePlatform.CrispInkFont=Config.CrispInkFont;}
        if(Active && ActiveProfile==profile){modeIntent=true;if(scalePlatform!=null){scalePlatform.ApplyInkScaling();scalePlatform.ApplyInkTextContrast(Original);}MaintainNightLight();return;}
        if(!Active) {
            var normalTheme=platform as INormalThemePlatform;if(normalTheme!=null)normalTheme.EnsureNormalTheme(Config.NormalThemeFile);
            Snapshot captured=platform.Capture();
            if(platform is WindowsPlatform)BackgroundPreservation.Protect(captured,folder);
            XmlStore.Write(recovery,captured); // Must finish before the FIRST system write.
            Original=captured;
        }
        else {
            platform.Restore(Original);
            // Upgrade pre-1.0.2 backups only AFTER restoring their normal mode.
            if(!Original.HasDesktopBackground || Original.DesktopLabels==null || (platform is WindowsPlatform && (Original.CursorRegistry==null || Original.CursorRegistry.Count==0))) {
                Snapshot restored=platform.Capture();
                if(!Original.HasDesktopBackground){Original.DesktopBackground=restored.DesktopBackground;Original.HasDesktopBackground=restored.HasDesktopBackground;}
                if(Original.DesktopLabels==null)Original.DesktopLabels=restored.DesktopLabels;
                if(Original.CursorRegistry==null || Original.CursorRegistry.Count==0)Original.CursorRegistry=restored.CursorRegistry;
                XmlStore.Write(recovery,Original);
            }
        }
        try {
            if(eyeCare!=null)eyeCare.SuspendForInk(Config.MonitorToken);
            if(Config.WarmNormal && night!=null)night.SetForMode(true);
            platform.Apply(profile,Original); ActiveProfile=profile; Log("墨水屏模式："+profile);
            modeIntent=true;
            driftSince=null;
        } catch(Exception applyError) {
            Config.Auto=false;
            try{Save();}catch(Exception saveError){Log("暂停自动模式的偏好未保存："+saveError.Message);}
            try {RestoreAll();}catch(Exception restoreError){throw new InvalidOperationException(applyError.Message+"\n恢复尚未完成："+restoreError.Message);}
            throw new InvalidOperationException("切换未完成，已恢复原设置。\n"+applyError.Message);
        }
    }
    public void Restore() {
        if(!Active)return;
        platform.Restore(Original);platform.VerifyRestored(Original);
        string archive=Path.Combine(folder,"历史恢复点");Directory.CreateDirectory(archive);
        File.Move(recovery,Path.Combine(archive,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".xml"));
        Original=null;ActiveProfile="";Log("已恢复并核对原设置");
    }
    public void NormalMode(bool refresh=false,string reason="普通屏请求") {
        bool changed=modeIntent!=false,restored=Active;
        Restore();modeIntent=false;if(changed)appliedStrength=null;MaintainNightLight();
        var normalTheme=platform as INormalThemePlatform;if(normalTheme!=null)normalTheme.EnsureNormalTheme(Config.NormalThemeFile);
        var themePlatform=platform as IThemeRefreshPlatform;
        if(themePlatform!=null && (refresh || changed || restored))themePlatform.RefreshTheme();
        MaintainEyeCare(true);
        driftSince=null;
        if(changed || restored || refresh)Log("普通屏模式；原因："+reason);
    }
    public void SuspendMaintenance(){modeIntent=null;driftSince=null;}
    public void AutoStep(bool connected) {if(connected)Enable(Config.Profile);else NormalMode(false,"连续有效检测未发现已启用的 DASUNG");}
    public void RecordScan(MonitorScan scan) {
        string stamp=scan.Valid+"|"+scan.Connected+"|"+scan.Detail;
        if(stamp==lastScanStamp)return;lastScanStamp=stamp;
        Log("屏幕检测：有效="+scan.Valid+"；连接="+scan.Connected+"；自动="+Config.Auto+"；"+scan.Detail);
    }
    public void MaintainInkMode() {
        var inkPlatform=platform as IInkStatePlatform;
        if(modeIntent!=true || !Active || String.IsNullOrEmpty(ActiveProfile) || inkPlatform==null){driftSince=null;return;}
        InkState state=inkPlatform.ReadInkState(ActiveProfile);long now=clock();
        if(!state.Valid) {
            driftSince=null;
            if(state.Detail!=lastInkReadError){lastInkReadError=state.Detail;Log("暂时无法核对实际配色，保持模式："+state.Detail);}
            return;
        }
        lastInkReadError=null;
        if(state.Matches){driftSince=null;return;}
        if(!driftSince.HasValue){driftSince=now;Log("检测到实际墨水屏配色偏离，等待确认："+state.Detail);return;}
        if(now-driftSince.Value<4000 || (lastRepair.HasValue && now-lastRepair.Value<15000))return;
        if(!repairWindow.HasValue || now-repairWindow.Value>=60000){repairWindow=now;repairCount=0;}
        if(repairCount>=3) {
            SuspendMaintenance();SetAuto(false,"一分钟内实际配色被连续修改，暂停反复切换");
            throw new InvalidOperationException("墨水屏配色被连续修改，已暂停自动切换，避免反复闪屏。恢复备份已保留。");
        }
        // Repair without first restoring normal or replacing the recovery point.
        lastRepair=now;repairCount++;driftSince=null;
        Log("实际配色持续偏离，重新应用墨水屏："+ActiveProfile+"；"+state.Detail);
        platform.Apply(ActiveProfile,Original);MaintainNightLight();
    }
    public void TryMaintainDesktopLabels() {
        try{MaintainDesktopLabels();}
        catch(Exception error) {
            long now=clock();if(!lastLabelWarning.HasValue || now-lastLabelWarning.Value>=30000){lastLabelWarning=now;Log("桌面文字刷新暂缓，不停用自动检测："+error.Message);}
        }
    }
    public void MaintainNightLight() {
        if(modeIntent==false && dark!=null){if(Config.DarkNormal)dark.Enable();else dark.Restore();}
        if(night==null)return;
        if(!Config.WarmNormal){night.Restore();return;}
        if(modeIntent.HasValue){
            int desiredWarmth=Config.WarmStrength;
            bool scheduledWarmth=false;
            if(modeIntent==false && Config.EyeCareSchedule) {
                var plan=eyeCare!=null?eyeCare.LastPlan:EyeCarePlan.Compute(Config,DateTime.Now);
                if(plan.OverrideWarmth){desiredWarmth=plan.TargetWarmth;scheduledWarmth=true;}
            }
            bool shouldWrite=warmth!=null && (!appliedStrength.HasValue || (scheduledWarmth ? Math.Abs(appliedStrength.Value-desiredWarmth)>=2 : appliedStrength.Value!=desiredWarmth));
            if(modeIntent==false && shouldWrite){warmth.SetStrength(desiredWarmth);appliedStrength=desiredWarmth;}
            night.SetForMode(modeIntent.Value);
        }
    }
    public void MaintainEyeCare(bool force=false) {
        if(eyeCare==null)return;
        if(Active){eyeCare.SuspendForInk(Config.MonitorToken);lastEyeCareEval=null;return;}
        long now=clock();
        if(!force && lastEyeCareEval.HasValue && now-lastEyeCareEval.Value<15000)return;
        lastEyeCareEval=now;
        var plan=eyeCare.ApplyForNormal(Config);
        if(!String.IsNullOrEmpty(eyeCare.LastError) && eyeCare.LastError!=lastEyeCareErr) {
            lastEyeCareErr=eyeCare.LastError;Log("普通屏护眼提示："+eyeCare.LastError);
        } else if(String.IsNullOrEmpty(eyeCare.LastError)) {
            lastEyeCareErr=null;
        }
        if(Config.EyeCareSchedule && plan.OverrideWarmth && modeIntent==false && Config.WarmNormal && night!=null) {
            MaintainNightLight();
        }
    }
    public void SetEyeCarePreset(string preset) {
        if(!EyeCarePreset.Allowed(preset))throw new ArgumentOutOfRangeException("preset");
        Config.EyeCarePreset=preset;
        Config.EyeCareDim=EyeCarePreset.DefaultDim(preset);
        if(preset!="Off")Config.EyeCareBrightness=EyeCarePreset.DefaultBrightness(preset);
        else if(Config.EyeCareSchedule){Config.EyeCareSchedule=false;appliedStrength=null;}
        Save();
        if(!Active){MaintainEyeCare(true);MaintainNightLight();}
        Log("普通屏护眼预设："+preset+"；压暗="+Config.EyeCareDim+"%；亮度="+Config.EyeCareBrightness+"%"+(Active?"（切回普通屏后生效）":""));
    }
    public void SetEyeCareDim(int dimPercent,bool save) {
        int clamped=Math.Max(0,Math.Min(EyeCarePreset.MaxDimPercent,dimPercent));
        Config.EyeCareDim=clamped;
        if(save)Save();
        if(!Active)MaintainEyeCare(true);
        if(save)Log("普通屏软件压暗："+clamped+"%");
    }
    public void SetEyeCareHardwareBrightness(bool enabled) {
        Config.EyeCareHwBrightness=enabled;Save();
        if(!Active)MaintainEyeCare(true);
        Log("普通屏硬件亮度联动="+enabled);
    }
    public void SetEyeCareBrightness(int percent,bool save) {
        int clamped=Math.Max(EyeCarePreset.MinHardwareBrightness,Math.Min(EyeCarePreset.MaxHardwareBrightness,percent));
        Config.EyeCareBrightness=clamped;
        if(save)Save();
        if(!Active)MaintainEyeCare(true);
        if(save)Log("普通屏目标硬件亮度："+clamped+"%");
    }
    public void SetEyeCareSchedule(bool enabled) {
        Config.EyeCareSchedule=enabled;Save();
        appliedStrength=null;
        if(!Active){MaintainEyeCare(true);MaintainNightLight();}
        Log("分时段护眼="+enabled+"（"+Config.EyeCareScheduleMode+"）");
    }
    public void SetEyeCareScheduleMode(string mode) {
        if(!EyeCareSchedule.Allowed(mode))throw new ArgumentOutOfRangeException("mode");
        Config.EyeCareScheduleMode=mode;Save();
        appliedStrength=null;
        if(!Active && Config.EyeCareSchedule){MaintainEyeCare(true);MaintainNightLight();}
        Log("分时段护眼方案："+mode);
    }
    public void RefreshEyeCareDisplayGeometry() {
        if(eyeCare!=null && !Active)eyeCare.RefreshDisplayGeometry(Config.MonitorToken);
    }
    public string SetTextContrast(string level) {
        if(!TextContrast.Allowed(level))throw new ArgumentOutOfRangeException("level");
        Config.SetActiveTextContrast(Config.Profile,level);Save();
        var windows=platform as WindowsPlatform;
        if(Active && windows!=null) {
            if(Original.InkGamma==null) {
                Original.InkGamma=TextContrast.Capture(Config.MonitorToken);
                if(Original.InkGamma!=null)XmlStore.Write(recovery,Original);
            }
            string message;
            if(TextContrast.Apply(level,Original.InkGamma,Config.MonitorToken,out message)) {
                Log("墨水屏文字加黑（"+Config.Profile+"）："+level);
                return message;
            }
            throw new IOException(message);
        }
        Log("预设墨水屏文字加黑（"+Config.Profile+"）："+level+"（进入墨水屏后生效）");
        return level=="Off"?"文字加黑：关闭":"已保存："+TextContrast.Label(level)+"（进入墨水屏时生效）";
    }
    public void SetCrispInkFont(bool enabled) {
        Config.CrispInkFont=enabled;Save();
        if(Active && platform is WindowsPlatform) {
            if(Original.InkFont==null || !Original.InkFont.Available) {
                Original.InkFont=InkFontRendering.Capture();
                if(Original.InkFont.Available)XmlStore.Write(recovery,Original);
            }
            if(enabled)InkFontRendering.ApplyInk(Original.InkFont);
            else InkFontRendering.Restore(Original.InkFont);
            Native.Broadcast();
        }
        Log("墨水屏清晰字体="+enabled);
    }
    public void SetWarmStrength(int value) {
        NightSettings.ToKelvin(value);
        if(modeIntent==false && Config.WarmNormal && night!=null)night.SetForMode(false);
        if(warmth!=null)warmth.SetStrength(value);
        Config.WarmStrength=value;Save();appliedStrength=value;
        Log("助手暖色强度："+value+"（0-100）");
    }
    public void RestoreAll() {
        modeIntent=null;appliedStrength=null;var errors=new List<string>();
        try{if(eyeCare!=null)eyeCare.RestoreAll(Config.MonitorToken);}catch(Exception ex){errors.Add(ex.Message);}
        try{Restore();}catch(Exception ex){errors.Add(ex.Message);}
        try{if(dark!=null)dark.Restore();}catch(Exception ex){errors.Add(ex.Message);}
        try{if(night!=null)night.Restore();}catch(Exception ex){errors.Add(ex.Message);}
        if(errors.Count>0)throw new InvalidOperationException(String.Join("\n",errors));
        var themePlatform=platform as IThemeRefreshPlatform;if(themePlatform!=null)themePlatform.RefreshTheme();
    }
    public void MaintainDesktopLabels() {
        var labelPlatform=platform as IDesktopLabelPlatform;
        if(Active && ActiveProfile=="Contrast" && labelPlatform!=null) labelPlatform.RefreshDesktopLabels(ActiveProfile,Original);
    }
    public void SetMonitorToken(string token) {
        Config.MonitorToken=String.IsNullOrWhiteSpace(token)?MonitorMatch.AutoToken:token.Trim();
        Save();
        Log("目标墨水屏="+Config.MonitorToken);
    }
    public void SetFastSwitch(bool fast) {
        Config.FastSwitch=fast;
        Save();
        Log("极速防抖="+fast);
    }
    public void SetLanguage(string lang) {
        if(!I18n.Allowed(lang))lang=I18n.Auto;
        Config.Language=lang;
        I18n.SetLanguage(lang);
        Save();
        Log("界面语言="+lang+" -> "+I18n.CurrentCode);
    }
    public MonitorScan Scan(){return platform.Scan(Config.MonitorToken);}
}
public static class Program {
    public static string ResolveStateFolder() {
        string baseDir=AppDomain.CurrentDomain.BaseDirectory;
        string legacy=Path.Combine(baseDir,"状态");
        if(Directory.Exists(legacy))return legacy;
        string portable=Path.Combine(baseDir,"state");
        try {
            Directory.CreateDirectory(portable);
            string probe=Path.Combine(portable,".write-test-"+Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe,"");File.Delete(probe);
            return portable;
        } catch {
            string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EInkDock","state");
            Directory.CreateDirectory(local);
            return local;
        }
    }
    [STAThread] public static int Main(string[] args) {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        string mode=args.Length>0?args[0]:"";
        string folder=ResolveStateFolder();
        try {
            if(mode=="--verify-ui")return UiVerification.Run(args[1]);
            if(mode=="--verify-eyecare")return EyeCareVerification.Run(args[1]);
            if(mode=="--verify-regressions")return RegressionVerification.Run(args[1]);
            if(mode=="--verify-regressions-live")return RegressionVerification.Live(args[1],args[2]);
            if(mode=="--diagnose-links")return RegressionVerification.Diagnose(args[1]);
            if(mode=="--repair-green")return RegressionVerification.RepairGreen(args[1]);
            if(mode=="--verify-cursors")return CursorVerification.Run(args[1]);
            if(mode=="--verify-cursors-live")return CursorVerification.RunLive(args[1],args.Length>2?args[2]:"");
            if(mode=="--verify-warmth")return WarmthVerification.Run(args[1]);
            if(mode=="--test-warmth-live")return WarmthVerification.Live(args[1],Int32.Parse(args[2]));
            if(mode=="--restore-warmth-test")return WarmthVerification.Restore(args[1]);
            if(mode=="--verify-recovery")return RecoveryVerification.Run(args[1]);
            if(mode=="--verify-stability")return StabilityVerification.Run(args[1]);
            if(mode=="--verify-stability-live")return StabilityVerification.RunLive(args[1],args.Length>2?args[2]:"");
            if(mode=="--verify-theme-cycle")return RecoveryVerification.RunLive(args[1],args.Length>2?args[2]:"");
            if(mode=="--diagnose") {
                string output=args.Length>1?Path.GetFullPath(args[1]):Path.Combine(folder,"只读检查.xml");
                var platform=new WindowsPlatform();XmlStore.Write(output,platform.Capture());
                XmlStore.Write(output+".monitors.xml",Native.Monitors());return 0;
            }
            if(mode=="--preview") {
                // Render only this app's controls. Does not capture or modify the desktop.
                var engine=new Engine(folder,new WindowsPlatform());
                using(var form=new MainForm(engine,true,null,null,null)) {
                    form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-30000,-30000);
                    form.ShowInTaskbar=false;form.Show();form.PerformLayout();Application.DoEvents();
                    using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(args[1]);}
                    form.Close();
                }
                return 0;
            }
            string name="Local\\EInkDock-"+WindowsPlatform.CurrentUser;
            bool created;
            using(var mutex=new Mutex(true,name,out created))
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,name+"-show"))
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,name+"-restore"))
            using(var auto=new EventWaitHandle(false,EventResetMode.AutoReset,name+"-auto")) {
                if(!created){(mode=="--restore"?restore:mode=="--auto"?auto:show).Set();return 0;}
                try {
                    using(var eyeCare=new EyeCareController(new WindowsMagnificationFilter(),new WindowsScreenDimmer(),new HardwareBrightnessLink(folder,new WindowsHardwareBrightness()))) {
                        var engine=new Engine(folder,new WindowsPlatform(),new NightLightLink(folder,new WindowsNightLight()),new DarkLink(folder,new WindowsDark()),new WindowsWarmth(folder),null,eyeCare);
                        engine.LogStartup();
                        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                        Application.ThreadException+=(sender,eventArgs)=>{
                            engine.SuspendMaintenance();engine.Config.Auto=false;try{engine.Save();}catch{}
                            engine.Log("未处理的界面异常，已暂停自动切换："+eventArgs.Exception);
                            MessageBox.Show("界面出现异常，已暂停自动切换；恢复备份保留。请重新打开 EInkDock 检查。", "EInkDock", MessageBoxButtons.OK,MessageBoxIcon.Warning);
                        };
                        AppDomain.CurrentDomain.UnhandledException+=(sender,eventArgs)=>engine.Log("进程未处理异常；终止="+eventArgs.IsTerminating+"；"+eventArgs.ExceptionObject);
                        if(mode=="--restore"){engine.Config.Auto=false;engine.Save();engine.RestoreAll();return 0;}
                        using(var form=new MainForm(engine,false,show,restore,auto)) {
                            if(mode=="--auto"){form.EnableAuto();form.Shown+=(s,e)=>form.Hide();}
                            if(mode=="--normal")form.Shown+=(s,e)=>form.StartNormal();
                            if(mode=="--ink")form.Shown+=(s,e)=>form.StartInk();
                            Application.Run(form);
                        }
                    }
                }finally{mutex.ReleaseMutex();}
            }
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"EInkDock",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
}
}

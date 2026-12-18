using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace InkAssistant {
// ABI identifiers and method order describe Windows' existing theme COM
// service. This is an undocumented Windows interface, isolated here and
// verified on the target Windows 10 22H2 x64 installation. No binary patches,
// theme-signature bypass, DLL injection, settings-window closure, or UI input.
internal static class SilentTheme {
    [ComImport,Guid("c1e8c83e-845d-4d95-81db-e283fdffc000"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Catalog {
        void Init(uint flags);
        void InitAsync(IntPtr parent,int reserved);
        void Refresh();
        void RefreshAsync(IntPtr parent,int reserved);
        void RefreshComplete();
        void GetThemeCount(out int count);
        void GetTheme(int index,[MarshalAs(UnmanagedType.Interface)]out object theme);
        void IsThemeDisabled(int index,out int disabled);
        void GetCurrentTheme(out int index);
        void SetCurrentTheme(IntPtr parent,int index,int apply,uint appearanceFlags,uint packFlags);
        void GetCustomTheme(out int index);
        void GetDefaultTheme(out int index);
        void CreateThemePack(IntPtr parent,[MarshalAs(UnmanagedType.LPWStr)]string file,uint flags);
        void CloneAndSetCurrentTheme(IntPtr parent,[MarshalAs(UnmanagedType.LPWStr)]string file,[MarshalAs(UnmanagedType.LPWStr)]out string result);
        void InstallThemePack(IntPtr parent,[MarshalAs(UnmanagedType.LPWStr)]string file,int reserved,uint flags,[MarshalAs(UnmanagedType.LPWStr)]out string result,[MarshalAs(UnmanagedType.Interface)]out object theme);
        void DeleteTheme([MarshalAs(UnmanagedType.LPWStr)]string file);
        void OpenTheme(IntPtr parent,[MarshalAs(UnmanagedType.LPWStr)]string file,uint flags);
        void AddAndSelectTheme(IntPtr parent,[MarshalAs(UnmanagedType.LPWStr)]string file,uint appearanceFlags,uint packFlags);
    }
    public static int AppliedCount {get;private set;}
    public static void Apply(string file) {
        if(!ThemeRecovery.IsStandardAeroTheme(file))
            throw new InvalidOperationException("普通屏主题不是经过核对的标准 Aero，未应用。");
        ApplyFile(file);
    }
    public static void ApplyHighContrast(string file) {
        if(!ThemeRecovery.IsHighContrastWhiteTheme(file))
            throw new InvalidOperationException("高对比主题不是经过核对的系统高对比白色（AeroLite），未应用。");
        ApplyFile(file);
    }
    static void ApplyFile(string file) {
        if(IntPtr.Size!=8 || Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA)
            throw new InvalidOperationException("后台主题切换需要 64 位 STA 线程；没有打开系统设置。");
        object instance=null;
        try {
            instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9324da94-50ec-4a14-a770-e90ca03e7c8f")));
            var manager=(Catalog)instance;manager.Init(0);
            // Preserve wallpaper, cursors, desktop icons, sounds and screensaver.
            // Silent pack flag: suppress theme UI and theme-change sounds.
            // Do not use OpenTheme: some Windows versions ignore its silent flag.
            manager.AddAndSelectTheme(IntPtr.Zero,Path.GetFullPath(file),0x37,4);
            AppliedCount++;
        }catch(COMException error) {
            // Deliberately no ShellExecute fallback: never trade the quiet
            // automatic switch for a visible Settings window on failure.
            throw new InvalidOperationException("后台主题切换未完成（"+error.ErrorCode.ToString("X8")+"），恢复备份已保留；没有打开系统设置。",error);
        }finally{if(instance!=null && Marshal.IsComObject(instance))Marshal.FinalReleaseComObject(instance);}
    }
}
}

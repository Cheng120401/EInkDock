using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace InkAssistant {
public class FontSnapshot {
    public bool Available;
    public bool Enabled;
    public uint Type;
    public uint Contrast;
}

// Per-mode font rendering tuning for B&W e-ink:
// Switches DirectWrite/Win32 FontSmoothingType from RGB ClearType (2) to
// standard grayscale (1) and raises FontSmoothingContrast to 2200 while
// preserving the user's overall FontSmoothing on/off choice. Fully restored
// when returning to the normal color display.
public static class InkFontRendering {
    const uint SPI_GETFONTSMOOTHING=0x004A;
    const uint SPI_SETFONTSMOOTHING=0x004B;
    const uint SPI_GETFONTSMOOTHINGTYPE=0x200A;
    const uint SPI_SETFONTSMOOTHINGTYPE=0x200B;
    const uint SPI_GETFONTSMOOTHINGCONTRAST=0x200C;
    const uint SPI_SETFONTSMOOTHINGCONTRAST=0x200D;
    const uint FE_FONTSMOOTHINGSTANDARD=1;
    const uint INK_CONTRAST=2200;

    [DllImport("user32.dll",SetLastError=true)] static extern bool SystemParametersInfo(uint action,uint param,ref bool value,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SystemParametersInfo(uint action,uint param,ref uint value,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SystemParametersInfo(uint action,uint param,IntPtr value,uint flags);

    public static FontSnapshot Capture() {
        bool enabled=false;uint type=0,contrast=0;
        if(!SystemParametersInfo(SPI_GETFONTSMOOTHING,0,ref enabled,0))return new FontSnapshot();
        if(!SystemParametersInfo(SPI_GETFONTSMOOTHINGTYPE,0,ref type,0))return new FontSnapshot();
        if(!SystemParametersInfo(SPI_GETFONTSMOOTHINGCONTRAST,0,ref contrast,0))contrast=1200;
        return new FontSnapshot{Available=true,Enabled=enabled,Type=type,Contrast=contrast};
    }
    public static bool Same(FontSnapshot a,FontSnapshot b) {
        if(a==null || !a.Available)return true;
        if(b==null || !b.Available)return false;
        return a.Enabled==b.Enabled && a.Type==b.Type && a.Contrast==b.Contrast;
    }
    public static void ApplyInk(FontSnapshot original) {
        if(original==null || !original.Available)return;
        // Write with SPIF_UPDATEINIFILE (1); caller's coalesced Broadcast notifies apps.
        Native.Check(SystemParametersInfo(SPI_SETFONTSMOOTHINGTYPE,0,new IntPtr((int)FE_FONTSMOOTHINGSTANDARD),1),"切换灰度字体平滑");
        Native.Check(SystemParametersInfo(SPI_SETFONTSMOOTHINGCONTRAST,0,new IntPtr((int)INK_CONTRAST),1),"增强墨水屏字体对比度");
    }
    public static void Restore(FontSnapshot original) {
        if(original==null || !original.Available)return;
        var now=Capture();
        if(Same(original,now))return;
        if(original.Type!=0)
            Native.Check(SystemParametersInfo(SPI_SETFONTSMOOTHINGTYPE,0,new IntPtr(unchecked((int)original.Type)),1),"恢复字体平滑类型");
        if(original.Contrast>=1000 && original.Contrast<=2200)
            Native.Check(SystemParametersInfo(SPI_SETFONTSMOOTHINGCONTRAST,0,new IntPtr(unchecked((int)original.Contrast)),1),"恢复字体平滑对比度");
        if(now.Enabled!=original.Enabled)
            Native.Check(SystemParametersInfo(SPI_SETFONTSMOOTHING,original.Enabled?1u:0u,IntPtr.Zero,1),"恢复字体平滑开关");
    }
}

// Software anti-ghosting flash (pure black -> pure white) strictly bounded to
// the active target E-Ink monitor. Non-blocking, click-through, no-activate.
public static class GhostFlush {
    static bool active;
    sealed class FlashForm : Form {
        public FlashForm(Rectangle bounds) {
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            Bounds=bounds;
            TopMost=true;
            BackColor=Color.Black;
            DoubleBuffered=true;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {
                var cp=base.CreateParams;
                // WS_EX_TOPMOST (0x8) | WS_EX_TRANSPARENT (0x20) | WS_EX_TOOLWINDOW (0x80) | WS_EX_NOACTIVATE (0x08000000)
                cp.ExStyle|=0x080000A8;
                return cp;
            }
        }
    }
    public static bool TryFindTargetBounds(string token,bool allowPrimaryFallback,out Rectangle bounds) {
        bounds=Rectangle.Empty;
        try {
            var dasung=Scaling.Monitors(token).FirstOrDefault(m=>m.Dasung);
            if(dasung!=null) {
                var screen=Screen.AllScreens.FirstOrDefault(s=>String.Equals(s.DeviceName,dasung.Device,StringComparison.OrdinalIgnoreCase));
                if(screen!=null){bounds=screen.Bounds;return true;}
            }
        }catch{}
        if(allowPrimaryFallback && Screen.PrimaryScreen!=null){bounds=Screen.PrimaryScreen.Bounds;return true;}
        return false;
    }
    public static bool Trigger(string token,bool allowPrimaryFallback,out string message) {
        message="";
        if(active){message=I18n.IsEnglish?"Ghosting flush is already running...":"正在执行清残影刷新…";return false;}
        Rectangle bounds;
        if(!TryFindTargetBounds(token,allowPrimaryFallback,out bounds)) {
            message=I18n.IsEnglish?"No active target E-Ink display detected; flush skipped.":"未检测到启用中的目标墨水屏，未触发清残影刷新。";
            return false;
        }
        active=true;
        var form=new FlashForm(bounds);
        int step=0;
        var timer=new Timer{Interval=110};
        timer.Tick+=(s,e)=>{
            step++;
            if(step==1){form.BackColor=Color.White;form.Refresh();}
            else {
                timer.Stop();timer.Dispose();
                try{form.Close();form.Dispose();}catch{}
                active=false;
            }
        };
        form.Show();form.Refresh();timer.Start();
        message=I18n.IsEnglish?"Triggered E-Ink anti-ghosting flash (Black -> White)":"已触发清残影全刷（黑→白）";
        return true;
    }
}

// Win32 global hotkeys (no administrator rights required).
public sealed class GlobalHotkeys : IDisposable {
    public const int WM_HOTKEY=0x0312;
    public const int IdToggleMode=1;
    public const int IdToggleProfile=2;
    public const int IdCycleContrast=3;
    public const int IdGhostFlush=4;
    public const int IdCycleEyeCare=5;
    const uint MOD_ALT=0x0001;
    const uint MOD_CONTROL=0x0002;
    const uint MOD_NOREPEAT=0x4000;

    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint fsModifiers,uint vk);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UnregisterHotKey(IntPtr hWnd,int id);

    IntPtr handle;
    readonly List<int> registered=new List<int>();

    public List<string> Register(IntPtr hwnd) {
        Unregister();
        handle=hwnd;
        var skipped=new List<string>();
        if(handle==IntPtr.Zero)return skipped;
        TryAdd(IdToggleMode,(uint)Keys.I,"Ctrl+Alt+I",skipped);
        TryAdd(IdToggleProfile,(uint)Keys.C,"Ctrl+Alt+C",skipped);
        TryAdd(IdCycleContrast,(uint)Keys.G,"Ctrl+Alt+G",skipped);
        TryAdd(IdGhostFlush,(uint)Keys.R,"Ctrl+Alt+R",skipped);
        TryAdd(IdCycleEyeCare,(uint)Keys.E,"Ctrl+Alt+E",skipped);
        return skipped;
    }
    void TryAdd(int id,uint vk,string label,List<string> skipped) {
        if(RegisterHotKey(handle,id,MOD_CONTROL|MOD_ALT|MOD_NOREPEAT,vk))registered.Add(id);
        else skipped.Add(label);
    }
    public void Unregister() {
        if(handle!=IntPtr.Zero) {
            foreach(int id in registered)try{UnregisterHotKey(handle,id);}catch{}
        }
        registered.Clear();handle=IntPtr.Zero;
    }
    public void Dispose(){Unregister();}
}
}

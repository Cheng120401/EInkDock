using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace InkAssistant {
// Normal-screen eye-care subsystem (color matrix filter, per-monitor click-through
// software dimmer, WMI/DDC-CI hardware brightness linkage, and time-of-day schedule).
// Strictly applies only in Normal screen mode and never targets the DASUNG e-ink display.
//
// Open-source MIT references (see THIRD-PARTY-NOTICES.txt):
// - Magnification API color matrix structure: depoledna/RedLightForWindows (MIT)
//   with Microsoft Learn row-vector MAGCOLOREFFECT convention.
// - Click-through capture-excluded dimmer overlay: ced2711/extra-dim Overlay.cs (MIT).
// - WMI + Dxva2 DDC/CI monitor brightness: emoacht/Monitorian MSMonitor.cs / MonitorConfiguration.cs (MIT).
// - Sunrise/sunset cosine/sine transition curve: Tyrrrz/LightBulb Cycle.cs (MIT).

public sealed class EyeCareStyle {
    public float Saturation;
    public float GainR, GainG, GainB;
    public float BlackR, BlackG, BlackB;

    public static readonly EyeCareStyle Identity = new EyeCareStyle {
        Saturation = 1f, GainR = 1f, GainG = 1f, GainB = 1f, BlackR = 0f, BlackG = 0f, BlackB = 0f
    };

    public bool IsIdentity {
        get {
            return Math.Abs(Saturation - 1f) < 0.001f
                && Math.Abs(GainR - 1f) < 0.001f && Math.Abs(GainG - 1f) < 0.001f && Math.Abs(GainB - 1f) < 0.001f
                && Math.Abs(BlackR) < 0.001f && Math.Abs(BlackG) < 0.001f && Math.Abs(BlackB) < 0.001f;
        }
    }

    public static EyeCareStyle Lerp(EyeCareStyle a, EyeCareStyle b, double t) {
        if(a == null) a = Identity;
        if(b == null) b = Identity;
        float k = (float)Math.Max(0.0, Math.Min(1.0, t));
        return new EyeCareStyle {
            Saturation = a.Saturation + (b.Saturation - a.Saturation) * k,
            GainR = a.GainR + (b.GainR - a.GainR) * k,
            GainG = a.GainG + (b.GainG - a.GainG) * k,
            GainB = a.GainB + (b.GainB - a.GainB) * k,
            BlackR = a.BlackR + (b.BlackR - a.BlackR) * k,
            BlackG = a.BlackG + (b.BlackG - a.BlackG) * k,
            BlackB = a.BlackB + (b.BlackB - a.BlackB) * k
        };
    }

    // Builds a 5x5 row-vector MAGCOLOREFFECT matrix: [R_in, G_in, B_in, A_in, 1] * M.
    // Rec. 709 luminance weights (0.2126, 0.7152, 0.0722) preserve perceptual brightness
    // when desaturating, followed by per-channel gain and gentle black-point offset.
    public float[] BuildMatrix() {
        const float lr = 0.2126f;
        const float lg = 0.7152f;
        const float lb = 0.0722f;
        float s = Math.Max(0f, Math.Min(1f, Saturation));
        float inv = 1f - s;
        float gr = Math.Max(0.2f, Math.Min(1f, GainR));
        float gg = Math.Max(0.2f, Math.Min(1f, GainG));
        float gb = Math.Max(0.2f, Math.Min(1f, GainB));
        float br = Math.Max(0f, Math.Min(0.1f, BlackR));
        float bg = Math.Max(0f, Math.Min(0.1f, BlackG));
        float bb = Math.Max(0f, Math.Min(0.1f, BlackB));
        if(gr + br > 1f) br = 1f - gr;
        if(gg + bg > 1f) bg = 1f - gg;
        if(gb + bb > 1f) bb = 1f - gb;
        return new float[] {
            (lr * inv + s) * gr, lr * inv * gg,       lr * inv * gb,       0f, 0f,
            lg * inv * gr,       (lg * inv + s) * gg, lg * inv * gb,       0f, 0f,
            lb * inv * gr,       lb * inv * gg,       (lb * inv + s) * gb, 0f, 0f,
            0f,                  0f,                  0f,                  1f, 0f,
            br,                  bg,                  bb,                  0f, 1f
        };
    }

    public string Signature() {
        return Math.Round(Saturation, 3) + "|" + Math.Round(GainR, 3) + "|" + Math.Round(GainG, 3) + "|" + Math.Round(GainB, 3)
            + "|" + Math.Round(BlackR, 3) + "|" + Math.Round(BlackG, 3) + "|" + Math.Round(BlackB, 3);
    }
}

public static class EyeCarePreset {
    public static readonly string[] All = { "Off", "Soft", "Paper", "Green", "Night" };
    public const int MaxDimPercent = 75;
    public const int MinHardwareBrightness = 10;
    public const int MaxHardwareBrightness = 100;

    public static bool Allowed(string id) {
        return !String.IsNullOrEmpty(id) && All.Contains(id);
    }

    public static string Label(string id) {
        switch(id) {
            case "Soft": return "办公柔光";
            case "Paper": return "纸感阅读";
            case "Green": return "护眼微绿";
            case "Night": return "深夜极暗";
            default: return "关闭";
        }
    }

    public static int DefaultDim(string id) {
        switch(id) {
            case "Soft": return 6;
            case "Paper": return 10;
            case "Green": return 8;
            case "Night": return 28;
            default: return 0;
        }
    }

    public static int DefaultBrightness(string id) {
        switch(id) {
            case "Soft": return 68;
            case "Paper": return 58;
            case "Green": return 62;
            case "Night": return 32;
            default: return 70;
        }
    }

    public static EyeCareStyle StyleOf(string id) {
        switch(id) {
            case "Soft":
                return new EyeCareStyle {
                    Saturation = 0.88f, GainR = 0.94f, GainG = 0.92f, GainB = 0.87f,
                    BlackR = 0.005f, BlackG = 0.005f, BlackB = 0.004f
                };
            case "Paper":
                return new EyeCareStyle {
                    Saturation = 0.28f, GainR = 0.90f, GainG = 0.87f, GainB = 0.78f,
                    BlackR = 0.018f, BlackG = 0.017f, BlackB = 0.014f
                };
            case "Green":
                return new EyeCareStyle {
                    Saturation = 0.82f, GainR = 0.86f, GainG = 0.93f, GainB = 0.84f,
                    BlackR = 0.005f, BlackG = 0.008f, BlackB = 0.005f
                };
            case "Night":
                return new EyeCareStyle {
                    Saturation = 0.72f, GainR = 0.84f, GainG = 0.73f, GainB = 0.56f,
                    BlackR = 0f, BlackG = 0f, BlackB = 0f
                };
            default:
                return EyeCareStyle.Identity;
        }
    }
}

public static class EyeCareSchedule {
    public static readonly string[] Modes = { "Standard", "Early", "Late" };
    public const double TransitionMinutes = 60.0;

    public static bool Allowed(string mode) {
        return !String.IsNullOrEmpty(mode) && Modes.Contains(mode);
    }

    public static string Label(string mode) {
        switch(mode) {
            case "Early": return "早休 07:00–19:00";
            case "Late": return "晚睡 08:00–22:00";
            default: return "标准 07:00–20:00";
        }
    }

    public static void Bounds(string mode, out int dayHour, out int nightHour) {
        switch(mode) {
            case "Early": dayHour = 7; nightHour = 19; return;
            case "Late": dayHour = 8; nightHour = 22; return;
            default: dayHour = 7; nightHour = 20; return;
        }
    }

    // Smooth sunrise (cosine) and sunset (sine) curve in [0.0 (day), 1.0 (night)].
    // Follows Tyrrrz/LightBulb Cycle.cs trigonometric interpolation (MIT).
    public static double NightFactor(string mode, DateTime localTime) {
        int dayHour, nightHour;
        Bounds(mode, out dayHour, out nightHour);
        double half = TransitionMinutes / 2.0;
        double sunriseStart = dayHour * 60.0 - half;
        double sunriseEnd = dayHour * 60.0 + half;
        double sunsetStart = nightHour * 60.0 - half;
        double sunsetEnd = nightHour * 60.0 + half;
        double m = localTime.TimeOfDay.TotalMinutes;
        if(m >= sunriseStart && m < sunriseEnd) {
            double progress = (m - sunriseStart) / TransitionMinutes;
            return Math.Max(0.0, Math.Min(1.0, Math.Cos(progress * Math.PI / 2.0)));
        }
        if(m >= sunsetStart && m < sunsetEnd) {
            double progress = (m - sunsetStart) / TransitionMinutes;
            return Math.Max(0.0, Math.Min(1.0, Math.Sin(progress * Math.PI / 2.0)));
        }
        if(m >= sunriseEnd && m < sunsetStart) return 0.0;
        return 1.0;
    }
}

public sealed class EyeCarePlan {
    public bool Active;
    public bool Scheduled;
    public double NightFactor;
    public EyeCareStyle Style = EyeCareStyle.Identity;
    public int DimPercent;
    public bool ControlHardwareBrightness;
    public int TargetHardwareBrightness;
    public bool OverrideWarmth;
    public int TargetWarmth;
    public string Summary = "关闭";

    public static EyeCarePlan Compute(Preferences config, DateTime localNow) {
        if(config == null) return new EyeCarePlan();
        string preset = EyeCarePreset.Allowed(config.EyeCarePreset) ? config.EyeCarePreset : "Off";
        int dim = Math.Max(0, Math.Min(EyeCarePreset.MaxDimPercent, config.EyeCareDim));
        int hw = Math.Max(EyeCarePreset.MinHardwareBrightness, Math.Min(EyeCarePreset.MaxHardwareBrightness, config.EyeCareBrightness));
        int warm = Math.Max(0, Math.Min(100, config.WarmStrength));

        if(!config.EyeCareSchedule) {
            bool active = preset != "Off" || dim > 0;
            string summary = preset != "Off" ? EyeCarePreset.Label(preset) : (dim > 0 ? "仅软件压暗" : "关闭");
            return new EyeCarePlan {
                Active = active,
                Scheduled = false,
                NightFactor = 0.0,
                Style = EyeCarePreset.StyleOf(preset),
                DimPercent = dim,
                ControlHardwareBrightness = config.EyeCareHwBrightness && active,
                TargetHardwareBrightness = hw,
                OverrideWarmth = false,
                TargetWarmth = warm,
                Summary = summary
            };
        }

        string mode = EyeCareSchedule.Allowed(config.EyeCareScheduleMode) ? config.EyeCareScheduleMode : "Standard";
        double nf = EyeCareSchedule.NightFactor(mode, localNow);
        string dayPreset = (preset == "Paper" || preset == "Green") ? preset : "Soft";
        EyeCareStyle style = EyeCareStyle.Lerp(EyeCarePreset.StyleOf(dayPreset), EyeCarePreset.StyleOf("Night"), nf);
        int dayDim = 0;
        int nightDim = Math.Max(EyeCarePreset.DefaultDim("Night"), dim);
        int effDim = (int)Math.Round(dayDim + (nightDim - dayDim) * nf);
        int dayHw = Math.Max(68, hw);
        int nightHw = Math.Min(35, hw);
        int effHw = (int)Math.Round(dayHw + (nightHw - dayHw) * nf);
        int dayWarm = Math.Min(warm, 32);
        int nightWarm = Math.Max(warm, 72);
        int effWarm = (int)Math.Round(dayWarm + (nightWarm - dayWarm) * nf);

        string phase;
        if(nf <= 0.01) phase = "分时段 · 白天(" + EyeCarePreset.Label(dayPreset) + ")";
        else if(nf >= 0.99) phase = "分时段 · 夜间(深夜极暗)";
        else phase = "分时段 · 过渡 " + (int)Math.Round(nf * 100.0) + "%";

        return new EyeCarePlan {
            Active = true,
            Scheduled = true,
            NightFactor = nf,
            Style = style,
            DimPercent = Math.Max(0, Math.Min(EyeCarePreset.MaxDimPercent, effDim)),
            ControlHardwareBrightness = config.EyeCareHwBrightness,
            TargetHardwareBrightness = Math.Max(EyeCarePreset.MinHardwareBrightness, Math.Min(EyeCarePreset.MaxHardwareBrightness, effHw)),
            OverrideWarmth = config.WarmNormal,
            TargetWarmth = Math.Max(0, Math.Min(100, effWarm)),
            Summary = phase
        };
    }
}

public interface IEyeCareFilter : IDisposable {
    bool Apply(EyeCareStyle style, out string error);
    void Reset();
}

// Applies full-screen 5x5 color matrices via Magnification.dll without touching
// GDI gamma ramps, so it composes cleanly alongside Windows Night Light.
public sealed class WindowsMagnificationFilter : IEyeCareFilter {
    [StructLayout(LayoutKind.Sequential)]
    struct MagColorEffect {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
        public float[] Transform;
    }

    [DllImport("Magnification.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool MagInitialize();

    [DllImport("Magnification.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool MagUninitialize();

    [DllImport("Magnification.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool MagSetFullscreenColorEffect(ref MagColorEffect pEffect);

    bool initialized;
    string lastSignature;

    public bool Apply(EyeCareStyle style, out string error) {
        error = "";
        if(style == null || style.IsIdentity) {
            Reset();
            return true;
        }
        string sig = style.Signature();
        if(initialized && sig == lastSignature) return true;
        try {
            if(!initialized) {
                if(!MagInitialize()) {
                    error = "Magnification 初始化失败（代码 " + Marshal.GetLastWin32Error() + "）";
                    return false;
                }
                initialized = true;
            }
            var effect = new MagColorEffect { Transform = style.BuildMatrix() };
            if(!MagSetFullscreenColorEffect(ref effect)) {
                error = "色彩滤镜应用失败（代码 " + Marshal.GetLastWin32Error() + "）";
                return false;
            }
            lastSignature = sig;
            return true;
        } catch(Exception ex) {
            error = "色彩滤镜不可用：" + ex.Message;
            return false;
        }
    }

    public void Reset() {
        lastSignature = null;
        if(!initialized) return;
        try {
            var id = new MagColorEffect { Transform = EyeCareStyle.Identity.BuildMatrix() };
            MagSetFullscreenColorEffect(ref id);
        } catch {}
        try { MagUninitialize(); } catch {}
        initialized = false;
    }

    public void Dispose() { Reset(); }
}

public interface IScreenDimmer : IDisposable {
    void Apply(int dimPercent, string monitorToken);
    void Clear();
    void RefreshGeometry(string monitorToken);
}

// Per-display click-through black overlay adapted from ced2711/extra-dim (MIT).
// Uses WDA_EXCLUDEFROMCAPTURE so screenshots and screen sharing remain unaffected,
// and strictly skips any connected DASUNG e-ink display.
public sealed class WindowsScreenDimmer : IScreenDimmer {
    const int WS_EX_TOPMOST = 0x00000008;
    const int WS_EX_TRANSPARENT = 0x00000020;
    const int WS_EX_TOOLWINDOW = 0x00000080;
    const int WS_EX_LAYERED = 0x00080000;
    const int WS_EX_NOACTIVATE = 0x08000000;
    const uint LWA_ALPHA = 0x00000002;
    const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOACTIVATE = 0x0010;
    const uint SWP_NOOWNERZORDER = 0x0200;

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint dwAffinity);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    sealed class DimOverlayForm : Form {
        byte currentAlpha;
        public DimOverlayForm(Rectangle bounds) {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            BackColor = Color.Black;
            TopMost = true;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return cp;
            }
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            SetLayeredWindowAttributes(Handle, 0, currentAlpha, LWA_ALPHA);
            try { SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE); } catch {}
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg == 0x0084) { m.Result = new IntPtr(-1); return; } // WM_NCHITTEST -> HTTRANSPARENT
            if(m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }  // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            base.WndProc(ref m);
        }
        public void UpdateDim(Rectangle bounds, byte alpha) {
            if(Bounds != bounds) Bounds = bounds;
            currentAlpha = alpha;
            if(alpha == 0) {
                if(Visible) Hide();
                return;
            }
            if(!Visible) Show();
            SetLayeredWindowAttributes(Handle, 0, alpha, LWA_ALPHA);
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }
    }

    readonly Dictionary<string, DimOverlayForm> overlays = new Dictionary<string, DimOverlayForm>(StringComparer.OrdinalIgnoreCase);
    int lastDimPercent;

    static HashSet<string> FindDasungDevices(string monitorToken) {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try {
            foreach(var m in Scaling.Monitors(monitorToken)) {
                if(m.Dasung && !String.IsNullOrEmpty(m.Device)) set.Add(m.Device);
            }
        } catch {}
        return set;
    }

    public void Apply(int dimPercent, string monitorToken) {
        int clamped = Math.Max(0, Math.Min(EyeCarePreset.MaxDimPercent, dimPercent));
        lastDimPercent = clamped;
        if(clamped <= 0) {
            Clear();
            return;
        }
        byte alpha = (byte)Math.Round((clamped / 100.0) * 255.0);
        var dasung = FindDasungDevices(monitorToken);
        var activeDevices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var screen in Screen.AllScreens) {
            if(dasung.Contains(screen.DeviceName)) continue;
            activeDevices.Add(screen.DeviceName);
            DimOverlayForm form;
            if(!overlays.TryGetValue(screen.DeviceName, out form) || form.IsDisposed) {
                form = new DimOverlayForm(screen.Bounds);
                overlays[screen.DeviceName] = form;
            }
            form.UpdateDim(screen.Bounds, alpha);
        }
        var stale = overlays.Keys.Where(k => !activeDevices.Contains(k)).ToArray();
        foreach(string key in stale) {
            try { overlays[key].Close(); overlays[key].Dispose(); } catch {}
            overlays.Remove(key);
        }
    }

    public void RefreshGeometry(string monitorToken) {
        if(lastDimPercent > 0) Apply(lastDimPercent, monitorToken);
    }

    public void Clear() {
        lastDimPercent = 0;
        foreach(var kv in overlays.ToArray()) {
            try { kv.Value.Hide(); kv.Value.Close(); kv.Value.Dispose(); } catch {}
        }
        overlays.Clear();
    }

    public void Dispose() { Clear(); }
}

public class HardwareBrightnessEntry {
    public string Kind; // "WMI" or "DDC"
    public string Id;
    public string Name;
    public int Brightness;
}

public class HardwareBrightnessSnapshot {
    public int Version = 1;
    public string User;
    public string Created;
    public List<HardwareBrightnessEntry> Displays = new List<HardwareBrightnessEntry>();
}

public interface IHardwareBrightnessPlatform {
    List<HardwareBrightnessEntry> ReadAll(string monitorToken);
    bool SetBrightness(HardwareBrightnessEntry entry, int percent, string monitorToken);
}

// Hardware backlight control for normal displays via WMI (laptop internal panel)
// and Dxva2.dll DDC/CI (external monitors), adapted from emoacht/Monitorian (MIT).
// Strictly skips any DASUNG e-ink monitor.
public sealed class WindowsHardwareBrightness : IHardwareBrightnessPlatform {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PhysicalMonitor {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
    }

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint size, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyPhysicalMonitors(uint size, [In] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetMonitorBrightness(IntPtr hPhysicalMonitor, out uint min, out uint current, out uint max);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetMonitorBrightness(IntPtr hPhysicalMonitor, uint newBrightness);

    static bool MatchesDasung(string text, string monitorToken) {
        return MonitorMatch.Matches(text, monitorToken);
    }

    static string ExtractHardwareModel(string id) {
        if(String.IsNullOrEmpty(id)) return "";
        string[] parts = id.Split('\\');
        return parts.Length >= 2 ? parts[1] : "";
    }

    public List<HardwareBrightnessEntry> ReadAll(string monitorToken) {
        var result = new List<HardwareBrightnessEntry>();
        var wmiModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Internal laptop panels via WMI (root\wmi WmiMonitorBrightness)
        try {
            using(var searcher = new ManagementObjectSearcher(new ManagementScope(@"root\wmi"), new SelectQuery("WmiMonitorBrightness")))
            using(var instances = searcher.Get()) {
                foreach(ManagementObject obj in instances) {
                    using(obj) {
                        string instance = Convert.ToString(obj["InstanceName"]);
                        if(String.IsNullOrEmpty(instance) || MatchesDasung(instance, monitorToken)) continue;
                        int current = Convert.ToInt32(obj["CurrentBrightness"]);
                        string model = ExtractHardwareModel(instance);
                        if(!String.IsNullOrEmpty(model)) wmiModels.Add(model);
                        result.Add(new HardwareBrightnessEntry {
                            Kind = "WMI",
                            Id = instance,
                            Name = String.IsNullOrEmpty(model) ? "内屏" : "内屏(" + model + ")",
                            Brightness = current
                        });
                    }
                }
            }
        } catch {}

        // 2. External non-DASUNG monitors via DDC/CI (Dxva2.dll)
        try {
            foreach(var m in Scaling.Monitors(monitorToken)) {
                if(m.Dasung || m.Handle == IntPtr.Zero) continue;
                string model = ExtractHardwareModel(m.Id);
                if(!String.IsNullOrEmpty(model) && wmiModels.Contains(model)) continue;
                uint count;
                if(!GetNumberOfPhysicalMonitorsFromHMONITOR(m.Handle, out count) || count == 0) continue;
                var phys = new PhysicalMonitor[count];
                if(!GetPhysicalMonitorsFromHMONITOR(m.Handle, count, phys)) continue;
                try {
                    for(int i = 0; i < phys.Length; i++) {
                        uint min, cur, max;
                        if(GetMonitorBrightness(phys[i].Handle, out min, out cur, out max) && max > min) {
                            int pct = (int)Math.Round((cur - min) * 100.0 / (max - min));
                            result.Add(new HardwareBrightnessEntry {
                                Kind = "DDC",
                                Id = m.Id + "#" + i,
                                Name = String.IsNullOrEmpty(model) ? "外接屏" : "外接屏(" + model + ")",
                                Brightness = Math.Max(0, Math.Min(100, pct))
                            });
                        }
                    }
                } finally {
                    DestroyPhysicalMonitors(count, phys);
                }
            }
        } catch {}

        return result;
    }

    public bool SetBrightness(HardwareBrightnessEntry entry, int percent, string monitorToken) {
        if(entry == null || String.IsNullOrEmpty(entry.Id)) return false;
        if(MatchesDasung(entry.Id, monitorToken)) return false;
        int clamped = Math.Max(0, Math.Min(EyeCarePreset.MaxHardwareBrightness, percent));
        if(entry.Kind == "WMI") return SetWmi(entry.Id, clamped);
        if(entry.Kind == "DDC") return SetDdc(entry.Id, clamped, monitorToken);
        return false;
    }

    static bool SetWmi(string instanceName, int percent) {
        try {
            using(var searcher = new ManagementObjectSearcher(new ManagementScope(@"root\wmi"), new SelectQuery("WmiMonitorBrightnessMethods")))
            using(var instances = searcher.Get()) {
                foreach(ManagementObject obj in instances) {
                    using(obj) {
                        string name = Convert.ToString(obj["InstanceName"]);
                        if(String.Equals(name, instanceName, StringComparison.OrdinalIgnoreCase)) {
                            object ret = obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)percent });
                            return ret == null || Convert.ToUInt32(ret) == 0;
                        }
                    }
                }
            }
        } catch {}
        return false;
    }

    static bool SetDdc(string compositeId, int percent, string monitorToken) {
        int hash = compositeId.LastIndexOf('#');
        if(hash <= 0) return false;
        string monitorId = compositeId.Substring(0, hash);
        int index;
        if(!Int32.TryParse(compositeId.Substring(hash + 1), out index) || index < 0) return false;
        try {
            foreach(var m in Scaling.Monitors(monitorToken)) {
                if(m.Dasung || !String.Equals(m.Id, monitorId, StringComparison.OrdinalIgnoreCase)) continue;
                uint count;
                if(!GetNumberOfPhysicalMonitorsFromHMONITOR(m.Handle, out count) || index >= count) return false;
                var phys = new PhysicalMonitor[count];
                if(!GetPhysicalMonitorsFromHMONITOR(m.Handle, count, phys)) return false;
                try {
                    uint min, cur, max;
                    if(!GetMonitorBrightness(phys[index].Handle, out min, out cur, out max) || max <= min) return false;
                    uint raw = min + (uint)Math.Round((percent / 100.0) * (max - min));
                    return SetMonitorBrightness(phys[index].Handle, raw);
                } finally {
                    DestroyPhysicalMonitors(count, phys);
                }
            }
        } catch {}
        return false;
    }
}

// Durable restore-point wrapper for normal-screen hardware brightness, mirroring
// NightLightLink and DarkLink: captures before the first write and restores cleanly.
public sealed class HardwareBrightnessLink {
    readonly string folder, path;
    readonly IHardwareBrightnessPlatform platform;
    readonly object sync = new object();
    readonly bool supportsAsync;
    int workerState; // 0=idle, 1=running, 2=rerun
    bool pendingApply;
    int pendingTarget;
    string pendingToken = MonitorMatch.AutoToken;
    HardwareBrightnessSnapshot original;
    int? lastApplied;
    string lastDetail = "联动未启用";

    public bool Active { get { lock(sync) { return original != null; } } }
    public string StatusDetail { get { lock(sync) { return lastDetail; } } }

    public HardwareBrightnessLink(string folder, IHardwareBrightnessPlatform platform) {
        this.folder = folder;
        this.platform = platform;
        supportsAsync = platform is WindowsHardwareBrightness;
        path = Path.Combine(folder, "硬件亮度恢复.xml");
        if(File.Exists(path)) {
            original = XmlStore.Read<HardwareBrightnessSnapshot>(path);
            if(original == null || original.Version != 1 || original.User != WindowsPlatform.CurrentUser || original.Displays == null)
                throw new InvalidDataException("硬件亮度恢复备份无效或不属于当前用户。");
        }
    }

    public void ScheduleApply(int targetPercent, string monitorToken) {
        if(!supportsAsync) { Apply(targetPercent, monitorToken); return; }
        Enqueue(true, targetPercent, monitorToken);
    }

    public void ScheduleRestore(string monitorToken) {
        if(!supportsAsync) { Restore(monitorToken); return; }
        if(!Active) return;
        Enqueue(false, 0, monitorToken);
    }

    void Enqueue(bool isApply, int target, string token) {
        bool spawn = false;
        lock(sync) {
            pendingApply = isApply;
            pendingTarget = target;
            pendingToken = token ?? MonitorMatch.AutoToken;
            if(workerState == 0) { workerState = 1; spawn = true; }
            else workerState = 2;
        }
        if(!spawn) return;
        System.Threading.ThreadPool.QueueUserWorkItem(_ => {
            while(true) {
                bool doApply; int t; string tok;
                lock(sync) { doApply = pendingApply; t = pendingTarget; tok = pendingToken; }
                try {
                    if(doApply) Apply(t, tok);
                    else Restore(tok);
                } catch {}
                lock(sync) {
                    if(workerState == 2) { workerState = 1; continue; }
                    workerState = 0; break;
                }
            }
        });
    }

    public string Describe(string monitorToken) {
        try {
            var list = platform.ReadAll(monitorToken);
            if(list.Count == 0) return "未检测到可控背光";
            return String.Join(" · ", list.Select(d => d.Name + " " + d.Brightness + "%").ToArray());
        } catch {
            return "暂无法读取背光";
        }
    }

    public bool Apply(int targetPercent, string monitorToken) {
        lock(sync) {
            int clamped = Math.Max(EyeCarePreset.MinHardwareBrightness, Math.Min(EyeCarePreset.MaxHardwareBrightness, targetPercent));
            if(lastApplied.HasValue && lastApplied.Value == clamped && original != null) return true;
            var current = platform.ReadAll(monitorToken);
            if(current.Count == 0) {
                lastDetail = "未检测到可控背光";
                return false;
            }
            if(original == null) {
                var captured = new HardwareBrightnessSnapshot {
                    User = WindowsPlatform.CurrentUser,
                    Created = DateTime.Now.ToString("s"),
                    Displays = current
                };
                XmlStore.Write(path, captured);
                original = captured;
            }
            int applied = 0;
            foreach(var d in current) {
                if(platform.SetBrightness(d, clamped, monitorToken)) applied++;
            }
            if(applied > 0) {
                lastApplied = clamped;
                lastDetail = "已同步 " + clamped + "%（" + applied + "台普通屏）";
                return true;
            }
            lastDetail = "背光暂未响应，保持原亮度";
            return false;
        }
    }

    public void Restore(string monitorToken) {
        lock(sync) {
            lastApplied = null;
            if(original == null) { lastDetail = "原背光"; return; }
            var attached = platform.ReadAll(monitorToken);
            bool allRestored = true;
            foreach(var saved in original.Displays) {
                var match = attached.FirstOrDefault(a => a.Kind == saved.Kind && String.Equals(a.Id, saved.Id, StringComparison.OrdinalIgnoreCase));
                if(match != null) {
                    int target = Math.Max(0, Math.Min(EyeCarePreset.MaxHardwareBrightness, saved.Brightness));
                    if(!platform.SetBrightness(match, target, monitorToken)) allRestored = false;
                }
            }
            if(!allRestored) {
                lastDetail = "原背光尚未完全恢复，备份已保留";
                return;
            }
            if(File.Exists(path)) {
                string archive = Path.Combine(folder, "历史恢复点");
                Directory.CreateDirectory(archive);
                File.Move(path, Path.Combine(archive, "硬件亮度-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".xml"));
            }
            original = null;
            lastDetail = "已还原原背光";
        }
    }
}

// Coordinates normal-screen eye-care components (color matrix filter, software
// dimmer, hardware brightness linkage, and scheduled warmth handoff).
public sealed class EyeCareController : IDisposable {
    readonly IEyeCareFilter filter;
    readonly IScreenDimmer dimmer;
    readonly HardwareBrightnessLink brightness;
    readonly Func<DateTime> clock;
    bool suspendedForInk;
    string lastError = "";
    EyeCarePlan lastPlan = new EyeCarePlan();

    public EyeCarePlan LastPlan { get { return lastPlan; } }
    public string LastError { get { return lastError; } }
    public bool HardwareBrightnessActive { get { return brightness != null && brightness.Active; } }
    public string HardwareBrightnessDetail { get { return brightness != null ? brightness.StatusDetail : ""; } }

    public EyeCareController(IEyeCareFilter filter, IScreenDimmer dimmer, HardwareBrightnessLink brightness, Func<DateTime> clock = null) {
        this.filter = filter;
        this.dimmer = dimmer;
        this.brightness = brightness;
        this.clock = clock ?? (() => DateTime.Now);
    }

    public string DescribeHardware(string monitorToken) {
        return brightness != null ? brightness.Describe(monitorToken) : "硬件亮度未启用";
    }

    public EyeCarePlan ApplyForNormal(Preferences config) {
        suspendedForInk = false;
        lastError = "";
        var plan = EyeCarePlan.Compute(config, clock());
        lastPlan = plan;
        string token = config != null ? config.MonitorToken : MonitorMatch.AutoToken;

        if(filter != null) {
            string err;
            if(!filter.Apply(plan.Active ? plan.Style : EyeCareStyle.Identity, out err)) lastError = err;
        }
        if(dimmer != null) {
            if(plan.Active && plan.DimPercent > 0) dimmer.Apply(plan.DimPercent, token);
            else dimmer.Clear();
        }
        if(brightness != null) {
            if(plan.Active && plan.ControlHardwareBrightness) brightness.ScheduleApply(plan.TargetHardwareBrightness, token);
            else if(brightness.Active) brightness.ScheduleRestore(token);
        }
        return plan;
    }

    public void SuspendForInk(string monitorToken) {
        suspendedForInk = true;
        lastError = "";
        if(filter != null) filter.Reset();
        if(dimmer != null) dimmer.Clear();
        if(brightness != null && brightness.Active) brightness.ScheduleRestore(monitorToken);
    }

    public void RefreshDisplayGeometry(string monitorToken) {
        if(!suspendedForInk && dimmer != null) dimmer.RefreshGeometry(monitorToken);
    }

    public void RestoreAll(string monitorToken) {
        suspendedForInk = false;
        lastError = "";
        if(filter != null) filter.Reset();
        if(dimmer != null) dimmer.Clear();
        if(brightness != null) brightness.Restore(monitorToken);
    }

    public void Dispose() {
        if(filter != null) filter.Dispose();
        if(dimmer != null) dimmer.Dispose();
    }
}
}

using System;
using System.Collections.Generic;
using System.Globalization;

namespace InkAssistant {
// Lightweight zero-dependency localization supporting Auto / zh-CN / en-US.
public static class I18n {
    public const string Auto = "Auto";
    public const string Zh = "zh-CN";
    public const string En = "en-US";

    static string currentCode = DetectSystem();

    public static string CurrentCode { get { return currentCode; } }
    public static bool IsEnglish { get { return currentCode == En; } }

    public static string DetectSystem() {
        try {
            string name = CultureInfo.CurrentUICulture.Name ?? "";
            return name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? Zh : En;
        } catch {
            return En;
        }
    }

    public static void SetLanguage(string pref) {
        if(String.Equals(pref, Zh, StringComparison.OrdinalIgnoreCase)) currentCode = Zh;
        else if(String.Equals(pref, En, StringComparison.OrdinalIgnoreCase)) currentCode = En;
        else currentCode = DetectSystem();
    }

    public static bool Allowed(string pref) {
        return String.Equals(pref, Auto, StringComparison.OrdinalIgnoreCase) ||
               String.Equals(pref, Zh, StringComparison.OrdinalIgnoreCase) ||
               String.Equals(pref, En, StringComparison.OrdinalIgnoreCase);
    }

    static readonly Dictionary<string, string> ZhMap = new Dictionary<string, string> {
        { "app.title", "EInkDock" },
        { "tab.eink", "墨水屏" },
        { "tab.eyecare", "护眼" },
        { "tab.settings", "设置" },
        { "mode.eink", "墨水屏" },
        { "mode.normal", "普通屏" },
        { "mode.backup", "存在恢复备份" },
        { "mode.switching", "切换中…" },
        { "mode.auto", "自动" },
        { "mode.auto_hold", "自动（手动暂用）" },
        { "mode.manual", "手动" },
        { "btn.quit", "恢复并退出" },
        { "btn.apply", "应用" },
        { "btn.flush", "清残影" },
        { "btn.nightlight", "夜间设置" },
        { "btn.hide", "隐藏面板" },
        { "btn.help", "说明" },
        { "btn.refresh_monitors", "刷新" },
        { "cap.palette", "配色" },
        { "cap.scale", "墨水屏缩放" },
        { "cap.darken", "文字加黑" },
        { "cap.eyecare", "普通屏护眼" },
        { "cap.dimmer", "软件压暗" },
        { "cap.brightness", "硬件亮度" },
        { "cap.warmth", "暖色强度" },
        { "cap.schedule", "护眼时段" },
        { "cap.target_monitor", "目标墨水屏" },
        { "cap.switch_speed", "插拔响应" },
        { "cap.language", "界面语言" },
        { "profile.light", "浅色阅读" },
        { "profile.contrast", "黑白高对比" },
        { "contrast.off", "关闭" },
        { "contrast.medium", "适中" },
        { "contrast.strong", "增强" },
        { "contrast.sharp", "锐利" },
        { "contrast.solid", "浓黑" },
        { "eyecare.off", "关闭" },
        { "eyecare.soft", "柔光" },
        { "eyecare.paper", "纸感" },
        { "eyecare.green", "微绿" },
        { "eyecare.night", "深夜" },
        { "sched.standard", "标准 07:00–20:00" },
        { "sched.early", "早休 07:00–19:00" },
        { "sched.late", "晚睡 08:00–22:00" },
        { "speed.fast", "极速 (0.25s / 1.2s)" },
        { "speed.steady", "稳健 (0.8s / 3.0s)" },
        { "lang.auto", "跟随系统" },
        { "lang.zh", "简体中文" },
        { "lang.en", "English" },
        { "toggle.auto", "自动切换" },
        { "toggle.startup", "开机启动" },
        { "toggle.warm", "暖色联动" },
        { "toggle.dark", "普通屏深色" },
        { "toggle.crispfont", "清晰字体" },
        { "toggle.hwbright", "亮度联动" },
        { "toggle.schedule", "分时段护眼" },
        { "monitor.auto_option", "自动识别墨水屏" },
        { "monitor.connected", "墨水屏已连接" },
        { "monitor.disconnected", "未检测到墨水屏" },
        { "monitor.unknown", "显示器状态未知" },
        { "scope.light", "浅色记忆" },
        { "scope.contrast", "高对比记忆" },
        { "status.only_normal", "仅普通屏" },
        { "status.auto_curve", "自动曲线" },
        { "status.hw_off", "联动已关闭" },
        { "status.hw_target", "目标" },
        { "status.hw_standby", "待启用" },
        { "status.eyecare_paused", "（墨水屏已暂停）" },
        { "status.eyecare_limited", "滤镜受限" },
        { "status.night_off", "暖色：不联动" },
        { "status.night_wait", "暖色：待切换" },
        { "status.night_on", "暖色：开启" },
        { "status.night_ink", "暖色：关闭（墨水屏）" },
        { "status.night_auto", "暖色：自动" },
        { "tray.toggle", "打开/隐藏面板" },
        { "tray.eink", "墨水屏 (Ctrl+Alt+I)" },
        { "tray.normal", "普通屏 (Ctrl+Alt+I)" },
        { "tray.profile", "切换配色 (Ctrl+Alt+C)" },
        { "tray.eyecare", "普通屏护眼 (Ctrl+Alt+E)" },
        { "tray.schedule", "切换分时段护眼" },
        { "tray.flush", "清残影 (Ctrl+Alt+R)" },
        { "tray.enable_auto", "启用自动切换" },
        { "tray.quit", "恢复并退出" }
    };

    static readonly Dictionary<string, string> EnMap = new Dictionary<string, string> {
        { "app.title", "EInkDock" },
        { "tab.eink", "E-Ink" },
        { "tab.eyecare", "Eye Care" },
        { "tab.settings", "Settings" },
        { "mode.eink", "E-Ink" },
        { "mode.normal", "Normal" },
        { "mode.backup", "Backup Pending" },
        { "mode.switching", "Switching..." },
        { "mode.auto", "Auto" },
        { "mode.auto_hold", "Auto (Manual Hold)" },
        { "mode.manual", "Manual" },
        { "btn.quit", "Restore & Exit" },
        { "btn.apply", "Apply" },
        { "btn.flush", "Flush" },
        { "btn.nightlight", "Night Light" },
        { "btn.hide", "Hide" },
        { "btn.help", "Guide" },
        { "btn.refresh_monitors", "Refresh" },
        { "cap.palette", "Theme" },
        { "cap.scale", "E-Ink Scaling" },
        { "cap.darken", "Text Darken" },
        { "cap.eyecare", "LCD Eye Care" },
        { "cap.dimmer", "Software Dim" },
        { "cap.brightness", "Backlight" },
        { "cap.warmth", "Warmth" },
        { "cap.schedule", "Schedule" },
        { "cap.target_monitor", "Monitor" },
        { "cap.switch_speed", "Auto Speed" },
        { "cap.language", "Language" },
        { "profile.light", "Light Reading" },
        { "profile.contrast", "B&W High Contrast" },
        { "contrast.off", "Off" },
        { "contrast.medium", "Medium" },
        { "contrast.strong", "Strong" },
        { "contrast.sharp", "Sharp" },
        { "contrast.solid", "Solid" },
        { "eyecare.off", "Off" },
        { "eyecare.soft", "Soft" },
        { "eyecare.paper", "Paper" },
        { "eyecare.green", "Green" },
        { "eyecare.night", "Night" },
        { "sched.standard", "Standard 07:00–20:00" },
        { "sched.early", "Early 07:00–19:00" },
        { "sched.late", "Late 08:00–22:00" },
        { "speed.fast", "Fast (0.25s / 1.2s)" },
        { "speed.steady", "Steady (0.8s / 3.0s)" },
        { "lang.auto", "Follow System" },
        { "lang.zh", "简体中文" },
        { "lang.en", "English" },
        { "toggle.auto", "Auto Switch" },
        { "toggle.startup", "Start with Windows" },
        { "toggle.warm", "Sync Night Light" },
        { "toggle.dark", "Dark Mode on LCD" },
        { "toggle.crispfont", "Crisp Grayscale Font" },
        { "toggle.hwbright", "Sync Backlight" },
        { "toggle.schedule", "Scheduled Eye Care" },
        { "monitor.auto_option", "Auto-detect" },
        { "monitor.connected", "E-Ink Connected" },
        { "monitor.disconnected", "No E-Ink Active" },
        { "monitor.unknown", "Display Unknown" },
        { "scope.light", "Light Memory" },
        { "scope.contrast", "Contrast Memory" },
        { "status.only_normal", "LCD Only" },
        { "status.auto_curve", "Auto Curve" },
        { "status.hw_off", "Sync Off" },
        { "status.hw_target", "Target" },
        { "status.hw_standby", "Standby" },
        { "status.eyecare_paused", " (Paused on E-Ink)" },
        { "status.eyecare_limited", "Filter Limited" },
        { "status.night_off", "Warmth: Off" },
        { "status.night_wait", "Warmth: Pending" },
        { "status.night_on", "Warmth: On" },
        { "status.night_ink", "Warmth: Off (E-Ink)" },
        { "status.night_auto", "Warmth: Auto" },
        { "tray.toggle", "Show / Hide Panel" },
        { "tray.eink", "E-Ink Mode (Ctrl+Alt+I)" },
        { "tray.normal", "Normal Mode (Ctrl+Alt+I)" },
        { "tray.profile", "Switch Theme (Ctrl+Alt+C)" },
        { "tray.eyecare", "LCD Eye Care (Ctrl+Alt+E)" },
        { "tray.schedule", "Toggle Time Schedule" },
        { "tray.flush", "Flush Ghosting (Ctrl+Alt+R)" },
        { "tray.enable_auto", "Enable Auto Switch" },
        { "tray.quit", "Restore & Exit" }
    };

    public static string T(string key) {
        string val;
        if(IsEnglish && EnMap.TryGetValue(key, out val)) return val;
        if(ZhMap.TryGetValue(key, out val)) return val;
        return key;
    }

    public static string ContrastLabel(string level) {
        switch(level) {
            case "Medium": return T("contrast.medium");
            case "Strong": return T("contrast.strong");
            case "Sharp": return T("contrast.sharp");
            case "Solid": return T("contrast.solid");
            default: return T("contrast.off");
        }
    }

    public static string EyeCareLabel(string preset) {
        switch(preset) {
            case "Soft": return T("eyecare.soft");
            case "Paper": return T("eyecare.paper");
            case "Green": return T("eyecare.green");
            case "Night": return T("eyecare.night");
            default: return T("eyecare.off");
        }
    }

    public static string ScheduleLabel(string mode) {
        switch(mode) {
            case "Early": return T("sched.early");
            case "Late": return T("sched.late");
            default: return T("sched.standard");
        }
    }
}
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace InkAssistant {
// Unified multi-brand E-Ink monitor matcher supporting:
// - "AUTO": matches common external E-Ink monitors (DASUNG, BOOX Mira, Bigme, generic E-Ink EDIDs)
// - Explicit token (e.g. "DSC0535", "MIRA", or user-selected hardware ID segment)
public static class MonitorMatch {
    public const string AutoToken = "AUTO";

    static readonly string[] KnownAutoTokens = new[] {
        "DSC", "DASUNG", "PAPERLIKE",
        "MIRA", "BOOX", "ONYX", "ONX",
        "BIGME", "EINK", "E-INK", "MODOS"
    };

    public static bool IsAuto(string token) {
        return String.IsNullOrWhiteSpace(token) || String.Equals(token.Trim(), AutoToken, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Matches(string idOrName, string token) {
        if(String.IsNullOrEmpty(idOrName)) return false;
        if(IsAuto(token)) {
            foreach(string k in KnownAutoTokens) {
                if(idOrName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
        string trimmed = token.Trim();
        if(trimmed.IndexOf(',') >= 0) {
            foreach(string part in trimmed.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) {
                string p = part.Trim();
                if(p.Length > 0 && idOrName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
        return idOrName.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static string ExtractModelCode(string deviceId) {
        if(String.IsNullOrEmpty(deviceId)) return "";
        var m = Regex.Match(deviceId, @"MONITOR\\([^\\]+)\\", RegexOptions.IgnoreCase);
        if(m.Success) return m.Groups[1].Value;
        m = Regex.Match(deviceId, @"DISPLAY\\([^\\]+)\\", RegexOptions.IgnoreCase);
        if(m.Success) return m.Groups[1].Value;
        return deviceId;
    }

    public static List<MonitorOption> ListSelectableMonitors() {
        var list = new List<MonitorOption>();
        list.Add(new MonitorOption { Token = AutoToken, Label = I18n.T("monitor.auto_option") });
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try {
            foreach(var m in Native.Monitors()) {
                string code = ExtractModelCode(m.Id);
                if(String.IsNullOrEmpty(code) || !seen.Add(code)) continue;
                bool isKnown = Matches(m.Id + " " + m.Name, AutoToken);
                string tag = isKnown ? " [E-Ink]" : "";
                list.Add(new MonitorOption {
                    Token = code,
                    Label = code + tag + " (" + m.Device.Replace(@"\\.\", "") + ")"
                });
            }
        } catch {}
        return list;
    }
}

public sealed class MonitorOption {
    public string Token = "";
    public string Label = "";
    public override string ToString() { return Label; }
}
}

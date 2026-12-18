using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace InkAssistant {
public static class EyeCareVerification {
    sealed class FakePlatform : IPlatform {
        public Snapshot Capture() {
            var s = new Snapshot {
                User = WindowsPlatform.CurrentUser, HcFlags = 126, Scheme = "normal", Wallpaper = "",
                VisualStyle = ThemeRecovery.StandardAero, Colors = Enumerable.Repeat(0xFFFFFF, 31).ToArray(),
                HasDesktopBackground = true, DesktopBackground = 0xFFFFFF
            };
            for(int i = 0; i < 10; i++) s.Effects.Add(new Effect { Get = (uint)i, Set = (uint)(i + 1), Value = 1, Name = "e" + i });
            return s;
        }
        public void Apply(string profile, Snapshot original) {}
        public void Restore(Snapshot original) {}
        public void VerifyRestored(Snapshot original) {}
        public MonitorScan Scan(string token) { return new MonitorScan { Valid = true, Connected = false }; }
    }

    sealed class FakeFilter : IEyeCareFilter {
        public EyeCareStyle Current = EyeCareStyle.Identity;
        public int ApplyCount, ResetCount;
        public bool Apply(EyeCareStyle style, out string error) {
            error = "";
            ApplyCount++;
            Current = style ?? EyeCareStyle.Identity;
            return true;
        }
        public void Reset() { ResetCount++; Current = EyeCareStyle.Identity; }
        public void Dispose() { Reset(); }
    }

    sealed class FakeDimmer : IScreenDimmer {
        public int DimPercent;
        public string LastToken;
        public int ClearCount;
        public void Apply(int dimPercent, string monitorToken) { DimPercent = dimPercent; LastToken = monitorToken; }
        public void Clear() { ClearCount++; DimPercent = 0; }
        public void RefreshGeometry(string monitorToken) {}
        public void Dispose() { Clear(); }
    }

    sealed class FakeHardwareBrightness : IHardwareBrightnessPlatform {
        public List<HardwareBrightnessEntry> Displays = new List<HardwareBrightnessEntry>();
        public bool FailSet;
        public int SetCalls;
        public List<HardwareBrightnessEntry> ReadAll(string monitorToken) {
            return Displays.Select(d => new HardwareBrightnessEntry { Kind = d.Kind, Id = d.Id, Name = d.Name, Brightness = d.Brightness }).ToList();
        }
        public bool SetBrightness(HardwareBrightnessEntry entry, int percent, string monitorToken) {
            SetCalls++;
            if(FailSet) return false;
            var match = Displays.FirstOrDefault(d => d.Kind == entry.Kind && String.Equals(d.Id, entry.Id, StringComparison.OrdinalIgnoreCase));
            if(match == null) return false;
            match.Brightness = percent;
            return true;
        }
    }

    sealed class FakeNightLight : INightLightPlatform {
        byte[] data = new NightLightData { Enabled = true, Source = 1, Modified = 100, Transition = 100 }.Encode(true, 1, DateTime.UtcNow);
        public byte[] Read() { return data; }
        public void Set(bool enabled, int source) {
            var cur = NightLightData.Parse(data);
            data = cur.Encode(enabled, source, DateTime.UtcNow.AddSeconds(5));
        }
    }

    sealed class FakeWarmth : IWarmthPlatform {
        public int? LastStrength;
        public int Calls;
        public void SetStrength(int value) { LastStrength = value; Calls++; }
    }

    static void Check(bool ok, string message, List<string> log) {
        if(!ok) throw new Exception(message);
        log.Add("PASS: " + message);
    }

    static float[] MultiplyRow(float r, float g, float b, float[] m) {
        return new float[] {
            r * m[0] + g * m[5] + b * m[10] + m[20],
            r * m[1] + g * m[6] + b * m[11] + m[21],
            r * m[2] + g * m[7] + b * m[12] + m[22]
        };
    }

    public static int Run(string output) {
        Directory.CreateDirectory(output);
        var log = new List<string>();
        try {
            // 1. Color matrix math (Microsoft Learn row-vector MAGCOLOREFFECT convention)
            float[] id = EyeCareStyle.Identity.BuildMatrix();
            Check(id.Length == 25 && id[0] == 1f && id[6] == 1f && id[12] == 1f && id[18] == 1f && id[24] == 1f && id[1] == 0f,
                "Identity style generates exact 5x5 identity matrix", log);

            var gray = new EyeCareStyle { Saturation = 0f, GainR = 1f, GainG = 1f, GainB = 1f };
            float[] gm = gray.BuildMatrix();
            float[] redOut = MultiplyRow(1f, 0f, 0f, gm);
            float[] greenOut = MultiplyRow(0f, 1f, 0f, gm);
            float[] blueOut = MultiplyRow(0f, 0f, 1f, gm);
            Check(Math.Abs(redOut[0] - 0.2126f) < 0.001f && Math.Abs(redOut[0] - redOut[1]) < 0.001f && Math.Abs(redOut[1] - redOut[2]) < 0.001f,
                "Row-vector grayscale maps pure red to Rec.709 0.2126 neutral gray", log);
            Check(Math.Abs(greenOut[0] - 0.7152f) < 0.001f && Math.Abs(blueOut[0] - 0.0722f) < 0.001f,
                "Row-vector grayscale maps green (0.7152) and blue (0.0722) without matrix transpose error", log);

            foreach(string preset in EyeCarePreset.All) {
                float[] m = EyeCarePreset.StyleOf(preset).BuildMatrix();
                foreach(var sample in new[] { new[] { 0f, 0f, 0f }, new[] { 1f, 1f, 1f }, new[] { 1f, 0f, 0f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0f, 1f } }) {
                    float[] o = MultiplyRow(sample[0], sample[1], sample[2], m);
                    Check(o[0] >= -0.001f && o[0] <= 1.001f && o[1] >= -0.001f && o[1] <= 1.001f && o[2] >= -0.001f && o[2] <= 1.001f,
                        "Preset " + preset + " output stays bounded in [0,1]", log);
                }
            }
            float[] whiteGreen = MultiplyRow(1f, 1f, 1f, EyeCarePreset.StyleOf("Green").BuildMatrix());
            Check(whiteGreen[1] > whiteGreen[0] && whiteGreen[1] > whiteGreen[2], "Green preset produces gentle green-dominant white point", log);
            float[] whiteNight = MultiplyRow(1f, 1f, 1f, EyeCarePreset.StyleOf("Night").BuildMatrix());
            Check(whiteNight[0] > whiteNight[1] && whiteNight[1] > whiteNight[2] && whiteNight[2] < 0.65f, "Night preset strongly attenuates blue light", log);
            float[] paperRed = MultiplyRow(1f, 0f, 0f, EyeCarePreset.StyleOf("Paper").BuildMatrix());
            Check(paperRed[0] - paperRed[2] < 0.35f, "Paper preset compresses chroma saturation cleanly", log);

            // 2. Time-of-day cosine/sine schedule curve (LightBulb Cycle.cs)
            Check(EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 12, 0, 0)) == 0.0, "Standard schedule is 0.0 at noon", log);
            Check(EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 23, 30, 0)) == 1.0, "Standard schedule is 1.0 at late night", log);
            Check(EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 2, 0, 0)) == 1.0, "Standard schedule is 1.0 at 02:00", log);
            double srMid = EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 7, 0, 0));
            double ssMid = EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 20, 0, 0));
            Check(Math.Abs(srMid - Math.Cos(Math.PI / 4.0)) < 0.001 && Math.Abs(ssMid - Math.Sin(Math.PI / 4.0)) < 0.001,
                "Sunrise and sunset midpoints follow exact cosine/sine easing", log);
            double ss1 = EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 19, 40, 0));
            double ss2 = EyeCareSchedule.NightFactor("Standard", new DateTime(2026, 12, 8, 20, 15, 0));
            Check(ss1 > 0.0 && ss1 < ss2 && ss2 < 1.0, "Sunset transition increases monotonically", log);
            Check(EyeCareSchedule.NightFactor("Early", new DateTime(2026, 12, 8, 19, 40, 0)) == 1.0 &&
                  EyeCareSchedule.NightFactor("Late", new DateTime(2026, 12, 8, 20, 30, 0)) == 0.0,
                "Early (07-19) and Late (08-22) schedule windows apply distinct boundaries", log);

            // 3. Hardware brightness durable backup, restore, unplugged safety, and crash recovery
            string hwDir = Path.Combine(output, "hw-link");
            var fakeHw = new FakeHardwareBrightness();
            fakeHw.Displays.Add(new HardwareBrightnessEntry { Kind = "WMI", Id = @"DISPLAY\LCD0001\UID_0", Name = "Built-in LCD (LCD0001)", Brightness = 5 });
            fakeHw.Displays.Add(new HardwareBrightnessEntry { Kind = "DDC", Id = @"MONITOR\DEL4100\001#0", Name = "外接屏(DEL4100)", Brightness = 80 });
            var link = new HardwareBrightnessLink(hwDir, fakeHw);
            Check(link.Apply(45, "DSC0535") && link.Active && File.Exists(Path.Combine(hwDir, "硬件亮度恢复.xml")),
                "Hardware brightness writes durable backup before modifying displays", log);
            Check(fakeHw.Displays[0].Brightness == 45 && fakeHw.Displays[1].Brightness == 45,
                "Both WMI and DDC displays update to target brightness", log);
            // Simulate restart/crash recovery from saved backup
            var recoveredLink = new HardwareBrightnessLink(hwDir, fakeHw);
            Check(recoveredLink.Active, "Fresh HardwareBrightnessLink adopts persisted recovery backup", log);
            // Simulate external monitor unplugged before restore
            fakeHw.Displays.RemoveAt(1);
            recoveredLink.Restore("DSC0535");
            Check(!recoveredLink.Active && fakeHw.Displays[0].Brightness == 5 && !File.Exists(Path.Combine(hwDir, "硬件亮度恢复.xml")),
                "Restore recovers exact original brightness (including low 5%) and skips unplugged displays safely", log);

            // Failed restore retains backup
            var failLink = new HardwareBrightnessLink(Path.Combine(output, "hw-fail"), fakeHw);
            failLink.Apply(50, "DSC0535");
            fakeHw.FailSet = true;
            failLink.Restore("DSC0535");
            Check(failLink.Active && File.Exists(Path.Combine(output, "hw-fail", "硬件亮度恢复.xml")),
                "Failed hardware brightness restore keeps backup intact", log);
            fakeHw.FailSet = false;
            failLink.Restore("DSC0535");
            Check(!failLink.Active && fakeHw.Displays[0].Brightness == 5, "Retry restores brightness cleanly", log);

            // 4. Legacy 1.0.25 Preferences.xml backward compatibility
            string legacyDir = Path.Combine(output, "legacy-prefs");
            Directory.CreateDirectory(legacyDir);
            File.WriteAllText(Path.Combine(legacyDir, "偏好.xml"),
                "<?xml version=\"1.0\" encoding=\"utf-8\"?><Preferences><Version>1</Version><Auto>true</Auto><WarmNormal>true</WarmNormal><DarkNormal>true</DarkNormal><CrispInkFont>true</CrispInkFont><WarmStrength>60</WarmStrength><InkScale>175</InkScale><Profile>Contrast</Profile><TextContrast>Solid</TextContrast><ContrastTextLevel>Solid</ContrastTextLevel><LightTextLevel>Solid</LightTextLevel><MonitorToken>DSC0535</MonitorToken></Preferences>",
                Encoding.UTF8);
            var legacyEngine = new Engine(legacyDir, new FakePlatform());
            Check(legacyEngine.Config.EyeCarePreset == "Off" && legacyEngine.Config.EyeCareDim == 0 && legacyEngine.Config.EyeCareHwBrightness && legacyEngine.Config.EyeCareBrightness == 65 && !legacyEngine.Config.EyeCareSchedule && legacyEngine.Config.EyeCareScheduleMode == "Standard",
                "Legacy 1.0.25 Preferences.xml deserializes cleanly with safe EyeCare defaults", log);

            // 5. Full Engine + EyeCareController + NightLight + Schedule lifecycle
            string engDir = Path.Combine(output, "engine-flow");
            var fakeFilter = new FakeFilter();
            var fakeDimmer = new FakeDimmer();
            var engHw = new FakeHardwareBrightness();
            engHw.Displays.Add(new HardwareBrightnessEntry { Kind = "WMI", Id = @"DISPLAY\LCD0001\UID_0", Name = "Built-in LCD (LCD0001)", Brightness = 70 });
            var engHwLink = new HardwareBrightnessLink(engDir, engHw);
            DateTime simNow = new DateTime(2026, 12, 8, 14, 0, 0);
            long tickNow = 0;
            var controller = new EyeCareController(fakeFilter, fakeDimmer, engHwLink, () => simNow);
            var fakeWarmth = new FakeWarmth();
            var engine = new Engine(engDir, new FakePlatform(), new NightLightLink(engDir, new FakeNightLight()), null, fakeWarmth, () => tickNow, controller);
            engine.Config.WarmStrength = 60;
            engine.NormalMode();
            engine.SetEyeCarePreset("Paper");
            Check(!fakeFilter.Current.IsIdentity && fakeDimmer.DimPercent == 10 && engHw.Displays[0].Brightness == 58,
                "Paper preset applies matrix, 10% dimmer, and 58% hardware brightness in normal mode", log);

            // Switching to Ink mode suspends ALL normal-screen eye care immediately
            engine.Enable("Contrast");
            Check(fakeFilter.Current.IsIdentity && fakeDimmer.DimPercent == 0 && engHw.Displays[0].Brightness == 70,
                "Entering Ink mode resets color matrix, clears dimmer overlay, and restores hardware brightness", log);

            // Returning to Normal mode re-applies Eye Care automatically
            engine.NormalMode();
            Check(!fakeFilter.Current.IsIdentity && fakeDimmer.DimPercent == 10 && engHw.Displays[0].Brightness == 58,
                "Returning to Normal mode automatically re-applies Paper eye care", log);

            // Schedule mode daytime -> nighttime smooth adaptation without overwriting saved WarmStrength
            engine.SetEyeCareSchedule(true);
            Check(engine.Config.WarmStrength == 60 && fakeWarmth.LastStrength == 32 && fakeDimmer.DimPercent == 0 && engHw.Displays[0].Brightness == 68,
                "Scheduled daytime softens warmth to 32 without overwriting saved WarmStrength=60", log);
            simNow = new DateTime(2026, 12, 8, 22, 30, 0);
            tickNow = 30000;
            engine.MaintainEyeCare();
            Check(engine.Config.WarmStrength == 60 && fakeWarmth.LastStrength == 72 && fakeDimmer.DimPercent == 28 && engHw.Displays[0].Brightness == 35,
                "Scheduled nighttime smoothly raises warmth to 72, dimmer to 28%, and lowers brightness to 35%", log);

            // Turning preset Off turns schedule off and restores hardware brightness & saved warmth
            engine.SetEyeCarePreset("Off");
            Check(!engine.Config.EyeCareSchedule && fakeFilter.Current.IsIdentity && fakeDimmer.DimPercent == 0 && engHw.Displays[0].Brightness == 70 && fakeWarmth.LastStrength == 60,
                "Selecting Off disables schedule, resets filter/dimmer, and restores original brightness and warmth", log);

            // RestoreAll cleanly restores everything even from active preset
            engine.SetEyeCarePreset("Night");
            Check(fakeDimmer.DimPercent == 28 && engHw.Displays[0].Brightness == 32, "Night preset activates before RestoreAll test", log);
            engine.RestoreAll();
            Check(fakeFilter.Current.IsIdentity && fakeDimmer.DimPercent == 0 && engHw.Displays[0].Brightness == 70,
                "RestoreAll resets filter, clears dimmer, and restores original hardware brightness", log);

            // 6. Read-only live hardware probe (no writes)
            var liveDisplays = new WindowsHardwareBrightness().ReadAll("DSC0535");
            Check(liveDisplays.All(d => d.Id.IndexOf("DSC0535", StringComparison.OrdinalIgnoreCase) < 0),
                "Read-only hardware brightness probe succeeds (" + liveDisplays.Count + " non-DASUNG display(s)) and excludes DASUNG", log);

            File.WriteAllLines(Path.Combine(output, "eyecare-results.txt"), log.ToArray(), new UTF8Encoding(true));
            return 0;
        } catch(Exception ex) {
            log.Add("FAIL: " + ex);
            File.WriteAllLines(Path.Combine(output, "eyecare-results.txt"), log.ToArray(), new UTF8Encoding(true));
            return 1;
        }
    }
}
}

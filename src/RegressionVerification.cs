using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace InkAssistant {
public class LinkDiagnosis {
    public Snapshot Appearance;
    public byte[] NightSettings,NightState;
    public int Kelvin;
    public bool NightEnabled,Previewing;
    public string Scaling;
}
public static class RegressionVerification {
    static void Check(bool pass,string message,List<string> log){if(!pass)throw new Exception(message);log.Add("PASS: "+message);}
    static void RequireStopped() {
        try{using(var mutex=Mutex.OpenExisting("Local\\EInkDock-"+WindowsPlatform.CurrentUser))throw new IOException("请先退出运行中的 EInkDock。");}
        catch(WaitHandleCannotBeOpenedException){}
    }
    public static int Diagnose(string file) {
        byte[] settings=WindowsWarmth.Read(),state=new WindowsNightLight().Read();var parsed=InkAssistant.NightSettings.Parse(settings);
        XmlStore.Write(file,new LinkDiagnosis{Appearance=new WindowsPlatform().Capture(),NightSettings=settings,NightState=state,
            Kelvin=parsed.Kelvin,Previewing=parsed.Previewing,NightEnabled=NightLightData.Parse(state).Enabled,Scaling=Scaling.Describe("DSC0535")});return 0;
    }
    public static int Run(string output) {
        Directory.CreateDirectory(output);var log=new List<string>();
        try {
            var hold=new ManualModeHold();
            Check(hold.Allow(true),"Automatic selection works without manual override",log);
            hold.Begin(new MonitorScan{Valid=true,Connected=true});
            Check(!hold.Allow(true) && hold.Active,"Manual normal remains selected while the same cable is attached",log);
            Check(hold.Allow(false) && !hold.Active,"Confirmed cable change resumes automatic selection",log);
            hold.Begin(new MonitorScan{Valid=false});
            Check(!hold.Allow(false) && !hold.Allow(false),"Unknown connection on manual selection does not immediately override it",log);
            Check(hold.Allow(true),"Next confirmed connection change releases the hold",log);
            hold.Begin(new MonitorScan{Valid=true,Connected=true});hold.Reset();
            Check(hold.Allow(true),"Explicit enabling of automatic selection clears the hold",log);
            Check(new Preferences().InkScale==150,"Old preferences without an InkScale field default to 150 percent",log);
            byte[] raw=WindowsWarmth.Read();var original=NightSettings.Parse(raw);
            byte[] preview=original.WithPreview(true,DateTime.UtcNow);var active=NightSettings.Parse(preview);
            Check(active.Previewing && active.Kelvin==original.Kelvin,"Preview flag does not alter the stored temperature",log);
            var finished=NightSettings.Parse(active.WithPreview(false,DateTime.UtcNow));
            Check(!finished.Previewing,"Preview ends with its flag cleared",log);
            Check(finished.NonTemperatureFields().SequenceEqual(original.NonTemperatureFields()),"Preview round trip keeps schedule and unrelated settings byte for byte",log);
            var changed=NightSettings.Parse(active.WithKelvin(3400,DateTime.UtcNow));
            Check(changed.Previewing && changed.Kelvin==3400,"Temperature replacement preserves an existing preview field",log);
            Check(changed.Modified>active.Modified && finished.Modified>active.Modified,"Each preview step advances the settings timestamp",log);
            string absentToken="NONEXISTENT_MONITOR_TOKEN_XYZ";
            string beforeDesc=Scaling.Describe("DSC0535");
            string absentMsg;
            Check(Scaling.Capture(absentToken)==null,"Disconnected monitor token returns no scaling snapshot",log);
            Check(!Scaling.Apply(175,absentToken,out absentMsg),"Disconnected monitor token refuses any scaling or resolution write",log);
            Scaling.Restore(new ScaleSnapshot{MonitorId="MONITOR\\FAKE\\0001",Percent=125},absentToken);
            Check(Scaling.Describe("DSC0535")==beforeDesc,"Disconnected scaling calls leave current display resolution and DPI untouched",log);
            Check(new Preferences().TextContrast=="Off","Old preferences without TextContrast default to Off",log);
            var rOff=TextContrast.BuildRamp("Off");
            var rMed=TextContrast.BuildRamp("Medium");
            var rStr=TextContrast.BuildRamp("Strong");
            var rShp=TextContrast.BuildRamp("Sharp");
            var rSol=TextContrast.BuildRamp("Solid");
            Check(rOff[0]==0 && rOff[255]==65535 && rOff[128]>rMed[128] && rMed[128]>rStr[128] && rStr[128]>rShp[128] && rShp[128]>rSol[128],"Text contrast curves darken mid-tones monotonically across all levels",log);
            bool mono=true;
            foreach(var ramp in new[]{rOff,rMed,rStr,rShp,rSol})for(int i=1;i<256;i++)if(ramp[i]<ramp[i-1])mono=false;
            Check(mono,"All text contrast gamma ramps are strictly non-decreasing",log);
            string absentGammaMsg;
            Check(TextContrast.Capture(absentToken)==null,"Disconnected monitor returns no gamma snapshot",log);
            Check(!TextContrast.Apply("Strong",null,absentToken,out absentGammaMsg),"Disconnected monitor refuses gamma writes",log);
            TextContrast.Restore(new GammaSnapshot{MonitorId="MONITOR\\FAKE\\0001",RampBytes=TextContrast.Pack(rOff)},absentToken);
            var perProfile=new Preferences();
            Check(perProfile.ActiveTextContrast("Contrast")=="Off" && perProfile.ActiveTextContrast("Light")=="Strong","Contrast defaults to Off while Light defaults to Strong",log);
            perProfile.SetActiveTextContrast("Contrast","Medium");
            perProfile.SetActiveTextContrast("Light","Sharp");
            Check(perProfile.ActiveTextContrast("Contrast")=="Medium" && perProfile.ActiveTextContrast("Light")=="Sharp","Contrast and Light remember independent text-contrast levels",log);
            var fontSnap=InkFontRendering.Capture();
            Check(fontSnap.Available,"Font smoothing state can be captured via SPI",log);
            Check(!InkFontRendering.Same(fontSnap,new FontSnapshot{Available=true,Enabled=fontSnap.Enabled,Type=fontSnap.Type==1u?2u:1u,Contrast=fontSnap.Contrast}),"Font smoothing mismatch is detected accurately",log);
            File.WriteAllLines(Path.Combine(output,"regression-results.txt"),log.ToArray(),new UTF8Encoding(true));return 0;
        }catch(Exception error){log.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(output,"regression-results.txt"),log.ToArray(),new UTF8Encoding(true));return 1;}
    }
    public static int RepairGreen(string output) {
        RequireStopped();Directory.CreateDirectory(output);
        var platform=new WindowsPlatform();Snapshot original=platform.Capture();
        if((original.HcFlags&1)!=0)throw new IOException("请先恢复普通屏模式，再修复绿色背景。");
        BackgroundPreservation.Protect(original,Path.Combine(Path.GetFullPath(output),"normal.theme"));
        XmlStore.Write(Path.Combine(output,"before-green.xml"),original);
        Native.Wallpaper("");Native.DesktopBackground(0x606848);ThemeRecovery.WriteDesktopColor(0x606848);
        WindowsPlatform.WriteReg(new RegValue{Key=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers",Name="BackgroundType",Exists=true,Kind="DWord",Value="1"});
        var labels=DesktopLabelColors.Read();if(labels.Available){labels.TextColor=0xFFFFFF;labels.TextBackground=0xFFFFFFFF;DesktopLabelColors.Apply(labels);}
        Native.Broadcast();var actual=platform.Capture();
        if(actual.Wallpaper!="" || actual.DesktopBackground!=0x606848 || actual.Colors[1]!=0x606848)throw new IOException("绿色背景尚未生效，原设置已保存在 D 盘。");
        XmlStore.Write(Path.Combine(output,"after-green.xml"),actual);return 0;
    }
    public static int Live(string output,string normalTheme) {
        RequireStopped();Directory.CreateDirectory(output);var log=new List<string>();
        var platform=new WindowsPlatform{NormalThemeFile=normalTheme};Snapshot original=platform.Capture();
        BackgroundPreservation.Protect(original,normalTheme);XmlStore.Write(Path.Combine(output,"original.xml"),original);
        byte[] settings=WindowsWarmth.Read(),state=new WindowsNightLight().Read();
        XmlStore.Write(Path.Combine(output,"night-before.xml"),new WarmthTestOriginal{Settings=settings,State=state,Kelvin=NightSettings.Parse(settings).Kelvin});
        string folder=Path.Combine(output,"state");var night=new NightLightLink(folder,new WindowsNightLight());
        var engine=new Engine(folder,platform,night,new DarkLink(folder,new WindowsDark()),new WindowsWarmth(folder));
        bool success=false;
        try {
            if((original.HcFlags&1)!=0)throw new IOException("Live test requires a normal baseline.");
            engine.Config.Profile="Contrast";engine.Config.Auto=true;engine.Config.NormalThemeFile=normalTheme;
            engine.Config.WarmStrength=NightSettings.ToStrength(NightSettings.Parse(settings).Kelvin);engine.Save();
            engine.NormalMode();
            Check(NightLightData.Parse(new WindowsNightLight().Read()).Enabled,"Normal mode enables Night Light",log);
            int strength=engine.Config.WarmStrength,other=strength<=70?strength+5:strength-5;
            engine.SetWarmStrength(other);
            var warm=NightSettings.Parse(WindowsWarmth.Read());
            Check(warm.Kelvin==NightSettings.ToKelvin(other) && !warm.Previewing,"Warmth Apply changes temperature and ends its preview",log);
            Check(warm.NonTemperatureFields().SequenceEqual(NightSettings.Parse(settings).NonTemperatureFields()),"Warmth Apply preserves the Windows schedule",log);
            engine.SetWarmStrength(strength);
            engine.Enable("Contrast");
            Check(platform.ReadInkState("Contrast").Matches,"Automatic connected branch applies verified ink colors, AeroLite visual style, readable clock and black cursor",log);
            var inkFont=InkFontRendering.Capture();
            Check(inkFont.Available && inkFont.Type==1 && inkFont.Contrast==2200,"Ink mode switches font smoothing to standard grayscale with contrast 2200",log);
            int clockColor=-1;
            Check(ThemeRecovery.SameStyle(ThemeRecovery.CurrentVisualStyle(),ThemeRecovery.AeroLite) && ThemeRecovery.TryReadClockTextColor(out clockColor) && ThemeRecovery.Contrast(0xFFFFFF,clockColor)>=3.0,"High Contrast White loads AeroLite with readable taskbar clock text (0x"+clockColor.ToString("X6")+")",log);
            var ink=Scaling.Capture("DSC0535");
            Check(ink!=null && ink.Percent==150,"Active DASUNG display is actually scaled to 150 percent",log);
            Check(!NightLightData.Parse(new WindowsNightLight().Read()).Enabled && !NightSettings.Parse(WindowsWarmth.Read()).Previewing,"Ink mode has Night Light and temperature preview both off",log);
            engine.Enable("Contrast");
            Check(Scaling.Capture("DSC0535").Percent==150,"Repeated automatic checks preserve the selected DPI",log);
            engine.NormalMode();
            var restored=Scaling.Capture("DSC0535");
            Check(original.InkScaling==null || (restored!=null && restored.Percent==original.InkScaling.Percent),"Normal mode restores the DASUNG's original scaling",log);
            Check(Native.DesktopBackground()==original.DesktopBackground && Native.Wallpaper()==original.Wallpaper,"Normal mode restores the desktop background",log);
            Check(NightLightData.Parse(new WindowsNightLight().Read()).Enabled,"Returning to normal reenables Night Light",log);
            var beforeGamma=TextContrast.Capture("DSC0535");
            engine.Enable("Light");
            Check(platform.ReadInkState("Light").Matches && Scaling.Capture("DSC0535").Percent==150,"Light ink profile also uses the default 150 percent scaling",log);
            var strongGamma=TextContrast.Capture("DSC0535");
            Check(beforeGamma!=null && strongGamma!=null && TextContrast.Unpack(strongGamma.RampBytes)[128]==TextContrast.BuildRamp("Strong")[128],"Light ink mode automatically applies its remembered Strong Gamma curve and verifies readback",log);
            engine.NormalMode();
            var restoredGamma=TextContrast.Capture("DSC0535");
            Check(restoredGamma!=null && restoredGamma.RampBytes.SequenceEqual(beforeGamma.RampBytes),"Normal mode restores the original DASUNG Gamma ramp byte-for-byte",log);
            success=true;
        }catch(Exception error){log.Add("FAIL: "+error);}
        finally {
            try {
                engine.RestoreAll();new WindowsWarmth(folder).SetKelvin(NightSettings.Parse(settings).Kelvin);
                var old=NightLightData.Parse(state);new WindowsNightLight().Set(old.Enabled,old.Source);
                platform.Restore(original);platform.VerifyRestored(original);
                Check(!NightSettings.Parse(WindowsWarmth.Read()).Previewing,"No preview is left active after the live test",log);
                Check(original.InkScaling==null || Scaling.Capture("DSC0535").Percent==original.InkScaling.Percent,"The original scaling is restored after the live test",log);
                log.Add("PASS: Original appearance, cursor, DPI and Night Light restored.");
            }catch(Exception error){success=false;log.Add("RESTORE FAILED: "+error);}
            File.WriteAllLines(Path.Combine(output,"live-results.txt"),log.ToArray(),new UTF8Encoding(true));
        }
        return success?0:1;
    }
}
}

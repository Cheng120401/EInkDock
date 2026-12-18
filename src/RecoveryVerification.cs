using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace InkAssistant {
public static class RecoveryVerification {
    static Snapshot Example() {
        var colors=Enumerable.Repeat(0xFFFFFF,31).ToArray();
        foreach(int index in new[]{7,8,18,23,14})colors[index]=0;
        return new Snapshot {HcFlags=126,Scheme="saved inactive contrast scheme",Wallpaper="test.jpg",Colors=colors,
            Registry=new List<RegValue>{new RegValue{Key=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",Name="AppsUseLightTheme",Exists=true,Kind="DWord",Value="0"},
                new RegValue{Key=@"Software\Microsoft\Windows\CurrentVersion\Themes\HighContrast",Name="Pre-High Contrast Scheme",Exists=true,Kind="String",Value="old.theme"}}};
    }
    static void Check(bool condition,string name,List<string> results){if(!condition)throw new Exception(name);results.Add("PASS: "+name);}
    public static int Run(string output) {
        Directory.CreateDirectory(output);var log=new List<string>();
        try {
            var saved=Example();var now=Example();
            now.Scheme="other inactive scheme";now.Registry[1].Value="Windows-refreshed.theme";
            Check(ThemeRecovery.Mismatch(saved,now)==null,"Normal mode accepts Windows-managed inactive theme cache",log);
            now.Registry[0].Value="1";
            Check(ThemeRecovery.Mismatch(saved,now).Contains("AppsUseLightTheme"),"Real app-theme mismatch is not ignored",log);
            now=Example();now.HcFlags|=0x1000;
            Check(ThemeRecovery.Mismatch(saved,now)==null,"Request-only flags do not cause a restoration failure",log);
            now=Example();now.HcFlags|=1;
            Check(ThemeRecovery.Mismatch(saved,now)!=null,"Actual high contrast state must match",log);
            saved=Example();now=Example();saved.HcFlags|=1;now.HcFlags|=1;now.Scheme="other active scheme";
            Check(ThemeRecovery.Mismatch(saved,now)!=null,"Active user contrast scheme remains strictly verified",log);
            saved=Example();saved.Colors[8]=0xFFFFFF;saved.Colors[18]=0xFFFFFF;
            int[] repaired=ThemeRecovery.RestoredColors(saved);
            Check(repaired[8]==0 && repaired[18]==0,"White background gets readable black text",log);
            Check(saved.Colors[8]==0xFFFFFF,"Original recovery snapshot is not modified",log);
            saved=Example();saved.Colors[5]=0;saved.Colors[8]=0;
            Check(ThemeRecovery.RestoredColors(saved)[8]==0xFFFFFF,"Dark background gets readable white text",log);
            saved=Example();now=Example();now.Colors[8]=0xFFFFFF;
            Check(ThemeRecovery.Mismatch(saved,now)!=null,"Unreadable normal color mismatch is not ignored",log);
            string fixtures=Path.Combine(output,"wallpaper-fixtures");Directory.CreateDirectory(fixtures);
            string image=Path.Combine(fixtures,"mutable-cache.jpg");
            File.WriteAllBytes(image,new byte[]{1,2,3,4});
            var picture=new Snapshot{Wallpaper=image};
            BackgroundPreservation.Protect(picture,Path.Combine(fixtures,"test.theme"));
            Check(BackgroundPreservation.WallpaperMatches(picture,image),"Wallpaper content matches its durable backup",log);
            File.WriteAllBytes(image,new byte[]{4,3,2,1});
            Check(!BackgroundPreservation.WallpaperMatches(picture,image),"Same wallpaper path with replaced bytes is detected",log);
            Check(File.ReadAllBytes(picture.WallpaperBackup).SequenceEqual(new byte[]{1,2,3,4}),"Original wallpaper bytes survive cache replacement",log);
            Check(BackgroundPreservation.WallpaperMatches(picture,picture.WallpaperBackup),"Durable original image is an accepted restoration source",log);
            Check(BackgroundPreservation.WallpaperMatches(new Snapshot{Wallpaper=""},""),"Solid-color background remains image-free",log);
            Check(ThemeRecovery.IsHighContrastWhiteTheme(ThemeRecovery.HighContrastWhiteTheme),"Built-in High Contrast White theme (AeroLite + HighContrast=4) is verified",log);
            string poisonedTheme=Path.Combine(fixtures,"poisoned-hc.theme");
            File.WriteAllText(poisonedTheme,"[VisualStyles]\r\nPath=%SystemRoot%\\Resources\\Themes\\Aero\\Aero.msstyles\r\nHighContrast=4\r\n",Encoding.UTF8);
            Check(!ThemeRecovery.IsHighContrastWhiteTheme(poisonedTheme),"Poisoned Aero.msstyles high-contrast theme is rejected",log);
            Check(ThemeRecovery.Contrast(0xFFFFFF,0xFFFFFF)<3.0 && ThemeRecovery.Contrast(0xFFFFFF,0x000000)>=3.0,"Clock contrast check distinguishes white-on-white from black-on-white",log);
            var lblSaved=Example();lblSaved.DesktopLabels=new DesktopLabelState{Available=true,TextColor=0xFFFFFF,TextBackground=0xFFFFFFFF,HasShadowStyle=true,ShadowStyle=DesktopLabelColors.ShadowText};
            var lblNow=Example();lblNow.DesktopLabels=new DesktopLabelState{Available=true,TextColor=0,TextBackground=0xFFFFFF,HasShadowStyle=true,ShadowStyle=0};
            Check(ThemeRecovery.Mismatch(lblSaved,lblNow)=="桌面文字","Desktop label mismatch after theme broadcast is detected",log);
            lblNow.DesktopLabels=new DesktopLabelState{Available=true,TextColor=0xFFFFFF,TextBackground=0xFFFFFFFF,HasShadowStyle=true,ShadowStyle=DesktopLabelColors.ShadowText};
            Check(ThemeRecovery.Mismatch(lblSaved,lblNow)==null,"Repaired desktop labels clear the mismatch",log);
            Native.Broadcast();Native.Broadcast();
            Check(Native.WaitBroadcast(3000),"Coalesced async theme broadcast completes cleanly when waited",log);
            File.WriteAllLines(Path.Combine(output,"recovery-results.txt"),log.ToArray(),new UTF8Encoding(true));return 0;
        }catch(Exception error){log.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(output,"recovery-results.txt"),log.ToArray(),new UTF8Encoding(true));return 1;}
    }
    public static int RunLive(string output,string normalTheme) {
        Directory.CreateDirectory(output);var log=new List<string>();
        string mutexName="Local\\EInkDock-"+WindowsPlatform.CurrentUser;
        try{using(var running=Mutex.OpenExisting(mutexName)){throw new InvalidOperationException("Exit the running assistant before the isolated theme test.");}}
        catch(WaitHandleCannotBeOpenedException){}
        var platform=new WindowsPlatform{NormalThemeFile=normalTheme??""};Snapshot original=platform.Capture();
        BackgroundPreservation.Protect(original,normalTheme);
        XmlStore.Write(Path.Combine(output,"original-before-live-test.xml"),original);
        bool success=false;
        try {
            // Exercise the real background COM path even if Windows already
            // happens to retain Aero during the subsequent contrast cycles.
            ThemeRecovery.ApplyStandardAero(normalTheme);
            Snapshot immediate=platform.Capture();
            if(!BackgroundPreservation.WallpaperMatches(original,immediate.Wallpaper) || immediate.DesktopBackground!=original.DesktopBackground || immediate.Colors[1]!=original.Colors[1])
                throw new InvalidOperationException("Background changed during the direct silent theme apply.");
            log.Add("PASS: theme application itself preserved wallpaper content and solid background");
            platform.Restore(original);platform.VerifyRestored(original);
            log.Add("PASS: direct silent Aero apply; count="+SilentTheme.AppliedCount);
            var engine=new Engine(Path.Combine(output,"state"),platform);
            engine.Config.NormalThemeFile=normalTheme??"";platform.NormalThemeFile=engine.Config.NormalThemeFile;
            foreach(string profile in new[]{"Contrast","Contrast","Light"}) {
                engine.Enable(profile);log.Add("Entered "+profile);
                engine.NormalMode(true);
                string mismatch=ThemeRecovery.Mismatch(original,platform.Capture());
                if(mismatch!=null)throw new InvalidOperationException(mismatch);
                log.Add("PASS: returned from "+profile+"; settings and readable text colors verified");
                log.Add("Normal visual style: "+ThemeRecovery.CurrentVisualStyle());
                log.Add("Silent theme applications: "+SilentTheme.AppliedCount);
            }
            success=true;
        }catch(Exception error){log.Add("FAIL: "+error);}
        finally {
            try{platform.Restore(original);platform.VerifyRestored(original);platform.RefreshTheme();log.Add("Original appearance restored and verified");}
            catch(Exception error){log.Add("RESTORE FAILED: "+error);success=false;}
            XmlStore.Write(Path.Combine(output,"actual-after-live-test.xml"),platform.Capture());
            File.WriteAllLines(Path.Combine(output,"live-results.txt"),log.ToArray(),new UTF8Encoding(true));
        }
        return success?0:1;
    }
}
}

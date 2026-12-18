using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace InkAssistant {
public static class CursorVerification {
    static void Check(bool ok,string message,List<string> log){if(!ok)throw new Exception(message);log.Add("PASS: "+message);}
    public static int Run(string output) {
        Directory.CreateDirectory(output);var log=new List<string>();
        try {
            var original=CursorAppearance.Capture();var black=CursorAppearance.BlackScheme();
            Check(CursorAppearance.HasSnapshot(original) && CursorAppearance.HasSnapshot(black),"Original and built-in black schemes have complete cursor roles",log);
            Check(black.Single(value=>value.Name=="Arrow").Value.EndsWith(@"\Cursors\arrow_r.cur",StringComparison.OrdinalIgnoreCase),"Black pointer uses the Windows solid-black arrow resource",log);
            Check(!black.Any(value=>value.Name=="CursorBaseSize" || value.Name=="CursorSize" || value.Name=="CursorType"),"Pointer size and accessibility color settings are not modified",log);
            Check(CursorAppearance.Same(original,CursorAppearance.Capture()),"Read-only checks do not change the current pointer settings",log);
            Check(CursorAppearance.Same(null,original) && CursorAppearance.Same(new List<RegValue>(),original),"Legacy snapshots without cursor data remain compatible",log);
            bool denied=false;try{CursorAppearance.ApplyBlack(new List<RegValue>());}catch(InvalidOperationException){denied=true;}
            Check(denied && CursorAppearance.Same(original,CursorAppearance.Capture()),"Missing original backup blocks all cursor writes",log);
            var changed=original.Select(value=>new RegValue{Key=value.Key,Name=value.Name,Kind=value.Kind,Exists=value.Exists,Value=value.Value}).ToList();
            changed.Single(value=>value.Name=="Arrow").Value="changed";
            Check(!CursorAppearance.Same(original,changed),"Changed arrow is detected during restoration verification",log);
            string file=Path.Combine(output,"cursor-snapshot.xml");XmlStore.Write(file,new Snapshot{CursorRegistry=original});
            Check(CursorAppearance.Same(original,XmlStore.Read<Snapshot>(file).CursorRegistry),"Cursor paths, missing values and registry types round-trip in the recovery file",log);
            Check(CursorAppearance.BlackArrowFingerprint().Length>0 && CursorAppearance.SystemArrowFingerprint().Length>0,"Windows black arrow and live system arrow resources can be read",log);
            File.WriteAllLines(Path.Combine(output,"cursor-results.txt"),log.ToArray(),new UTF8Encoding(true));return 0;
        }catch(Exception error){log.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(output,"cursor-results.txt"),log.ToArray(),new UTF8Encoding(true));return 1;}
    }
    public static int RunLive(string output,string normalTheme) {
        Directory.CreateDirectory(output);var log=new List<string>();
        string mutexName="Local\\EInkDock-"+WindowsPlatform.CurrentUser;
        try{using(var running=Mutex.OpenExisting(mutexName)){throw new InvalidOperationException("Exit the running assistant before the isolated cursor test.");}}
        catch(WaitHandleCannotBeOpenedException){}
        var platform=new WindowsPlatform{NormalThemeFile=normalTheme??""};Snapshot original=platform.Capture();
        XmlStore.Write(Path.Combine(output,"before-live-test.xml"),original);
        string oldArrow=CursorAppearance.SystemArrowFingerprint();bool success=false;
        try {
            var engine=new Engine(Path.Combine(output,"state"),platform);engine.Config.NormalThemeFile=normalTheme;engine.Save();
            foreach(string profile in new[]{"Contrast","Light"}) {
                engine.Enable(profile);
                Check(CursorAppearance.IsBlack(),profile+" ink mode applies the built-in black cursor scheme",log);
                Check(CursorAppearance.SystemArrowFingerprint()==CursorAppearance.BlackArrowFingerprint(),profile+" live system arrow image matches the black cursor resource",log);
                Check(CursorAppearance.Same(original.CursorRegistry,engine.Original.CursorRegistry),profile+" preserves the original normal-mode cursor backup",log);
                engine.NormalMode(true,"黑色指针实机测试");
                Check(CursorAppearance.Same(original.CursorRegistry,CursorAppearance.Capture()),profile+" returns the exact original cursor registry values",log);
                Check(CursorAppearance.SystemArrowFingerprint()==oldArrow,profile+" returns the original live system arrow image",log);
            }
            success=true;
        }catch(Exception error){log.Add("FAIL: "+error);}
        finally {
            try{platform.Restore(original);platform.VerifyRestored(original);platform.RefreshTheme();log.Add("Original appearance and cursor restored and verified");}
            catch(Exception error){success=false;log.Add("RESTORE FAILED: "+error);}
            XmlStore.Write(Path.Combine(output,"after-live-test.xml"),platform.Capture());
            File.WriteAllLines(Path.Combine(output,"cursor-live-results.txt"),log.ToArray(),new UTF8Encoding(true));
        }
        return success?0:1;
    }
}
}

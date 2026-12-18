using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace InkAssistant {
public static class StabilityVerification {
    sealed class Fake : IPlatform,IInkStatePlatform,IDesktopLabelPlatform {
        public int Applied,Restored;
        public bool Matches,Valid=true,FailLabels,FailApply;
        public Snapshot Capture(){return Example();}
        public void Apply(string profile,Snapshot original){Applied++;if(FailApply)throw new IOException("simulated apply error");Matches=true;}
        public void Restore(Snapshot original){Restored++;Matches=false;}
        public void VerifyRestored(Snapshot original){}
        public MonitorScan Scan(string token){return ScanResult(true,true);}
        public InkState ReadInkState(string profile){return new InkState{Valid=Valid,Matches=Matches,Detail=Valid?"simulated mode":"simulated read failure"};}
        public void RefreshDesktopLabels(string profile,Snapshot original){if(FailLabels)throw new IOException("simulated Explorer busy");}
    }
    static Snapshot Example() {
        var result=new Snapshot{User=WindowsPlatform.CurrentUser,HcFlags=126,Scheme="normal",Wallpaper="",VisualStyle=ThemeRecovery.StandardAero,
            Colors=Enumerable.Repeat(0xFFFFFF,31).ToArray(),HasDesktopBackground=true,DesktopBackground=0xFFFFFF};
        for(int i=0;i<10;i++)result.Effects.Add(new Effect{Get=(uint)i,Set=(uint)(i+1),Value=1,Name="test"});
        return result;
    }
    static MonitorScan ScanResult(bool valid,bool connected){return new MonitorScan{Valid=valid,Connected=connected};}
    static void Check(bool ok,string name,List<string> log){if(!ok)throw new Exception(name);log.Add("PASS: "+name);}
    static Engine NewEngine(string output,string name,Fake platform,Func<long> clock) {
        var e=new Engine(Path.Combine(output,name),platform,null,null,null,clock);e.Config.Profile="Contrast";e.Save();return e;
    }
    public static int Run(string output) {
        Directory.CreateDirectory(output);var log=new List<string>();
        try {
            var d=new Debouncer();var absent=ScanResult(true,false);var present=ScanResult(true,true);var unknown=ScanResult(false,false);
            Check(!d.Push(present,0).HasValue && d.Push(present,800)==true,"Confirmed connection after 800ms",log);
            d.Reset();Check(!d.Push(absent,0).HasValue && !d.Push(absent,1).HasValue && !d.Push(absent,2).HasValue,"Rapid samples cannot count as elapsed disconnect time",log);
            d.Reset();bool early=false;for(int t=0;t<3000;t+=500)early|=d.Push(absent,t).HasValue;
            Check(!early && d.Push(absent,3000)==false,"Normal mode requires three seconds of valid absent samples",log);
            d.Reset();d.Push(absent,0);d.Push(absent,1000);d.Push(absent,2000);
            Check(!d.Push(present,2500).HasValue && d.Push(present,3300)==true,"Brief monitor loss does not trigger a normal-mode decision",log);
            d.Reset();d.Push(absent,0);d.Push(absent,1000);d.Push(absent,2000);d.Push(unknown,2500);
            Check(!d.Push(absent,3500).HasValue && !d.Push(absent,4500).HasValue,"Unknown scan breaks disconnect evidence",log);
            d.Reset();d.Push(absent,0);d.Push(absent,1000);d.Push(absent,2000);
            Check(!d.Push(absent,10000).HasValue,"Sleep or a blocked UI cannot immediately prove disconnection",log);
            d.Reset();d.Push(absent,10000);Check(!d.Push(absent,0).HasValue,"Clock rewind resets the candidate",log);
            var fast=new Debouncer(250,2,1200,3);
            Check(!fast.Push(present,0).HasValue && !fast.Push(present,200).HasValue && fast.Push(present,250)==true,"Fast debouncer confirms connection at 250ms",log);
            fast.Reset();Check(!fast.Push(absent,0).HasValue && !fast.Push(absent,600).HasValue && !fast.Push(absent,1100).HasValue && fast.Push(absent,1200)==false,"Fast debouncer confirms disconnect at 1200ms with 3 samples",log);

            long now=0;var f=new Fake();var e=NewEngine(output,"drift",f,()=>now);e.Enable("Contrast");
            string backup=Path.Combine(output,"drift","恢复备份.xml");string original=File.ReadAllText(backup);
            e.MaintainInkMode();e.MaintainInkMode();Check(f.Applied==1 && f.Restored==0,"Stable ink does not keep reapplying its theme",log);
            f.Matches=false;e.MaintainInkMode();now=2000;e.MaintainInkMode();Check(f.Applied==1,"Transient color drift is not immediately overwritten",log);
            now=4000;e.MaintainInkMode();Check(f.Applied==2 && f.Restored==0,"Persistent drift repairs ink directly without flashing normal",log);
            Check(File.ReadAllText(backup)==original,"Drift repair does not replace the original recovery backup",log);
            f.Matches=false;f.Valid=false;now=20000;e.MaintainInkMode();now=24000;e.MaintainInkMode();Check(f.Applied==2,"Unknown actual theme is never treated as a verified mismatch",log);
            f.Valid=true;f.Matches=true;var resumed=new Engine(Path.Combine(output,"drift"),f,null,null,null,()=>now);resumed.Enable("Contrast");
            Check(f.Applied==2 && f.Restored==0 && resumed.ActiveProfile=="Contrast","Restart adopts a verified existing ink mode without normal restore",log);
            resumed.NormalMode();int applied=f.Applied;f.Matches=false;now=30000;resumed.MaintainInkMode();now=40000;resumed.MaintainInkMode();
            Check(f.Applied==applied && !resumed.Active,"Manual normal mode is not overridden by the ink guard",log);

            now=0;f=new Fake();e=NewEngine(output,"limits",f,()=>now);e.Config.Auto=true;e.Save();e.Enable("Contrast");
            f.Matches=false;e.MaintainInkMode();now=4000;e.MaintainInkMode();
            now=5000;f.Matches=false;e.MaintainInkMode();now=18000;e.MaintainInkMode();Check(f.Applied==2,"Repair cooldown prevents rapid repeated theme writes",log);
            now=19000;e.MaintainInkMode();now=20000;f.Matches=false;e.MaintainInkMode();now=34000;e.MaintainInkMode();
            now=35000;f.Matches=false;e.MaintainInkMode();now=49000;bool stopped=false;
            try{e.MaintainInkMode();}catch(InvalidOperationException){stopped=true;}
            Check(stopped && !e.Config.Auto && e.Active && f.Applied==4,"Repeated external changes pause safely with the recovery point retained",log);
            now=80000;e.MaintainInkMode();Check(f.Applied==4,"Paused maintenance cannot continue forcing the theme",log);

            f=new Fake();e=NewEngine(output,"desktop",f,()=>now);e.Config.Auto=true;e.Save();e.Enable("Contrast");f.FailLabels=true;
            e.TryMaintainDesktopLabels();Check(e.Config.Auto && e.Active,"Busy Explorer label refresh does not disable automatic monitor detection",log);
            f=new Fake();e=NewEngine(output,"apply-failure",f,()=>now);e.Enable("Contrast");backup=Path.Combine(output,"apply-failure","恢复备份.xml");original=File.ReadAllText(backup);
            f.Matches=false;e.MaintainInkMode();now+=4000;f.FailApply=true;bool failed=false;try{e.MaintainInkMode();}catch(IOException){failed=true;}
            Check(failed && e.Active && File.ReadAllText(backup)==original,"Failed drift repair preserves the recovery data",log);
            File.WriteAllLines(Path.Combine(output,"stability-results.txt"),log.ToArray(),new UTF8Encoding(true));return 0;
        }catch(Exception error){log.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(output,"stability-results.txt"),log.ToArray(),new UTF8Encoding(true));return 1;}
    }
    public static int RunLive(string output,string normalTheme) {
        Directory.CreateDirectory(output);var log=new List<string>();
        string mutexName="Local\\EInkDock-"+WindowsPlatform.CurrentUser;
        try{using(var running=Mutex.OpenExisting(mutexName)){throw new InvalidOperationException("Exit the running assistant before the isolated theme test.");}}
        catch(WaitHandleCannotBeOpenedException){}
        var platform=new WindowsPlatform{NormalThemeFile=normalTheme??""};var original=platform.Capture();
        XmlStore.Write(Path.Combine(output,"original-before-live-test.xml"),original);bool success=false;
        try {
            if((original.HcFlags&1)!=0)throw new InvalidOperationException("The live drift test requires a restored normal baseline.");
            long now=0;var engine=new Engine(Path.Combine(output,"state"),platform,null,null,null,()=>now);
            engine.Config.Profile="Contrast";engine.Config.NormalThemeFile=normalTheme;engine.Save();engine.Enable("Contrast");
            Check(platform.ReadInkState("Contrast").Matches,"Real Windows ink mode initially matches",log);
            string backup=Path.Combine(output,"state","恢复备份.xml"),saved=File.ReadAllText(backup);
            var resumed=new Engine(Path.Combine(output,"state"),platform,null,null,null,()=>now);
            Check(resumed.ActiveProfile=="Contrast","Real Windows restart adopts verified ink state",log);
            platform.Restore(original);platform.VerifyRestored(original);
            Check(!platform.ReadInkState("Contrast").Matches,"Controlled external normal-theme change is detected",log);
            resumed.MaintainInkMode();now=4000;resumed.MaintainInkMode();
            Check(platform.ReadInkState("Contrast").Matches,"Real Windows persistent drift is corrected to ink",log);
            Check(File.ReadAllText(backup)==saved,"Real Windows correction preserves the recovery file byte-for-byte",log);
            resumed.NormalMode(true,"实机测试：手动返回普通屏");now=20000;resumed.MaintainInkMode();
            Check(!resumed.Active && (platform.Capture().HcFlags&1)==0,"Real Windows manual normal mode stays normal",log);
            success=true;
        }catch(Exception error){log.Add("FAIL: "+error);}
        finally {
            try{platform.Restore(original);platform.VerifyRestored(original);platform.RefreshTheme();log.Add("Original appearance restored and verified");}
            catch(Exception error){log.Add("RESTORE FAILED: "+error);success=false;}
            XmlStore.Write(Path.Combine(output,"actual-after-live-test.xml"),platform.Capture());
            File.WriteAllLines(Path.Combine(output,"live-stability-results.txt"),log.ToArray(),new UTF8Encoding(true));
        }
        return success?0:1;
    }
}
}

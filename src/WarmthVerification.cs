using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;

namespace InkAssistant {
public sealed class WarmthTestOriginal {
    public byte[] Settings,State;
    public Snapshot Appearance;
    public int Kelvin;
}
public static class WarmthVerification {
    static void Check(bool pass,string message,List<string> log){if(!pass)throw new Exception(message);log.Add("PASS: "+message);}
    public static int Run(string output) {
        Directory.CreateDirectory(output);var log=new List<string>();
        try {
            byte[] raw=WindowsWarmth.Read();var original=NightSettings.Parse(raw);
            var oldClock=new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc);
            foreach(int strength in new[]{0,56,86,100}) {
                var changed=NightSettings.Parse(original.WithKelvin(NightSettings.ToKelvin(strength),oldClock));
                Check(changed.Kelvin==NightSettings.ToKelvin(strength),"Temperature encoded for strength "+strength,log);
                Check(changed.NonTemperatureFields().SequenceEqual(original.NonTemperatureFields()),"Schedule and other fields retained for "+strength,log);
                Check(changed.Modified>=original.Modified+2,"Timestamp advances at least two seconds for "+strength,log);
            }
            var repeat=NightSettings.Parse(original.WithKelvin(original.Kelvin,oldClock));
            Check(repeat.Modified>=original.Modified+2,"Same-value Apply carries a new request timestamp",log);
            var state=NightLightData.Parse(new WindowsNightLight().Read());
            foreach(bool enabled in new[]{false,true}) {
                var next=NightLightData.Parse(state.Encode(enabled,state.Source,oldClock));
                Check(next.Enabled==enabled && next.Source==state.Source,"Refresh serialization preserves requested state/source: "+enabled,log);
                Check(next.Modified>=state.Modified+2,"State timestamp advances by two seconds: "+enabled,log);
            }
            File.WriteAllLines(Path.Combine(output,"warmth-results.txt"),log.ToArray(),new UTF8Encoding(true));return 0;
        }catch(Exception error){log.Add("FAIL: "+error);File.WriteAllLines(Path.Combine(output,"warmth-results.txt"),log.ToArray(),new UTF8Encoding(true));return 1;}
    }
    public static int Live(string output,int strength) {
        Directory.CreateDirectory(output);string originalPath=Path.Combine(output,"original.xml");
        if(File.Exists(originalPath))throw new IOException("A live-test backup already exists; use a new directory.");
        var monitors=Native.Monitors();
        if(monitors.Any(m=>(m.Id+" "+m.Name).IndexOf("DSC0535",StringComparison.OrdinalIgnoreCase)>=0))throw new IOException("Live warmth test requires normal LCD mode with DASUNG disconnected.");
        var night=new WindowsNightLight();byte[] state=night.Read();
        if(!NightLightData.Parse(state).Enabled)throw new IOException("Night Light is off; the test will not enable it.");
        byte[] settings=WindowsWarmth.Read();var original=NightSettings.Parse(settings);
        XmlStore.Write(originalPath,new WarmthTestOriginal{Settings=settings,State=state,Kelvin=original.Kelvin,Appearance=new WindowsPlatform().Capture()});
        new WindowsWarmth(output).SetStrength(strength);
        XmlStore.Write(Path.Combine(output,"after-settings.xml"),WindowsWarmth.Read());
        File.WriteAllText(Path.Combine(output,"request-result.txt"),"Stored and refreshed request: "+strength+"; Kelvin="+NightSettings.Parse(WindowsWarmth.Read()).Kelvin+". Visual effect MUST be confirmed by the user.",new UTF8Encoding(true));
        return 0;
    }
    public static int Restore(string output) {
        var original=XmlStore.Read<WarmthTestOriginal>(Path.Combine(output,"original.xml"));
        var now=NightSettings.Parse(WindowsWarmth.Read());var before=NightSettings.Parse(original.Settings);
        if(!now.NonTemperatureFields().SequenceEqual(before.NonTemperatureFields()))throw new IOException("Schedule or other settings changed during the test; not overwriting them.");
        new WindowsWarmth(output).SetKelvin(original.Kelvin);
        if(NightSettings.Parse(WindowsWarmth.Read()).Kelvin!=original.Kelvin)throw new IOException("Original temperature was not restored.");
        string mismatch=ThemeRecovery.Mismatch(original.Appearance,new WindowsPlatform().Capture());
        if(mismatch!=null)throw new IOException("Appearance changed during the warmth test: "+mismatch);
        File.WriteAllText(Path.Combine(output,"restored.txt"),"Original temperature restored; theme, background, colors and desktop labels unchanged.",new UTF8Encoding(true));return 0;
    }
}
}

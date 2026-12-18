using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
namespace InkAssistant {
public interface IDarkPlatform {List<RegValue> Capture();void Dark();void Restore(List<RegValue> values);}
public sealed class WindowsDark : IDarkPlatform {
    public const string Key=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static readonly string[] Names={"AppsUseLightTheme","SystemUsesLightTheme"};
    public List<RegValue> Capture(){return Names.Select(n=>WindowsPlatform.ReadReg(Key,n)).ToList();}
    public void Dark(){bool changed=false;foreach(var r in Capture())if(!r.Exists || r.Kind!="DWord" || r.Value!="0") {WindowsPlatform.WriteReg(new RegValue{Key=Key,Name=r.Name,Exists=true,Kind="DWord",Value="0"});changed=true;}if(changed)Native.Broadcast();if(Capture().Any(r=>!r.Exists || r.Value!="0"))throw new IOException("系统未接受深色模式请求。");}
    public void Restore(List<RegValue> values){foreach(var r in values)WindowsPlatform.WriteReg(r);Native.Broadcast();var now=Capture();if(!now.Zip(values,(a,b)=>a.Exists==b.Exists&&a.Value==b.Value&&a.Kind==b.Kind).All(x=>x))throw new IOException("原深浅色设置尚未恢复，备份已保留。");}
}
public class DarkSnapshot {public int Version=1;public string User;public List<RegValue> Values;}
public sealed class DarkLink {
    readonly string path,folder;readonly IDarkPlatform platform;DarkSnapshot original;
    public bool Active {get{return original!=null;}}
    static void Validate(DarkSnapshot s){if(s==null || s.Version!=1 || s.User!=WindowsPlatform.CurrentUser || s.Values==null || s.Values.Count!=2 || s.Values.Any(r=>r==null) || !s.Values.Select(r=>r.Name).SequenceEqual(WindowsDark.Names) || s.Values.Any(r=>r.Key!=WindowsDark.Key || (r.Exists && (r.Kind!="DWord" || (r.Value!="0" && r.Value!="1")))))throw new InvalidDataException("深色模式备份无效，未修改设置。");}
    public DarkLink(string folder,IDarkPlatform platform){this.folder=folder;this.platform=platform;path=Path.Combine(folder,"深色模式恢复.xml");if(File.Exists(path)){original=XmlStore.Read<DarkSnapshot>(path);Validate(original);}}
    public void Enable(){if(original==null){var captured=new DarkSnapshot{User=WindowsPlatform.CurrentUser,Values=platform.Capture()};Validate(captured);XmlStore.Write(path,captured);original=captured;}platform.Dark();}
    public void Restore(){if(original==null)return;platform.Restore(original.Values);string archive=Path.Combine(folder,"历史恢复点");Directory.CreateDirectory(archive);File.Move(path,Path.Combine(archive,"深色-"+Guid.NewGuid().ToString("N")+".xml"));original=null;}
}
// Only the color-temperature field is replaced; every scheduling field is kept
// byte-for-byte. The 0..100 assistant scale is linear in Kelvin (6500..1200).
// It is not claimed to be Windows' undocumented UI slider conversion.
public sealed class NightSettings {
    public int Kelvin;public ulong Modified;public bool Previewing;
    byte[] payload;int start,end,previewStart=-1,previewEnd=-1,previewInsert=-1;
    static InvalidDataException Invalid(){return new InvalidDataException("夜间模式强度格式不兼容，未修改强度。");}
    public static int ToKelvin(int strength){if(strength<0 || strength>100)throw new ArgumentOutOfRangeException("strength");return 6500-53*strength;}
    public static int ToStrength(int kelvin){if(kelvin<1200 || kelvin>6500)throw Invalid();return (int)Math.Round((6500-kelvin)/53.0);}
    public static NightSettings Parse(byte[] raw){
        var r=new NightLightData.Reader(raw);r.Expect(NightLightData.Header);r.Expect(10,2,1,0,42,6);var s=new NightSettings();s.Modified=r.Var();r.Expect(42,43,14);ulong len=r.Var();if(len<5 || len>256 || len>(ulong)(raw.Length-r.P-3))throw Invalid();s.payload=raw.Skip(r.P).Take((int)len).ToArray();r.P+=(int)len;r.Expect(0,0,0);r.End();
        var p=new NightLightData.Reader(s.payload);p.Expect(NightLightData.Header);int last=-1;bool temp=false;
        while(true){int fieldStart=p.P;byte tag=p.Byte();if(tag==0){if(s.previewInsert<0)s.previewInsert=fieldStart;break;}int id=tag>>5,type=tag&31;if(id==6)id=p.Byte();else if(id==7)throw Invalid();if(id<=last)throw Invalid();last=id;
            if(id>70 && s.previewInsert<0)s.previewInsert=fieldStart;
            if((id==0 || id==10 || id==70 || id==80) && type==2){byte value=p.Byte();if(value>1)throw Invalid();if(id==70){s.Previewing=value!=0;s.previewStart=fieldStart;s.previewEnd=p.P;}}
            else if((id==20 || id==30 || id==50 || id==60) && type==10){int previous=-1;while(true){byte time=p.Byte();if(time==0)break;int field=time>>5;if((time&31)!=14 || field>1 || field<=previous)throw Invalid();previous=field;int value=p.Byte();if(value>(field==0?23:59))throw Invalid();}}
            else if(id==40 && type==15){s.start=p.P;ulong v=p.Var();if((v&1)!=0 || v<2400 || v>13000)throw Invalid();s.Kelvin=(int)(v/2);s.end=p.P;temp=true;}
            else throw Invalid();
        }p.End();if(!temp)throw Invalid();return s;
    }
    public byte[] WithKelvin(int kelvin,DateTime now){if(kelvin<1200 || kelvin>6500)throw Invalid();var inner=new List<byte>(payload.Take(start));NightLightData.Var(inner,(ulong)(kelvin*2));inner.AddRange(payload.Skip(end));var b=new List<byte>(NightLightData.Header);b.AddRange(new byte[]{10,2,1,0,42,6});ulong seconds=(ulong)(now.ToUniversalTime()-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;NightLightData.Var(b,Math.Max(seconds,Modified+2));b.AddRange(new byte[]{42,43,14});NightLightData.Var(b,(ulong)inner.Count);b.AddRange(inner);b.AddRange(new byte[]{0,0,0});return b.ToArray();}
    public byte[] NonTemperatureFields(){return payload.Take(start).Concat(payload.Skip(end)).ToArray();}
    public byte[] WithPreview(bool enabled,DateTime now) {
        int a=previewStart<0?previewInsert:previewStart,b=previewStart<0?a:previewEnd;
        var inner=new List<byte>(payload.Take(a));
        if(enabled)inner.AddRange(new byte[]{0xC2,70,1});
        inner.AddRange(payload.Skip(b));
        var bytes=new List<byte>(NightLightData.Header);bytes.AddRange(new byte[]{10,2,1,0,42,6});
        ulong seconds=(ulong)(now.ToUniversalTime()-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
        NightLightData.Var(bytes,Math.Max(seconds,Modified+2));bytes.AddRange(new byte[]{42,43,14});
        NightLightData.Var(bytes,(ulong)inner.Count);bytes.AddRange(inner);bytes.AddRange(new byte[]{0,0,0});return bytes.ToArray();
    }
}
public interface IWarmthPlatform {void SetStrength(int value);}
public class StrengthBackup {public string User;public int BeforeKelvin,AfterKelvin;public byte[] Before,After;}
public sealed class WindowsWarmth : IWarmthPlatform {
    public const string Key=@"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.settings\windows.data.bluelightreduction.settings";
    readonly string folder;public WindowsWarmth(string folder){this.folder=folder;}
    public static byte[] Read(){using(var key=Registry.CurrentUser.OpenSubKey(Key)){if(key==null || key.GetValueKind("Data")!=RegistryValueKind.Binary)throw new IOException("无法读取夜间模式强度。");var raw=key.GetValue("Data") as byte[];NightSettings.Parse(raw);return raw;}}
    public void SetStrength(int value){
        SetKelvin(NightSettings.ToKelvin(value));
    }
    internal void SetKelvin(int kelvin){
        // An explicit Apply must send a fresh request even when the persisted
        // Kelvin value already matches. Matching registry bytes alone are not
        // evidence that Windows' live color pipeline refreshed.
        var night=new WindowsNightLight();bool enabled=NightLightData.Parse(night.Read()).Enabled;
        byte[] before=Read();var s=NightSettings.Parse(before);if(s.Previewing)throw new IOException("系统夜间模式滑杆正在调整，请松开后重试。");byte[] after=s.WithKelvin(kelvin,DateTime.UtcNow);var check=NightSettings.Parse(after);if(check.Kelvin!=kelvin || !check.NonTemperatureFields().SequenceEqual(s.NonTemperatureFields()))throw new IOException("强度修改校验失败，未写入。");
        string backup=Path.Combine(folder,"历史恢复点","暖色强度-"+Guid.NewGuid().ToString("N")+".xml");XmlStore.Write(backup,new StrengthBackup{User=WindowsPlatform.CurrentUser,BeforeKelvin=s.Kelvin,AfterKelvin=kelvin,Before=before,After=after});
        using(var key=Registry.CurrentUser.OpenSubKey(Key,true)){if(key==null || !((key.GetValue("Data") as byte[])??new byte[0]).SequenceEqual(before))throw new IOException("强度刚被其他程序更改，本次未覆盖，请重试。");key.SetValue("Data",after,RegistryValueKind.Binary);key.Flush();}
        var result=NightSettings.Parse(Read());if(result.Kelvin!=kelvin || !result.NonTemperatureFields().SequenceEqual(s.NonTemperatureFields()))throw new IOException("系统尚未保留强度设置，原值备份已保存。");
        // A settings write alone can be ignored after Explorer restarts. Follow
        // the Windows slider's short preview transaction, then always clear it.
        // Reference: kvnxiao/win-nightlight-cli, apply_color_temperature (MIT).
        if(enabled) {
            bool attempted=false;
            try {
                byte[] current=Read();attempted=true;
                WriteChecked(current,NightSettings.Parse(current).WithPreview(true,DateTime.UtcNow));
                System.Threading.Thread.Sleep(60);
            }finally {
                if(attempted) {
                    Exception failure=null;
                    for(int attempt=0;attempt<3;attempt++)try {
                        byte[] current=Read();var settings=NightSettings.Parse(current);
                        if(settings.Previewing)WriteChecked(current,settings.WithPreview(false,DateTime.UtcNow));
                        failure=null;break;
                    }catch(Exception error){failure=error;}
                    if(failure!=null)throw new IOException("暖色预览尚未结束，请打开夜间设置松开滑杆。",failure);
                }
            }
        }
        var applied=NightSettings.Parse(Read());
        if(applied.Kelvin!=kelvin || applied.Previewing)throw new IOException("暖色请求被其他程序修改，请重试。");
    }
    static void WriteChecked(byte[] before,byte[] after) {
        NightSettings.Parse(after);
        using(var key=Registry.CurrentUser.OpenSubKey(Key,true)) {
            if(key==null || !((key.GetValue("Data") as byte[])??new byte[0]).SequenceEqual(before))throw new IOException("夜间设置正在被其他程序修改，请重试。");
            key.SetValue("Data",after,RegistryValueKind.Binary);key.Flush();
        }
    }
}
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace InkAssistant {
// Windows has no documented public Night Light setter. This optional adapter
// accepts ONLY the verified CloudStore CompactBinary-v1 state schema, preserves
// settings/strength/schedule, and refuses unknown formats instead of guessing
// fixed byte offsets. See 使用说明.txt for compatibility limits and references.
public sealed class NightLightData {
    public bool Enabled;
    public int Source;
    public ulong Modified, Transition;
    public byte[] SupportField = new byte[0];
    internal static readonly byte[] Header={0x43,0x42,1,0};
    static InvalidDataException Invalid(){return new InvalidDataException("夜间模式数据格式不兼容，未写入设置。请使用 Windows 夜间模式开关。");}
    internal sealed class Reader {
        public readonly byte[] Data;public int P;
        public Reader(byte[] data){Data=data;if(data==null || data.Length>1024)throw Invalid();}
        public byte Byte(){if(P>=Data.Length)throw Invalid();return Data[P++];}
        public void Expect(params byte[] expected){foreach(byte b in expected)if(Byte()!=b)throw Invalid();}
        public ulong Var(){ulong n=0;for(int i=0;i<10;i++){byte b=Byte();if(i==9 && b>1)throw Invalid();n|=((ulong)(b&127))<<(i*7);if((b&128)==0)return n;}throw Invalid();}
        public void End(){if(P!=Data.Length)throw Invalid();}
    }
    internal static void Var(List<byte> b,ulong n){while(n>=128){b.Add((byte)((n&127)|128));n>>=7;}b.Add((byte)n);}
    public static NightLightData Parse(byte[] bytes) {
        var r=new Reader(bytes);r.Expect(Header);r.Expect(10,2,1,0,42,6);
        var d=new NightLightData();d.Modified=r.Var();r.Expect(42,43,14);
        ulong length=r.Var();if(length<5 || length>128 || length>(ulong)(r.Data.Length-r.P-3))throw Invalid();
        var inner=new Reader(r.Data.Skip(r.P).Take((int)length).ToArray());r.P+=(int)length;r.Expect(0,0,0);r.End();
        inner.Expect(Header);bool hasTime=false;int last=-1;
        while(true){byte tag=inner.Byte();if(tag==0)break;
            int type=tag&31,id=tag>>5;if(id==6)id=inner.Byte();else if(id==7)throw Invalid();
            if(id<=last)throw Invalid();last=id;
            if(id==0 && type==16){if(inner.Var()!=0)throw Invalid();d.Enabled=true;}
            else if(id==10 && type==16){ulong source=inner.Var();if(source>2 || source==1)throw Invalid();d.Source=(int)(source/2);}
            else if(id==20 && type==6){d.Transition=inner.Var();hasTime=true;}
            else if(id==30 && type==2){byte supported=inner.Byte();if(supported>1)throw Invalid();d.SupportField=new byte[]{0xC2,30,supported};}
            else throw Invalid();
        }
        inner.End();if(!hasTime || d.Transition==0)throw Invalid();return d;
    }
    public byte[] Encode(bool enabled,int source,DateTime now) {
        if(source<0 || source>1)throw Invalid();
        var b=new List<byte>(Header);if(enabled)b.AddRange(new byte[]{16,0});
        if(source!=0)b.AddRange(new byte[]{0xD0,10,2});
        b.AddRange(new byte[]{0xC6,20});Var(b,(ulong)now.ToUniversalTime().ToFileTimeUtc());
        b.AddRange(SupportField);b.Add(0);
        var outer=new List<byte>(Header);outer.AddRange(new byte[]{10,2,1,0,42,6});
        ulong seconds=(ulong)(now.ToUniversalTime()-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
        Var(outer,Math.Max(seconds,Modified+2));outer.AddRange(new byte[]{42,43,14});Var(outer,(ulong)b.Count);
        outer.AddRange(b);outer.AddRange(new byte[]{0,0,0});return outer.ToArray();
    }
}
public class NightLightSnapshot {
    public int Version=1;
    public string User,Created;
    public byte[] State;
}
public interface INightLightPlatform {
    byte[] Read();
    void Set(bool enabled,int source);
}
public sealed class WindowsNightLight : INightLightPlatform {
    public const string StateKey=@"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
    public byte[] Read() {
        using(var key=Registry.CurrentUser.OpenSubKey(StateKey)) {
            if(key==null || key.GetValueKind("Data")!=RegistryValueKind.Binary)throw new InvalidOperationException("这台电脑暂时不能读取夜间模式，请先在 Windows 设置中确认功能可用。");
            byte[] raw=key.GetValue("Data") as byte[];var state=NightLightData.Parse(raw);
            if(state.SupportField.Length>0 && state.SupportField[2]==0)throw new InvalidOperationException("Windows 报告当前显示配置不支持夜间模式。");
            return raw;
        }
    }
    public void Set(bool enabled,int source) {
        byte[] before=Read();var current=NightLightData.Parse(before);
        if(current.Enabled==enabled && current.Source==source)return;
        byte[] next=current.Encode(enabled,source,DateTime.UtcNow);NightLightData.Parse(next);
        using(var key=Registry.CurrentUser.OpenSubKey(StateKey,true)) {
            if(key==null || !(key.GetValue("Data") as byte[] ?? new byte[0]).SequenceEqual(before))
                throw new InvalidOperationException("夜间模式刚刚被其他程序更改，本次未覆盖，请重试。");
            key.SetValue("Data",next,RegistryValueKind.Binary);key.Flush();
        }
        var after=NightLightData.Parse(Read());
        if(after.Enabled!=enabled || after.Source!=source)throw new InvalidOperationException("Windows 尚未保留夜间模式请求，恢复备份已保留。");
    }
    public void RefreshCurrentState() {
        byte[] before=Read();var current=NightLightData.Parse(before);
        // Respect ink mode and a user-disabled Night Light. Do not pulse it
        // off/on or turn it on simply because a strength value was saved.
        if(!current.Enabled)return;
        byte[] next=current.Encode(true,current.Source,DateTime.UtcNow);
        using(var key=Registry.CurrentUser.OpenSubKey(StateKey,true)) {
            if(key==null || !((key.GetValue("Data") as byte[])??new byte[0]).SequenceEqual(before))
                throw new IOException("夜间模式正在被其他程序改变，未强制刷新，请重试。");
            key.SetValue("Data",next,RegistryValueKind.Binary);key.Flush();
        }
        var result=NightLightData.Parse(Read());
        if(!result.Enabled || result.Source!=current.Source)throw new IOException("夜间模式刷新请求尚未保留，请使用系统滑杆。");
    }
}
public sealed class NightLightLink {
    readonly string folder,path;readonly INightLightPlatform platform;
    NightLightSnapshot original;
    public bool Active {get{return original!=null;}}
    public bool? LastRequested;
    public NightLightLink(string folder,INightLightPlatform platform) {
        this.folder=folder;this.platform=platform;path=Path.Combine(folder,"夜间模式恢复.xml");
        if(File.Exists(path)) {
            original=XmlStore.Read<NightLightSnapshot>(path);
            if(original.Version!=1 || original.User!=WindowsPlatform.CurrentUser)throw new InvalidDataException("夜间模式恢复备份无效或不属于当前用户。");
            NightLightData.Parse(original.State);
        }
    }
    public void SetForMode(bool ink) {
        if(original==null) {
            byte[] raw=platform.Read();NightLightData.Parse(raw);
            var captured=new NightLightSnapshot{User=WindowsPlatform.CurrentUser,Created=DateTime.Now.ToString("s"),State=raw};
            XmlStore.Write(path,captured);original=captured; // durable before any write
        }
        platform.Set(!ink,1);LastRequested=!ink;
    }
    public void Restore() {
        if(original==null)return;
        var saved=NightLightData.Parse(original.State);platform.Set(saved.Enabled,saved.Source);
        var after=NightLightData.Parse(platform.Read());
        if(after.Enabled!=saved.Enabled || after.Source!=saved.Source)throw new InvalidOperationException("夜间模式未恢复，备份已保留。");
        string archive=Path.Combine(folder,"历史恢复点");Directory.CreateDirectory(archive);
        File.Move(path,Path.Combine(archive,"夜间模式-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".xml"));
        original=null;LastRequested=null;
    }
}
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace InkAssistant {
public static class CursorAppearance {
    public const string Key=@"Control Panel\Cursors";
    static readonly string[] Roles={"Arrow","Help","AppStarting","Wait","Crosshair","IBeam","NWPen","No","SizeNS","SizeWE","SizeNWSE","SizeNESW","SizeAll","UpArrow","Hand","Pin","Person"};
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)]
    static extern bool SystemParametersInfo(uint action,uint parameter,IntPtr value,uint flags);
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)] static extern int SHLoadIndirectString(string source,StringBuilder value,uint count,IntPtr reserved);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadCursorFromFile(string file);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadCursor(IntPtr instance,IntPtr name);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
    [DllImport("user32.dll",SetLastError=true)] static extern bool GetIconInfo(IntPtr icon,out IconInfo info);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr value);
    [StructLayout(LayoutKind.Sequential)] struct IconInfo {public bool Icon;public uint X,Y;public IntPtr Mask,Color;}
    public static List<RegValue> Capture() {
        return Roles.Concat(new[]{"","Scheme Source"}).Select(name=>WindowsPlatform.ReadReg(Key,name)).ToList();
    }
    public static List<RegValue> BlackScheme() {
        string scheme;
        using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Cursors\Schemes"))
            scheme=key==null?null:key.GetValue("Windows Black",null) as string;
        if(String.IsNullOrWhiteSpace(scheme))throw new InvalidOperationException("找不到 Windows 自带的黑色指针方案，未改动指针。");
        string[] parts=scheme.Split(',');if(parts.Length<Roles.Length)throw new InvalidOperationException("Windows 黑色指针方案格式未知。");
        string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Cursors")+Path.DirectorySeparatorChar;
        var values=new List<RegValue>();
        for(int i=0;i<Roles.Length;i++) {
            string file=Environment.ExpandEnvironmentVariables(parts[i].Trim());
            if(file.Length>0 && (!Path.GetFullPath(file).StartsWith(directory,StringComparison.OrdinalIgnoreCase) || !File.Exists(file)))
                throw new InvalidOperationException("系统黑色指针文件不可用："+Roles[i]);
            values.Add(new RegValue{Key=Key,Name=Roles[i],Kind="String",Exists=true,Value=file});
        }
        string name="Windows Black";
        if(parts.Length>Roles.Length && parts[Roles.Length].StartsWith("@")) {
            var text=new StringBuilder(512);
            if(SHLoadIndirectString(String.Join(",",parts.Skip(Roles.Length)),text,512,IntPtr.Zero)==0 && text.Length>0)name=text.ToString();
        }
        values.Add(new RegValue{Key=Key,Name="",Kind="String",Exists=true,Value=name});
        values.Add(new RegValue{Key=Key,Name="Scheme Source",Kind="DWord",Exists=true,Value="2"});
        return values;
    }
    public static bool HasSnapshot(List<RegValue> values) {
        if(values==null || values.Count!=Roles.Length+2)return false;
        return Roles.Concat(new[]{"","Scheme Source"}).All(name=>values.Count(value=>value!=null && value.Key==Key && value.Name==name)==1) &&
            values.All(value=>!value.Exists || value.Kind=="String" || value.Kind=="ExpandString" || (value.Name=="Scheme Source" && value.Kind=="DWord"));
    }
    public static bool Same(List<RegValue> expected,List<RegValue> actual) {
        if(expected==null || expected.Count==0)return true;
        if(!HasSnapshot(expected))return false;
        if(actual==null)return false;
        return expected.All(value=>ThemeRecovery.SameReg(value,actual.FirstOrDefault(now=>now.Key==value.Key && now.Name==value.Name)));
    }
    public static bool IsBlack(){return Same(BlackScheme(),Capture());}
    public static void Reload(){Native.Check(SystemParametersInfo(0x57,0,IntPtr.Zero,2),"刷新系统鼠标指针");}
    public static void ApplyBlack(List<RegValue> original) {
        if(!HasSnapshot(original))throw new InvalidOperationException("尚未完整保存普通模式鼠标指针，未应用黑色指针。");
        var desired=BlackScheme();
        foreach(var value in desired)WindowsPlatform.WriteReg(value);
        Reload();if(!Same(desired,Capture()))throw new InvalidOperationException("黑色鼠标指针尚未生效，恢复备份已保留。");
    }
    public static void Restore(List<RegValue> original) {
        if(original==null || original.Count==0)return;
        if(!HasSnapshot(original))throw new InvalidOperationException("鼠标指针恢复备份不完整，已停止恢复。");
        foreach(var value in original)WindowsPlatform.WriteReg(value);
        Reload();if(!Same(original,Capture()))throw new InvalidOperationException("普通模式鼠标指针尚未恢复，备份已保留。");
    }
    static string Fingerprint(IntPtr cursor) {
        if(cursor==IntPtr.Zero)throw new InvalidOperationException("无法读取指针资源。");
        IconInfo info;Native.Check(GetIconInfo(cursor,out info),"读取指针图像");
        try {
            using(var memory=new MemoryStream())using(var writer=new BinaryWriter(memory)) {
                writer.Write(info.X);writer.Write(info.Y);
                foreach(IntPtr handle in new[]{info.Mask,info.Color}) {
                    writer.Write(handle!=IntPtr.Zero);if(handle==IntPtr.Zero)continue;
                    using(var bitmap=Image.FromHbitmap(handle)){bitmap.Save(memory,System.Drawing.Imaging.ImageFormat.Bmp);}
                }
                writer.Flush();using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(memory.ToArray()));
            }
        }finally{if(info.Mask!=IntPtr.Zero)DeleteObject(info.Mask);if(info.Color!=IntPtr.Zero)DeleteObject(info.Color);}
    }
    public static string SystemArrowFingerprint(){return Fingerprint(LoadCursor(IntPtr.Zero,new IntPtr(32512)));}
    public static string BlackArrowFingerprint() {
        string file=BlackScheme().First(value=>value.Name=="Arrow").Value;
        IntPtr cursor=LoadCursorFromFile(file);try{return Fingerprint(cursor);}finally{if(cursor!=IntPtr.Zero)DestroyCursor(cursor);}
    }
}
}

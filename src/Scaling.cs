using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace InkAssistant {
public class ScaleSnapshot {public string MonitorId;public int Percent;}
// DPI-only scaling for the DASUNG monitor. It changes the DisplayConfig
// source scale (the same switch the Settings app uses) and never touches
// the display mode, so the resolution stays exactly as it is.
static class Scaling {
    public static bool Allowed(int percent){return percent==100 || percent==125 || percent==150 || percent==175 || percent==200;}
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct MonitorInfoEx {
        public int Size; public Rect Monitor; public Rect Work; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DisplayDevice {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string DeviceKey;
    }
    [StructLayout(LayoutKind.Sequential)] struct DpiGet {
        public uint Type; public uint Size; public uint AdapterLow; public int AdapterHigh; public uint Id;
        public int MinRel; public int CurRel; public int MaxRel;
    }
    [StructLayout(LayoutKind.Sequential)] struct DpiSet {
        public uint Type; public uint Size; public uint AdapterLow; public int AdapterHigh; public uint Id; public int ScaleRel;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct SourceName {
        public uint Type; public uint Size; public uint AdapterLow; public int AdapterHigh; public uint Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string GdiName;
    }

    delegate bool EnumProc(IntPtr hMon,IntPtr hdc,IntPtr rect,IntPtr data);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DevMode {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string DeviceName;
        public short SpecVersion,DriverVersion,Size,DriverExtra;
        public int Fields;
        public int PositionX,PositionY;
        public int DisplayOrientation,DisplayFixedOutput;
        public short Color,Duplex,YResolution,TTOption,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel,Width,Height,DisplayFlags,DisplayFrequency;
        public int ICMMethod,ICMIntent,MediaType,DitherType,Reserved1,Reserved2,PanningWidth,PanningHeight;
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string device,int mode,ref DevMode dm);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc,IntPtr clip,EnumProc cb,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr h,ref MonitorInfoEx mi);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev,uint i,ref DisplayDevice dd,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint numPath,out uint numMode);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint numPath,IntPtr paths,ref uint numMode,IntPtr modes,IntPtr topo);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref DpiGet p);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName p);
    [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref DpiSet p);

    static readonly uint[] DpiVals={100,125,150,175,200,225,250,300,350,400,450,500};

    public class Info {
        public string Device="",Id="",Name="";
        public IntPtr Handle;
        public int Width,Height;
        public bool Dasung;
    }

    public static List<Info> Monitors(string token) {
        var list=new List<Info>();
        EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr h,IntPtr hdc,IntPtr rc,IntPtr data) {
            var mi=new MonitorInfoEx(); mi.Size=Marshal.SizeOf(typeof(MonitorInfoEx));
            if(!GetMonitorInfo(h,ref mi)) return true;
            var dd=new DisplayDevice(); dd.Size=Marshal.SizeOf(typeof(DisplayDevice));
            string id="",name="";
            if(EnumDisplayDevices(mi.Device,0,ref dd,0)) {id=dd.DeviceID;name=dd.DeviceString;}
            list.Add(new Info{Device=mi.Device,Id=id,Name=name,Handle=h,
                Width=mi.Monitor.Right-mi.Monitor.Left,Height=mi.Monitor.Bottom-mi.Monitor.Top,
                Dasung=MonitorMatch.Matches(id+" "+name,token)});
            return true;
        },IntPtr.Zero);
        return list;
    }

    public static string Describe(string token) {
        try {
            Info ink=null;
            foreach(var m in Monitors(token)) if(m.Dasung) ink=m;
            if(ink==null) return I18n.T("monitor.disconnected");
            uint aLow; int aHigh; uint sourceId;
            if(!FindSource(ink.Device,out aLow,out aHigh,out sourceId)) return "找不到该显示器的缩放源。";
            int pct=CurrentPercent(aLow,aHigh,sourceId);
            return (pct>0?pct+"%":"未知")+" · "+ModeSize(ink.Device);
        } catch(Exception error) {return "无法读取缩放："+error.GetType().Name;}
    }

    static int CurrentPercent(uint aLow,int aHigh,uint sourceId) {
        var g=new DpiGet(); g.Type=unchecked((uint)-3); g.Size=(uint)Marshal.SizeOf(typeof(DpiGet));
        g.AdapterLow=aLow; g.AdapterHigh=aHigh; g.Id=sourceId;
        if(DisplayConfigGetDeviceInfo(ref g)!=0) return -1;
        int index=Math.Abs(g.MinRel)+g.CurRel;
        if(index<0||index>=DpiVals.Length) return -1;
        return (int)DpiVals[index];
    }

    static string ModeSize(string device) {
        var dm=new DevMode(); dm.Size=(short)Marshal.SizeOf(typeof(DevMode));
        if(EnumDisplaySettings(device,-1,ref dm)) return dm.Width+"×"+dm.Height;
        return "原分辨率";
    }

    public static bool Apply(int percent,string token,out string message) {
        message="";
        Info ink=null;
        try {foreach(var m in Monitors(token)) if(m.Dasung) ink=m;}
        catch(Exception error) {message="读取显示器失败："+error.Message;return false;}
        if(ink==null) {message="未检测到启用中的 DASUNG；普通屏模式不会改动缩放。";return false;}
        uint aLow; int aHigh; uint sourceId;
        if(!FindSource(ink.Device,out aLow,out aHigh,out sourceId)) {message="找不到该显示器的缩放源，未做改动。";return false;}
        string resolution=ModeSize(ink.Device);
        if(CurrentPercent(aLow,aHigh,sourceId)==percent){message="当前 "+percent+"% · "+resolution;return true;}
        int rc=ApplyScale(aLow,aHigh,sourceId,percent);
        if(rc!=0) {message="缩放设置失败（代码 "+rc+"），分辨率未改动。";return false;}
        if(CurrentPercent(aLow,aHigh,sourceId)!=percent || ModeSize(ink.Device)!=resolution){message="缩放未通过实际核对，请在 Windows 显示设置中检查。";return false;}
        message="缩放已设为 "+percent+"%，分辨率保持 "+ModeSize(ink.Device)+" 不变。";
        return true;
    }
    public static ScaleSnapshot Capture(string token) {
        foreach(var ink in Monitors(token))if(ink.Dasung) {
            uint low,id;int high;if(!FindSource(ink.Device,out low,out high,out id))return null;
            int percent=CurrentPercent(low,high,id);if(percent<=0)return null;
            return new ScaleSnapshot{MonitorId=ink.Id,Percent=percent};
        }
        return null;
    }
    public static void Restore(ScaleSnapshot original,string token) {
        if(original==null)return;
        var current=Capture(token);
        if(current==null)return; // A disconnected display must never redirect the write to the laptop.
        if(!String.Equals(current.MonitorId,original.MonitorId,StringComparison.OrdinalIgnoreCase))return;
        string message;if(!Apply(original.Percent,token,out message))throw new InvalidOperationException(message);
    }

    public static bool IsExclusiveSource(string gdiDevice) {
        uint low,id;int high;return FindSource(gdiDevice,out low,out high,out id);
    }

    static bool FindSource(string gdiDevice,out uint aLow,out int aHigh,out uint sourceId) {
        aLow=0;aHigh=0;sourceId=0;
        uint numPath,numMode;
        if(GetDisplayConfigBufferSizes(2,out numPath,out numMode)!=0) return false;
        IntPtr paths=Marshal.AllocHGlobal((int)numPath*72);
        IntPtr modes=Marshal.AllocHGlobal((int)numMode*64);
        try {
            if(QueryDisplayConfig(2,ref numPath,paths,ref numMode,modes,IntPtr.Zero)!=0) return false;
            for(int i=0;i<numPath;i++) {
                IntPtr p=IntPtr.Add(paths,i*72);
                uint al=(uint)Marshal.ReadInt32(p,0);
                int ah=Marshal.ReadInt32(p,4);
                uint sid=(uint)Marshal.ReadInt32(p,8);
                var sn=new SourceName(); sn.Type=1; sn.Size=(uint)Marshal.SizeOf(typeof(SourceName));
                sn.AdapterLow=al; sn.AdapterHigh=ah; sn.Id=sid;
                if(DisplayConfigGetDeviceInfo(ref sn)!=0) continue;
                if(string.Equals(sn.GdiName,gdiDevice,StringComparison.OrdinalIgnoreCase)) {
                    // Cloned displays share a source and therefore share DPI.
                    // Refuse to change the laptop through that shared source.
                    int shared=0;for(int j=0;j<numPath;j++) {
                        IntPtr other=IntPtr.Add(paths,j*72);
                        if((uint)Marshal.ReadInt32(other,0)==al && Marshal.ReadInt32(other,4)==ah && (uint)Marshal.ReadInt32(other,8)==sid)shared++;
                    }
                    if(shared!=1)return false;
                    aLow=al;aHigh=ah;sourceId=sid;return true;
                }
            }
            return false;
        } finally {
            Marshal.FreeHGlobal(paths);Marshal.FreeHGlobal(modes);
        }
    }

    static int ApplyScale(uint aLow,int aHigh,uint sourceId,int percent) {
        var g=new DpiGet(); g.Type=unchecked((uint)-3); g.Size=(uint)Marshal.SizeOf(typeof(DpiGet));
        g.AdapterLow=aLow; g.AdapterHigh=aHigh; g.Id=sourceId;
        if(DisplayConfigGetDeviceInfo(ref g)!=0) return -1;
        int minAbs=Math.Abs(g.MinRel);
        if(minAbs>=DpiVals.Length) return -2;
        uint recommended=DpiVals[minAbs];
        int idxTarget=Array.IndexOf(DpiVals,(uint)percent);
        int idxRec=Array.IndexOf(DpiVals,recommended);
        if(idxTarget<0||idxRec<0) return -3;
        int rel=idxTarget-idxRec;
        if(rel<g.MinRel || rel>g.MaxRel)return -4;
        var s=new DpiSet(); s.Type=unchecked((uint)-4); s.Size=(uint)Marshal.SizeOf(typeof(DpiSet));
        s.AdapterLow=aLow; s.AdapterHigh=aHigh; s.Id=sourceId; s.ScaleRel=rel;
        return DisplayConfigSetDeviceInfo(ref s);
    }
}
}

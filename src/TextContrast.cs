using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace InkAssistant {
public class GammaSnapshot {
    public string MonitorId;
    public byte[] RampBytes;
}

// Per-display text-contrast tone curves via Win32 SetDeviceGammaRamp.
// Curve math and preset levels (Medium, Strong, Sharp, Solid) follow
// kiteretsu903/eink-assistant ToneCurve.cpp (MIT License).
// No administrator privileges required; only targets the identified exclusive
// DASUNG display and never touches a disconnected or cloned laptop screen.
public static class TextContrast {
    public static readonly string[] Levels={"Off","Medium","Strong","Sharp","Solid"};

    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateDC(string driver,string device,string output,IntPtr initData);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll",SetLastError=true)] static extern bool GetDeviceGammaRamp(IntPtr hdc,ushort[] ramp);
    [DllImport("gdi32.dll",SetLastError=true)] static extern bool SetDeviceGammaRamp(IntPtr hdc,ushort[] ramp);

    public static bool Allowed(string level) {
        return !String.IsNullOrEmpty(level) && Levels.Contains(level);
    }
    public static string Label(string level) {
        switch(level) {
            case "Medium": return "适中";
            case "Strong": return "增强";
            case "Sharp": return "锐利";
            case "Solid": return "浓黑";
            default: return "关闭";
        }
    }
    public static double Evaluate(double input,string level) {
        double knee=0.0,gamma=1.0,blackPoint=0.0,whitePoint=1.0;
        switch(level) {
            case "Medium": knee=0.65;gamma=2.10;blackPoint=0.0;break;
            case "Strong": knee=0.80;gamma=2.70;blackPoint=0.0;break;
            case "Sharp": knee=1.00;gamma=5.00;blackPoint=0.10;break;
            case "Solid": knee=1.00;gamma=6.00;blackPoint=0.34;break;
            default: return Math.Max(0.0,Math.Min(input,1.0));
        }
        double v=Math.Max(0.0,Math.Min(input,1.0));
        double hi=Math.Max(whitePoint,blackPoint+0.001);
        if(blackPoint>0.0 || hi<1.0)v=Math.Max(0.0,Math.Min((v-blackPoint)/(hi-blackPoint),1.0));
        if(knee<=0.0 || v<=0.0 || v>=knee)return v;
        double u=Math.Max(0.0,Math.Min(v/knee,1.0));
        double weight=1.0-(u*u*(3.0-2.0*u));
        return Math.Max(0.0,Math.Min((1.0-weight)*v+weight*Math.Pow(v,gamma),1.0));
    }
    public static ushort[] BuildRamp(string level) {
        var ramp=new ushort[768];
        for(int i=0;i<256;i++) {
            double x=i/255.0;
            ushort val=(ushort)Math.Round(Evaluate(x,level)*65535.0);
            ramp[i]=ramp[256+i]=ramp[512+i]=val;
        }
        return ramp;
    }
    public static byte[] Pack(ushort[] ramp) {
        if(ramp==null || ramp.Length!=768)return null;
        var bytes=new byte[1536];
        Buffer.BlockCopy(ramp,0,bytes,0,1536);
        return bytes;
    }
    public static ushort[] Unpack(byte[] bytes) {
        if(bytes==null || bytes.Length!=1536)return null;
        var ramp=new ushort[768];
        Buffer.BlockCopy(bytes,0,ramp,0,1536);
        return ramp;
    }
    static Scaling.Info FindExclusiveDasung(string token,out string reason) {
        reason="";
        Scaling.Info ink=null;
        try {
            foreach(var m in Scaling.Monitors(token))if(m.Dasung)ink=m;
        }catch(Exception error){reason="读取显示器失败："+error.Message;return null;}
        if(ink==null){reason="未检测到启用中的目标墨水屏；普通屏不会改动文字加黑曲线。";return null;}
        if(!Scaling.IsExclusiveSource(ink.Device)){reason="复制屏幕共享显示源，已跳过文字加黑以保护笔记本屏幕。";return null;}
        return ink;
    }
    public static GammaSnapshot Capture(string token) {
        string ignored;
        var ink=FindExclusiveDasung(token,out ignored);
        if(ink==null)return null;
        IntPtr dc=CreateDC("DISPLAY",ink.Device,null,IntPtr.Zero);
        if(dc==IntPtr.Zero)return null;
        try {
            var ramp=new ushort[768];
            if(!GetDeviceGammaRamp(dc,ramp))return null;
            return new GammaSnapshot{MonitorId=ink.Id,RampBytes=Pack(ramp)};
        }finally{DeleteDC(dc);}
    }
    public static bool Apply(string level,GammaSnapshot original,string token,out string message) {
        message="";
        if(!Allowed(level)){message="未知的文字加黑档位。";return false;}
        string reason;
        var ink=FindExclusiveDasung(token,out reason);
        if(ink==null){message=reason;return false;}
        ushort[] desired;
        if(level=="Off") {
            desired=original!=null && String.Equals(original.MonitorId,ink.Id,StringComparison.OrdinalIgnoreCase)
                ? Unpack(original.RampBytes) : null;
            if(desired==null)desired=BuildRamp("Off");
        }else {
            desired=BuildRamp(level);
        }
        IntPtr dc=CreateDC("DISPLAY",ink.Device,null,IntPtr.Zero);
        if(dc==IntPtr.Zero){message="无法打开目标墨水屏显示设备上下文，未改动 Gamma。";return false;}
        try {
            if(!SetDeviceGammaRamp(dc,desired)) {
                int code=Marshal.GetLastWin32Error();
                message="系统未接受文字加黑曲线（代码 "+code+"），原显示保持不变。";
                return false;
            }
            var readback=new ushort[768];
            if(!GetDeviceGammaRamp(dc,readback) || readback[128]!=desired[128]) {
                message="文字加黑曲线未通过读回核对。";
                return false;
            }
            message=level=="Off"?"文字加黑：已关闭":"文字加黑："+Label(level)+"（仅墨水屏）";
            return true;
        }finally{DeleteDC(dc);}
    }
    public static void Restore(GammaSnapshot original,string token) {
        if(original==null || original.RampBytes==null || original.RampBytes.Length!=1536)return;
        string ignored;
        var ink=FindExclusiveDasung(token,out ignored);
        if(ink==null)return; // Disconnected display must never write to the laptop.
        if(!String.Equals(ink.Id,original.MonitorId,StringComparison.OrdinalIgnoreCase))return;
        ushort[] ramp=Unpack(original.RampBytes);
        if(ramp==null)return;
        IntPtr dc=CreateDC("DISPLAY",ink.Device,null,IntPtr.Zero);
        if(dc==IntPtr.Zero)return;
        try {
            if(!SetDeviceGammaRamp(dc,ramp))
                throw new InvalidOperationException("原 Gamma 曲线尚未恢复，备份已保留。");
        }finally{DeleteDC(dc);}
    }
}
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace InkAssistant {
public enum GlyphKind { None, AutoSwitch, Startup, Warmth, DarkMode, Contrast, Scale, TextDarken, EyeCare, Dimmer, Brightness, Schedule }

public sealed class UiPalette {
    public bool HighContrast,Dark;
    public int RawAccent;
    public Color Canvas,Card,CardBorder,CardHighlight,Divider,TrayBg,TrayBorder,RowHover,Text,MutedText;
    public Color Accent,AccentHover,AccentPressed,AccentText;
    public Color ButtonBg,ButtonHover,ButtonPressed,ButtonBorder,ButtonEdgeHighlight;
    public Color DotActive,DotHalo,DotInactive;
    public Color ToggleOffBg,ToggleOffHoverBg,ToggleOffBorder,ToggleOnBg,ToggleOnHoverBg,ToggleKnobOn,ToggleKnobOff;
    public Color SliderTrack,SliderBorder,SliderFill,SliderThumbBg,SliderThumbBorder,SliderThumbInner;
    public Color InputBg,InputHoverBg,InputBorder,InputBottomEdge,DisabledBg,DisabledText;
    public Color MenuBg,MenuBorder,MenuHover,MenuSeparator;
    public float BorderWidth;

    public static bool IsDarkMode() {
        if(SystemInformation.HighContrast)return false;
        try {
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) {
                if(key!=null) {
                    object raw=key.GetValue("AppsUseLightTheme");
                    if(raw is int)return ((int)raw)==0;
                }
            }
        }catch{}
        return false;
    }

    public static int ReadRawAccent() {
        try {
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM")) {
                if(key!=null) {
                    object raw=key.GetValue("AccentColor");
                    if(raw is int)return (int)raw;
                }
            }
        }catch{}
        return unchecked((int)0xFFD47800); // Default Windows 11 Blue #0078D4 (ABGR)
    }

    static Color AccentFromRaw(int abgr) {
        int r=abgr&0xFF,g=(abgr>>8)&0xFF,b=(abgr>>16)&0xFF;
        // Fallback if registry returns near-black or near-white invalid color
        if((r+g+b)<30 || (r+g+b)>740)return Color.FromArgb(0,120,212);
        return Color.FromArgb(r,g,b);
    }

    static Color Blend(Color a,Color b,float t) {
        t=Math.Max(0f,Math.Min(1f,t));
        return Color.FromArgb(
            (int)Math.Round(a.R+(b.R-a.R)*t),
            (int)Math.Round(a.G+(b.G-a.G)*t),
            (int)Math.Round(a.B+(b.B-a.B)*t));
    }

    static double RelativeLuminance(Color c) {
        Func<int,double> ch=v=>{double s=v/255.0;return s<=0.03928?s/12.92:Math.Pow((s+0.055)/1.055,2.4);};
        return 0.2126*ch(c.R)+0.7152*ch(c.G)+0.0722*ch(c.B);
    }

    static double ContrastRatio(Color a,Color b) {
        double l1=RelativeLuminance(a),l2=RelativeLuminance(b);
        return (Math.Max(l1,l2)+0.05)/(Math.Min(l1,l2)+0.05);
    }

    static Color MakeDarkModeAccent(Color baseColor) {
        // WinUI 3 dark mode uses AccentLight2 (~38-46% lifted toward white) for crisp readability on #202020/#2B2B2B
        Color c=baseColor;
        for(int i=0;i<6 && RelativeLuminance(c)<0.36;i++)c=Blend(c,Color.White,0.22f);
        if(RelativeLuminance(c)<0.32)c=Color.FromArgb(96,205,255);
        return c;
    }

    static Color MakeLightModeAccent(Color baseColor) {
        // WinUI 3 light mode uses AccentDark1 so white foreground meets >= 4.5:1 contrast
        Color c=Blend(baseColor,Color.Black,0.12f);
        for(int i=0;i<6 && ContrastRatio(c,Color.White)<4.5;i++)c=Blend(c,Color.Black,0.16f);
        return c;
    }

    public static UiPalette Current() {
        int rawAccent=ReadRawAccent();
        if(SystemInformation.HighContrast) {
            Color bg=SystemColors.Window;
            Color fg=SystemColors.WindowText;
            bool darkHc=(bg.R*299+bg.G*587+bg.B*114)/1000<128;
            Color hover=darkHc?Color.FromArgb(38,38,38):Color.FromArgb(238,238,238);
            Color pressed=darkHc?Color.FromArgb(66,66,66):Color.FromArgb(218,218,218);
            Color soft=darkHc?Color.FromArgb(26,26,26):Color.FromArgb(245,245,245);
            Color div=darkHc?Color.FromArgb(95,95,95):Color.FromArgb(180,180,180);
            return new UiPalette {
                HighContrast=true,Dark=darkHc,RawAccent=rawAccent,BorderWidth=1.5f,
                Canvas=bg,Card=bg,CardBorder=fg,CardHighlight=fg,Divider=div,
                TrayBg=bg,TrayBorder=fg,RowHover=hover,Text=fg,MutedText=fg,
                Accent=fg,AccentHover=fg,AccentPressed=fg,AccentText=bg,
                ButtonBg=bg,ButtonHover=hover,ButtonPressed=pressed,ButtonBorder=fg,ButtonEdgeHighlight=fg,
                DotActive=fg,DotHalo=soft,DotInactive=bg,
                ToggleOffBg=bg,ToggleOffHoverBg=hover,ToggleOffBorder=fg,ToggleOnBg=fg,ToggleOnHoverBg=fg,ToggleKnobOn=bg,ToggleKnobOff=fg,
                SliderTrack=bg,SliderBorder=fg,SliderFill=fg,SliderThumbBg=bg,SliderThumbBorder=fg,SliderThumbInner=fg,
                InputBg=bg,InputHoverBg=hover,InputBorder=fg,InputBottomEdge=fg,DisabledBg=bg,DisabledText=SystemColors.GrayText,
                MenuBg=bg,MenuBorder=fg,MenuHover=hover,MenuSeparator=div
            };
        }
        Color sysBase=AccentFromRaw(rawAccent);
        if(IsDarkMode()) {
            Color accent=MakeDarkModeAccent(sysBase);
            Color accentHover=Blend(accent,Color.White,0.12f);
            Color accentPressed=Blend(accent,Color.Black,0.14f);
            Color darkInk=Color.FromArgb(10,16,22);
            Color accentText=ContrastRatio(accent,darkInk)>=ContrastRatio(accent,Color.White)?darkInk:Color.White;
            return new UiPalette {
                HighContrast=false,Dark=true,RawAccent=rawAccent,BorderWidth=1.0f,
                Canvas=Color.FromArgb(32,32,32),         // Win11 #202020 Mica Base
                Card=Color.FromArgb(43,43,43),           // Win11 #2B2B2B Card Surface
                CardBorder=Color.FromArgb(56,56,56),     // Subtle 1px hairline
                CardHighlight=Color.FromArgb(66,66,66),  // Top subtle elevation edge
                Divider=Color.FromArgb(54,54,54),
                TrayBg=Color.FromArgb(34,34,34),
                TrayBorder=Color.FromArgb(52,52,52),
                RowHover=Color.FromArgb(53,53,53),
                Text=Color.FromArgb(245,245,245),
                MutedText=Color.FromArgb(166,166,166),
                Accent=accent,
                AccentHover=accentHover,
                AccentPressed=accentPressed,
                AccentText=accentText,
                ButtonBg=Color.FromArgb(52,52,52),
                ButtonHover=Color.FromArgb(60,60,60),
                ButtonPressed=Color.FromArgb(46,46,46),
                ButtonBorder=Color.FromArgb(66,66,66),
                ButtonEdgeHighlight=Color.FromArgb(78,78,78),
                DotActive=Color.FromArgb(108,203,95),    // Win11 SystemFillColorSuccess
                DotHalo=Color.FromArgb(41,62,42),
                DotInactive=Color.FromArgb(130,130,130),
                ToggleOffBg=Color.FromArgb(39,39,39),    // Hollow WinUI 3 switch track
                ToggleOffHoverBg=Color.FromArgb(50,50,50),
                ToggleOffBorder=Color.FromArgb(156,156,156),
                ToggleOnBg=accent,
                ToggleOnHoverBg=accentHover,
                ToggleKnobOn=accentText,
                ToggleKnobOff=Color.FromArgb(207,207,207),
                SliderTrack=Color.FromArgb(118,118,118),
                SliderBorder=Color.FromArgb(90,90,90),
                SliderFill=accent,
                SliderThumbBg=Color.FromArgb(69,69,69),  // WinUI 3 Dark Thumb Outer
                SliderThumbBorder=Color.FromArgb(92,92,92),
                SliderThumbInner=accent,
                InputBg=Color.FromArgb(45,45,45),
                InputHoverBg=Color.FromArgb(54,54,54),
                InputBorder=Color.FromArgb(66,66,66),
                InputBottomEdge=Color.FromArgb(148,148,148),
                DisabledBg=Color.FromArgb(40,40,40),
                DisabledText=Color.FromArgb(118,118,118),
                MenuBg=Color.FromArgb(44,44,44),
                MenuBorder=Color.FromArgb(66,66,66),
                MenuHover=Color.FromArgb(58,58,58),
                MenuSeparator=Color.FromArgb(60,60,60)
            };
        }
        Color lightAccent=MakeLightModeAccent(sysBase);
        Color lightHover=Blend(lightAccent,Color.White,0.10f);
        Color lightPressed=Blend(lightAccent,Color.Black,0.14f);
        return new UiPalette {
            HighContrast=false,Dark=false,RawAccent=rawAccent,BorderWidth=1.0f,
            Canvas=Color.FromArgb(243,243,243),          // Win11 #F3F3F3 Solid Base
            Card=Color.FromArgb(255,255,255),            // Win11 #FFFFFF Card Surface
            CardBorder=Color.FromArgb(229,229,229),
            CardHighlight=Color.FromArgb(218,218,218),   // Subtle bottom hairline
            Divider=Color.FromArgb(235,235,235),
            TrayBg=Color.FromArgb(239,239,239),
            TrayBorder=Color.FromArgb(224,224,224),
            RowHover=Color.FromArgb(245,245,245),
            Text=Color.FromArgb(26,26,26),
            MutedText=Color.FromArgb(94,94,94),
            Accent=lightAccent,
            AccentHover=lightHover,
            AccentPressed=lightPressed,
            AccentText=Color.White,
            ButtonBg=Color.FromArgb(251,251,251),
            ButtonHover=Color.FromArgb(245,245,245),
            ButtonPressed=Color.FromArgb(238,238,238),
            ButtonBorder=Color.FromArgb(226,226,226),
            ButtonEdgeHighlight=Color.FromArgb(204,204,204),
            DotActive=Color.FromArgb(15,123,15),         // Win11 SystemFillColorSuccess
            DotHalo=Color.FromArgb(223,246,221),
            DotInactive=Color.FromArgb(158,158,158),
            ToggleOffBg=Color.FromArgb(251,251,251),     // Hollow WinUI 3 switch track
            ToggleOffHoverBg=Color.FromArgb(242,242,242),
            ToggleOffBorder=Color.FromArgb(134,134,134),
            ToggleOnBg=lightAccent,
            ToggleOnHoverBg=lightHover,
            ToggleKnobOn=Color.White,
            ToggleKnobOff=Color.FromArgb(92,92,92),
            SliderTrack=Color.FromArgb(182,182,182),
            SliderBorder=Color.FromArgb(196,196,196),
            SliderFill=lightAccent,
            SliderThumbBg=Color.White,
            SliderThumbBorder=Color.FromArgb(206,206,206),
            SliderThumbInner=lightAccent,
            InputBg=Color.White,
            InputHoverBg=Color.FromArgb(249,249,249),
            InputBorder=Color.FromArgb(222,222,222),
            InputBottomEdge=Color.FromArgb(136,136,136),
            DisabledBg=Color.FromArgb(245,245,245),
            DisabledText=Color.FromArgb(156,156,156),
            MenuBg=Color.FromArgb(249,249,249),
            MenuBorder=Color.FromArgb(218,218,218),
            MenuHover=Color.FromArgb(236,236,236),
            MenuSeparator=Color.FromArgb(230,230,230)
        };
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd,string subAppName,string subIdList);

    static int ToColorRef(Color c){return c.R|(c.G<<8)|(c.B<<16);}

    public void ApplyTitleBar(IntPtr handle) {
        if(handle==IntPtr.Zero)return;
        int dark=Dark && !HighContrast ? 1 : 0;
        try {
            if(DwmSetWindowAttribute(handle,20,ref dark,4)!=0)DwmSetWindowAttribute(handle,19,ref dark,4);
            // Win11 rounded window corners (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2)
            int cornerPref=HighContrast ? 1 : 2;
            DwmSetWindowAttribute(handle,33,ref cornerPref,4);
            if(!HighContrast) {
                // Seamless Win11 title bar matching layered canvas color (DWMWA_CAPTION_COLOR = 35)
                int captionColor=ToColorRef(Canvas);
                int textColor=ToColorRef(Text);
                int borderColor=ToColorRef(CardBorder);
                DwmSetWindowAttribute(handle,35,ref captionColor,4);
                DwmSetWindowAttribute(handle,36,ref textColor,4);
                DwmSetWindowAttribute(handle,34,ref borderColor,4);
            } else {
                int defColor=unchecked((int)0xFFFFFFFF); // DWMWA_COLOR_DEFAULT
                DwmSetWindowAttribute(handle,35,ref defColor,4);
                DwmSetWindowAttribute(handle,36,ref defColor,4);
                DwmSetWindowAttribute(handle,34,ref defColor,4);
            }
        }catch{}
    }

    public void ApplyScrollBarTheme(IntPtr handle) {
        if(handle==IntPtr.Zero)return;
        try {
            SetWindowTheme(handle,Dark && !HighContrast ? "DarkMode_Explorer" : "Explorer",null);
        }catch{}
    }

    public void ApplyDarkControlTheme(IntPtr handle,string darkTheme) {
        if(handle==IntPtr.Zero)return;
        try {
            SetWindowTheme(handle,Dark && !HighContrast ? darkTheme : "Explorer",null);
        }catch{}
    }
}

public static class RoundedGraphics {
    public static GraphicsPath RoundedRect(RectangleF bounds,float radius) {
        var path=new GraphicsPath();
        float maxRadius=Math.Min(bounds.Width,bounds.Height)/2f;
        float r=Math.Max(0.5f,Math.Min(radius,maxRadius));
        float d=r*2f;
        path.AddArc(bounds.X,bounds.Y,d,d,180,90);
        path.AddArc(bounds.Right-d,bounds.Y,d,d,270,90);
        path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
        path.AddArc(bounds.X,bounds.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }

    public static void DrawGlyph(Graphics g,GlyphKind kind,RectangleF r,Color color,float stroke) {
        if(kind==GlyphKind.None)return;
        using(var pen=new Pen(color,stroke){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
        using(var brush=new SolidBrush(color)) {
            float cx=r.X+r.Width/2f,cy=r.Y+r.Height/2f,w=r.Width,h=r.Height;
            switch(kind) {
                case GlyphKind.AutoSwitch:
                    using(var scr=RoundedRect(new RectangleF(r.X+1f,r.Y+1.5f,w-2f,h*0.64f),2.2f))g.DrawPath(pen,scr);
                    g.DrawLine(pen,cx-w*0.22f,r.Bottom-1.5f,cx+w*0.22f,r.Bottom-1.5f);
                    g.DrawLine(pen,cx,r.Y+1.5f+h*0.64f,cx,r.Bottom-1.5f);
                    break;
                case GlyphKind.Startup:
                    g.DrawArc(pen,r.X+2f,r.Y+2.5f,w-4f,h-4f,-55,290);
                    g.DrawLine(pen,cx,r.Y+1f,cx,cy);
                    break;
                case GlyphKind.Warmth:
                    float sr=w*0.22f;
                    g.DrawEllipse(pen,cx-sr,cy-sr,sr*2f,sr*2f);
                    for(int i=0;i<8;i++) {
                        double a=i*Math.PI/4.0;
                        float r1=w*0.34f,r2=w*0.46f;
                        g.DrawLine(pen,cx+(float)(Math.Cos(a)*r1),cy+(float)(Math.Sin(a)*r1),
                            cx+(float)(Math.Cos(a)*r2),cy+(float)(Math.Sin(a)*r2));
                    }
                    break;
                case GlyphKind.DarkMode:
                    using(var moon=new GraphicsPath()) {
                        moon.AddArc(r.X+2f,r.Y+1.5f,w-4f,h-3f,35,250);
                        moon.AddArc(r.X+w*0.36f,r.Y+1.5f,w-5.5f,h-5f,265,-190);
                        moon.CloseFigure();
                        g.DrawPath(pen,moon);
                    }
                    break;
                case GlyphKind.Contrast:
                    var cr=new RectangleF(r.X+1.5f,r.Y+1.5f,w-3f,h-3f);
                    g.DrawEllipse(pen,cr);
                    g.FillPie(brush,cr.X,cr.Y,cr.Width,cr.Height,90,180);
                    break;
                case GlyphKind.Scale:
                    using(var box=RoundedRect(new RectangleF(r.X+1.5f,r.Y+1.5f,w-3f,h-3f),2.2f))g.DrawPath(pen,box);
                    g.DrawLine(pen,r.X+w*0.35f,r.Bottom-h*0.35f,r.Right-w*0.28f,r.Y+h*0.28f);
                    g.DrawLine(pen,r.Right-w*0.5f,r.Y+h*0.28f,r.Right-w*0.28f,r.Y+h*0.28f);
                    g.DrawLine(pen,r.Right-w*0.28f,r.Y+h*0.28f,r.Right-w*0.28f,r.Y+h*0.5f);
                    break;
                case GlyphKind.TextDarken:
                    g.DrawLine(pen,r.X+w*0.20f,r.Bottom-2f,cx,r.Y+2f);
                    g.DrawLine(pen,cx,r.Y+2f,r.Right-w*0.20f,r.Bottom-2f);
                    g.DrawLine(pen,r.X+w*0.31f,r.Y+h*0.64f,r.Right-w*0.31f,r.Y+h*0.64f);
                    break;
                case GlyphKind.EyeCare:
                    using(var eye=new GraphicsPath()) {
                        eye.AddBezier(r.X+1f,cy, cx-w*0.22f,r.Y+1.5f, cx+w*0.22f,r.Y+1.5f, r.Right-1f,cy);
                        eye.AddBezier(r.Right-1f,cy, cx+w*0.22f,r.Bottom-1.5f, cx-w*0.22f,r.Bottom-1.5f, r.X+1f,cy);
                        g.DrawPath(pen,eye);
                    }
                    float pr=w*0.16f;
                    g.FillEllipse(brush,cx-pr,cy-pr,pr*2f,pr*2f);
                    break;
                case GlyphKind.Dimmer:
                    var dr=new RectangleF(r.X+1.8f,r.Y+1.8f,w-3.6f,h-3.6f);
                    g.DrawEllipse(pen,dr);
                    g.FillPie(brush,dr.X,dr.Y,dr.Width,dr.Height,270,180);
                    break;
                case GlyphKind.Brightness:
                    float br=w*0.24f;
                    g.DrawEllipse(pen,cx-br,cy-br,br*2f,br*2f);
                    g.DrawLine(pen,cx,r.Y+1f,cx,r.Y+h*0.22f);
                    g.DrawLine(pen,cx,r.Bottom-h*0.22f,cx,r.Bottom-1f);
                    g.DrawLine(pen,r.X+1f,cy,r.X+w*0.22f,cy);
                    g.DrawLine(pen,r.Right-w*0.22f,cy,r.Right-1f,cy);
                    break;
                case GlyphKind.Schedule:
                    g.DrawEllipse(pen,r.X+1.5f,r.Y+1.5f,w-3f,h-3f);
                    g.DrawLine(pen,cx,cy,cx,r.Y+h*0.26f);
                    g.DrawLine(pen,cx,cy,r.Right-w*0.28f,cy+h*0.14f);
                    break;
            }
        }
    }
}

public sealed class StatusOrb : Control {
    public UiPalette Palette=UiPalette.Current();
    public bool Active;
    public StatusOrb() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Size=new Size(30,30);TabStop=false;
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color bg=Parent!=null?Parent.BackColor:Palette.Canvas;
        using(var b=new SolidBrush(bg))e.Graphics.FillRectangle(b,ClientRectangle);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        float size=Math.Min(Width,Height)-2f;
        float ox=(Width-size)/2f,oy=(Height-size)/2f;
        using(var halo=new SolidBrush(Active?Palette.DotHalo:Palette.TrayBg))g.FillEllipse(halo,ox,oy,size,size);
        if(Palette.HighContrast) {
            using(var pen=new Pen(Palette.CardBorder,1.5f))g.DrawEllipse(pen,ox+0.5f,oy+0.5f,size-1f,size-1f);
        }else {
            using(var pen=new Pen(Active?Palette.DotHalo:Palette.CardBorder,1f))g.DrawEllipse(pen,ox+0.5f,oy+0.5f,size-1f,size-1f);
        }
        float inner=size*0.38f;
        float ix=(Width-inner)/2f,iy=(Height-inner)/2f;
        using(var dot=new SolidBrush(Active?Palette.DotActive:Palette.DotInactive))g.FillEllipse(dot,ix,iy,inner,inner);
        if(Palette.HighContrast && !Active) {
            using(var pen=new Pen(Palette.CardBorder,1.3f))g.DrawEllipse(pen,ix,iy,inner,inner);
        }
    }
}

public sealed class RoundedCard : TableLayoutPanel {
    public UiPalette Palette=UiPalette.Current();
    public float CornerRadius=8f; // Win11 Fluent standard Overlay/Card radius
    public RoundedCard() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        ColumnCount=1;RowCount=0;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100F));
        Size=Size.Empty;
        AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Dock=DockStyle.Fill;
        Padding=new Padding(14,12,14,12);
        Margin=new Padding(0,0,0,10);
    }
    public override Size GetPreferredSize(Size proposedSize) {
        int w=proposedSize.Width;
        if(w<=1 || w==int.MaxValue) {
            int parentW=Parent!=null?Parent.ClientSize.Width-Parent.Padding.Horizontal-Margin.Horizontal:0;
            w=Math.Max(Width,parentW);
        }
        if(w<=1)return base.GetPreferredSize(proposedSize);
        int innerW=Math.Max(1,w-Padding.Horizontal);
        int h=Padding.Vertical;
        foreach(Control c in Controls) {
            if(!c.Visible)continue;
            int childW=Math.Max(1,innerW-c.Margin.Horizontal);
            Size cs=c.GetPreferredSize(new Size(childW,0));
            h+=cs.Height+c.Margin.Vertical;
        }
        return new Size(w,h);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        using(var canvas=new SolidBrush(Palette.Canvas))e.Graphics.FillRectangle(canvas,ClientRectangle);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        var rect=new RectangleF(0.5f,0.5f,Math.Max(1f,Width-1.25f),Math.Max(1f,Height-1.25f));
        using(var path=RoundedGraphics.RoundedRect(rect,CornerRadius)) {
            using(var fill=new SolidBrush(Palette.Card))g.FillPath(fill,path);
            using(var pen=new Pen(Palette.CardBorder,Palette.BorderWidth))g.DrawPath(pen,path);
        }
        if(!Palette.HighContrast && Width>CornerRadius*2+4) {
            // Subtle WinUI 3 elevation hairline (top highlight in dark mode, bottom shadow in light mode)
            float y=Palette.Dark ? 1.0f : Height-1.0f;
            using(var edge=new Pen(Palette.CardHighlight,1f))
                g.DrawLine(edge,CornerRadius,y,Width-CornerRadius,y);
        }
    }
}

public sealed class ResponsiveHeader : Panel {
    public UiPalette Palette=UiPalette.Current();
    readonly StatusOrb orb;
    readonly Label title,subtitle;
    readonly PillButton action;
    public ResponsiveHeader(StatusOrb orb,Label title,Label subtitle,PillButton action) {
        this.orb=orb;this.title=title;this.subtitle=subtitle;this.action=action;
        Size=Size.Empty;AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Dock=DockStyle.Fill;Margin=new Padding(0,0,0,10);
        Controls.Add(orb);Controls.Add(title);Controls.Add(subtitle);Controls.Add(action);
    }
    public override Size GetPreferredSize(Size proposedSize) {
        int w=proposedSize.Width;
        if(w<=1 || w==int.MaxValue) {
            int parentW=Parent!=null?Parent.ClientSize.Width-Parent.Padding.Horizontal-Margin.Horizontal:0;
            w=Math.Max(Width,parentW);
        }
        Size ts=title.GetPreferredSize(Size.Empty);
        Size ss=subtitle.GetPreferredSize(Size.Empty);
        Size acts=action.GetPreferredSize(Size.Empty);
        int textW=Math.Max(ts.Width,ss.Width);
        int textH=ts.Height+2+ss.Height;
        int orbSize=Math.Max(28,Math.Min(36,textH-2));
        int leftW=orbSize+10+textW;
        int topH=Math.Max(orbSize,Math.Max(textH,acts.Height));
        if(w<=1)return new Size(leftW+12+acts.Width,topH);
        bool wrap=leftW+12+acts.Width>w;
        int totalH=wrap?Math.Max(orbSize,textH)+8+acts.Height:topH;
        return new Size(w,totalH);
    }
    bool layingOut;
    protected override void OnLayout(LayoutEventArgs levent) {
        base.OnLayout(levent);
        if(layingOut || Width<=1)return;
        layingOut=true;
        try {
            Size ts=title.GetPreferredSize(Size.Empty);
            Size ss=subtitle.GetPreferredSize(Size.Empty);
            Size acts=action.GetPreferredSize(Size.Empty);
            if(title.Size!=ts)title.Size=ts;
            if(subtitle.Size!=ss)subtitle.Size=ss;
            if(action.Size!=acts)action.Size=acts;
            int textW=Math.Max(ts.Width,ss.Width);
            int textH=ts.Height+2+ss.Height;
            int orbSize=Math.Max(28,Math.Min(36,textH-2));
            int leftW=orbSize+10+textW;
            int topH=Math.Max(orbSize,textH);
            bool wrap=leftW+12+acts.Width>Width;

            var orbRect=new Rectangle(0,Math.Max(0,(topH-orbSize)/2),orbSize,orbSize);
            if(orb.Bounds!=orbRect)orb.Bounds=orbRect;
            int tx=orbSize+10;
            var tLoc=new Point(tx,0);
            if(title.Location!=tLoc)title.Location=tLoc;
            var sLoc=new Point(tx,ts.Height+2);
            if(subtitle.Location!=sLoc)subtitle.Location=sLoc;
            Point aLoc=wrap
                ? new Point(0,topH+8)
                : new Point(Math.Max(tx+textW+8,Width-acts.Width),Math.Max(0,(topH-acts.Height)/2));
            if(action.Location!=aLoc)action.Location=aLoc;
        }finally{layingOut=false;}
    }
}

public sealed class SegmentedGrid : TableLayoutPanel {
    public UiPalette Palette=UiPalette.Current();
    public float CornerRadius=6f;
    public SegmentedGrid(int columns) {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        ColumnCount=columns;RowCount=1;
        for(int i=0;i<columns;i++)ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100F/columns));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Size=Size.Empty;AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Dock=DockStyle.Fill;
        Padding=new Padding(3,3,3,3);
        Margin=new Padding(0,0,0,10);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color outerBg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var clear=new SolidBrush(outerBg))e.Graphics.FillRectangle(clear,ClientRectangle);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        var rect=new RectangleF(0.5f,0.5f,Math.Max(1f,Width-1.25f),Math.Max(1f,Height-1.25f));
        using(var path=RoundedGraphics.RoundedRect(rect,CornerRadius)) {
            using(var fill=new SolidBrush(Palette.TrayBg))g.FillPath(fill,path);
            using(var pen=new Pen(Palette.TrayBorder,Palette.BorderWidth))g.DrawPath(pen,path);
        }
    }
}

public sealed class SegmentedTray : FlowLayoutPanel {
    public UiPalette Palette=UiPalette.Current();
    public float CornerRadius=6f;
    public SegmentedTray() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Size=Size.Empty;
        AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Dock=DockStyle.Fill;WrapContents=true;
        FlowDirection=FlowDirection.LeftToRight;
        Padding=new Padding(3,3,3,3);
        Margin=new Padding(0,2,0,4);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color outerBg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var clear=new SolidBrush(outerBg))e.Graphics.FillRectangle(clear,ClientRectangle);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        var rect=new RectangleF(0.5f,0.5f,Math.Max(1f,Width-1.25f),Math.Max(1f,Height-1.25f));
        using(var path=RoundedGraphics.RoundedRect(rect,CornerRadius)) {
            using(var fill=new SolidBrush(Palette.TrayBg))g.FillPath(fill,path);
            using(var pen=new Pen(Palette.TrayBorder,Palette.BorderWidth))g.DrawPath(pen,path);
        }
    }
}

public sealed class PillButton : Button {
    public UiPalette Palette=UiPalette.Current();
    public bool Selected,Subtle,FullPill,Segmented;
    public float CornerRadius=5f; // Win11 Fluent ControlCornerRadius (4-6px)
    bool hovered,pressed;
    public PillButton() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
        AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Cursor=Cursors.Hand;
        Padding=new Padding(10,3,10,3);
    }
    public override Size GetPreferredSize(Size proposedSize) {
        Size text=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        int w=Math.Max(MinimumSize.Width,text.Width+Padding.Horizontal+4);
        int h=Math.Max(MinimumSize.Height,text.Height+Padding.Vertical+8);
        return new Size(w,h);
    }
    protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hovered=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color parentBg=Segmented?Palette.TrayBg:(Parent!=null?Parent.BackColor:Palette.Card);
        using(var brush=new SolidBrush(parentBg))e.Graphics.FillRectangle(brush,ClientRectangle);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        Color parentBg=Segmented?Palette.TrayBg:(Parent!=null?Parent.BackColor:Palette.Card);
        using(var clear=new SolidBrush(parentBg))g.FillRectangle(clear,ClientRectangle);

        Color fill,border,fg;
        bool drawBorder=true;
        bool drawElevationEdge=false;
        if(!Enabled) {
            fill=Palette.DisabledBg;border=Palette.CardBorder;fg=Palette.DisabledText;
        }else if(Selected) {
            fill=pressed?Palette.AccentPressed:hovered?Palette.AccentHover:Palette.Accent;
            border=Palette.Accent;fg=Palette.AccentText;
            drawBorder=Palette.HighContrast;
        }else if(Segmented) {
            fill=pressed?Palette.ButtonPressed:hovered?Palette.ButtonHover:Palette.TrayBg;
            border=Palette.TrayBg;fg=Palette.Text;drawBorder=false;
        }else if(Subtle) {
            fill=pressed?Palette.ButtonPressed:hovered?Palette.ButtonHover:Palette.ButtonBg;
            border=Palette.ButtonBorder;fg=Palette.Text;
            drawElevationEdge=!Palette.HighContrast && !pressed;
        }else {
            fill=pressed?Palette.ButtonPressed:hovered?Palette.ButtonHover:Palette.ButtonBg;
            border=Palette.ButtonBorder;fg=Palette.Text;
            drawElevationEdge=!Palette.HighContrast && !pressed;
        }
        var rect=new RectangleF(0.5f,0.5f,Math.Max(1f,Width-1.25f),Math.Max(1f,Height-1.25f));
        float radius=FullPill?rect.Height/2f:CornerRadius;
        using(var path=RoundedGraphics.RoundedRect(rect,radius)) {
            using(var b=new SolidBrush(fill))g.FillPath(b,path);
            if(drawBorder)using(var p=new Pen(border,Palette.BorderWidth))g.DrawPath(p,path);
        }
        if(drawElevationEdge && Width>radius*2+2) {
            // WinUI 3 ControlElevationBorder: crisp top specular in dark mode, subtle bottom lip in light mode
            float edgeY=Palette.Dark ? 1.0f : Height-1.0f;
            using(var ep=new Pen(Palette.ButtonEdgeHighlight,1f))
                g.DrawLine(ep,radius,edgeY,Width-radius,edgeY);
        }
        if(Focused && ShowFocusCues && Enabled) {
            var focusRect=RectangleF.Inflate(rect,-2f,-2f);
            if(focusRect.Width>4 && focusRect.Height>4) {
                using(var fpath=RoundedGraphics.RoundedRect(focusRect,Math.Max(2f,radius-1.5f)))
                using(var fpen=new Pen(Selected?Palette.AccentText:Palette.Accent,1.2f){DashStyle=DashStyle.Dot})
                    g.DrawPath(fpen,fpath);
            }
        }
        TextRenderer.DrawText(g,Text,Font,ClientRectangle,fg,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
}

public sealed class SettingToggleRow : CheckBox {
    public UiPalette Palette=UiPalette.Current();
    public GlyphKind Glyph=GlyphKind.None;
    public bool ShowDivider;
    bool hovered,pressed;
    public SettingToggleRow() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AutoSize=true;Dock=DockStyle.Fill;UseVisualStyleBackColor=false;
        Cursor=Cursors.Hand;
        Margin=Padding.Empty;
    }
    int TrackHeight(){int h=Math.Max(20,(int)Math.Round(Font.Height*1.12f));return h%2==0?h:h+1;}
    int TrackWidth(int h){return h*2;} // Authentic WinUI 3 2:1 ToggleSwitch proportion (e.g. 40x20)
    int IconSize(){return Math.Max(14,(int)Math.Round(Font.Height*0.86f));}
    public override Size GetPreferredSize(Size proposedSize) {
        int th=TrackHeight(),tw=TrackWidth(th),icon=Glyph==GlyphKind.None?0:IconSize()+10;
        Size text=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        int minW=icon+text.Width+tw+16;
        int w=proposedSize.Width>minW && proposedSize.Width<int.MaxValue?proposedSize.Width:minW;
        int h=Math.Max(th+14,text.Height+14);
        return new Size(w,h);
    }
    protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);Invalidate();}
    protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hovered=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaintBackground(PaintEventArgs e) {
        using(var b=new SolidBrush(Palette.Card))e.Graphics.FillRectangle(b,ClientRectangle);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        using(var clear=new SolidBrush(Palette.Card))g.FillRectangle(clear,ClientRectangle);

        if(hovered && Enabled) {
            var hr=new RectangleF(0f,1.5f,Math.Max(1f,Width-1f),Math.Max(1f,Height-(ShowDivider?4f:3f)));
            using(var hp=RoundedGraphics.RoundedRect(hr,5f))
            using(var hb=new SolidBrush(Palette.RowHover))g.FillPath(hb,hp);
        }

        int left=6;
        if(Glyph!=GlyphKind.None) {
            int ic=IconSize();
            var iconRect=new RectangleF(left,(Height-ic)/2f,ic,ic);
            RoundedGraphics.DrawGlyph(g,Glyph,iconRect,Enabled?Palette.MutedText:Palette.DisabledText,Palette.HighContrast?1.6f:1.35f);
            left+=ic+10;
        }

        int th=TrackHeight(),tw=TrackWidth(th);
        float tx=Math.Max(left+4,Width-tw-6);
        float ty=(Height-th)/2f;
        var textRect=new Rectangle(left,0,Math.Max(1,(int)tx-left-6),Height);
        TextRenderer.DrawText(g,Text,Font,textRect,Enabled?Palette.Text:Palette.DisabledText,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);

        // Authentic Win11 WinUI 3 ToggleSwitch
        var trackRect=new RectangleF(tx,ty,tw,th);
        Color trackFill=!Enabled?Palette.DisabledBg:Checked?(hovered?Palette.ToggleOnHoverBg:Palette.ToggleOnBg):(hovered?Palette.ToggleOffHoverBg:Palette.ToggleOffBg);
        Color trackBorder=!Enabled?Palette.CardBorder:Checked?trackFill:Palette.ToggleOffBorder;
        using(var path=RoundedGraphics.RoundedRect(trackRect,th/2f)) {
            using(var fill=new SolidBrush(trackFill))g.FillPath(fill,path);
            using(var pen=new Pen(trackBorder,Palette.HighContrast?1.5f:1.1f))g.DrawPath(pen,path);
        }
        float baseKnob=Math.Max(10f,th-8f);
        float knobH=hovered&&Enabled ? Math.Min(th-6f,baseKnob+1.5f) : baseKnob;
        float knobW=pressed&&Enabled ? Math.Min(tw*0.48f,knobH+3f) : knobH;
        float pad=(th-knobH)/2f;
        float kx=Checked?trackRect.Right-pad-knobW:trackRect.Left+pad;
        float ky=trackRect.Top+pad;
        Color knobColor=!Enabled?Palette.DisabledText:Checked?Palette.ToggleKnobOn:Palette.ToggleKnobOff;
        using(var kp=RoundedGraphics.RoundedRect(new RectangleF(kx,ky,knobW,knobH),knobH/2f))
        using(var kb=new SolidBrush(knobColor))g.FillPath(kb,kp);

        if(Focused && ShowFocusCues && Enabled) {
            var fr=new RectangleF(0.75f,1.5f,Math.Max(1f,Width-1.5f),Math.Max(1f,Height-(ShowDivider?4f:3f)));
            using(var fp=RoundedGraphics.RoundedRect(fr,5f))
            using(var fpen=new Pen(Palette.Accent,1.1f){DashStyle=DashStyle.Dot})g.DrawPath(fpen,fp);
        }
        if(ShowDivider) {
            using(var dp=new Pen(Palette.Divider,1f))g.DrawLine(dp,6,Height-1,Width-6,Height-1);
        }
    }
}

public sealed class SmoothSlider : TrackBar {
    public UiPalette Palette=UiPalette.Current();
    bool dragging,hovered;
    public SmoothSlider() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AutoSize=false;Size=new Size(60,30);Cursor=Cursors.Hand;
    }
    protected override Size DefaultSize {get{return new Size(60,30);}}
    public override Size GetPreferredSize(Size proposedSize){return new Size(40,Height);}
    protected override void OnValueChanged(EventArgs e){base.OnValueChanged(e);Invalidate();}
    protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
    void SetFromX(int x) {
        if(!Enabled || Maximum<=Minimum)return;
        float thumbR=ThumbRadius();
        float left=thumbR+2f,right=Math.Max(left+1f,Width-thumbR-2f);
        float ratio=Math.Max(0f,Math.Min(1f,(x-left)/(right-left)));
        int next=Minimum+(int)Math.Round(ratio*(Maximum-Minimum));
        if(next!=Value)Value=next;
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Left && Enabled){Focus();dragging=true;Capture=true;SetFromX(e.X);}
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if(dragging && Enabled)SetFromX(e.X);
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if(dragging){dragging=false;Capture=false;Invalidate();}
        base.OnMouseUp(e);
    }
    float ThumbRadius(){return Math.Max(8.5f,Math.Min(10f,Height*0.31f));}
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color bg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var b=new SolidBrush(bg))e.Graphics.FillRectangle(b,ClientRectangle);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        Color bg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var clear=new SolidBrush(bg))g.FillRectangle(clear,ClientRectangle);

        float tr=ThumbRadius();
        float left=tr+2f,right=Math.Max(left+2f,Width-tr-2f);
        // Win11 Fluent slim 4px rail (keep thicker 6px rail in High Contrast for E-Ink visibility)
        float trackH=Palette.HighContrast ? 6f : 4f;
        float cy=Height/2f;
        var trackRect=new RectangleF(left,cy-trackH/2f,right-left,trackH);
        using(var tp=RoundedGraphics.RoundedRect(trackRect,trackH/2f)) {
            using(var tb=new SolidBrush(Enabled?Palette.SliderTrack:Palette.DisabledBg))g.FillPath(tb,tp);
            if(Palette.HighContrast)using(var tpen=new Pen(Palette.SliderBorder,1.4f))g.DrawPath(tpen,tp);
        }
        float ratio=Maximum>Minimum?(float)(Value-Minimum)/(Maximum-Minimum):0f;
        float knobX=left+ratio*(right-left);
        float fillW=Math.Max(0f,knobX-left);
        if(fillW>1f) {
            var fillRect=new RectangleF(left,cy-trackH/2f,fillW,trackH);
            using(var fp=RoundedGraphics.RoundedRect(fillRect,trackH/2f))
            using(var fb=new SolidBrush(Enabled?Palette.SliderFill:Palette.DisabledText))g.FillPath(fb,fp);
        }
        // WinUI 3 iconic dual-ring thumb: outer neutral disc + accent inner dot that expands on hover & contracts on press
        var outerRect=new RectangleF(knobX-tr,cy-tr,tr*2f,tr*2f);
        using(var kb=new SolidBrush(Enabled?Palette.SliderThumbBg:Palette.DisabledBg))g.FillEllipse(kb,outerRect);
        using(var kp=new Pen(Enabled?Palette.SliderThumbBorder:Palette.DisabledText,Palette.HighContrast?1.8f:1.1f))g.DrawEllipse(kp,outerRect);

        float innerScale=dragging?0.44f:hovered?0.64f:0.54f;
        float ir=Math.Max(3.5f,tr*innerScale);
        var innerRect=new RectangleF(knobX-ir,cy-ir,ir*2f,ir*2f);
        using(var ib=new SolidBrush(Enabled?Palette.SliderThumbInner:Palette.DisabledText))g.FillEllipse(ib,innerRect);
    }
}

public sealed class FluentComboBox : ComboBox {
    public UiPalette Palette=UiPalette.Current();
    bool hovered;
    const int WM_PAINT=0x000F,WM_PRINT=0x0317,WM_PRINTCLIENT=0x0318;
    public FluentComboBox() {
        DropDownStyle=ComboBoxStyle.DropDownList;
        DrawMode=DrawMode.OwnerDrawFixed;
        FlatStyle=FlatStyle.Flat;
        ItemHeight=22;
        Cursor=Cursors.Hand;
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        Palette.ApplyDarkControlTheme(Handle,"DarkMode_CFD");
    }
    protected override void OnFontChanged(EventArgs e) {
        base.OnFontChanged(e);
        ItemHeight=Math.Max(18,Font.Height+2);
        if(Parent!=null)Parent.PerformLayout();
    }
    public override Size GetPreferredSize(Size proposedSize) {
        Size s=base.GetPreferredSize(proposedSize);
        return new Size(s.Width,Math.Max(s.Height,Height));
    }
    protected override void OnMouseEnter(EventArgs e){hovered=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hovered=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnDrawItem(DrawItemEventArgs e) {
        if(e.Index<0 || e.Index>=Items.Count)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        bool comboEdit=(e.State&DrawItemState.ComboBoxEdit)!=0;
        Color bg=comboEdit ? Palette.InputBg : (selected ? Palette.RowHover : Palette.MenuBg);
        Color fg=Enabled ? Palette.Text : Palette.DisabledText;
        using(var b=new SolidBrush(bg))g.FillRectangle(b,e.Bounds);
        if(!comboEdit && selected && Enabled) {
            var pill=new RectangleF(e.Bounds.X+3f,e.Bounds.Y+2f,Math.Max(1f,e.Bounds.Width-6f),Math.Max(1f,e.Bounds.Height-4f));
            using(var p=RoundedGraphics.RoundedRect(pill,4f))
            using(var hb=new SolidBrush(Palette.MenuHover))g.FillPath(hb,p);
            var bar=new RectangleF(e.Bounds.X+5f,e.Bounds.Y+6f,3f,Math.Max(6f,e.Bounds.Height-12f));
            using(var bp=RoundedGraphics.RoundedRect(bar,1.5f))
            using(var ab=new SolidBrush(Palette.Accent))g.FillPath(ab,bp);
        }
        var textRect=new Rectangle(e.Bounds.X+(comboEdit?8:12),e.Bounds.Y,Math.Max(1,e.Bounds.Width-(comboEdit?28:18)),e.Bounds.Height);
        string text=GetItemText(Items[e.Index]);
        TextRenderer.DrawText(g,text,Font,textRect,fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if(m.Msg==WM_PAINT) {
            using(var g=Graphics.FromHwnd(Handle))PaintFluentChrome(g);
        }else if((m.Msg==WM_PRINT || m.Msg==WM_PRINTCLIENT) && m.WParam!=IntPtr.Zero) {
            using(var g=Graphics.FromHdc(m.WParam))PaintFluentChrome(g);
        }
    }
    void PaintFluentChrome(Graphics g) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        Color outerBg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var ob=new SolidBrush(outerBg))g.FillRectangle(ob,0,0,Width,Height);

        var rect=new RectangleF(0.5f,0.5f,Math.Max(1f,Width-1.25f),Math.Max(1f,Height-1.25f));
        Color fill=!Enabled?Palette.DisabledBg:(hovered||DroppedDown)?Palette.InputHoverBg:Palette.InputBg;
        Color border=!Enabled?Palette.CardBorder:(Focused||DroppedDown)?Palette.Accent:Palette.InputBorder;
        using(var path=RoundedGraphics.RoundedRect(rect,5f)) {
            using(var fb=new SolidBrush(fill))g.FillPath(fb,path);
            using(var bp=new Pen(border,Palette.HighContrast?1.5f:1f))g.DrawPath(bp,path);
        }
        if(!Palette.HighContrast && Enabled && Width>14) {
            float y=Height-1.0f;
            using(var ep=new Pen((Focused||DroppedDown)?Palette.Accent:Palette.InputBottomEdge,(Focused||DroppedDown)?1.8f:1f))
                g.DrawLine(ep,5f,y,Width-5f,y);
        }
        string text=SelectedIndex>=0 && SelectedIndex<Items.Count ? GetItemText(Items[SelectedIndex]) : "";
        var textRect=new Rectangle(10,0,Math.Max(1,Width-32),Height);
        TextRenderer.DrawText(g,text,Font,textRect,Enabled?Palette.Text:Palette.DisabledText,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);

        // Win11 sleek chevron glyph
        float cx=Width-15f,cy=Height/2f;
        using(var cp=new Pen(Enabled?Palette.MutedText:Palette.DisabledText,1.4f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
            g.DrawLines(cp,new[]{new PointF(cx-4f,cy-1.8f),new PointF(cx,cy+2.2f),new PointF(cx+4f,cy-1.8f)});
        }
    }
}

public sealed class FluentInputFrame : Panel {
    public UiPalette Palette=UiPalette.Current();
    bool innerFocused;
    public FluentInputFrame() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
    }
    public void BindInput(Control inner) {
        inner.Enter+=(s,e)=>{innerFocused=true;Invalidate();};
        inner.Leave+=(s,e)=>{innerFocused=false;Invalidate();};
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color outer=Parent!=null?Parent.BackColor:Palette.Card;
        using(var b=new SolidBrush(outer))e.Graphics.FillRectangle(b,ClientRectangle);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        var rect=new RectangleF(0.5f,0.5f,Math.Max(1f,Width-1.25f),Math.Max(1f,Height-1.25f));
        using(var path=RoundedGraphics.RoundedRect(rect,5f)) {
            using(var fb=new SolidBrush(Palette.InputBg))g.FillPath(fb,path);
            using(var bp=new Pen(innerFocused?Palette.Accent:Palette.InputBorder,Palette.HighContrast?1.5f:1f))g.DrawPath(bp,path);
        }
        if(!Palette.HighContrast && Width>12) {
            float y=Height-1.2f;
            using(var ep=new Pen(innerFocused?Palette.Accent:Palette.InputBottomEdge,innerFocused?2.0f:1f))
                g.DrawLine(ep,5f,y,Width-5f,y);
        }
    }
}

public sealed class FluentMenuRenderer : ToolStripProfessionalRenderer {
    public UiPalette Palette=UiPalette.Current();
    public FluentMenuRenderer(UiPalette palette) : base(new FluentColorTable(palette)) {
        Palette=palette;
        RoundedEdges=true;
    }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
        using(var b=new SolidBrush(Palette.MenuBg))e.Graphics.FillRectangle(b,e.AffectedBounds);
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
        var r=new Rectangle(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        using(var p=new Pen(Palette.MenuBorder,1f))e.Graphics.DrawRectangle(p,r);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
        if(!e.Item.Selected || !e.Item.Enabled)return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var r=new RectangleF(4f,1f,Math.Max(1f,e.Item.Width-8f),Math.Max(1f,e.Item.Height-2f));
        using(var path=RoundedGraphics.RoundedRect(r,4f))
        using(var b=new SolidBrush(Palette.MenuHover))g.FillPath(b,path);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
        e.TextColor=e.Item.Enabled?Palette.Text:Palette.DisabledText;
        base.OnRenderItemText(e);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
        int y=e.Item.Height/2;
        using(var p=new Pen(Palette.MenuSeparator,1f))e.Graphics.DrawLine(p,10,y,e.Item.Width-10,y);
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
        e.ArrowColor=Palette.MutedText;
        base.OnRenderArrow(e);
    }
    sealed class FluentColorTable : ProfessionalColorTable {
        readonly UiPalette p;
        public FluentColorTable(UiPalette palette){p=palette;}
        public override Color ToolStripDropDownBackground {get{return p.MenuBg;}}
        public override Color MenuBorder {get{return p.MenuBorder;}}
        public override Color MenuItemBorder {get{return Color.Transparent;}}
        public override Color MenuItemSelected {get{return p.MenuHover;}}
        public override Color ImageMarginGradientBegin {get{return p.MenuBg;}}
        public override Color ImageMarginGradientMiddle {get{return p.MenuBg;}}
        public override Color ImageMarginGradientEnd {get{return p.MenuBg;}}
        public override Color SeparatorDark {get{return p.MenuSeparator;}}
        public override Color SeparatorLight {get{return p.MenuSeparator;}}
    }
}

public sealed class InlineDivider : Control {
    public UiPalette Palette=UiPalette.Current();
    public InlineDivider() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Dock=DockStyle.Fill;Height=1;Margin=new Padding(0,7,0,7);TabStop=false;
    }
    public override Size GetPreferredSize(Size proposedSize) {
        return new Size(Math.Max(1,proposedSize.Width),1);
    }
    protected override void OnPaint(PaintEventArgs e) {
        using(var p=new Pen(Palette.Divider,1f))e.Graphics.DrawLine(p,0,0,Width,0);
    }
}

public sealed class GlyphCaption : Label {
    public UiPalette Palette=UiPalette.Current();
    public GlyphKind Glyph=GlyphKind.None;
    public GlyphCaption() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AutoSize=true;
    }
    int IconSize(){return Math.Max(13,(int)Math.Round(Font.Height*0.82f));}
    public override Size GetPreferredSize(Size proposedSize) {
        int ic=Glyph==GlyphKind.None?0:IconSize()+8;
        Size text=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        return new Size(ic+text.Width+4,Math.Max(IconSize()+4,text.Height+2));
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        Color bg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var b=new SolidBrush(bg))e.Graphics.FillRectangle(b,ClientRectangle);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        Color bg=Parent!=null?Parent.BackColor:Palette.Card;
        using(var clear=new SolidBrush(bg))g.FillRectangle(clear,ClientRectangle);
        int left=0;
        if(Glyph!=GlyphKind.None) {
            int ic=IconSize();
            RoundedGraphics.DrawGlyph(g,Glyph,new RectangleF(1f,(Height-ic)/2f,ic,ic),Palette.MutedText,Palette.HighContrast?1.5f:1.35f);
            left=ic+8;
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(left,0,Math.Max(1,Width-left),Height),Palette.Text,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
}
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace InkAssistant {
public class MainForm : Form {
    readonly Engine engine;
    Debouncer debounce;
    readonly ManualModeHold manualHold=new ManualModeHold();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer dimSaveTimer=new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer hwApplyTimer=new System.Windows.Forms.Timer();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly StatusOrb orb=new StatusOrb();
    readonly Label status=new Label(),monitor=new Label(),nightStatus=new Label(),scaleStatus=new Label(),gammaStatus=new Label();
    readonly Label eyeCareStatus=new Label(),dimStatus=new Label(),hwBrightnessStatus=new Label();
    readonly List<Label> mutedLabels=new List<Label>();
    readonly List<GlyphCaption> glyphCaptions=new List<GlyphCaption>();
    readonly List<InlineDivider> dividers=new List<InlineDivider>();
    readonly List<RoundedCard> cards=new List<RoundedCard>();
    readonly List<SegmentedTray> trays=new List<SegmentedTray>();
    readonly SegmentedGrid modeTray,tabTray;
    readonly FlowLayoutPanel headerRow;
    readonly TableLayoutPanel titleStack;
    bool aligningHeader;
    readonly FluentInputFrame numBox=new FluentInputFrame();
    readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
    readonly Dictionary<int,PillButton> scaleButtons=new Dictionary<int,PillButton>();
    readonly Dictionary<string,PillButton> gammaButtons=new Dictionary<string,PillButton>();
    readonly Dictionary<string,PillButton> eyeCareButtons=new Dictionary<string,PillButton>();
    readonly PillButton inkButton,normalButton,quitButton,applyButton;
    readonly PillButton tabInkBtn,tabEyeBtn,tabSetBtn;
    readonly PillButton flushButton,nightBtn,hideInkBtn,hideSetBtn,helpBtn,refreshMonBtn;
    readonly TableLayoutPanel tabInkPage,tabEyePage,tabSetPage;
    int activeTab;
    bool lastHighContrast,lastDarkMode;
    UiPalette palette=UiPalette.Current();
    Icon trayIcon;
    readonly SettingToggleRow automatic=new SettingToggleRow(),startup=new SettingToggleRow(),warm=new SettingToggleRow(),dark=new SettingToggleRow(),crispFont=new SettingToggleRow();
    readonly SettingToggleRow hwBrightnessToggle=new SettingToggleRow(),eyeCareScheduleToggle=new SettingToggleRow();
    readonly GlyphCaption paletteCaption,scaleLabel,gammaLabel,eyeCareLabel,dimLabel,hwLabel,warmthLabel,scheduleCaption;
    readonly GlyphCaption monitorCaption,speedCaption,langCaption;
    readonly GlobalHotkeys hotkeys=new GlobalHotkeys();
    readonly SmoothSlider strength=new SmoothSlider(),dimSlider=new SmoothSlider(),hwBrightnessSlider=new SmoothSlider();
    readonly NumericUpDown strengthNumber=new NumericUpDown();
    readonly FluentComboBox profile=new FluentComboBox(),scheduleMode=new FluentComboBox();
    readonly FluentComboBox monitorCombo=new FluentComboBox(),speedCombo=new FluentComboBox(),langCombo=new FluentComboBox();
    List<MonitorOption> monitorOptions=new List<MonitorOption>();
    readonly Panel viewport=new Panel();
    readonly TableLayoutPanel body;
    readonly EventWaitHandle showEvent,restoreEvent,autoEvent;
    bool updating,quitting,preview,working;
    DateTime nextScan=DateTime.MinValue;
    DateTime nextHwDescribe=DateTime.MinValue;
    string cachedHwSummary="";
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValueName="EInkDock";

    public MainForm(Engine engine,bool preview,EventWaitHandle show,EventWaitHandle restore,EventWaitHandle auto) {
        this.engine=engine;this.preview=preview;showEvent=show;restoreEvent=restore;autoEvent=auto;
        I18n.SetLanguage(engine.Config.Language);
        debounce=CreateDebouncer();
        SuspendLayout();
        Text=I18n.T("app.title")+" "+typeof(Engine).Assembly.GetName().Version.ToString(3);
        AutoScaleDimensions=new SizeF(96F,96F);AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font("Microsoft YaHei UI",10F);
        ClientSize=new Size(460,550);MinimumSize=new Size(380,360);
        StartPosition=FormStartPosition.CenterScreen;
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{Icon=SystemIcons.Application;}

        viewport.Dock=DockStyle.Fill;viewport.AutoScroll=true;Controls.Add(viewport);
        viewport.HandleCreated+=(s,e)=>palette.ApplyScrollBarTheme(viewport.Handle);
        body=Table(1);body.Dock=DockStyle.Top;body.Padding=new Padding(16,12,16,14);
        viewport.Controls.Add(body);
        viewport.SizeChanged+=(s,e)=>{if(!IsDisposed){body.PerformLayout();AlignHeaderQuitButton();}};

        // Persistent Header (Status Orb + Title/Monitor on left, Restore & Exit right-aligned)
        headerRow=Flow();headerRow.Margin=new Padding(0,0,0,10);
        orb.Margin=new Padding(0,4,10,4);
        headerRow.Controls.Add(orb);

        titleStack=Table(1);titleStack.Dock=DockStyle.None;titleStack.Margin=new Padding(0,0,10,4);
        status.AutoSize=true;status.Font=new Font(Font.FontFamily,12F,FontStyle.Bold);
        status.Margin=new Padding(0,0,0,2);
        monitor.AutoSize=true;monitor.Margin=Padding.Empty;
        mutedLabels.Add(monitor);
        AddRow(titleStack,status);
        AddRow(titleStack,monitor);
        headerRow.Controls.Add(titleStack);

        quitButton=ActionButton(I18n.T("btn.quit"),QuitRestoring,88,32,true,false);
        quitButton.Margin=new Padding(0,4,0,4);
        headerRow.Controls.Add(quitButton);
        headerRow.Layout+=(s,e)=>AlignHeaderQuitButton();
        AddRow(body,headerRow);

        // Persistent Mode Switcher (E-Ink / Normal)
        modeTray=new SegmentedGrid(2){Palette=palette,Margin=new Padding(0,0,0,8)};
        inkButton=SegmentButton(I18n.T("mode.eink"),ManualInk,48,34);
        inkButton.Dock=DockStyle.Fill;inkButton.Padding=new Padding(6,2,6,2);inkButton.Margin=new Padding(1,1,2,1);
        normalButton=SegmentButton(I18n.T("mode.normal"),ManualNormal,48,34);
        normalButton.Dock=DockStyle.Fill;normalButton.Padding=new Padding(6,2,6,2);normalButton.Margin=new Padding(2,1,1,1);
        modeTray.Controls.Add(inkButton,0,0);
        modeTray.Controls.Add(normalButton,1,0);
        AddRow(body,modeTray);

        // Win11 Compact 3-Tab Navigation Bar (E-Ink | Eye Care | Settings)
        tabTray=new SegmentedGrid(3){Palette=palette,Margin=new Padding(0,0,0,10)};
        tabInkBtn=NavTabButton(I18n.T("tab.eink"),0);
        tabEyeBtn=NavTabButton(I18n.T("tab.eyecare"),1);
        tabSetBtn=NavTabButton(I18n.T("tab.settings"),2);
        tabTray.Controls.Add(tabInkBtn,0,0);
        tabTray.Controls.Add(tabEyeBtn,1,0);
        tabTray.Controls.Add(tabSetBtn,2,0);
        AddRow(body,tabTray);

        // ==================== TAB 0: E-Ink Page ====================
        tabInkPage=Table(1);tabInkPage.Margin=Padding.Empty;
        var displayCard=CreateCard();

        var paletteRow=SingleRowTable(2);paletteRow.ColumnStyles.Clear();
        paletteRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        paletteRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        paletteRow.Margin=new Padding(0,2,0,2);
        paletteCaption=CreateGlyphCaption(I18n.T("cap.palette"),GlyphKind.Contrast);
        paletteCaption.Margin=new Padding(2,4,12,2);paletteCaption.Anchor=AnchorStyles.Left;
        paletteRow.Controls.Add(paletteCaption,0,0);
        profile.Palette=palette;profile.Dock=DockStyle.Top;profile.Margin=Padding.Empty;
        profile.Items.AddRange(new object[]{I18n.T("profile.light"),I18n.T("profile.contrast")});
        profile.SelectedIndex=engine.Config.Profile=="Contrast"?1:0;
        paletteRow.Controls.Add(profile,1,0);
        AddRow(displayCard,paletteRow);

        AddRow(displayCard,CreateDivider());

        var scaleHeader=Flow();scaleHeader.Margin=new Padding(2,0,0,4);
        scaleLabel=CreateGlyphCaption(I18n.T("cap.scale"),GlyphKind.Scale);
        scaleLabel.Margin=new Padding(0,0,10,2);
        scaleStatus.AutoSize=true;scaleStatus.Margin=new Padding(0,1,0,2);
        mutedLabels.Add(scaleStatus);
        scaleHeader.Controls.Add(scaleLabel);
        scaleHeader.Controls.Add(scaleStatus);
        AddRow(displayCard,scaleHeader);

        var scaleTray=CreateTray();scaleTray.Margin=new Padding(0,2,0,0);
        foreach(int percent in new[]{100,125,150,175,200}) {
            int value=percent;
            var scaleButton=SegmentButton(percent+"%",()=>ApplyScale(value),46,30);
            scaleButton.Padding=new Padding(5,2,5,2);
            scaleButtons[value]=scaleButton;
            scaleTray.Controls.Add(scaleButton);
        }
        AddRow(displayCard,scaleTray);

        AddRow(displayCard,CreateDivider());

        var gammaHeader=Flow();gammaHeader.Margin=new Padding(2,0,0,4);
        gammaLabel=CreateGlyphCaption(I18n.T("cap.darken"),GlyphKind.TextDarken);
        gammaLabel.Margin=new Padding(0,0,10,2);
        gammaStatus.AutoSize=true;gammaStatus.Margin=new Padding(0,1,0,2);
        mutedLabels.Add(gammaStatus);
        gammaHeader.Controls.Add(gammaLabel);
        gammaHeader.Controls.Add(gammaStatus);
        AddRow(displayCard,gammaHeader);

        var gammaTray=CreateTray();gammaTray.Margin=new Padding(0,2,0,0);
        foreach(string lv in TextContrast.Levels) {
            string level=lv;
            var gb=SegmentButton(I18n.ContrastLabel(level),()=>ApplyTextContrast(level),48,30);
            gb.Padding=new Padding(7,2,7,2);
            gammaButtons[level]=gb;
            gammaTray.Controls.Add(gb);
        }
        AddRow(displayCard,gammaTray);

        AddRow(displayCard,CreateDivider());
        AddSettingRow(displayCard,crispFont,I18n.T("toggle.crispfont"),GlyphKind.TextDarken,false);
        AddRow(tabInkPage,displayCard);

        var inkFooter=Flow();inkFooter.Margin=new Padding(0,2,0,0);
        flushButton=ActionButton(I18n.T("btn.flush"),TriggerGhostFlush,74,32,true,false);flushButton.Padding=new Padding(10,2,10,2);flushButton.Margin=new Padding(0,0,8,4);
        hideInkBtn=ActionButton(I18n.T("btn.hide"),()=>Hide(),74,32,true,false);hideInkBtn.Padding=new Padding(10,2,10,2);hideInkBtn.Margin=new Padding(0,0,0,4);
        inkFooter.Controls.Add(flushButton);
        inkFooter.Controls.Add(hideInkBtn);
        AddRow(tabInkPage,inkFooter);
        AddRow(body,tabInkPage);

        // ==================== TAB 1: Eye Care Page ====================
        tabEyePage=Table(1);tabEyePage.Margin=Padding.Empty;tabEyePage.Visible=false;
        var eyeCareCard=CreateCard();

        var eyeCareHeader=Flow();eyeCareHeader.Margin=new Padding(2,0,0,4);
        eyeCareLabel=CreateGlyphCaption(I18n.T("cap.eyecare"),GlyphKind.EyeCare);
        eyeCareLabel.Margin=new Padding(0,0,10,2);
        eyeCareStatus.AutoSize=true;eyeCareStatus.Margin=new Padding(0,1,0,2);
        mutedLabels.Add(eyeCareStatus);
        eyeCareHeader.Controls.Add(eyeCareLabel);
        eyeCareHeader.Controls.Add(eyeCareStatus);
        AddRow(eyeCareCard,eyeCareHeader);

        var eyeCareTray=CreateTray();eyeCareTray.Margin=new Padding(0,2,0,0);
        foreach(string presetId in EyeCarePreset.All) {
            string preset=presetId;
            var pb=SegmentButton(I18n.EyeCareLabel(preset),()=>ApplyEyeCarePreset(preset),42,30);
            pb.Padding=new Padding(7,2,7,2);
            eyeCareButtons[preset]=pb;
            eyeCareTray.Controls.Add(pb);
        }
        AddRow(eyeCareCard,eyeCareTray);

        AddRow(eyeCareCard,CreateDivider());

        var dimHeader=Flow();dimHeader.Margin=new Padding(2,0,0,2);
        dimLabel=CreateGlyphCaption(I18n.T("cap.dimmer"),GlyphKind.Dimmer);
        dimLabel.Margin=new Padding(0,0,10,2);
        dimStatus.AutoSize=true;dimStatus.Margin=new Padding(0,1,0,2);
        mutedLabels.Add(dimStatus);
        dimHeader.Controls.Add(dimLabel);
        dimHeader.Controls.Add(dimStatus);
        AddRow(eyeCareCard,dimHeader);

        dimSlider.Minimum=0;dimSlider.Maximum=EyeCarePreset.MaxDimPercent;dimSlider.TickStyle=TickStyle.None;
        dimSlider.Value=Math.Max(0,Math.Min(EyeCarePreset.MaxDimPercent,engine.Config.EyeCareDim));
        dimSlider.Dock=DockStyle.Fill;dimSlider.Margin=new Padding(0,0,0,2);
        dimSlider.AccessibleName="软件压暗滑杆，0到75%";
        AddRow(eyeCareCard,dimSlider);

        AddRow(eyeCareCard,CreateDivider());

        var hwHeader=Flow();hwHeader.Margin=new Padding(2,0,0,2);
        hwLabel=CreateGlyphCaption(I18n.T("cap.brightness"),GlyphKind.Brightness);
        hwLabel.Margin=new Padding(0,0,10,2);
        hwBrightnessStatus.AutoSize=true;hwBrightnessStatus.Margin=new Padding(0,1,0,2);
        mutedLabels.Add(hwBrightnessStatus);
        hwHeader.Controls.Add(hwLabel);
        hwHeader.Controls.Add(hwBrightnessStatus);
        AddRow(eyeCareCard,hwHeader);

        hwBrightnessSlider.Minimum=EyeCarePreset.MinHardwareBrightness;
        hwBrightnessSlider.Maximum=EyeCarePreset.MaxHardwareBrightness;
        hwBrightnessSlider.TickStyle=TickStyle.None;
        hwBrightnessSlider.Value=Math.Max(EyeCarePreset.MinHardwareBrightness,Math.Min(EyeCarePreset.MaxHardwareBrightness,engine.Config.EyeCareBrightness));
        hwBrightnessSlider.Dock=DockStyle.Fill;hwBrightnessSlider.Margin=new Padding(0,0,0,2);
        hwBrightnessSlider.AccessibleName="硬件亮度目标滑杆，10到100%";
        AddRow(eyeCareCard,hwBrightnessSlider);

        AddRow(eyeCareCard,CreateDivider());

        var warmthHeader=Flow();warmthHeader.Margin=new Padding(2,0,0,2);
        warmthLabel=CreateGlyphCaption(I18n.T("cap.warmth"),GlyphKind.Warmth);
        warmthLabel.Margin=new Padding(0,0,10,2);
        nightStatus.AutoSize=true;nightStatus.Margin=new Padding(0,1,0,2);
        mutedLabels.Add(nightStatus);
        warmthHeader.Controls.Add(warmthLabel);
        warmthHeader.Controls.Add(nightStatus);
        AddRow(eyeCareCard,warmthHeader);

        strength.Minimum=0;strength.Maximum=100;strength.TickStyle=TickStyle.None;
        strength.Value=engine.Config.WarmStrength;strength.Dock=DockStyle.Fill;
        strength.Margin=new Padding(0,0,0,6);strength.AccessibleName="暖色强度滑杆，助手刻度0到100";
        AddRow(eyeCareCard,strength);

        var warmthActions=Flow();warmthActions.Margin=new Padding(0,0,0,2);
        numBox.Palette=palette;numBox.Size=new Size(84,32);numBox.Margin=new Padding(0,0,10,0);
        strengthNumber.BorderStyle=BorderStyle.None;
        strengthNumber.Minimum=0;strengthNumber.Maximum=100;strengthNumber.Value=engine.Config.WarmStrength;
        strengthNumber.Width=72;strengthNumber.AccessibleName="暖色强度数值，助手刻度";
        strengthNumber.HandleCreated+=(s,e)=>{if(strengthNumber.Controls.Count>0)palette.ApplyDarkControlTheme(strengthNumber.Controls[0].Handle,"DarkMode_Explorer");};
        numBox.Controls.Add(strengthNumber);
        numBox.BindInput(strengthNumber);
        numBox.Layout+=(s,e)=>{
            strengthNumber.Width=Math.Max(60,numBox.ClientSize.Width-12);
            strengthNumber.Location=new Point(6,Math.Max(2,(numBox.ClientSize.Height-strengthNumber.Height)/2));
        };
        applyButton=ActionButton(I18n.T("btn.apply"),()=>{engine.SetWarmStrength((int)strengthNumber.Value);RefreshStatus();},64,32,false,false);
        applyButton.Selected=true;applyButton.Padding=new Padding(12,2,12,2);applyButton.Margin=Padding.Empty;
        warmthActions.Controls.Add(numBox);warmthActions.Controls.Add(applyButton);
        AddRow(eyeCareCard,warmthActions);
        strength.ValueChanged+=(s,e)=>{if(strengthNumber.Value!=strength.Value)strengthNumber.Value=strength.Value;};
        strengthNumber.ValueChanged+=(s,e)=>{if(strength.Value!=(int)strengthNumber.Value)strength.Value=(int)strengthNumber.Value;};

        AddRow(eyeCareCard,CreateDivider());

        var scheduleRow=SingleRowTable(2);scheduleRow.ColumnStyles.Clear();
        scheduleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        scheduleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        scheduleRow.Margin=new Padding(0,2,0,0);
        scheduleCaption=CreateGlyphCaption(I18n.T("cap.schedule"),GlyphKind.Schedule);
        scheduleCaption.Margin=new Padding(2,4,12,2);scheduleCaption.Anchor=AnchorStyles.Left;
        scheduleRow.Controls.Add(scheduleCaption,0,0);
        scheduleMode.Palette=palette;scheduleMode.Dock=DockStyle.Top;scheduleMode.Margin=Padding.Empty;
        foreach(string m in EyeCareSchedule.Modes)scheduleMode.Items.Add(I18n.ScheduleLabel(m));
        int smIdx=Array.IndexOf(EyeCareSchedule.Modes,engine.Config.EyeCareScheduleMode);
        scheduleMode.SelectedIndex=smIdx>=0?smIdx:0;
        scheduleRow.Controls.Add(scheduleMode,1,0);
        AddRow(eyeCareCard,scheduleRow);

        AddRow(tabEyePage,eyeCareCard);
        AddRow(body,tabEyePage);

        // ==================== TAB 2: Settings Page ====================
        tabSetPage=Table(1);tabSetPage.Margin=Padding.Empty;tabSetPage.Visible=false;

        var deviceCard=CreateCard();
        // Target E-Ink Monitor Selector
        var monRow=SingleRowTable(3);monRow.ColumnStyles.Clear();
        monRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        monRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        monRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        monRow.Margin=new Padding(0,2,0,2);
        monitorCaption=CreateGlyphCaption(I18n.T("cap.target_monitor"),GlyphKind.AutoSwitch);
        monitorCaption.Margin=new Padding(2,4,10,2);monitorCaption.Anchor=AnchorStyles.Left;
        monRow.Controls.Add(monitorCaption,0,0);
        monitorCombo.Palette=palette;monitorCombo.Dock=DockStyle.Top;monitorCombo.Margin=Padding.Empty;
        monRow.Controls.Add(monitorCombo,1,0);
        refreshMonBtn=ActionButton(I18n.T("btn.refresh_monitors"),()=>PopulateMonitorOptions(),50,28,true,false);
        refreshMonBtn.Padding=new Padding(8,1,8,1);refreshMonBtn.Margin=new Padding(6,0,0,0);refreshMonBtn.Anchor=AnchorStyles.Right;
        monRow.Controls.Add(refreshMonBtn,2,0);
        AddRow(deviceCard,monRow);

        AddRow(deviceCard,CreateDivider());

        // Switch Speed Selector
        var speedRow=SingleRowTable(2);speedRow.ColumnStyles.Clear();
        speedRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        speedRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        speedRow.Margin=new Padding(0,2,0,2);
        speedCaption=CreateGlyphCaption(I18n.T("cap.switch_speed"),GlyphKind.Scale);
        speedCaption.Margin=new Padding(2,4,10,2);speedCaption.Anchor=AnchorStyles.Left;
        speedRow.Controls.Add(speedCaption,0,0);
        speedCombo.Palette=palette;speedCombo.Dock=DockStyle.Top;speedCombo.Margin=Padding.Empty;
        speedCombo.Items.AddRange(new object[]{I18n.T("speed.fast"),I18n.T("speed.steady")});
        speedCombo.SelectedIndex=engine.Config.FastSwitch?0:1;
        speedRow.Controls.Add(speedCombo,1,0);
        AddRow(deviceCard,speedRow);

        AddRow(deviceCard,CreateDivider());

        // Language Selector
        var langRow=SingleRowTable(2);langRow.ColumnStyles.Clear();
        langRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        langRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        langRow.Margin=new Padding(0,2,0,0);
        langCaption=CreateGlyphCaption(I18n.T("cap.language"),GlyphKind.TextDarken);
        langCaption.Margin=new Padding(2,4,10,2);langCaption.Anchor=AnchorStyles.Left;
        langRow.Controls.Add(langCaption,0,0);
        langCombo.Palette=palette;langCombo.Dock=DockStyle.Top;langCombo.Margin=Padding.Empty;
        langCombo.Items.AddRange(new object[]{I18n.T("lang.auto"),I18n.T("lang.zh"),I18n.T("lang.en")});
        langCombo.SelectedIndex=LanguageIndex(engine.Config.Language);
        langRow.Controls.Add(langCombo,1,0);
        AddRow(deviceCard,langRow);
        AddRow(tabSetPage,deviceCard);

        // Toggle Switches Card
        var switchesCard=CreateCard();switchesCard.Padding=new Padding(10,6,10,6);
        AddSettingRow(switchesCard,automatic,I18n.T("toggle.auto"),GlyphKind.AutoSwitch,true);
        AddSettingRow(switchesCard,startup,I18n.T("toggle.startup"),GlyphKind.Startup,true);
        AddSettingRow(switchesCard,warm,I18n.T("toggle.warm"),GlyphKind.Warmth,true);
        AddSettingRow(switchesCard,dark,I18n.T("toggle.dark"),GlyphKind.DarkMode,true);
        AddSettingRow(switchesCard,hwBrightnessToggle,I18n.T("toggle.hwbright"),GlyphKind.Brightness,true);
        AddSettingRow(switchesCard,eyeCareScheduleToggle,I18n.T("toggle.schedule"),GlyphKind.Schedule,false);
        AddRow(tabSetPage,switchesCard);

        // Settings Footer Utility Row
        var footer=Flow();footer.Margin=new Padding(0,2,0,0);
        nightBtn=ActionButton(I18n.T("btn.nightlight"),()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:nightlight"){UseShellExecute=true}),76,32,true,false);nightBtn.Padding=new Padding(8,2,8,2);nightBtn.Margin=new Padding(0,0,6,4);
        hideSetBtn=ActionButton(I18n.T("btn.hide"),()=>Hide(),72,32,true,false);hideSetBtn.Padding=new Padding(8,2,8,2);hideSetBtn.Margin=new Padding(0,0,6,4);
        helpBtn=ActionButton(I18n.T("btn.help"),OpenGuide,54,32,true,false);helpBtn.Padding=new Padding(8,2,8,2);helpBtn.Margin=new Padding(0,0,0,4);
        footer.Controls.Add(nightBtn);
        footer.Controls.Add(hideSetBtn);
        footer.Controls.Add(helpBtn);
        AddRow(tabSetPage,footer);
        AddRow(body,tabSetPage);

        PopulateMonitorOptions();
        SelectTab(0);
        ResumeLayout(true);

        dimSaveTimer.Interval=220;
        dimSaveTimer.Tick+=(s,e)=>{
            dimSaveTimer.Stop();
            if(preview || updating)return;
            Safe(()=>{engine.SetEyeCareDim(dimSlider.Value,true);RefreshStatus();});
        };
        hwApplyTimer.Interval=150;
        hwApplyTimer.Tick+=(s,e)=>{
            hwApplyTimer.Stop();
            if(preview || updating)return;
            Safe(()=>{engine.SetEyeCareBrightness(hwBrightnessSlider.Value,true);nextHwDescribe=DateTime.MinValue;RefreshStatus();});
        };
        dimSlider.ValueChanged+=(s,e)=>{
            if(updating)return;
            dimStatus.Text=dimSlider.Value+"% · "+I18n.T("status.only_normal");
            if(preview)return;
            Safe(()=>{engine.SetEyeCareDim(dimSlider.Value,false);});
            dimSaveTimer.Stop();dimSaveTimer.Start();
        };
        hwBrightnessSlider.ValueChanged+=(s,e)=>{
            if(updating)return;
            hwBrightnessStatus.Text=I18n.T("status.hw_target")+" "+hwBrightnessSlider.Value+"%";
            if(preview)return;
            hwApplyTimer.Stop();hwApplyTimer.Start();
        };

        dark.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.Config.DarkNormal=dark.Checked;engine.Save();engine.MaintainNightLight();RefreshStatus();});};
        warm.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.Config.WarmNormal=warm.Checked;engine.Save();engine.MaintainNightLight();engine.MaintainEyeCare(true);RefreshStatus();});};
        crispFont.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.SetCrispInkFont(crispFont.Checked);RefreshStatus();});};
        hwBrightnessToggle.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.SetEyeCareHardwareBrightness(hwBrightnessToggle.Checked);nextHwDescribe=DateTime.MinValue;RefreshStatus();});};
        eyeCareScheduleToggle.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.SetEyeCareSchedule(eyeCareScheduleToggle.Checked);nextHwDescribe=DateTime.MinValue;RefreshStatus();});};
        scheduleMode.SelectedIndexChanged+=(s,e)=>{
            if(updating || scheduleMode.SelectedIndex<0 || scheduleMode.SelectedIndex>=EyeCareSchedule.Modes.Length)return;
            Safe(()=>{engine.SetEyeCareScheduleMode(EyeCareSchedule.Modes[scheduleMode.SelectedIndex]);RefreshStatus();});
        };
        automatic.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.SetAuto(automatic.Checked,"面板开关");manualHold.Reset();debounce.Reset();nextScan=DateTime.MinValue;RefreshStatus();});};
        profile.SelectedIndexChanged+=(s,e)=>{if(updating)return;Safe(()=>{engine.Config.Profile=profile.SelectedIndex==1?"Contrast":"Light";engine.Save();if(engine.Active)RunChange(()=>engine.Enable(engine.Config.Profile));RefreshStatus();});};
        monitorCombo.SelectedIndexChanged+=(s,e)=>{
            if(updating || monitorCombo.SelectedIndex<0 || monitorCombo.SelectedIndex>=monitorOptions.Count)return;
            string chosen=monitorOptions[monitorCombo.SelectedIndex].Token;
            Safe(()=>{engine.SetMonitorToken(chosen);manualHold.Reset();debounce.Reset();nextScan=DateTime.MinValue;nextHwDescribe=DateTime.MinValue;RefreshStatus();});
        };
        speedCombo.SelectedIndexChanged+=(s,e)=>{
            if(updating || speedCombo.SelectedIndex<0)return;
            bool fast=speedCombo.SelectedIndex==0;
            Safe(()=>{engine.SetFastSwitch(fast);debounce=CreateDebouncer();RefreshStatus();});
        };
        langCombo.SelectedIndexChanged+=(s,e)=>{
            if(updating || langCombo.SelectedIndex<0)return;
            string code=langCombo.SelectedIndex==1?I18n.Zh:langCombo.SelectedIndex==2?I18n.En:I18n.Auto;
            Safe(()=>{engine.SetLanguage(code);ApplyLocalization();RefreshStatus();});
        };
        startup.CheckedChanged+=(s,e)=>{if(updating)return;Safe(()=>{
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(startup.Checked)key.SetValue(RunValueName,"\""+Application.ExecutablePath+"\" --auto",RegistryValueKind.String);
                else {string current=Convert.ToString(key.GetValue(RunValueName,""));if(current.IndexOf(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)>=0)key.DeleteValue(RunValueName,false);}
            }
            RefreshStatus();
        });};

        HandleCreated+=(s,e)=>{
            palette.ApplyTitleBar(Handle);
            if(!preview) {
                var skipped=hotkeys.Register(Handle);
                if(skipped.Count>0)engine.Log("部分全局快捷键已被其他程序占用："+String.Join("、",skipped));
            }
        };
        if(!preview) {
            SystemEvents.UserPreferenceChanged+=OnUserPreferenceChanged;
            SystemEvents.DisplaySettingsChanged+=OnDisplaySettingsChanged;
            tray.Icon=Icon;tray.Text="EInkDock";tray.Visible=true;
            BuildTrayMenu();
            tray.ContextMenuStrip=trayMenu;
            tray.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)TogglePanelNearTray();};
            timer.Interval=100;timer.Tick+=(s,e)=>Tick();timer.Start();
            uint hcFlags;string hcScheme;Native.GetHighContrast(out hcFlags,out hcScheme);lastHighContrast=(hcFlags&1)!=0;
            lastDarkMode=UiPalette.IsDarkMode();
            var iconTimer=new System.Windows.Forms.Timer{Interval=1500};
            iconTimer.Tick+=(s,e)=>{iconTimer.Stop();iconTimer.Dispose();RefreshTrayIcon();};
            iconTimer.Start();
        }
        FormClosing+=(s,e)=>{
            if(preview || quitting)return;
            if(e.CloseReason==CloseReason.WindowsShutDown || e.CloseReason==CloseReason.TaskManagerClosing) {
                try{engine.RestoreAll();}catch(Exception ex){engine.Log("关机恢复待下次重试："+ex.Message);}return;
            }
            e.Cancel=true;Hide();
        };
        FormClosed+=(s,e)=>{
            if(!preview){hotkeys.Dispose();SystemEvents.UserPreferenceChanged-=OnUserPreferenceChanged;SystemEvents.DisplaySettingsChanged-=OnDisplaySettingsChanged;}
            dimSaveTimer.Stop();dimSaveTimer.Dispose();
            hwApplyTimer.Stop();hwApplyTimer.Dispose();
            timer.Stop();tray.Visible=false;tray.Dispose();
        };
        ApplyPalette(UiPalette.Current());
        RefreshStatus();
    }

    Debouncer CreateDebouncer() {
        return engine.Config.FastSwitch ? new Debouncer(250,2,1200,3) : new Debouncer(800,2,3000,3);
    }

    static int LanguageIndex(string lang) {
        if(String.Equals(lang,I18n.Zh,StringComparison.OrdinalIgnoreCase))return 1;
        if(String.Equals(lang,I18n.En,StringComparison.OrdinalIgnoreCase))return 2;
        return 0;
    }

    PillButton NavTabButton(string text,int index) {
        var b=new PillButton{Text=text,Palette=palette,Segmented=true,CornerRadius=5f,
            MinimumSize=new Size(36,28),Dock=DockStyle.Fill,Padding=new Padding(2,2,2,2),Margin=new Padding(1,1,1,1)};
        b.Click+=(s,e)=>SelectTab(index);
        return b;
    }

    public void SelectTab(int index) {
        activeTab=Math.Max(0,Math.Min(2,index));
        tabInkBtn.Selected=activeTab==0;tabInkBtn.Invalidate();
        tabEyeBtn.Selected=activeTab==1;tabEyeBtn.Invalidate();
        tabSetBtn.Selected=activeTab==2;tabSetBtn.Invalidate();
        tabInkPage.Visible=activeTab==0;
        tabEyePage.Visible=activeTab==1;
        tabSetPage.Visible=activeTab==2;
        viewport.AutoScrollPosition=Point.Empty;
        body.PerformLayout();
        AlignHeaderQuitButton();
    }

    void PopulateMonitorOptions() {
        bool prev=updating;
        updating=true;
        try {
            monitorOptions=preview
                ? new List<MonitorOption>{
                    new MonitorOption{Token=MonitorMatch.AutoToken,Label=I18n.T("monitor.auto_option")},
                    new MonitorOption{Token="DSC0535",Label="DSC0535 [E-Ink] (DISPLAY2)"}
                }
                : MonitorMatch.ListSelectableMonitors();
            string cur=engine.Config.MonitorToken ?? MonitorMatch.AutoToken;
            if(!monitorOptions.Any(o=>String.Equals(o.Token,cur,StringComparison.OrdinalIgnoreCase))) {
                monitorOptions.Add(new MonitorOption{Token=cur,Label=cur});
            }
            monitorCombo.Items.Clear();
            foreach(var opt in monitorOptions)monitorCombo.Items.Add(opt.Label);
            int idx=monitorOptions.FindIndex(o=>String.Equals(o.Token,cur,StringComparison.OrdinalIgnoreCase));
            monitorCombo.SelectedIndex=idx>=0?idx:0;
        }finally{updating=prev;}
    }

    void OpenGuide() {
        string baseDir=AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates=I18n.IsEnglish
            ? new[]{"README.md","README_zh.md","使用说明.txt"}
            : new[]{"README_zh.md","使用说明.txt","README.md"};
        foreach(string name in candidates) {
            string p=Path.Combine(baseDir,name);
            if(File.Exists(p)){System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p){UseShellExecute=true});return;}
            string parent=Path.GetDirectoryName(baseDir.TrimEnd('\\'));
            if(!String.IsNullOrEmpty(parent)) {
                string up=Path.Combine(parent,name);
                if(File.Exists(up)){System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(up){UseShellExecute=true});return;}
            }
        }
        MessageBox.Show(this,I18n.IsEnglish
            ?"Hotkeys:\nCtrl+Alt+I: Toggle E-Ink / Normal\nCtrl+Alt+C: Toggle Light / B&W Contrast\nCtrl+Alt+G: Cycle Text Darken\nCtrl+Alt+E: Cycle LCD Eye Care\nCtrl+Alt+R: Flush E-Ink Ghosting"
            :"全局快捷键：\nCtrl+Alt+I：切换墨水屏 / 普通屏\nCtrl+Alt+C：切换浅色 / 黑白高对比\nCtrl+Alt+G：循环文字加黑档位\nCtrl+Alt+E：循环普通屏护眼预设\nCtrl+Alt+R：墨水屏清残影",
            Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
    }

    void BuildTrayMenu() {
        trayMenu.Items.Clear();
        trayMenu.ShowImageMargin=false;
        trayMenu.Padding=new Padding(2,4,2,4);
        trayMenu.Font=new Font("Microsoft YaHei UI",9.5F);
        trayMenu.Items.Add(I18n.T("tray.toggle"),null,(s,e)=>TogglePanelNearTray());
        trayMenu.Items.Add(I18n.T("tray.eink"),null,(s,e)=>Safe(ManualInk));
        trayMenu.Items.Add(I18n.T("tray.normal"),null,(s,e)=>Safe(ManualNormal));
        trayMenu.Items.Add(I18n.T("tray.profile"),null,(s,e)=>Safe(ToggleProfile));
        var eyeMenu=new ToolStripMenuItem(I18n.T("tray.eyecare"));
        foreach(string presetId in EyeCarePreset.All) {
            string preset=presetId;
            eyeMenu.DropDownItems.Add(I18n.EyeCareLabel(preset),null,(s,e)=>Safe(()=>ApplyEyeCarePreset(preset)));
        }
        eyeMenu.DropDownItems.Add(new ToolStripSeparator());
        eyeMenu.DropDownItems.Add(I18n.T("tray.schedule"),null,(s,e)=>Safe(()=>{engine.SetEyeCareSchedule(!engine.Config.EyeCareSchedule);RefreshStatus();}));
        trayMenu.Items.Add(eyeMenu);
        trayMenu.Items.Add(I18n.T("tray.flush"),null,(s,e)=>Safe(TriggerGhostFlush));
        trayMenu.Items.Add(I18n.T("tray.enable_auto"),null,(s,e)=>Safe(EnableAuto));
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(I18n.T("tray.quit"),null,(s,e)=>Safe(QuitRestoring));
        trayMenu.Renderer=new FluentMenuRenderer(palette);
        trayMenu.BackColor=palette.MenuBg;trayMenu.ForeColor=palette.Text;
    }

    public void ApplyLocalization() {
        bool prev=updating;updating=true;
        try {
            Text=I18n.T("app.title")+" "+typeof(Engine).Assembly.GetName().Version.ToString(3);
            quitButton.Text=I18n.T("btn.quit");
            inkButton.Text=I18n.T("mode.eink");
            normalButton.Text=I18n.T("mode.normal");
            tabInkBtn.Text=I18n.T("tab.eink");
            tabEyeBtn.Text=I18n.T("tab.eyecare");
            tabSetBtn.Text=I18n.T("tab.settings");
            paletteCaption.Text=I18n.T("cap.palette");
            scaleLabel.Text=I18n.T("cap.scale");
            gammaLabel.Text=I18n.T("cap.darken");
            eyeCareLabel.Text=I18n.T("cap.eyecare");
            dimLabel.Text=I18n.T("cap.dimmer");
            hwLabel.Text=I18n.T("cap.brightness");
            warmthLabel.Text=I18n.T("cap.warmth");
            scheduleCaption.Text=I18n.T("cap.schedule");
            monitorCaption.Text=I18n.T("cap.target_monitor");
            speedCaption.Text=I18n.T("cap.switch_speed");
            langCaption.Text=I18n.T("cap.language");
            applyButton.Text=I18n.T("btn.apply");
            flushButton.Text=I18n.T("btn.flush");
            nightBtn.Text=I18n.T("btn.nightlight");
            hideInkBtn.Text=I18n.T("btn.hide");
            hideSetBtn.Text=I18n.T("btn.hide");
            helpBtn.Text=I18n.T("btn.help");
            refreshMonBtn.Text=I18n.T("btn.refresh_monitors");
            automatic.Text=I18n.T("toggle.auto");
            startup.Text=I18n.T("toggle.startup");
            warm.Text=I18n.T("toggle.warm");
            dark.Text=I18n.T("toggle.dark");
            crispFont.Text=I18n.T("toggle.crispfont");
            hwBrightnessToggle.Text=I18n.T("toggle.hwbright");
            eyeCareScheduleToggle.Text=I18n.T("toggle.schedule");
            foreach(var kv in gammaButtons)kv.Value.Text=I18n.ContrastLabel(kv.Key);
            foreach(var kv in eyeCareButtons)kv.Value.Text=I18n.EyeCareLabel(kv.Key);

            int pIdx=profile.SelectedIndex;
            profile.Items.Clear();profile.Items.AddRange(new object[]{I18n.T("profile.light"),I18n.T("profile.contrast")});
            profile.SelectedIndex=pIdx>=0?pIdx:0;

            int sIdx=scheduleMode.SelectedIndex;
            scheduleMode.Items.Clear();foreach(string m in EyeCareSchedule.Modes)scheduleMode.Items.Add(I18n.ScheduleLabel(m));
            scheduleMode.SelectedIndex=sIdx>=0?sIdx:0;

            int spIdx=speedCombo.SelectedIndex;
            speedCombo.Items.Clear();speedCombo.Items.AddRange(new object[]{I18n.T("speed.fast"),I18n.T("speed.steady")});
            speedCombo.SelectedIndex=spIdx>=0?spIdx:0;

            int lIdx=LanguageIndex(engine.Config.Language);
            langCombo.Items.Clear();langCombo.Items.AddRange(new object[]{I18n.T("lang.auto"),I18n.T("lang.zh"),I18n.T("lang.en")});
            langCombo.SelectedIndex=lIdx;

            PopulateMonitorOptions();
            if(!preview)BuildTrayMenu();
            body.PerformLayout();
            AlignHeaderQuitButton();
            Invalidate(true);
        }finally{updating=prev;}
    }

    void OnDisplaySettingsChanged(object sender,EventArgs e) {
        if(IsDisposed || !IsHandleCreated)return;
        try{BeginInvoke((Action)(()=>{nextScan=DateTime.MinValue;nextHwDescribe=DateTime.MinValue;engine.RefreshEyeCareDisplayGeometry();if(!working && !quitting)Tick();}));}catch{}
    }
    void OnUserPreferenceChanged(object sender,UserPreferenceChangedEventArgs e) {
        if(IsDisposed || !IsHandleCreated)return;
        try{BeginInvoke((Action)(()=>SyncPaletteIfChanged()));}catch{}
    }
    protected override void OnSystemColorsChanged(EventArgs e) {
        base.OnSystemColorsChanged(e);
        if(!IsDisposed)SyncPaletteIfChanged();
    }
    void AlignHeaderQuitButton() {
        if(aligningHeader || headerRow==null || quitButton==null || titleStack==null || headerRow.ClientSize.Width<=1)return;
        aligningHeader=true;
        try {
            int leftNeeded=orb.Width+orb.Margin.Horizontal+titleStack.Width+titleStack.Margin.Horizontal;
            int rightNeeded=quitButton.Width;
            int gap=headerRow.ClientSize.Width-leftNeeded-rightNeeded;
            int targetLeft=gap>=6 ? gap : 0;
            if(quitButton.Margin.Left!=targetLeft) {
                quitButton.Margin=new Padding(targetLeft,4,0,4);
            }
        }finally{aligningHeader=false;}
    }
    void SyncPaletteIfChanged() {
        bool hc=SystemInformation.HighContrast,dm=UiPalette.IsDarkMode();
        int rawAccent=UiPalette.ReadRawAccent();
        if(hc!=palette.HighContrast || dm!=palette.Dark || rawAccent!=palette.RawAccent)ApplyPalette(UiPalette.Current());
    }
    void ApplyPalette(UiPalette p) {
        palette=p;
        BackColor=p.Canvas;ForeColor=p.Text;
        viewport.BackColor=p.Canvas;viewport.ForeColor=p.Text;
        body.BackColor=p.Canvas;body.ForeColor=p.Text;
        headerRow.BackColor=p.Canvas;headerRow.ForeColor=p.Text;
        titleStack.BackColor=p.Canvas;titleStack.ForeColor=p.Text;
        tabInkPage.BackColor=p.Canvas;tabEyePage.BackColor=p.Canvas;tabSetPage.BackColor=p.Canvas;
        orb.Palette=p;orb.BackColor=p.Canvas;orb.Invalidate();
        status.BackColor=p.Canvas;status.ForeColor=p.Text;
        monitor.BackColor=p.Canvas;monitor.ForeColor=p.MutedText;
        foreach(var card in cards) {
            card.Palette=p;card.BackColor=p.Card;card.ForeColor=p.Text;card.Invalidate();
            foreach(Control child in Descendants(card)) {
                if(child is SegmentedTray || child is SegmentedGrid || child is FluentInputFrame)continue;
                if(child is TableLayoutPanel || child is FlowLayoutPanel || child.GetType()==typeof(Panel)){child.BackColor=p.Card;child.ForeColor=p.Text;}
            }
        }
        modeTray.Palette=p;modeTray.BackColor=p.TrayBg;modeTray.Invalidate();
        tabTray.Palette=p;tabTray.BackColor=p.TrayBg;tabTray.Invalidate();
        foreach(var tr in trays){tr.Palette=p;tr.BackColor=p.TrayBg;tr.Invalidate();}
        foreach(Control c in Descendants(body)) {
            if(c is FlowLayoutPanel && (c.Parent==tabInkPage || c.Parent==tabEyePage || c.Parent==tabSetPage || c.Parent==body)){c.BackColor=p.Canvas;c.ForeColor=p.Text;}
        }
        foreach(var btn in Descendants(this).OfType<PillButton>()){btn.Palette=p;btn.Invalidate();}
        foreach(var sw in Descendants(this).OfType<SettingToggleRow>()){sw.Palette=p;sw.BackColor=p.Card;sw.ForeColor=p.Text;sw.Invalidate();}
        foreach(var cap in glyphCaptions){cap.Palette=p;cap.BackColor=p.Card;cap.ForeColor=p.Text;cap.Invalidate();}
        foreach(var div in dividers){div.Palette=p;div.BackColor=p.Card;div.Invalidate();}
        foreach(var lbl in mutedLabels) {
            if(lbl==monitor)continue;
            lbl.ForeColor=p.MutedText;lbl.BackColor=p.Card;
        }
        foreach(var cb in new[]{profile,scheduleMode,monitorCombo,speedCombo,langCombo}) {
            cb.Palette=p;cb.BackColor=p.InputBg;cb.ForeColor=p.Text;
            if(cb.IsHandleCreated)p.ApplyDarkControlTheme(cb.Handle,"DarkMode_CFD");
            cb.Invalidate();
        }
        strength.Palette=p;strength.BackColor=p.Card;strength.Invalidate();
        dimSlider.Palette=p;dimSlider.BackColor=p.Card;dimSlider.Invalidate();
        hwBrightnessSlider.Palette=p;hwBrightnessSlider.BackColor=p.Card;hwBrightnessSlider.Invalidate();
        numBox.Palette=p;numBox.BackColor=p.InputBg;numBox.Invalidate();
        strengthNumber.BackColor=p.InputBg;strengthNumber.ForeColor=p.Text;
        if(strengthNumber.IsHandleCreated && strengthNumber.Controls.Count>0)p.ApplyDarkControlTheme(strengthNumber.Controls[0].Handle,"DarkMode_Explorer");
        trayMenu.Renderer=new FluentMenuRenderer(p);
        trayMenu.BackColor=p.MenuBg;trayMenu.ForeColor=p.Text;
        if(IsHandleCreated)p.ApplyTitleBar(Handle);
        if(viewport.IsHandleCreated)p.ApplyScrollBarTheme(viewport.Handle);
        Invalidate(true);
    }
    RoundedCard CreateCard() {
        var card=new RoundedCard{Palette=palette};
        cards.Add(card);
        return card;
    }
    SegmentedTray CreateTray() {
        var trayPanel=new SegmentedTray{Palette=palette};
        trays.Add(trayPanel);
        return trayPanel;
    }
    InlineDivider CreateDivider() {
        var div=new InlineDivider{Palette=palette};
        dividers.Add(div);
        return div;
    }
    GlyphCaption CreateGlyphCaption(string text,GlyphKind kind) {
        var cap=new GlyphCaption{Text=text,Glyph=kind,Palette=palette};
        glyphCaptions.Add(cap);
        return cap;
    }
    static TableLayoutPanel Table(int columns) {
        var table=new TableLayoutPanel{ColumnCount=columns,RowCount=0,Size=Size.Empty,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=Padding.Empty};
        for(int i=0;i<columns;i++)table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100F/columns));
        return table;
    }
    static TableLayoutPanel SingleRowTable(int columns) {
        var table=Table(columns);
        table.RowCount=1;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return table;
    }
    static void AddRow(TableLayoutPanel table,Control control) {
        int row=table.RowCount++;table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control,0,row);
    }
    static FlowLayoutPanel Flow() {
        return new FlowLayoutPanel{Size=Size.Empty,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,
            WrapContents=true,FlowDirection=FlowDirection.LeftToRight,Margin=Padding.Empty,Padding=Padding.Empty};
    }
    void AddSettingRow(RoundedCard card,SettingToggleRow row,string text,GlyphKind glyph,bool divider) {
        row.Text=text;row.Glyph=glyph;row.ShowDivider=divider;row.Palette=palette;
        AddRow(card,row);
    }
    PillButton SegmentButton(string text,Action action,int minWidth,int minHeight) {
        var button=new PillButton{Text=text,Palette=palette,Segmented=true,CornerRadius=5f,
            MinimumSize=new Size(minWidth,minHeight),Margin=new Padding(2,1,2,1),Padding=new Padding(10,2,10,2)};
        button.Click+=(s,e)=>Safe(action);return button;
    }
    PillButton ActionButton(string text,Action action,int minWidth,int minHeight,bool subtle,bool fullPill) {
        var button=new PillButton{Text=text,Palette=palette,Subtle=subtle,FullPill=fullPill,CornerRadius=5f,
            MinimumSize=new Size(minWidth,minHeight),Margin=new Padding(0,0,8,4),Padding=new Padding(10,2,10,2)};
        button.Click+=(s,e)=>Safe(action);return button;
    }
    internal static IEnumerable<Control> Descendants(Control parent) {
        foreach(Control child in parent.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}
    }
    static string BriefNight(string text) {
        switch(text) {
            case "暖色联动已关闭": return I18n.T("status.night_off");
            case "暖色联动：等待模式确认": return I18n.T("status.night_wait");
            case "夜间模式请求：开启（正常模式）": return I18n.T("status.night_on");
            case "夜间模式请求：关闭（墨水屏模式）": return I18n.T("status.night_ink");
            default:return text;
        }
    }
    void Safe(Action work) {
        if(preview || working)return;
        working=true;timer.Stop();
        try{work();}catch(Exception ex){
            engine.SuspendMaintenance();
            engine.Config.Auto=false;try{engine.Save();}catch{}
            engine.Log(ex.ToString());RefreshStatus();ShowPanel();
            MessageBox.Show(this,ex.Message+"\n\n已暂停自动切换。恢复备份会保留，直到恢复成功。",Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{working=false;if(!quitting)timer.Start();}
    }
    void RunChange(Action work) {
        var inputs=Descendants(this).Where(c=>c is Button || c is CheckBox || c is ComboBox || c is TrackBar || c is NumericUpDown).ToArray();
        foreach(var c in inputs)c.Enabled=false;
        status.Text=I18n.T("mode.switching");status.Refresh();
        try{work();}finally{foreach(var c in inputs)c.Enabled=true;RefreshStatus();}
    }
    public void EnableAuto(){engine.SetAuto(true,"启用自动切换");manualHold.Reset();debounce.Reset();nextScan=DateTime.MinValue;RefreshStatus();}
    public void StartNormal(){Safe(ManualNormal);}
    public void StartInk(){Safe(ManualInk);}
    void HoldManualMode(){if(engine.Config.Auto){manualHold.Begin(engine.Scan());engine.Log("手动暂用，自动切换保持开启；下次连接状态变化后恢复自动选择。");}debounce.Reset();}
    void ManualInk(){HoldManualMode();RunChange(()=>engine.Enable(engine.Config.Profile));RefreshStatus();}
    void ManualNormal(){HoldManualMode();RunChange(()=>engine.NormalMode(true,"手动选择普通屏"));RefreshStatus();}
    void QuitRestoring(){RunChange(()=>engine.RestoreAll());quitting=true;Close();}
    void ApplyScale(int percent) {
        RunChange(()=>{
            string message;
            if(Scaling.Apply(percent,engine.Config.MonitorToken,out message)) {
                engine.Config.InkScale=percent;engine.Save();
                scaleStatus.Text=percent+"%";
            } else {
                scaleStatus.Text=message;
                MessageBox.Show(this,message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        });
    }
    protected override void WndProc(ref Message m) {
        if(!preview && m.Msg==0x007E) { // WM_DISPLAYCHANGE
            nextScan=DateTime.MinValue;
            nextHwDescribe=DateTime.MinValue;
            try{BeginInvoke((Action)(()=>{engine.RefreshEyeCareDisplayGeometry();if(!working && !quitting)Tick();}));}catch{}
        }
        if(!preview && m.Msg==GlobalHotkeys.WM_HOTKEY) {
            int id=m.WParam.ToInt32();
            if(id==GlobalHotkeys.IdToggleMode)Safe(()=>{if(engine.Active)ManualNormal();else ManualInk();});
            else if(id==GlobalHotkeys.IdToggleProfile)Safe(ToggleProfile);
            else if(id==GlobalHotkeys.IdCycleContrast)Safe(CycleTextContrast);
            else if(id==GlobalHotkeys.IdGhostFlush)Safe(TriggerGhostFlush);
            else if(id==GlobalHotkeys.IdCycleEyeCare)Safe(CycleEyeCarePreset);
            return;
        }
        base.WndProc(ref m);
    }
    void ToggleProfile() {
        engine.Config.Profile=engine.Config.Profile=="Contrast"?"Light":"Contrast";
        engine.Save();
        if(engine.Active)RunChange(()=>engine.Enable(engine.Config.Profile));
        RefreshStatus();
    }
    void CycleTextContrast() {
        string current=engine.Config.ActiveTextContrast(engine.Config.Profile);
        int idx=Array.IndexOf(TextContrast.Levels,current);
        string next=TextContrast.Levels[(idx+1)%TextContrast.Levels.Length];
        ApplyTextContrast(next);
    }
    void CycleEyeCarePreset() {
        int idx=Array.IndexOf(EyeCarePreset.All,engine.Config.EyeCarePreset);
        string next=EyeCarePreset.All[(idx+1)%EyeCarePreset.All.Length];
        ApplyEyeCarePreset(next);
    }
    void ApplyEyeCarePreset(string preset) {
        engine.SetEyeCarePreset(preset);
        nextHwDescribe=DateTime.MinValue;
        RefreshStatus();
    }
    void TriggerGhostFlush() {
        string message;
        if(GhostFlush.Trigger(engine.Config.MonitorToken,engine.Active,out message)) {
            engine.Log(message);
        }else if(Visible) {
            MessageBox.Show(this,message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }
    void ApplyTextContrast(string level) {
        RunChange(()=>{
            string msg=engine.SetTextContrast(level);
            gammaStatus.Text=msg;
        });
    }
    void TogglePanelNearTray() {
        if(Visible && WindowState!=FormWindowState.Minimized){Hide();return;}
        ShowPanel(true);
    }
    void PositionNearTray() {
        var screen=Screen.FromPoint(Cursor.Position) ?? Screen.PrimaryScreen;
        if(screen==null)return;
        Rectangle work=screen.WorkingArea;
        int margin=12;
        if(Height>work.Height-margin*2)Height=Math.Max(MinimumSize.Height,work.Height-margin*2);
        int x=Math.Max(work.Left+margin,work.Right-Width-margin);
        int y=Math.Max(work.Top+margin,work.Bottom-Height-margin);
        StartPosition=FormStartPosition.Manual;
        Location=new Point(x,y);
    }
    void ShowPanel(){ShowPanel(true);}
    void ShowPanel(bool nearTray){
        SyncPaletteIfChanged();
        if(nearTray)PositionNearTray();
        Show();WindowState=FormWindowState.Normal;
        if(nearTray)PositionNearTray();
        Activate();
    }
    void UpdateTrayText() {
        if(preview)return;
        string mode=engine.Active?I18n.T("mode.eink"):I18n.T("mode.normal");
        string level=I18n.ContrastLabel(engine.Config.ActiveTextContrast(engine.Config.Profile));
        var plan=engine.ActiveEyeCarePlan;
        string eyeBrief=plan.Active?I18n.EyeCareLabel(engine.Config.EyeCarePreset):I18n.T("eyecare.off");
        string tip=engine.Active
            ? ("EInkDock · "+mode+" · "+engine.Config.InkScale+"% · "+level)
            : ("EInkDock · "+mode+" · "+eyeBrief);
        if(tip.Length>63)tip=tip.Substring(0,63);
        if(tray.Text!=tip)tray.Text=tip;
    }
    void RefreshStatus() {
        updating=true;
        try {
            SyncPaletteIfChanged();
            status.Text=engine.Active ? (engine.ActiveProfile==""?I18n.T("mode.backup"):I18n.T("mode.eink")) : I18n.T("mode.normal");
            status.Text+=" · "+(engine.Config.Auto?(manualHold.Active?I18n.T("mode.auto_hold"):I18n.T("mode.auto")):I18n.T("mode.manual"));
            inkButton.Selected=engine.Active;inkButton.Invalidate();
            normalButton.Selected=!engine.Active;normalButton.Invalidate();
            foreach(var kv in scaleButtons){kv.Value.Selected=(kv.Key==engine.Config.InkScale);kv.Value.Invalidate();}
            string activeLevel=engine.Config.ActiveTextContrast(engine.Config.Profile);
            foreach(var kv in gammaButtons){kv.Value.Selected=(kv.Key==activeLevel);kv.Value.Invalidate();}
            string scope=engine.Config.Profile=="Light"?I18n.T("scope.light"):I18n.T("scope.contrast");
            gammaStatus.Text=I18n.ContrastLabel(activeLevel)+" · "+scope;

            var plan=engine.ActiveEyeCarePlan;
            foreach(var kv in eyeCareButtons){kv.Value.Selected=(kv.Key==engine.Config.EyeCarePreset);kv.Value.Invalidate();}
            string presetText=plan.Active ? (plan.Scheduled?I18n.T("toggle.schedule"):I18n.EyeCareLabel(engine.Config.EyeCarePreset)) : I18n.T("eyecare.off");
            if(engine.Active) {
                eyeCareStatus.Text=plan.Active?presetText+I18n.T("status.eyecare_paused"):I18n.T("eyecare.off");
            }else if(!String.IsNullOrEmpty(engine.EyeCareError)) {
                eyeCareStatus.Text=presetText+" · "+I18n.T("status.eyecare_limited");
            }else {
                eyeCareStatus.Text=presetText;
            }
            int shownDim=Math.Max(0,Math.Min(EyeCarePreset.MaxDimPercent,plan.Scheduled?plan.DimPercent:engine.Config.EyeCareDim));
            if(dimSlider.Value!=shownDim)dimSlider.Value=shownDim;
            dimStatus.Text=plan.Scheduled ? (plan.DimPercent+"% · "+I18n.T("status.auto_curve")) : (engine.Config.EyeCareDim+"% · "+I18n.T("status.only_normal"));

            int shownHw=Math.Max(EyeCarePreset.MinHardwareBrightness,Math.Min(EyeCarePreset.MaxHardwareBrightness,plan.Scheduled?plan.TargetHardwareBrightness:engine.Config.EyeCareBrightness));
            if(hwBrightnessSlider.Value!=shownHw)hwBrightnessSlider.Value=shownHw;
            if(preview) {
                hwBrightnessStatus.Text=engine.Config.EyeCareHwBrightness?(shownHw+"% · LCD 70%"):I18n.T("status.hw_off");
            }else {
                if(DateTime.UtcNow>=nextHwDescribe) {
                    cachedHwSummary=engine.DescribeHardwareBrightness();
                    nextHwDescribe=DateTime.UtcNow.AddSeconds(15);
                }
                hwBrightnessStatus.Text=!engine.Config.EyeCareHwBrightness ? I18n.T("status.hw_off") : (plan.ControlHardwareBrightness ? (I18n.T("status.hw_target")+" "+plan.TargetHardwareBrightness+"% · "+cachedHwSummary) : (I18n.T("status.hw_standby")+" · "+cachedHwSummary));
            }

            automatic.Checked=engine.Config.Auto;
            warm.Checked=engine.Config.WarmNormal;
            nightStatus.Text=plan.Scheduled && plan.OverrideWarmth && !engine.Active ? (I18n.T("status.night_auto")+" "+plan.TargetWarmth) : BriefNight(engine.NightStatus);
            dark.Checked=engine.Config.DarkNormal;
            crispFont.Checked=engine.Config.CrispInkFont;
            hwBrightnessToggle.Checked=engine.Config.EyeCareHwBrightness;
            eyeCareScheduleToggle.Checked=engine.Config.EyeCareSchedule;
            profile.SelectedIndex=engine.Config.Profile=="Contrast"?1:0;
            int smIdx=Array.IndexOf(EyeCareSchedule.Modes,engine.Config.EyeCareScheduleMode);
            if(smIdx>=0 && scheduleMode.SelectedIndex!=smIdx)scheduleMode.SelectedIndex=smIdx;
            speedCombo.SelectedIndex=engine.Config.FastSwitch?0:1;
            langCombo.SelectedIndex=LanguageIndex(engine.Config.Language);
            scaleStatus.Text=preview?"150% · 2200×1650":Scaling.Describe(engine.Config.MonitorToken);
            if(!preview)using(var key=Registry.CurrentUser.OpenSubKey(RunKey)) startup.Checked=key!=null && Convert.ToString(key.GetValue(RunValueName,"")).IndexOf(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)>=0;
            if(preview){monitor.Text=I18n.T("monitor.connected")+" (DSC0535)";orb.Active=true;orb.Invalidate();}
            headerRow.PerformLayout();
            AlignHeaderQuitButton();
            UpdateTrayText();
        }finally{updating=false;}
    }
    void RefreshTrayIcon() {
        if(preview)return;
        try {
            var ico=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if(ico!=null){var old=trayIcon;trayIcon=ico;tray.Icon=ico;if(old!=null)old.Dispose();}
            UpdateTrayText();
        } catch(Exception error) {engine.Log("托盘图标刷新失败："+error.Message);}
    }
    void Tick() {
        if(showEvent.WaitOne(0))ShowPanel();
        if(restoreEvent.WaitOne(0))Safe(()=>{ManualNormal();ShowPanel();});
        if(autoEvent.WaitOne(0))Safe(EnableAuto);
        if(DateTime.UtcNow<nextScan)return;
        bool fastScan=false;
        Safe(()=>{
            uint nowFlags;string nowScheme;Native.GetHighContrast(out nowFlags,out nowScheme);
            bool highContrast=(nowFlags&1)!=0;
            bool darkNow=UiPalette.IsDarkMode();
            if(highContrast!=lastHighContrast){lastHighContrast=highContrast;RefreshTrayIcon();SyncPaletteIfChanged();}
            else if(darkNow!=lastDarkMode){lastDarkMode=darkNow;SyncPaletteIfChanged();}
            engine.TryMaintainDesktopLabels();
            var scan=engine.Scan();engine.RecordScan(scan);
            string description=scan.Description;
            if(monitor.Text!=description || orb.Active!=scan.Connected){monitor.Text=description;orb.Active=scan.Connected;orb.Invalidate();headerRow.PerformLayout();AlignHeaderQuitButton();UpdateTrayText();}
            if(!engine.Config.Auto){engine.MaintainInkMode();engine.MaintainNightLight();engine.MaintainEyeCare();if(Visible && engine.Config.EyeCareSchedule)RefreshStatus();else nightStatus.Text=BriefNight(engine.NightStatus);return;}
            bool? stable=debounce.Push(scan);
            if(stable.HasValue && manualHold.Allow(stable.Value)) {
                bool changing=stable.Value ? !engine.Active || engine.ActiveProfile!=engine.Config.Profile : engine.Active;
                if(changing)RunChange(()=>engine.AutoStep(stable.Value));else engine.AutoStep(stable.Value);
                RefreshStatus();
            }
            fastScan=debounce.IsTransitioning(engine.Active);
            engine.MaintainInkMode();engine.MaintainNightLight();engine.MaintainEyeCare();
            if(Visible && engine.Config.EyeCareSchedule)RefreshStatus();
            else nightStatus.Text=BriefNight(engine.NightStatus);
        });
        nextScan=DateTime.UtcNow.AddMilliseconds(fastScan?100:1500);
    }
}
public sealed class ManualModeHold {
    bool? connection;public bool Active {get;private set;}
    public void Reset(){Active=false;connection=null;}
    public void Begin(MonitorScan scan){Active=true;connection=scan.Valid?(bool?)scan.Connected:null;}
    public bool Allow(bool stableConnection) {
        if(!Active)return true;
        if(!connection.HasValue){connection=stableConnection;return false;}
        if(connection.Value==stableConnection)return false;
        Reset();return true;
    }
}
}

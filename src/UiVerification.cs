using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace InkAssistant {
// Verifies all 3 Win11 tabs across multiple window sizes, DPI font scales, and languages (zh-CN & en-US).
public static class UiVerification {
    sealed class NoSystemChanges : IPlatform {
        static Exception Forbidden(){return new InvalidOperationException("Preview attempted a system operation");}
        public Snapshot Capture(){throw Forbidden();}
        public void Apply(string profile,Snapshot original){throw Forbidden();}
        public void Restore(Snapshot original){throw Forbidden();}
        public void VerifyRestored(Snapshot original){throw Forbidden();}
        public MonitorScan Scan(string token){throw Forbidden();}
    }
    static string Identity(Control c){return c.GetType().Name+" "+c.Text;}
    static void CheckLayout(Control parent,List<string> problems) {
        var children=parent.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
        for(int i=0;i<children.Length;i++) {
            var a=children[i];
            if(a.Width<=0 || a.Height<=0)problems.Add("Empty: "+Identity(a));
            if(a is NumericUpDown && a.Width<50)problems.Add("NumericUpDown collapsed: "+a.Bounds);
            bool scrollable=parent is ScrollableControl && ((ScrollableControl)parent).AutoScroll;
            if(!scrollable && (a.Left<0 || a.Top<0 || a.Right>parent.ClientSize.Width+1 || a.Bottom>parent.ClientSize.Height+1))
                problems.Add("Clipped: "+Identity(a)+" "+a.Bounds+" in "+parent.ClientSize);
            if(a is Label || a is Button || a is CheckBox) {
                Size preferred=a.GetPreferredSize(Size.Empty);
                if(a.Width+1<preferred.Width || a.Height+1<preferred.Height)
                    problems.Add("Text clipped: "+Identity(a)+" actual="+a.Size+" preferred="+preferred);
            }
            for(int j=i+1;j<children.Length;j++) {
                Rectangle overlap=Rectangle.Intersect(a.Bounds,children[j].Bounds);
                if(overlap.Width>1 && overlap.Height>1)problems.Add("Overlap: "+Identity(a)+" / "+Identity(children[j]));
            }
            if(a is Panel)CheckLayout(a,problems);
        }
    }
    static void Render(Form form,string file) {
        using(var bitmap=new Bitmap(form.Width,form.Height)) {
            form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));
            bitmap.Save(file,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    public static int Run(string directory) {
        string output=Path.GetFullPath(directory);Directory.CreateDirectory(output);
        var log=new List<string>();bool passed=true;
        try {
            string state=Path.Combine(output,"preview-state-not-created");
            if(Directory.Exists(state))throw new IOException("Preview state folder must not exist");
            string[] cases={"normal-zh","normal-en","compact-zh","compact-en","large","font125","font150-compact"};
            string[] langs={I18n.Zh,I18n.En,I18n.Zh,I18n.En,I18n.En,I18n.Zh,I18n.Zh};
            Size[] logicalSizes={new Size(460,550),new Size(460,550),new Size(380,360),new Size(380,360),new Size(540,600),new Size(575,660),new Size(570,540)};
            float[] scales={1F,1F,1F,1F,1F,1.25F,1.5F};
            for(int k=0;k<cases.Length;k++) {
                var engine=new Engine(state,new NoSystemChanges());
                engine.Config.Auto=true;engine.Config.Profile="Contrast";engine.Config.Language=langs[k];
                I18n.SetLanguage(langs[k]);
                using(var form=new MainForm(engine,true,null,null,null)) {
                    form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-30000,-30000);
                    form.ShowInTaskbar=false;form.Show();Application.DoEvents();
                    float hostDpi=Math.Max(1F,form.CurrentAutoScaleDimensions.Width/96F);
                    if(scales[k]!=1F) {
                        form.Scale(new SizeF(scales[k],scales[k]));
                        form.Font=new Font(form.Font.FontFamily,10F*scales[k]);
                        foreach(var label in MainForm.Descendants(form).OfType<Label>().Where(c=>c.Font.Bold))
                            label.Font=new Font(form.Font.FontFamily,12F*scales[k],FontStyle.Bold);
                    }
                    form.ClientSize=new Size((int)Math.Round(logicalSizes[k].Width*hostDpi),(int)Math.Round(logicalSizes[k].Height*hostDpi));
                    form.PerformLayout();Application.DoEvents();
                    var problems=new List<string>();

                    // Check all 3 tabs thoroughly
                    string[] tabNames={"eink","eyecare","settings"};
                    for(int tab=0;tab<3;tab++) {
                        form.SelectTab(tab);form.PerformLayout();Application.DoEvents();
                        CheckLayout(form,problems);
                        if(k<2)Render(form,Path.Combine(output,cases[k]+"-"+tabNames[tab]+".png"));
                    }
                    form.SelectTab(0);form.PerformLayout();Application.DoEvents();

                    var all=MainForm.Descendants(form).ToArray();
                    if(all.OfType<CheckBox>().Count()!=7)problems.Add("Expected 7 switches, got "+all.OfType<CheckBox>().Count());
                    var sliders=all.OfType<TrackBar>().ToArray();
                    if(sliders.Length!=3)problems.Add("Expected 3 sliders");
                    var slider=sliders.Single(t=>t.AccessibleName!=null && t.AccessibleName.Contains("暖色强度"));
                    var dimBar=sliders.Single(t=>t.AccessibleName!=null && t.AccessibleName.Contains("软件压暗"));
                    var hwBar=sliders.Single(t=>t.AccessibleName!=null && t.AccessibleName.Contains("硬件亮度"));
                    if(dimBar.Minimum!=0 || dimBar.Maximum!=EyeCarePreset.MaxDimPercent)problems.Add("Dim slider range mismatch");
                    if(hwBar.Minimum!=EyeCarePreset.MinHardwareBrightness || hwBar.Maximum!=EyeCarePreset.MaxHardwareBrightness)problems.Add("HW brightness slider range mismatch");
                    var number=all.OfType<NumericUpDown>().Single();
                    foreach(int value in new[]{0,100,56}) {
                        slider.Value=value;if(number.Value!=value)problems.Add("Slider synchronization failed");
                        number.Value=100-value;if(slider.Value!=100-value)problems.Add("Number synchronization failed");
                    }
                    slider.Value=56;dimBar.Value=25;dimBar.Value=0;hwBar.Value=45;hwBar.Value=65;
                    foreach(var button in all.OfType<Button>())button.PerformClick();
                    if(engine.Config.WarmStrength!=56 || !engine.Config.Auto || engine.Config.Profile!="Contrast" || engine.Config.EyeCarePreset!="Off" || engine.Config.EyeCareDim!=0)
                        problems.Add("Preview changed preferences");
                    if(Directory.Exists(state))problems.Add("Preview wrote state");
                    log.Add(cases[k]+": "+(problems.Count==0?"PASS":"FAIL")+"; client="+form.ClientSize);
                    log.AddRange(problems);passed&=problems.Count==0;form.Close();
                }
            }
        }catch(Exception error){log.Add(error.ToString());passed=false;}
        File.WriteAllLines(Path.Combine(output,"results.txt"),log.ToArray(),new UTF8Encoding(true));
        return passed?0:1;
    }
}
}

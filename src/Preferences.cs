using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MineTimer {
    // The user can also remove this shortcut directly from their Startup folder.
    internal sealed class LoginShortcut {
        readonly string path;
        const string Note="Open MineTimer at Windows sign-in";
        public LoginShortcut(string directory=null) {
            string root=directory??Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if(String.IsNullOrEmpty(root))throw new IOException("Windows could not locate your Startup folder.");
            path=Path.Combine(root,"MineTimer.lnk");
        }
        public bool Enabled {get{return File.Exists(path)&&Inspect(false);}}
        bool Inspect(bool create) {
            dynamic shell=null,link=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                link=shell.CreateShortcut(path);
                if(create) {
                    link.TargetPath=Application.ExecutablePath;
                    link.WorkingDirectory=Application.StartupPath;
                    link.Description=Note;
                    link.Save();
                    return true;
                }
                if((string)link.Description!=Note)throw new IOException("A different shortcut already uses MineTimer.lnk in your Startup folder.");
                return string.Equals((string)link.TargetPath,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);
            }finally{
                if(link!=null)Marshal.FinalReleaseComObject(link);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
        public void Set(bool enabled){
            if(File.Exists(path)){
                bool current=Inspect(false);
                if(!enabled){File.Delete(path);return;}
                if(current)return;
            }
            if(enabled) {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Inspect(true);
                if(!Enabled)throw new IOException("Could not verify the Windows startup shortcut.");
            }
        }
    }

    internal sealed class LoginSwitch : CheckBox {
        public LoginSwitch(){
            DoubleBuffered=true;AutoSize=false;Cursor=Cursors.Hand;AccessibleName="Start with Windows";
        }
        protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.Clear(Parent.BackColor);
            UI.Fill(g,UI.R(0,0,46,27),14,Checked&&Parent.BackColor==HeaterFace.Cream?HeaterFace.Green:UI.C(Checked?0x28B962:0xC7C7CC));
            UI.Fill(g,UI.R(Checked?21:2,2,23,23),12,Color.White);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }
    internal sealed class OpenRow : RadioButton {
        readonly string symbol,subtitle;
        readonly Color tint;
        readonly Font small=UI.Face(12,false);
        public OpenRow(string title,string sub,string icon,int rgb,int top) {
            AutoSize=false;DoubleBuffered=true;Cursor=Cursors.Hand;
            Text=title;AccessibleName=title;AccessibleDescription=sub;
            subtitle=sub;symbol=icon;tint=UI.C(rgb);
            Bounds=UI.R(12,top,406,59);Font=UI.Face(15,true);
        }
        protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Parent.BackColor);
            bool festive=Parent.BackColor==HeaterFace.Cream;
            UI.Fill(g,UI.R(5,14,31,31),9,festive?(Checked?HeaterFace.Berry:HeaterFace.Green):tint);
            UI.Glyph(g,symbol,10,19,Color.White);
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g,Text,Font,UI.R(49,7,318,23),festive?HeaterFace.Pine:UI.C(0x1C1C21),flags);
            TextRenderer.DrawText(g,subtitle,small,UI.R(49,29,323,21),festive?HeaterFace.Green:UI.C(0x656570),flags);
            if(Checked)UI.Glyph(g,"check",376,19,festive?HeaterFace.Berry:UI.C(0x006AE5));
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,UI.R(45,4,325,51));
        }
        protected override void Dispose(bool disposing){if(disposing)small.Dispose();base.Dispose(disposing);}
    }

    internal partial class Window {
        internal Opening opening;
        internal Button settingsButton;
        internal ToolStripMenuItem traySettings;
        Form openDialog;
        void Preferences() {
            if(openDialog!=null){openDialog.Activate();return;}
            if(!Enabled)return;
            if(!Visible||WindowState==FormWindowState.Minimized)RestoreWindow();
            try {
                var shortcut=new LoginShortcut();
                bool initial=shortcut.Enabled;
                using(var dialog=BuildPreferences(initial,delegate(bool login,Opening mode){
                    SavePreferences(shortcut,initial,login,mode,null);
                })){
                    openDialog=dialog;
                    dialog.ShowDialog(this);
                }
            } catch(Exception ex){Bubble.Warn(this,"MineTimer settings",ex.Message);}
            finally {
                openDialog=null;
            }
        }
        const string HistoryKey="PRL";
        Settings Snapshot(){
            string path=LauncherPath();
            return new Settings{Christmas=christmas,ShowPower=showPowerReading,ShowTemp=showTemperature,FileName=path,Arguments=Settings.Exe(path)?args:"",Log=log,
                WholeDay=wholeDay,From=Minutes(from),To=Minutes(to),OnOpen=opening};
        }
        internal void SavePreferences(LoginShortcut shortcut,bool initial,bool login,Opening mode,string location) {
            var s=Snapshot();
            s.OnOpen=mode;
            if(mode!=Opening.Off) {
                if(mode==Opening.Scheduled&&s.From==s.To)throw new ArgumentException("Choose different schedule times on the dashboard first.");
                if(String.IsNullOrEmpty(s.FileName))throw new ArgumentException("Set up SRBMiner before enabling automatic mining.");
                s.Check();
            }
            if(initial!=login)shortcut.Set(login);
            try{s.Save(location);}
            catch{
                if(initial!=login)shortcut.Set(initial);
                throw;
            }
            opening=mode;
            if(active!=null){active.Christmas=christmas;active.OnOpen=mode;active.ShowPower=showPowerReading;active.ShowTemp=showTemperature;}
            if(plan==null)IdleText();
        }
        internal void ApplyOpening() {
            if(opening==Opening.Off || plan!=null)return;
            SetMode(opening==Opening.WholeDay);
            Arm(false);
            if(plan==null)Status("Not started","Check the launcher and schedule");
        }
        void IdleText(){
            string next=opening==Opening.Scheduled?"On open · Scheduled":opening==Opening.WholeDay?"On open · Whole day":wholeDay?"Whole day selected":"Schedule off";
            Status("Idle",next);
        }
        internal Form BuildPreferences(bool login,Action<bool,Opening> save) {
            var dialog=new SkinForm{Text="MineTimer settings",BackColor=Pale,StartPosition=FormStartPosition.CenterParent,
                AutoScaleMode=AutoScaleMode.None,ClientSize=UI.R(0,0,478,640).Size,MaximizeBox=false,MinimizeBox=false,
                ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            Note(dialog,"Settings",23,13,142,39,25,Ink,true);
            var system=Area(dialog,24,65,430,69,White);
            var icon=Area(system,17,19,31,31,Blue);
            icon.Radius=9;
            icon.Paint+=delegate(object sender,PaintEventArgs p){UI.Glyph(p.Graphics,"desktop",5,5,Color.White);};
            var toggle=new LoginSwitch{Bounds=UI.R(365,21,46,27),Checked=login};
            system.Controls.Add(toggle);
            var title=Note(system,"Start with Windows",58,11,288,24,15,Ink,true);
            var subtitle=Note(system,"Open MineTimer when you sign in.",58,34,290,23,12,Muted,false);
            title.Click+=delegate{toggle.Checked=!toggle.Checked;};
            subtitle.Click+=delegate{toggle.Checked=!toggle.Checked;};
            Note(dialog,"When MineTimer opens",26,144,390,31,14,Muted,true);
            var choices=Area(dialog,24,178,430,187,White);
            var no=new OpenRow("Off","Wait for me to start mining.","off",0x77798C,4);
            var scheduled=new OpenRow("Scheduled","Mine from "+from.Value.ToString("HH:mm")+" to "+to.Value.ToString("HH:mm")+" each day.","time",0x6558DE,64);
            var whole=new OpenRow("Whole day","Start immediately and run until stopped.","sun",0xEE920B,124);
            choices.Controls.AddRange(new Control[]{no,scheduled,whole});
            choices.Paint+=delegate(object sender,PaintEventArgs p){
                using(var line=new Pen(choices.BackColor==HeaterFace.Cream?Color.FromArgb(219,215,194):Hex(0xE5E5EA),1))
                foreach(int y in new[]{63,123})p.Graphics.DrawLine(line,UI.Px(61),UI.Px(y),UI.Px(411),UI.Px(y));
            };
            (opening==Opening.Scheduled?scheduled:opening==Opening.WholeDay?whole:no).Checked=true;
            var hint=Note(dialog,"",26,369,427,51,12,Muted,false);
            EventHandler explain=delegate{
                bool missing=!no.Checked&&fileState.Text!="File found";
                hint.ForeColor=dialog.BackColor==HeaterFace.Pine?(missing?HeaterFace.Gold:HeaterFace.Frost):(missing?Red:Muted);
                hint.Text=missing?"Launcher unavailable. Automatic mining needs a valid launcher on the dashboard.":
                    "Applies the next time you open MineTimer, including at sign-in. Your current session stays unchanged.";
            };
            no.CheckedChanged+=explain;scheduled.CheckedChanged+=explain;whole.CheckedChanged+=explain;
            explain(null,EventArgs.Empty);
            var gpu=Area(dialog,24,424,430,67,White);
            var bolt=Area(gpu,17,18,31,31,Hex(0xED9300));
            bolt.Radius=9;
            bolt.Paint+=delegate(object sender,PaintEventArgs p){UI.Glyph(p.Graphics,"power",5,5,Color.White);};
            var heading=Note(gpu,"GPU power limit",58,9,151,25,15,Ink,true);
            var desc=Note(gpu,"NVIDIA controls",58,32,147,23,12,Muted,false);
            Action showPower=delegate{
                if(running!=null){Bubble.Warn(dialog,"Power test in progress","Cancel the power test before editing the limit.");return;}
                using(var panel=BuildPowerDialog(Sensors.Limits(),gpuIndex,Sensors.ApplyLimit))panel.ShowDialog(dialog);
            };
            heading.Click+=delegate{showPower();};
            desc.Click+=delegate{showPower();};
            ActionButton(gpu,"Power test",204,15,106,37,Soft,Blue,delegate{
                var card=Sensors.Limits().Find(l=>running==null?l.Index==gpuIndex:l.Id==trialGpu);
                using(var report=BuildTest(card))report.ShowDialog(dialog);
            });
            ActionButton(gpu,"Manage…",318,15,96,37,Soft,Blue,showPower);
            var readings=Area(dialog,24,501,430,64,White);
            Note(readings,"CPU power",13,11,116,41,14,Ink,true);
            Note(readings,"CPU temperature",216,11,143,41,14,Ink,true);
            var showW=new LoginSwitch{Name="ShowW",AccessibleName="Show CPU power",Bounds=UI.R(135,18,46,27),Checked=showPowerReading};
            var showC=new LoginSwitch{Name="ShowC",AccessibleName="Show CPU temperature",Bounds=UI.R(365,18,46,27),Checked=showTemperature};
            readings.Controls.AddRange(new Control[]{showW,showC});
            ActionButton(dialog,"Background…",24,582,151,39,Soft,Blue,delegate{
                using(var editor=BuildBackground())editor.ShowDialog(dialog);
            }).Name="Background";
            var holiday=new LoginSwitch{Name="Christmas",AccessibleName="Christmas mode",Checked=christmas,
                AccessibleDescription="Switch dashboards without starting mining.",Bounds=UI.R(406,19,46,27)};
            var caption=Note(dialog,"Christmas mode",232,13,163,39,15,Ink,true);
            caption.TextAlign=ContentAlignment.MiddleRight;
            dialog.Controls.Add(holiday);
            caption.Click+=delegate{holiday.Checked=!holiday.Checked;};
            var tip=new ToolTip();
            tip.SetToolTip(holiday,"Preview the heater dashboard without starting mining.");
            dialog.Disposed+=delegate{tip.Dispose();};
            var cancel=ActionButton(dialog,"Cancel",231,582,102,39,White,Ink,dialog.Close);
            var done=ActionButton(dialog,"Save",343,582,111,39,Blue,White,delegate{
                try {
                    bool oldW=showPowerReading,oldC=showTemperature,oldChristmas=christmas;
                    christmas=holiday.Checked;
                    showPowerReading=showW.Checked;showTemperature=showC.Checked;
                    try{save(toggle.Checked,scheduled.Checked?Opening.Scheduled:whole.Checked?Opening.WholeDay:Opening.Off);}catch{christmas=oldChristmas;showPowerReading=oldW;showTemperature=oldC;throw;}
                    ArrangeMetrics();
                    dialog.DialogResult=DialogResult.OK;
                    dialog.Close();
                }catch(Exception ex){hint.ForeColor=holiday.Checked?HeaterFace.Gold:Red;hint.Text=ex.Message;}
            });
            // Keep the same controls and layout. Remember the original palette for Cancel
            // and for switching back after a system theme change.
            var palette=new System.Collections.Generic.Dictionary<Control,Color[]>();
            Action<Control> remember=null;
            remember=c=>{
                palette[c]=new[]{c.BackColor,c.ForeColor};
                foreach(Control child in c.Controls)remember(child);
            };
            remember(dialog);
            Action paintHoliday=delegate{
                foreach(var pair in palette){
                    var c=pair.Key;
                    if(!holiday.Checked){
                        c.BackColor=Appearance.Match(pair.Value[0]);
                        c.ForeColor=Appearance.Match(pair.Value[1]);
                    }else if(c==dialog||c.Parent==dialog&&!(c is Card)&&!(c is Button)){
                        c.BackColor=HeaterFace.Pine;c.ForeColor=c==caption?HeaterFace.Gold:HeaterFace.Cream;
                    }else if(c is Button){
                        c.BackColor=c==done?HeaterFace.Berry:HeaterFace.Green;c.ForeColor=HeaterFace.Cream;
                    }else{
                        c.BackColor=c is Card&&c.Parent!=dialog?HeaterFace.Berry:HeaterFace.Cream;
                        c.ForeColor=HeaterFace.Pine;
                    }
                }
                explain(null,EventArgs.Empty);
                dialog.Invalidate(true);
            };
            holiday.CheckedChanged+=delegate{
                christmasPreview=holiday.Checked;
                paintHoliday();
                ShowChristmasView();
            };
            dialog.FormClosed+=delegate{
                christmasPreview=null;
                if(!IsDisposed)ShowChristmasView();
            };
            if(holiday.Checked)paintHoliday();
            dialog.AcceptButton=done;dialog.CancelButton=cancel;
            return dialog;
        }
    }
}

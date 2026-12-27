using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;
[assembly: System.Reflection.AssemblyVersion("4.0.0.0")]

namespace MineTimer {
    internal static class Entry {
        [STAThread]
        public static void Main(string[] args) {
            if(args.Length>0&&args[0]=="--power-test"){Environment.ExitCode=PowerSession.Run(args);return;}
            if(args.Length>0 && args[0]=="--gpu-limit"){
                Environment.ExitCode=Sensors.Helper(args);return;
            }
            bool first;
            using(var mutex=new Mutex(true,@"Local\MineTimer-Schedule-v1",out first)) {
                if(!first) {Application.EnableVisualStyles();Bubble.Info(null,"MineTimer is open","Double-click the MineTimer icon in the system tray to open the dashboard.");return;}
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var win=new Window(false)) Application.Run(win);
            }
        }
    }

    internal partial class Window : SkinForm {
        static Color Hex(int value){return UI.C(value);}
        static Color Ink{get{return Hex(0x1C1C21);}}
        static Color Muted{get{return Hex(0x666872);}}
        static Color Blue{get{return Hex(0x006AE5);}}
        static Color Pale{get{return Hex(0xF4F5F9);}}
        static Color Soft{get{return Hex(0xE4EFFF);}}
        static Color White{get{return Appearance.Surface;}}
        static Color Red{get{return Hex(0xC72C39);}}
        static Font Face(float px,bool bold) {return UI.Face(px,bold);}
        Label Note(Control box,string text,int x,int y,int w,int h,float size,Color color,bool bold) {
            var l=new DashboardLabel {Text=text,Bounds=UI.R(x,y,w,h),ForeColor=color,BackColor=box.BackColor,
                Font=Face(size,bold),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
            box.Controls.Add(l);return l;
        }
        Card Area(Control box,int x,int y,int w,int h,Color color) {
            var p=new Card {Bounds=UI.R(x,y,w,h),BackColor=color,Surround=box.BackColor};
            box.Controls.Add(p);return p;
        }
        Button ActionButton(Control box,string text,int x,int y,int w,int h,Color bg,Color fg,Action run) {
            var b=new SoftButton {Text=text,Bounds=UI.R(x,y,w,h),FlatStyle=FlatStyle.Flat,BackColor=bg,ForeColor=fg,
                Cursor=Cursors.Hand,Font=Face(14,true),UseVisualStyleBackColor=false};
            b.Click+=delegate{run();}; box.Controls.Add(b);return b;
        }
        ClockInput Clock(Control p,int y,int mins,string name) {
            var t=new ClockInput {Bounds=UI.R(234,y,298,60),Text=name,Value=DateTime.Today.AddMinutes(mins),AccessibleName="Daily "+name};
            t.ValueChanged+=delegate{Duration();};
            p.Controls.Add(t);return t;
        }
        bool showPowerReading,showTemperature;
        internal Label cpuTemp;
        Panel metricBox;
        readonly List<Panel> slots=new List<Panel>();
        Label Metric(Panel parent,string caption,int ignored,string symbol,Color ink,Color tint) {
            var p=new MetricPanel{BackColor=White};parent.Controls.Add(p);slots.Add(p);
            var badge=Area(p,0,4,24,24,tint);
            badge.Paint+=delegate(object o,PaintEventArgs e){UI.Glyph(e.Graphics,symbol,2,2,Appearance.Match(ink));};
            Note(p,caption,26,0,95,31,13,Muted,true);
            return Note(p,"—",0,28,120,35,20,Ink,true);
        }
        internal void ArrangeMetrics(){
            int n=3+(showPowerReading?1:0)+(showTemperature?1:0),i=0;
            int first=n==5?132:n==4?152:188;
            foreach(Panel p in slots){
                bool visible=(p!=cpuPower.Parent||showPowerReading)&&(p!=cpuTemp.Parent||showTemperature);
                p.Visible=visible;
                if(!visible)continue;
                int left=i==0?0:first+(i-1)*(552-first)/(n-1);
                int right=i==0?first:first+i*(552-first)/(n-1);
                int padding=n==5?6:12,width=right-left-padding-(i==n-1?5:2);
                p.Bounds=UI.R(left+padding,49,width,63);
                var title=(Label)p.Controls[1];var value=(Label)p.Controls[2];
                title.Width=UI.Px(width-26);value.Width=UI.Px(width);
                if(p==speed.Parent){
                    title.Text=n==3?"Mining speed":"Hashrate";
                    title.Width=UI.Px(width-53);
                    historyButton.Bounds=UI.R(width-26,4,23,23);
                }
                title.Font=Face(n==5?11:13,true);
                value.Font=Face(n==5?17:20,true);
                i++;
            }
            cpuPower.Text=cpuTemp.Text="—";metricBox.Invalidate();
        }
        internal ClockInput from,to;
        internal TextBox file;
        internal Button schedule,now,stop;
        Button browse,options;
        Label spanText,state,detail,speed,temp,power,duration,foot,wholeText;
        internal Label cpuPower;
        readonly PackageMeter cpuMeter=new PackageMeter();
        internal Label gpuName,vram,limitText;
        Card limitBadge;
        Button gpuSelect;
        internal Button scheduledButton,wholeButton;
        bool wholeDay;
        List<Sensors.CardInfo> cards=new List<Sensors.CardInfo>();
        List<Sensors.CardInfo> inventory=new List<Sensors.CardInfo>();
        int gpuIndex;
        Card scheduleCard,fileBadge;
        internal Label fileState;
        readonly System.Windows.Forms.Timer fileTimer=new System.Windows.Forms.Timer();
        bool checking;
        string lastPath;
        ToolTip trayHelp;
        NotifyIcon tray;
        ToolStripMenuItem trayStop;
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        readonly bool testing;
        bool quitting,reading;
        DateTime nextSample;
        string args,log;
        internal MiningJob job;
        internal Plan plan;
        Settings active;
        internal Window(bool test) : this(test,false) {}
        internal Window(bool test,bool testTray,Settings testSettings=null) {
            testing=test;
            dataFolder=test?Path.GetFullPath("work/analysis"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MineTimer");
            history=new History(Path.Combine(dataFolder,"History"));
            Settings s;
            string warning="";
            try {s=test?(testSettings??new Settings()):Settings.Load();}
            catch {s=new Settings();warning="Saved settings could not be read. Choose your launcher again.";}
            christmas=s.Christmas;showPowerReading=s.ShowPower;showTemperature=s.ShowTemp;args=s.Arguments;log=s.Log;wholeDay=s.WholeDay;opening=s.OnOpen;
            Text="MineTimer";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize=UI.R(0,0,600,641).Size;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;
            BackColor=Pale;
            Font=Face(14,false);
            settingsButton=ActionButton(this,"Settings",22,19,108,35,White,Blue,Preferences);
            ((SoftButton)settingsButton).Symbol="gear";
            var mark=new PictureBox {Bounds=UI.R(209,14,45,45)};
            mark.Paint+=delegate(object o,PaintEventArgs e){Underlay(mark,e.Graphics);Mark.Draw(e.Graphics,mark.Width);};
            Controls.Add(mark);
            Note(this,"MineTimer",260,8,135,33,23,Ink,true);
            var number=typeof(Window).Assembly.GetName().Version;
            string version="v"+number.ToString(number.Build==0?2:3);
            var versionBadge=Area(this,264,42,56,18,Soft);
            versionBadge.Radius=8;
            var versionLabel=Note(versionBadge,version,4,2,48,14,10,Blue,true);
            versionLabel.Name="AppVersion";
            versionLabel.TextAlign=ContentAlignment.MiddleCenter;
            versionLabel.AccessibleName="MineTimer "+version;
            state=Note(this,"",399,10,178,30,15,Muted,true);
            state.TextAlign=ContentAlignment.MiddleRight;
            detail=Note(this,"",396,37,181,21,12,Muted,false);
            detail.TextAlign=ContentAlignment.MiddleRight;
            var metrics=Area(this,24,74,552,123,White);
            gpuSelect=ActionButton(metrics,"GPU",15,7,92,30,Soft,Blue,delegate{
                if(cards.Count>1){gpuIndex=cards[(SelectedCard()+1)%cards.Count].Index;ShowCard();}
            });
            gpuSelect.Font=Face(12,true);
            gpuName=Note(metrics,"Reading graphics card…",108,7,304,30,13,Ink,true);
            limitBadge=Area(metrics,344,11,48,22,Soft);
            limitBadge.Radius=9;limitBadge.Visible=false;
            limitText=Note(limitBadge,"",3,3,42,16,11,Blue,true);
            limitText.TextAlign=ContentAlignment.MiddleCenter;
            vram=Note(metrics,"",396,7,142,30,12,Muted,true);
            vram.TextAlign=ContentAlignment.MiddleRight;
            speed=Metric(metrics,"Mining speed",14,"speed",Blue,Hex(0xE7F2FF));
            historyButton=ActionButton(speed.Parent,"",0,0,24,24,Soft,Blue,delegate{using(var report=BuildHistory())report.ShowDialog(this);});
            ((SoftButton)historyButton).Symbol="history";
            historyButton.AccessibleName="Mining history";
            temp=Metric(metrics,"GPU temp",164,"temp",Hex(0xE44545),Hex(0xFFEAE8));
            cpuPower=Metric(metrics,"CPU power",294,"chip",Hex(0x7450CC),Hex(0xF0EAFE));
            cpuPower.AccessibleDescription="CPU package watts reported by Windows Energy Meter";
            cpuTemp=Metric(metrics,"CPU temp",0,"temp",Hex(0x008A7B),Hex(0xDFF7EF));
            power=Metric(metrics,"GPU power",426,"power",Hex(0xDC8900),Hex(0xFFF3D8));
            metricBox=metrics;ArrangeMetrics();
            metrics.Paint+=delegate(object o,PaintEventArgs e) {
                using(var p=new Pen(Hex(0xEDEDF1),UI.Px(1)))
                {
                    e.Graphics.DrawLine(p,UI.Px(18),UI.Px(43),UI.Px(534),UI.Px(43));
                    foreach(Panel slot in slots)if(slot.Visible&&slot!=slots[0]){
                        int x=slot.Left-UI.Px(showTemperature&&showPowerReading?6:12);
                        e.Graphics.DrawLine(p,x,UI.Px(55),x,UI.Px(109));
                    }
                }
            };
            scheduleCard=Area(this,24,210,552,214,White);
            var modes=Area(scheduleCard,234,18,298,36,Hex(0xEDEEF3));
            modes.Radius=8;
            scheduledButton=ActionButton(modes,"Scheduled",3,3,145,30,White,Ink,delegate{SetMode(false);});
            wholeButton=ActionButton(modes,"Whole day",150,3,145,30,White,Ink,delegate{SetMode(true);});
            ((SoftButton)scheduledButton).Segment=((SoftButton)wholeButton).Segment=true;
            from=Clock(scheduleCard,65,s.From,"Start");
            to=Clock(scheduleCard,136,s.To,"End");
            duration=Note(scheduleCard,"",60,105,118,26,12,Muted,false);
            duration.TextAlign=ContentAlignment.MiddleCenter;
            spanText=Note(scheduleCard,"",60,75,118,36,23,Ink,true);
            spanText.TextAlign=ContentAlignment.MiddleCenter;
            wholeText=Note(scheduleCard,"Mine continuously until you stop or quit.",238,75,285,100,17,Ink,true);
            wholeText.TextAlign=ContentAlignment.MiddleCenter;
            scheduleCard.Paint+=DrawSchedule;
            ConnectDial();
            Duration();
            var settings=Area(this,24,437,552,98,White);
            Note(settings,"Mining launcher",14,10,129,32,15,Ink,true);
            fileBadge=Area(settings,143,14,106,25,Pale);
            fileState=Note(fileBadge,"",25,3,74,19,12,Muted,true);
            fileBadge.Paint+=delegate(object o,PaintEventArgs e) {
                if(fileState.Text=="File found"||fileState.Text=="Not found"||fileState.Text=="Invalid file")
                    UI.Glyph(e.Graphics,fileState.Text=="File found"?"found":"missing",4,2,fileState.ForeColor);
            };
            addressBadge=Area(settings,255,14,157,25,Pale);
            addressState=Note(addressBadge,"",25,3,127,19,12,Muted,true);
            addressBadge.Paint+=delegate(object sender,PaintEventArgs e){
                UI.Glyph(e.Graphics,addressState.Text=="Address Found"?"found":"cross",4,2,addressState.ForeColor);
            };
            options=ActionButton(settings,"PRL · Options…",415,11,131,32,White,Blue,Options);
            options.Font=Face(13,true);
            var pathBox=Area(settings,20,45,408,38,Hex(0xF3F4F8));
            pathBox.Radius=10;
            file=new TextBox {Bounds=UI.R(11,10,384,22),BorderStyle=BorderStyle.None,Font=Face(14,false),Text=s.FileName,AccessibleName="Mining launcher",ForeColor=Ink,BackColor=pathBox.BackColor};
            pathBox.Controls.Add(file);
            var compact=new Panel {Bounds=UI.R(11,4,386,32),BackColor=pathBox.BackColor,Cursor=Cursors.IBeam};
            pathBox.Controls.Add(compact);
            compact.Paint+=delegate(object o,PaintEventArgs e){
                TextRenderer.DrawText(e.Graphics,file.Text,file.Font,compact.ClientRectangle,file.Enabled?Ink:Muted,
                    TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.PathEllipsis|TextFormatFlags.NoPadding);
            };
            compact.BringToFront();
            compact.Click+=delegate{file.Focus();};
            pathBox.Click+=delegate{file.Focus();};
            file.EnabledChanged+=delegate{compact.Cursor=file.Enabled?Cursors.IBeam:Cursors.Default;compact.Invalidate();};
            pathBox.Paint+=delegate(object o,PaintEventArgs e) {
                if(!file.Focused)return;
                using(var line=new Pen(Blue,UI.Px(1)))
                using(var shape=UI.Curve(new RectangleF(1,1,pathBox.Width-3,pathBox.Height-3),UI.Px(10)))e.Graphics.DrawPath(line,shape);
            };
            file.GotFocus+=delegate{compact.Visible=false;pathBox.Invalidate();};
            file.LostFocus+=delegate{compact.Visible=true;pathBox.Invalidate();};
            browse=ActionButton(settings,"Browse…",438,45,94,38,Soft,Blue,Browse);
            schedule=ActionButton(this,"Start schedule",24,550,199,44,Blue,White,delegate{Arm(false);});
            now=ActionButton(this,"Start mining now",234,550,207,44,Soft,Blue,delegate{Arm(true);});
            stop=ActionButton(this,"Stop all",452,550,124,44,Hex(0xFCE3E5),Red,Disarm);
            ((SoftButton)stop).Symbol="stop";
            ((SoftButton)now).Symbol="play";
            foot=Note(this,"",22,596,556,40,13,Muted,false);
            foot.TextAlign=ContentAlignment.MiddleCenter;
            trayHelp=new ToolTip();
            trayHelp.SetToolTip(compact,file.Text);
            trayHelp.SetToolTip(now,"Run until the next end time, then follow the daily schedule.");
            trayHelp.SetToolTip(historyButton,"Mining history · 10 minutes, hourly, daily");
            trayHelp.SetToolTip(settingsButton,"Settings  (Ctrl+,)");
            trayHelp.SetToolTip(foot,"Close to keep running in the tray. Right-click the tray icon to quit.");
            trayHelp.SetToolTip(limitText,"Current NVIDIA power limit. GPU power below shows actual draw.");
            trayHelp.SetToolTip(gpuSelect,"Click to switch between available GPUs.");
            trayHelp.SetToolTip(from,"Select hours or minutes, then type or use the arrow keys.");
            trayHelp.SetToolTip(to,"Select hours or minutes, then type or use the arrow keys.");
            ActiveControl=schedule;
            lastPath=LauncherPath();
            RefreshAddress();
            fileTimer.Tick+=delegate{CheckFile();};
            file.TextChanged+=delegate{
                trayHelp.SetToolTip(compact,file.Text);
                compact.Invalidate();
                if(!String.Equals(lastPath,LauncherPath(),StringComparison.OrdinalIgnoreCase)){
                    args="";log="";lastPath=LauncherPath();
                }
                fileTimer.Stop();
                RefreshAddress();
                SetBadge("Checking…",Muted,Pale);
                fileTimer.Interval=200;
                if(Visible)fileTimer.Start();
            };
            VisibleChanged+=delegate{if(Visible)CheckFile();else fileTimer.Stop();};
            Activated+=delegate{CheckFile();if(!testing&&Visible&&!reading&&job==null)Sample(null);};
            if(!test || testTray) {
                var menu=new ContextMenuStrip{ShowImageMargin=false,Renderer=new ToolStripProfessionalRenderer(new MenuPalette()),Font=Face(14,false)};
                menu.Opening+=delegate{
                    Appearance.Sync();
                    menu.BackColor=White;menu.ForeColor=Ink;
                    foreach(ToolStripItem row in menu.Items)row.ForeColor=Ink;
                };
                menu.Items.Add("Open MineTimer",null,delegate{RestoreWindow();});
                traySettings=new ToolStripMenuItem("Settings…",null,delegate{Preferences();});
                menu.Items.Add(traySettings);
                menu.Items.Add(new ToolStripSeparator());
                trayStop=new ToolStripMenuItem("Stop miner and schedule",null,delegate{Disarm();});
                menu.Items.Add(trayStop);
                menu.Items.Add("Quit MineTimer",null,delegate{quitting=true;Close();});
                tray=new NotifyIcon {Icon=Icon,Text="MineTimer",Visible=true,ContextMenuStrip=menu};
                tray.DoubleClick+=delegate{RestoreWindow();};
            }
            ShowMode();
            if(!test)LoadPhoto();
            Shown+=delegate{
                if(!reading)Sample(null);
                if(!test)ApplyOpening();
            };
            Disarm();
            if(warning!="") Message(warning,true);
            timer.Tick+=delegate{TickAt(DateTime.Now);};
        }
        string LauncherPath(){return file.Text.Trim().Trim('"');}
        void SetBadge(string caption,Color text,Color fill) {
            if(fileState.Text==caption)return;
            fileState.Text=caption;
            fileState.ForeColor=text;
            fileBadge.BackColor=fileState.BackColor=fill;
            fileBadge.Invalidate();
        }
        // Only check while open. Never block the UI or the schedule on a slow drive.
        internal void CheckFile() {
            if(!Visible||checking||IsDisposed)return;
            fileTimer.Stop();
            string path=LauncherPath();
            if(path.Length==0){SetBadge("Choose file",Muted,Pale);return;}
            checking=true;
            ThreadPool.QueueUserWorkItem(delegate{
                bool exists=File.Exists(path),valid=false;
                string scriptWallet=null;
                if(exists) {
                    try {
                        new Settings {FileName=path}.Check();
                        valid=!String.Equals(Path.GetFullPath(path),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);
                        if(valid&&!Settings.Exe(path))scriptWallet=ReadScriptWallet(path);
                    } catch(ArgumentException){} catch(IOException){} catch(NotSupportedException){}
                }
                try {
                    BeginInvoke((Action)delegate{
                        checking=false;
                        if(IsDisposed||!Visible)return;
                        if(path!=LauncherPath()){CheckFile();return;}
                        if(!Settings.Exe(path))RefreshAddress(scriptWallet);
                        if(valid)SetBadge("File found",Hex(0x137643),Hex(0xE2F7EA));
                        else if(exists)SetBadge("Invalid file",Red,Hex(0xFFE9E9));
                        else SetBadge("Not found",Hex(0xA2490C),Hex(0xFFF1DD));
                        fileTimer.Interval=5000;
                        fileTimer.Start();
                    });
                }catch(InvalidOperationException){}
            });
        }
        void Duration(){
            if(spanText==null)return;
            int minutes=wholeDay?1440:(Minutes(to)-Minutes(from)+1440)%1440;
            spanText.Text=minutes==0?"—":(minutes<60?"":minutes/60+"h")+(minutes%60==0?"":(minutes<60?"":" ")+minutes%60+"m");
            duration.Text=minutes==0?"Times match":wholeDay?"Nonstop":Minutes(to)<Minutes(from)?"Overnight":"Same day";
            duration.ForeColor=minutes==0?Red:Muted;
            scheduleCard.AccessibleName=wholeDay?"Whole day":"Daily schedule, "+from.Value.ToString("HH:mm")+" to "+to.Value.ToString("HH:mm")+", "+spanText.Text;
            scheduleCard.Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(dragging!=Grip.None){
                if(key==Keys.Escape)ReleaseDial(true);
                return true;
            }
            if(key==(Keys.Control|Keys.Oemcomma)){Preferences();return true;}
            if(key==(Keys.Control|Keys.O)&&browse.Enabled){Browse();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        static int Minutes(ClockInput c) { return c.Value.Hour*60+c.Value.Minute; }
        void Browse() {
            using(var dlg=new OpenFileDialog {Title="Choose your configured mining launcher",Filter="SRBMiner launchers|SRBMiner-MULTI.exe;*.bat;*.cmd",RestoreDirectory=true}) {
                try {if(Directory.Exists(Path.GetDirectoryName(file.Text))) dlg.InitialDirectory=Path.GetDirectoryName(file.Text);}catch(ArgumentException){}
                if(dlg.ShowDialog(this)==DialogResult.OK) {
                    if(!String.Equals(file.Text,dlg.FileName,StringComparison.OrdinalIgnoreCase)) {args="";log="";}
                    file.Text=dlg.FileName;
                    Message(Settings.Exe(file.Text)?"If your EXE needs pool or wallet arguments, enter them in Options.":"Ready. Choose Start schedule or Start mining now.",false);
                }
            }
        }
        void Options() {
            using(var dialog=BuildOptions())dialog.ShowDialog(this);
        }
        internal Form BuildOptions(){
            var dialog=new SkinForm {Text="MineTimer",StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.None,
                ClientSize=UI.R(0,0,536,429).Size,BackColor=Pale,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            Note(dialog,"Launcher options",23,12,460,42,24,Ink,true);
            var box=Area(dialog,24,65,488,224,White);
            bool executable=Settings.Exe(LauncherPath());
            Note(box,"EXE arguments",17,11,453,26,15,Ink,true);
            Note(box,executable?"Enter only the arguments to pass to your miner.":"For .bat and .cmd launchers, edit the arguments in the file.",17,36,456,22,13,Muted,false);
            var a=new TextBox {Bounds=UI.R(19,67,450,28),Font=Face(15,false),Text=args,ReadOnly=!executable,TabStop=executable,AccessibleName="EXE arguments"};
            box.Controls.Add(a);
            Note(box,"SRBMiner log",17,119,453,26,15,Ink,true);
            Note(box,"Optional. Select your miner’s log if the hashrate stays blank.",17,144,456,22,13,Muted,false);
            var l=new TextBox {Bounds=UI.R(19,175,339,28),Text=log,Font=Face(15,false),AccessibleName="Optional miner log",Name="LogPath"};
            box.Controls.Add(l);
            ActionButton(box,"Browse…",369,170,100,34,Soft,Blue,delegate{
                using(var d=new OpenFileDialog {Filter="Log files|*.log;*.txt|All files|*.*",RestoreDirectory=true})
                    if(d.ShowDialog(dialog)==DialogResult.OK)l.Text=d.FileName;
            });
            ActionButton(dialog,"Set up PEARL with SRBMiner…",24,302,488,40,Soft,Blue,delegate{if(MinerSetup(dialog))dialog.Close();});
            Note(dialog,"Settings save when you start.",24,364,270,41,13,Muted,false);
            dialog.CancelButton=ActionButton(dialog,"Cancel",302,364,100,41,White,Ink,dialog.Close);
            dialog.AcceptButton=ActionButton(dialog,"Apply",412,364,100,41,Blue,White,delegate{
                args=executable?a.Text.Trim():"";log=l.Text.Trim().Trim('"');if(executable)RefreshAddress();dialog.Close();
            });
            return dialog;
        }
        void Message(string msg,bool error) {foot.ForeColor=error?Red:Muted;foot.Text=msg;}
        void Status(string text,string next) {
            state.ForeColor=text=="Mining"?Hex(0x137643):text=="Stopped"?Red:text=="Idle"?Muted:Blue;
            state.Text="●  "+text;detail.Text=next;
            if(tray!=null) {
                string label="MineTimer • "+text+" • "+next;
                label=label.Substring(0,Math.Min(63,label.Length));
                if(tray.Text!=label) tray.Text=label;
            }
        }
        void ShowMode(){
            scheduledButton.BackColor=wholeDay?scheduledButton.Parent.BackColor:White;
            wholeButton.BackColor=wholeDay?White:wholeButton.Parent.BackColor;
            scheduledButton.ForeColor=wholeDay?Muted:Blue;
            wholeButton.ForeColor=wholeDay?Blue:Muted;
            scheduledButton.AccessibleDescription=wholeDay?"":"Selected";
            wholeButton.AccessibleDescription=wholeDay?"Selected":"";
            from.Visible=to.Visible=now.Visible=!wholeDay;
            wholeText.Visible=wholeDay;
            schedule.Text=wholeDay?"Start mining":"Start schedule";
            ((SoftButton)schedule).Symbol=wholeDay?"play":"time";
            schedule.Bounds=UI.R(24,550,wholeDay?417:199,44);
            Duration();
        }
        internal void SetMode(bool continuous) {
            if(continuous==wholeDay)return;
            try {
                var t=DateTime.Now;
                if(plan!=null){
                    var replacement=new Plan(plan.Start,plan.End,t,false,continuous);
                    if(!testing){
                        active.WholeDay=continuous;
                        try{active.Save();}catch{active.WholeDay=wholeDay;throw;}
                    }
                    plan=replacement;
                }
                wholeDay=continuous;
                ShowMode();
                if(plan==null)Disarm();else TickAt(t);
            } catch(Exception ex) {Message(ex.Message,true);}
        }
        void ControlsForPlan() {
            bool idle=plan==null;
            file.Enabled=from.Enabled=to.Enabled=options.Enabled=browse.Enabled=schedule.Enabled=idle;
            now.Enabled=idle||job==null;
            stop.Enabled=!idle;
            if(trayStop!=null) trayStop.Enabled=!idle;
        }
        internal void Arm(bool manual) {
            try {
                var t=DateTime.Now;
                var s=Snapshot();
                var newPlan=new Plan(TimeSpan.FromMinutes(s.From),TimeSpan.FromMinutes(s.To),t,manual,wholeDay);
                s.Check();
                if(!testing) s.Save();
                active=s;
                plan=newPlan;
                TickAt(t);
            } catch(Exception ex){Message(ex.Message,true);}
        }
        void StopJob() {
            EndTrial("Mining stopped.");history.Stop();liveKey=null;lastValid=DateTime.MinValue;
            if(job!=null) {job.Dispose();job=null;}
            speed.Text=temp.Text=cpuTemp.Text=cpuPower.Text=power.Text="—";
            if(cards!=inventory){cards=inventory;ShowCard();if(!testing&&Visible&&!reading)Sample(null);}
        }
        internal void Disarm() {
            timer.Stop();
            StopJob();plan=null;active=null;
            ShowChristmasView();
            ControlsForPlan();
            IdleText();
            Message(wholeDay?"Switch back to Scheduled to use your daily start and end times.":"Drag either dot to set a time or drag the colored arc to move both.",false);
        }
        void Error(string msg) {
            Disarm();
            Status("Stopped","Check the launcher");
            Message(msg,true);
            if(tray!=null&&!Visible) tray.ShowBalloonTip(5000,"MineTimer stopped",msg,ToolTipIcon.Warning);
        }
        static string When(DateTime t,DateTime next) {
            return (t.Date==next.Date?"today":"tomorrow")+" at "+next.ToString("HH:mm");
        }
        internal void TickAt(DateTime t) {
            if(plan==null) return;
            try {
                bool run=plan.Active(t);
                DateTime next=run?(plan.Until??Plan.Next(t,plan.End)):Plan.Next(t,plan.Start);
                if(!run) {
                    StopJob();
                    RefreshHeater(null);
                    Status("Scheduled","Starts "+When(t,next));
                    Message("Start mining now overrides the start time once. Stop all disables the schedule.",false);
                } else {
                    if(job==null) {
                        if(!testing){
                            const string name="SRBMiner-MULTI";
                            var others=Process.GetProcessesByName(name);
                            foreach(var proc in others)proc.Dispose();
                            if(others.Length>0){Error(name+" is already open. Close it before starting MineTimer.");return;}
                        }
                        job=new MiningJob(active);nextSample=DateTime.MinValue;
                    }
                    if(!job.Alive) {Error("Launcher exited. Check the file, its arguments and pool settings.");return;}
                    string rate=job.Meter.Read();
                    Status(rate==null?"Launcher running":"Mining", wholeDay?"Whole day  ·  No end time":"Stops "+When(t,next));
                    speed.Text=rate??"—";
                    RefreshHeater(rate);
                    bool missing=rate==null && DateTime.UtcNow-job.Started>TimeSpan.FromSeconds(90);
                    Message(missing?"No recent speed report. Check the miner or select its log under Options after stopping.":
                        (wholeDay?"Whole day is on. Switch to Scheduled to apply your saved hours immediately.":plan.Until.HasValue?"Manual run. The daily schedule takes over at the next end time.":"Daily schedule active. Stop all ends this run and disables the schedule."),missing);
                    if(!testing && !reading && DateTime.UtcNow>=nextSample) Sample(job);
                }
                ControlsForPlan();
                if(running!=null)Message("Power test   ·   "+running.Current.Cap+" W   ·   Settings → Power test for results",false);
                int max=run&&(Visible||running!=null)?2000:15000;
                timer.Interval=wholeDay?max:Math.Max(100,Math.Min(max,(int)(next-t).TotalMilliseconds));
                if(!testing&&!timer.Enabled) timer.Start();
            } catch(Exception ex) { Error(ex.Message); }
        }
        int SelectedCard(){return Math.Max(0,cards.FindIndex(c=>c.Index==gpuIndex));}
        internal void PreviewAdapter(Sensors.CardInfo card){
            if(!testing)throw new InvalidOperationException();
            cards=card==null?inventory:new List<Sensors.CardInfo>{card};
            gpuIndex=0;ShowCard();
        }
        void ShowCard(){
            if(cards.Count==0){
                limitBadge.Visible=false;gpuName.Width=UI.Px(300);gpuName.Text="No graphics adapter detected";vram.Text="";
                gpuSelect.Text="GPU";gpuSelect.Cursor=Cursors.Default;
                temp.Text=power.Text="—";return;
            }
            var c=cards[SelectedCard()];
            gpuIndex=c.Index;
            gpuSelect.Cursor=cards.Count>1?Cursors.Hand:Cursors.Default;
            gpuSelect.BackColor=c.Matched?Hex(0xE2F7EA):Soft;
            gpuSelect.ForeColor=c.Matched?Hex(0x137643):Blue;
            gpuSelect.Text=(c.Matched?"In use":c.Virtual?"Virtual":"Detected")+(cards.Count>1?" "+cards.IndexOf(c)+"  ›":"");
            string title=c.Name,cap=c.LimitText;
            string info=c.Name+" · "+(cap.Length==0?"Power limit unavailable":(c.ConfiguredLimit?"Configured limit ":"Enforced limit ")+cap);
            if(cap.Length==0)cap="— W";
            if(gpuName.AccessibleDescription!=info){
                gpuName.AccessibleDescription=info;trayHelp.SetToolTip(gpuName,info);trayHelp.SetToolTip(limitText,info);
            }
            int right=UI.Px(538);
            int memoryWidth=Math.Min(UI.Px(150),TextRenderer.MeasureText(c.Vram,vram.Font).Width+UI.Px(2));
            vram.SetBounds(right-memoryWidth,vram.Top,memoryWidth,vram.Height);
            int maxWidth=vram.Left-gpuName.Left-UI.Px(cap.Length==0?6:58);
            int width=TextRenderer.MeasureText(title,gpuName.Font).Width;
            if(width>maxWidth){
                title=title.Replace("NVIDIA GeForce ","NVIDIA ");
                width=TextRenderer.MeasureText(title,gpuName.Font).Width;
            }
            gpuName.Width=Math.Min(maxWidth,width);
            gpuName.Text=title;
            limitText.Text=cap;
            limitBadge.Left=gpuName.Right+UI.Px(4);
            limitBadge.Visible=cap.Length>0;

            vram.Text=c.Vram;
            temp.Text=job==null?"—":c.Temp;
            power.Text=job==null?"—":c.Power;
        }
        internal void Sample(MiningJob current) {
            reading=true;
            nextSample=DateTime.UtcNow.AddSeconds(5);
            bool watts=Visible&&showPowerReading,heat=Visible&&showTemperature;
            uint[] ids=current==null?null:current.ProcessIds();
            ThreadPool.QueueUserWorkItem(delegate {
                if(current!=null)current.Meter.PollLog();
                var sample=new Sensors(ids);
                string package=current==null||!watts?"—":cpuMeter.Read(),celsius="—";
                if(current!=null&&(heat||(watts&&package=="—")))ExtraSensors.Read(ref package,ref celsius,watts,heat);
                try {
                    BeginInvoke((Action)delegate {
                        reading=false;
                        if(IsDisposed)return;
                        if(current==null)inventory=sample.Cards;
                        if(job!=current)return;
                        cards=current==null?inventory:sample.DisplayCards();
                        if(showPowerReading)cpuPower.Text=package;
                        if(showTemperature)cpuTemp.Text=celsius;
                        ShowCard();
                        if(current!=null){speed.Text=current.Meter.Read()??"—";CaptureReading(current,sample.Cards);}
                        ShowChristmasView();
                    });
                } catch(InvalidOperationException){}
            });
        }
        void RestoreWindow() {
            Show();WindowState=FormWindowState.Normal;Activate();
            nextSample=DateTime.MinValue;
            TickAt(DateTime.Now);
        }
        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            if(WindowState==FormWindowState.Minimized&&tray!=null) Hide();
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(!quitting && e.CloseReason==CloseReason.UserClosing && tray!=null) {
                e.Cancel=true;Hide();return;
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                if(trayHelp!=null)trayHelp.Dispose();fileTimer.Dispose();timer.Dispose();
                EndTrial("MineTimer closing.");history.Stop();
                if(canvas!=null)canvas.Dispose();if(photo!=null)photo.Dispose();
                cpuMeter.Dispose();
                if(job!=null) job.Dispose();
                if(tray!=null) {tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();tray=null;}
            }
            base.Dispose(disposing);
        }
    }
}



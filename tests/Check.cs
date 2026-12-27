using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace MineTimer {
    internal static class Check {
        // Optional driver test. Hold an idle CUDA context in a child without
        // submitting any GPU work. Windows releases it when the child exits.
        [DllImport("nvcuda.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int cuInit(uint flags);
        [DllImport("nvcuda.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int cuDevicePrimaryCtxRetain(out IntPtr handle,int device);
        static void Assert(bool condition,string spec) {
            if (!condition) throw new Exception("FAILED: "+spec);
            Console.WriteLine("OK "+spec);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wparam,string lparam);
        static void Image(Form w,string name) {
            bool original=Appearance.Dark;
            foreach(bool night in new[]{false,true}){
                Appearance.Preview=night;
                SendMessage(w.Handle,0x1A,IntPtr.Zero,"ImmersiveColorSet");
                Application.DoEvents();
                Assert(Appearance.Dark==night,"Windows theme notification "+name);
                Assert(name=="holiday-settings"?w.BackColor==HeaterFace.Pine:w.BackColor==Appearance.Surface||w.BackColor==UI.C(0xF4F5F9),"appearance "+name+" "+night);
                using(var b=new Bitmap(w.Width,w.Height)) {
                    w.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));
                    using(var content=b.Clone(new Rectangle(w.PointToScreen(Point.Empty).X-w.Left,w.PointToScreen(Point.Empty).Y-w.Top,w.ClientSize.Width,w.ClientSize.Height),b.PixelFormat))
                        content.Save("work\\"+name+(night?"-dark":"-light")+".png");
                }
            }
            Appearance.Preview=null;Appearance.Sync();
            Assert(Appearance.Dark==original,"restored Windows mode");
        }
        static void RingDrag(Window w,int a,int b){
            var card=w.from.Parent;
            Action<string,int> send=delegate(string method,int minutes){
                double angle=minutes*Math.PI/720;
                int x=UI.Px((float)(119+74*Math.Sin(angle))),y=UI.Px((float)(107-74*Math.Cos(angle)));
                typeof(Control).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(card,new object[]{new MouseEventArgs(MouseButtons.Left,1,x,y,0)});
            };
            send("OnMouseDown",a);send("OnMouseMove",b);send("OnMouseUp",b);
        }
        static void Reports(Window w){
            Assert(Average.ParseRate("90 TH/s")==90&&Average.ParseRate("1000 GH/s")==1,"normalize miner units");
            var card=new Limit{Id="sim",Name="Simulated RTX 3080",Current=215000,Minimum=100000,Maximum=320000,Factory=320000};
            var t=Window.Defaults(card);
            Assert(t.First==140&&t.Last==180&&t.Step==5&&t.Minutes==5,"default 45 minute test");
            foreach(var invalid in new[]{new[]{141,180,5,5},new[]{140,181,5,5},new[]{140,180,6,5},new[]{140,180,15,5},new[]{140,180,5,6}}){
                bool rejected=false;
                try{new Trial(invalid[0],invalid[1],invalid[2],invalid[3]);}catch(ArgumentException){rejected=true;}
                Assert(rejected,"invalid test input");
            }
            var writes=new System.Collections.Generic.List<uint>();
            Func<Limit,uint,int> fake=delegate(Limit l,uint mw){writes.Add(mw);return 0;};
            int code=PowerSession.Sequence(card,t,delegate(int cap){
                var start=DateTime.UtcNow;t.Begin(start);
                for(int sec=5;sec<=300;sec+=5){
                    var now=start.AddSeconds(sec);
                    t.Sample(now,now,sec<30?900:90+(cap-160)*0.25,cap-1);
                }
                return true;
            },fake);
            Assert(code==0&&writes.Count==10&&writes[9]==215000&&t.Results.Count==9&&t.Results[4].Rate==90,"nine steps restore original and exclude warmup");
            writes.Clear();
            PowerSession.Sequence(card,t,delegate{return false;},fake);
            Assert(writes.Count==2&&writes[1]==215000,"cancel restores limit");
            writes.Clear();
            code=PowerSession.Sequence(card,t,delegate{return true;},delegate(Limit l,uint mw){writes.Add(mw);return mw==145000?2:0;});
            Assert(code==2&&writes[2]==215000,"write failure restores limit");
            var empty=new Trial(140,180,5,5);
            bool stopped=false;
            empty.Begin(DateTime.UtcNow);
            try{for(int i=5;i<=300;i+=5)empty.Sample(empty.Since.AddSeconds(i),empty.Since,50,150);}
            catch(InvalidOperationException){stopped=true;}
            Assert(stopped&&empty.Results.Count==0,"reject stale data");
            var startHour=DateTime.Today.AddHours(1).ToUniversalTime();
            string key=w.Scope;
            var log=new History(Path.GetFullPath("work/log-"+Guid.NewGuid().ToString("N")));
            for(int k=0;k<12;k++)for(int j=0;j<40;j++)log.Record(key,startHour.AddMinutes(k*10).AddSeconds(j*15),85+k,140+k*4);
            log.Stop();
            var keys=new System.Collections.Generic.HashSet<string>();
            var history=log.Load(key,keys);
            Assert(history.Count==12&&History.Group(history,60).Count==2&&History.Group(history,1440).Count==1,"10 minute hourly daily groups");
            Assert(Math.Abs(History.Group(history,60)[History.Bucket(startHour.ToLocalTime(),60)].Rate-87.5)<0.01,"weighted hourly speed");
            var weighted=new Average();weighted.Add(90,160,15);weighted.Add(95,180,5);
            Assert(weighted.Rate==91.25&&weighted.Watts==165,"uneven sampling");
            Assert(log.Load("other",keys).Count==0,"isolate GPU and coin");
            w.history=log;
            using(var h=w.BuildHistory()){h.Opacity=0;h.Show();Application.DoEvents();Image(h,"history");}
            foreach(bool continuous in new[]{true,false}){
                w.SetMode(continuous);
                using(var d=w.BuildTest(card)){
                    var button=d.Controls.Find("StartPowerTest",true)[0];
                    Assert(button.Text==(continuous?"Start test, then mine all day":"Start test, then resume schedule"),"test action reflects mining mode");
                    Assert(TextRenderer.MeasureText(button.Text,button.Font).Width<button.Width,"test action fits");
                }
            }
            w.results=t.Results;w.SavePoints();w.plotKey=null;
            using(var d=w.BuildTest(card)){Assert(w.results.Count==9&&w.results[4].Watts==159,"load saved test graph");d.Opacity=0;d.Show();Application.DoEvents();Image(d,"sweep");}
        }
        static void HasRate(MiningJob job) {
            if(job==null) throw new Exception("Missing process");
            for(int i=0;i<60 && job.Meter.Read()==null;i++) Thread.Sleep(50);
            Assert(job.Alive && job.Meter.Read()=="54.57 TH/s","child output through redirected pipe");
        }
        static void Badge(Window w,string text) {
            for(int i=0;i<410 && w.fileState.Text!=text;i++){Application.DoEvents();Thread.Sleep(15);}
            Assert(w.fileState.Text==text,"launcher badge "+text);
        }
        static void PowerTests(Window w){
            uint requested=0;
            var limits=Sensors.Limits();
            foreach(var info in limits)
                Console.WriteLine(info.Name+" factory "+Limit.Watts(info.Factory)+" reporting "+Limit.Watts(info.Enforced));
            using(var view=w.BuildPowerDialog(limits,0,delegate {throw new Exception("Read-only preview");})){
                view.Opacity=0;view.ShowInTaskbar=false;view.Show();Application.DoEvents();
                Image(view,"power");
            }
            var test=new Limit{Name="Demo GPU",Id="simulated",Minimum=50000,Maximum=200000,Factory=170000,Current=115000,Enforced=115000};
            Assert(!test.Allows(170001)&&test.Allows(170000)&&test.Allows(50000)&&!test.Allows(49999),"factory default higher than driver ceiling");
            test.Enforced=0;
            Assert(test.Upper==170000,"missing ceiling falls back to factory");
            test.Enforced=210000;
            Assert(test.Upper==200000,"hard NVIDIA write range respected");
            test.Minimum=5000;test.Enforced=175000;test.Factory=80000;
            Assert(test.Allows(175000)&&!test.Allows(175001)&&test.Allows(80000),"higher driver ceiling allows 175 W with 80 W default");
            Assert(!new Limit().Allows(0),"missing bounds locked");
            using(var view=w.BuildPowerDialog(new System.Collections.Generic.List<Limit>{test},0,delegate(Limit l,uint value){requested=value;test.Current=value;return 0;})){
                view.Opacity=0;view.ShowInTaskbar=false;view.Show();Application.DoEvents();
                var edit=(Button)view.Controls.Find("Edit",true)[0];
                var reset=(Button)view.Controls.Find("Default",true)[0];
                var input=(NumericUpDown)view.Controls.Find("Watts",true)[0];
                Assert(!input.Enabled&&!reset.Enabled,"GPU controls locked initially");
                edit.PerformClick();
                Assert(input.Enabled&&input.Minimum==5&&input.Maximum==175&&input.Value==115,"unlock explicitly and use selected GPU");
                input.Value=110;
                Assert(requested==0,"edits staged");
                edit.PerformClick();
                for(int i=0;i<100&&!edit.Enabled;i++){Thread.Sleep(10);Application.DoEvents();}
                Assert(requested==110000&&!input.Enabled,"mock cap applies and relocks");
                edit.PerformClick();reset.PerformClick();
                Assert(requested==110000&&input.Value==80,"restore selects exact factory value pending Apply");
                edit.PerformClick();
                for(int i=0;i<100&&!edit.Enabled;i++){Thread.Sleep(10);Application.DoEvents();}
                Assert(requested==80000&&!input.Enabled,"mock reset applies and relocks");
            }
        }
        [STAThread]
        static int Main(string[] args) {
            if(args.Length>0) {
                if(args[0]=="gpu.id") {
                    IntPtr context;
                    try {
                        if(cuInit(0)!=0||cuDevicePrimaryCtxRetain(out context,0)!=0)return 3;
                    }catch(DllNotFoundException){return 3;}catch(EntryPointNotFoundException){return 3;}
                }
                Console.WriteLine("[2026-12-16 22:52:10]     Hashrate                54.57 TH/s  165.0W   0.331");
                Console.WriteLine("[2026-12-16 22:52:10]     1 min                   54.64 TH/s");
                File.WriteAllText(args[0],Process.GetCurrentProcess().Id.ToString());
                Thread.Sleep(45000);
                return 0;
            }
            try {
                DateTime day=new DateTime(2026,12,17);
                var start=TimeSpan.FromHours(23);var end=TimeSpan.FromHours(7);
                var night=new Plan(start,end,day,false);
                Assert(night.Active(day)&&!night.Active(day.AddHours(7))&&!night.Active(day.AddHours(22.99))&&night.Active(day.AddHours(23)),"night boundaries");
                var daytime=new Plan(end,start,day,false);
                Assert(!daytime.Active(day)&&daytime.Active(day.AddHours(7))&&!daytime.Active(day.AddHours(23)),"day boundaries");
                var manual=new Plan(start,end,day.AddHours(13),true);
                Assert(manual.Active(day.AddHours(13))&&manual.Active(day.AddDays(1))&&!manual.Active(day.AddHours(31))&&manual.Active(day.AddHours(47))&&!manual.Active(day.AddHours(55)),"manual once then daily");
                var resume=new Plan(start,end,day.AddHours(6),true);
                Assert(resume.Until==day.AddHours(7)&&!resume.Active(day.AddHours(34))&&resume.Until==null,"wake after end");
                bool rejected=false;
                try{new Plan(end,end,day,true);}catch(ArgumentException){rejected=true;}
                Assert(rejected,"equal times refused");
                var full=new Plan(start,end,day,true,true);
                Assert(full.Until==null && full.Active(day.AddHours(7)) && full.Active(day.AddDays(2)) && full.Active(day.AddHours(14)),"whole day ignores boundaries");
                var log="work\\sample.log";
                File.WriteAllText(log,"Hashrate 88 TH/s\n");
                var meter=new Meter(log);
                meter.PollLog();
                Assert(meter.Read()==null,"ignore old entries");
                File.AppendAllText(log,"\x1b[33mHashrate \x1b[0m42,2 ");
                meter.PollLog();
                File.AppendAllText(log,"TH/s\r\n");
                meter.PollLog();
                Assert(meter.Read()=="42.2 TH/s","append and ANSI");
                var sensor=new Sensors(new uint[]{(uint)Process.GetCurrentProcess().Id});
                foreach(var gpu in sensor.Cards)
                    Console.WriteLine("GPU "+gpu.Index+" "+gpu.Name+" "+gpu.Vram+" "+gpu.Temp+" "+gpu.Power+" matched "+gpu.Matched);
                Assert(Sensors.MemoryType("NVIDIA GeForce RTX 5080 Laptop GPU")=="GDDR7"&&Sensors.MemoryType("NVIDIA GeForce RTX 3060")=="GDDR6","laptop and desktop memory");
                Assert(Sensors.MemoryType("NVIDIA GeForce RTX 3060 Ti")==""&&Sensors.MemoryType("NVIDIA GeForce RTX 3080")=="GDDR6X"&&Sensors.MemoryType("NVIDIA GeForce GTX 1070")=="GDDR5","avoid guessing mixed variants");
                var model=new Sensors.CardInfo{Name="NVIDIA GeForce RTX 5080 Laptop GPU",EnforcedMilliwatts=175000,Power="74 W"};
                Assert(model.LimitText=="175 W","suffix shows limit instead of draw");
                model.EnforcedMilliwatts=110000;
                Assert(model.LimitText=="110 W","updated enforced cap");
                model.EnforcedMilliwatts=0;
                Assert(model.LimitText=="","omit unavailable cap");
                var vm=Sensors.WindowsCard("VMware SVGA 3D",2147483648UL,0x15ad,0);
                Assert(vm.Virtual&&vm.Vram=="2 GB VRAM"&&vm.LimitText=="","virtual GPU data without invented watts");
                Assert(Sensors.Capacity("Other GPU",12884901888UL)=="12 GB VRAM","64-bit unknown memory type");
                Assert(Sensors.Capacity("NVIDIA GeForce RTX 5080 Laptop GPU",17179869184UL)=="16 GB GDDR7","known memory type");
                Assert(Sensors.Capacity("Shared only",0)=="VRAM unavailable","exclude shared RAM");
                sensor.Cards.Clear();
                sensor.Cards.Add(new Sensors.CardInfo{Index=0,Matched=false});
                sensor.Cards.Add(new Sensors.CardInfo{Index=1,Matched=true});
                Assert(sensor.DisplayCards().Count==1&&sensor.DisplayCards()[0].Index==1,"select miner GPU instead of GPU 0");
                string fixture=Path.GetFullPath("work/mock-miner");
                Directory.CreateDirectory(fixture);
                string exe=Path.Combine(fixture,PearlMiner.Exe);
                File.Copy(Application.ExecutablePath,exe,true);
                if(Environment.GetEnvironmentVariable("MINETIMER_GPU_TEST")=="1"){
                    using(var probe=new MiningJob(new Settings{FileName=exe,Arguments="gpu.id"})){
                        bool match=false;
                        for(int i=0;i<30 && probe.Alive && !match;i++){
                            Thread.Sleep(250);
                            var live=new Sensors(probe.ProcessIds());
                            match=live.Cards.Exists(c=>c.Matched);
                        }
                        Assert(match,"NVIDIA process attribution for an idle CUDA child");
                    }
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string launcher=Path.GetFullPath("work\\dummy & child.bat");
                File.WriteAllText(launcher,"@echo off\r\nmock-miner\\SRBMiner-MULTI.exe child.id\r\npause\r\n");
                using(var other=new MiningJob(new Settings {FileName=exe,Arguments="other.id"}))
                using(var w=new Window(true)) {
                    HasRate(other);
                    w.Opacity=0; w.ShowInTaskbar=false; w.Show();
                    Application.DoEvents();
                    for(int i=0;i<30;i++){Application.DoEvents();Thread.Sleep(10);}
                    for(int i=0;i<100 && w.gpuName.Text.StartsWith("Reading");i++){Application.DoEvents();Thread.Sleep(25);}
                    Console.WriteLine(w.gpuName.Text+" "+w.vram.Text);
                    Assert(w.addressState.Text=="Address Not Found","missing address badge");
                    Assert(w.Controls.Find("AppVersion",true)[0].Text=="v"+typeof(Window).Assembly.GetName().Version.ToString(2),"v4.0 version badge");
                    Image(w,"idle");
                    Reports(w);
                    w.PreviewAdapter(vm);
                    Assert(w.gpuName.Text==vm.Name&&w.vram.Text=="2 GB VRAM"&&w.limitText.Text=="— W","VMware dashboard");
                    Image(w,"vmware");
                    w.PreviewAdapter(null);
                    using(var pattern=new Bitmap(1024,600)){
                        using(var g=Graphics.FromImage(pattern)){
                            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            using(var sky=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,1024,600),Color.MidnightBlue,Color.LightSalmon,90f))
                                g.FillRectangle(sky,0,0,1024,600);
                            g.FillEllipse(Brushes.PeachPuff,375,124,132,132);
                            g.FillEllipse(Brushes.DarkSlateBlue,180,220,990,600);
                            g.FillEllipse(Brushes.SlateBlue,-270,260,1070,700);
                            g.FillEllipse(Brushes.MidnightBlue,345,325,935,570);
                        }
                        pattern.Save(@"work\photo.png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                    using(var fit=Window.ImportPhoto(@"work\photo.png")){
                        Assert(fit.Width==1200&&fit.Height==1282,"center crop background");
                        w.SavePhoto(fit,60);
                    }
                    File.Delete(@"work\photo.png");
                    w.SetPhoto(null,35);w.LoadPhoto();
                    Image(w,"custom");
                    using(var editor=w.BuildBackground()){
                        editor.Opacity=0;editor.ShowInTaskbar=false;editor.Show();Application.DoEvents();
                        var slider=(TrackBar)editor.Controls.Find("Transparency",true)[0];
                        Assert(slider.Enabled&&slider.Value==60,"photo survives source removal and reload");
                        slider.Value=85;Image(editor,"background");
                        ((Button)editor.Controls.Find("ResetPhoto",true)[0]).PerformClick();
                        Assert(!slider.Enabled,"default disables slider");
                        editor.CancelButton.PerformClick();
                    }
                    using(var editor=w.BuildBackground()){
                        editor.Opacity=0;editor.ShowInTaskbar=false;editor.Show();Application.DoEvents();
                        Assert(((TrackBar)editor.Controls.Find("Transparency",true)[0]).Value==60,"cancel restores picture and transparency");
                        ((Button)editor.Controls.Find("ResetPhoto",true)[0]).PerformClick();
                        editor.AcceptButton.PerformClick();
                    }
                    Assert(!File.Exists(w.PhotoPath),"remove saved background");
                    Assert(w.from.Value.Hour==23&&w.to.Value.Hour==7&&w.plan==null,"theme preserves idle schedule");
                    using(var options=w.BuildOptions()){
                        options.ShowInTaskbar=false;options.Opacity=0;options.Show();Application.DoEvents();
                        var logPath=(TextBox)options.Controls.Find("LogPath",true)[0];
                        logPath.Text=@"D:\Mining\example.log";
                        Image(options,"options");
                        Assert(logPath.Text==@"D:\Mining\example.log"&&w.BackColor==UI.C(0xF4F5F9),"retain unsaved options and refresh the main window");
                    }
                    using(var setup=w.BuildSetup()){
                        setup.ShowInTaskbar=false;setup.Opacity=0;setup.Show();Application.DoEvents();
                        Image(setup,"setup");
                    }
                    const string valid="prl1pqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqen4g90";
                    Assert(Pearl.Validate(valid)==valid&&Pearl.Validate(valid.ToUpperInvariant())==valid,"synthetic Pearl test address");
                    Assert(Pearl.Validate(valid.Substring(0,62)+"x")==null&&Pearl.Validate(valid.Replace("prl","btc"))==null&&Pearl.Validate("P"+valid.Substring(1))==null,"reject bad checksum, network and mixed case");
                    string fake=Path.GetFullPath("work/SRBMiner-MULTI.exe"),setupPath=Path.GetFullPath("work/pearl-test.dat");
                    File.WriteAllText(fake,"inert test fixture");
                    using(var init=new Window(true)){
                        bool denied=false;
                        try{init.InitializeMiner(fake,valid+"x","test.invalid:123","rig",setupPath);}catch(ArgumentException){denied=true;}
                        Assert(denied,"reject invalid initialization");
                        init.InitializeMiner(fake,valid,"test.invalid:123","rig",setupPath);
                        var config=Settings.Load(setupPath);
                        Assert(config.FileName==fake&&config.Arguments.Contains("--wallet "+valid+" --worker rig")&&init.job==null,"save validated launcher without starting");
                    }
                    var oldProfile=File.ReadAllLines(setupPath);
                    Assert(oldProfile.Length==9&&!File.ReadAllText(setupPath).Contains(valid),"single encrypted launcher");
                    Array.Resize(ref oldProfile,13);
                    oldProfile[9]="PRL";oldProfile[11]="retired";oldProfile[12]="retired";
                    File.WriteAllLines(setupPath,oldProfile);
                    Assert(Settings.Load(setupPath).Arguments.Contains(valid),"v2 PRL migration");
                    Array.Resize(ref oldProfile,12);
                    oldProfile[9]="SRB";oldProfile[6]="auto-scheduled";
                    File.WriteAllLines(setupPath,oldProfile);
                    var migrated=Settings.Load(setupPath);
                    Assert(migrated.Arguments.Contains(valid)&&migrated.OnOpen==Opening.Scheduled,"keep active v3 SRB settings");
                    oldProfile[9]="WildRig";oldProfile[0]="retired.exe";
                    File.WriteAllLines(setupPath,oldProfile);
                    Assert(Settings.Load(setupPath).FileName==""&&Settings.Load(setupPath).OnOpen==Opening.Off,"no fallback to retired launcher");
                    oldProfile[10]=Convert.ToBase64String(System.Security.Cryptography.ProtectedData.Protect(
                        System.Text.Encoding.UTF8.GetBytes(fake+"\0"+migrated.Arguments+"\0"),null,System.Security.Cryptography.DataProtectionScope.CurrentUser));
                    File.WriteAllLines(setupPath,oldProfile);
                    migrated=Settings.Load(setupPath);
                    Assert(migrated.FileName==fake&&migrated.Arguments.Contains(valid)&&migrated.OnOpen==Opening.Off,"recover SRB with manual restart");
                    using(var dialog=Bubble.Setup(valid,"prl.kryptex.network:7048","test-rig",Opening.Off)){
                        dialog.Opacity=0;dialog.Show();Application.DoEvents();
                        Image(dialog,"confirm-setup");
                        Assert(dialog.FormBorderStyle==FormBorderStyle.None&&dialog.Region!=null&&dialog.ActiveControl==dialog.CancelButton,"safe setup focus and rounded prompt");
                        ((Button)dialog.CancelButton).PerformClick();
                        Assert(dialog.DialogResult==DialogResult.Cancel,"cancel setup");
                    }
                    using(var dialog=Bubble.Confirm("Start power test?","Sample power test","Start test")){
                        dialog.Opacity=0;dialog.Show();Application.DoEvents();
                        dialog.Controls.OfType<Button>().Single(b=>b.DialogResult==DialogResult.OK).PerformClick();
                        Assert(dialog.DialogResult==DialogResult.OK,"explicit confirmation");
                    }
                    foreach(bool accept in new[]{false,true}){
                        using(var dialog=Bubble.Setup(valid,"test.invalid:123","rig",Opening.Scheduled)){
                            dialog.Opacity=0;
                            dialog.Shown+=delegate{
                                var choice=accept?DialogResult.OK:DialogResult.Cancel;
                                dialog.Controls.OfType<Button>().Single(b=>b.DialogResult==choice).PerformClick();
                            };
                            Assert(dialog.ShowDialog(w)==(accept?DialogResult.OK:DialogResult.Cancel),"modal setup decision "+accept);
                        }
                    }
                    using(var multi=new Window(true)){
                        multi.Opacity=0;multi.ShowInTaskbar=false;multi.Show();Application.DoEvents();
                        multi.InitializeMiner(fake,valid,"test.invalid:123","rig",setupPath);
                        Badge(multi,"File found");
                        Assert(multi.addressState.Text=="Address Found","address found after setup");
                        Image(multi,"address");
                        Assert(Window.ArgumentValue("--wallet \""+valid+"\"","--wallet")==valid&&Window.ArgumentValue("--wallet a --wallet b","--wallet")=="","quoted and ambiguous wallets");
                        string script=Path.GetFullPath("work/address-test.cmd");
                        File.WriteAllText(script,"rem SRBMiner-MULTI.exe --wallet ignored\r\nSRBMiner-MULTI.exe --wallet "+valid);
                        Assert(Window.ReadScriptWallet(script)==valid,"literal batch wallet");
                        File.WriteAllText(script,"echo SRBMiner-MULTI.exe --wallet "+valid);
                        Assert(Window.ReadScriptWallet(script)=="","ignore echoed commands");
                        File.WriteAllText(script,"wildrig.exe --user "+valid);
                        Assert(!Window.IsSrbScript(script)&&Window.ReadScriptWallet(script)=="","reject other miner scripts");
                        bool mismatch=false;
                        try{new Settings{FileName=Application.ExecutablePath}.Check();}catch(ArgumentException){mismatch=true;}
                        Assert(mismatch,"reject non-SRB executable");
                        using(var wizard=multi.BuildSetup()){
                            wizard.Opacity=0;wizard.Show();Application.DoEvents();
                            Assert(wizard.Controls.Find("Pool",true)[0].Text=="test.invalid:123"&&wizard.Controls.Find("Wallet",true)[0].Text==valid,"keep custom SRB pool and wallet");
                        }
                        multi.InitializeMiner(fake,valid,"prl.kryptex.network:7048","RTX3080",setupPath);
                        Assert(Settings.Load(setupPath).Arguments.EndsWith("--wallet "+valid+".RTX3080")&&multi.addressState.Text=="Address Found","Kryptex worker suffix and address badge");
                        using(var restored=multi.BuildSetup()){
                            Assert(restored.Controls.Find("Worker",true)[0].Text=="RTX3080"&&restored.Controls.Find("Wallet",true)[0].Text==valid,"restore Kryptex worker separately");
                        }
                        File.WriteAllText(script,"SRBMiner-MULTI.exe --wallet "+valid+".GTX1060");
                        Assert(Window.ReadScriptWallet(script)==valid,"Kryptex batch wallet");
                        multi.file.Text="";
                        Assert(multi.addressState.Text=="Address Not Found","clear badge on launcher change");
                    }
                    PowerTests(w);
                    w.wholeButton.PerformClick();
                    Assert(!w.from.Visible&&!w.now.Visible&&w.job==null&&w.plan==null,"switch idle to whole day without launching");
                    RingDrag(w,1380,0);
                    Assert(w.from.Value.Hour==23,"whole day ring locked");
                    Image(w,"whole");
                    w.scheduledButton.PerformClick();
                    Assert(w.from.Visible&&w.now.Visible,"restore schedule fields");
                    var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
                    RingDrag(w,1380,0);
                    Assert(w.from.Value.TimeOfDay==TimeSpan.Zero&&w.to.Value.Hour==7,"rotate start across midnight");
                    RingDrag(w,420,360);
                    Assert(w.to.Value.TimeOfDay==TimeSpan.FromHours(6)&&w.from.Value.Hour==0,"rotate end independently");
                    RingDrag(w,180,60);
                    Assert(w.from.Value.TimeOfDay==TimeSpan.FromHours(22)&&w.to.Value.TimeOfDay==TimeSpan.FromHours(4),"rotate range through midnight");
                    RingDrag(w,720,480);
                    Assert(w.from.Value.Hour==22&&w.to.Value.Hour==4,"ignore empty track");
                    w.from.Value=DateTime.Today.AddHours(23);w.to.Value=DateTime.Today.AddHours(7);
                    var type=typeof(ClockInput);
                    foreach(char c in "0935")type.GetMethod("OnKeyPress",flags).Invoke(w.from,new object[]{new KeyPressEventArgs(c)});
                    Assert(w.from.Value.Hour==9 && w.from.Value.Minute==35,"typed time");
                    type.GetMethod("OnKeyDown",flags).Invoke(w.from,new object[]{new KeyEventArgs(Keys.Up)});
                    Assert(w.from.Value.Minute==36,"step minute");
                    type.GetMethod("OnKeyDown",flags).Invoke(w.from,new object[]{new KeyEventArgs(Keys.Left)});
                    type.GetMethod("OnKeyDown",flags).Invoke(w.from,new object[]{new KeyEventArgs(Keys.Down)});
                    Assert(w.from.Value.Hour==8,"step hour");
                    w.from.Value=DateTime.Today.AddHours(23);
                    w.file.Text=launcher+".txt";
                    Badge(w,"Not found");
                    w.file.Text=Path.GetFullPath(log);
                    Badge(w,"Invalid file");
                    w.file.Text="";
                    Badge(w,"Choose file");
                    var added=Path.GetFullPath("work\\"+Guid.NewGuid().ToString()+".cmd");
                    w.file.Text=added;
                    Badge(w,"Not found");
                    File.WriteAllText(added,"@echo off\r\nSRBMiner-MULTI.exe --wallet "+valid);
                    Badge(w,"File found");
                    File.Delete(added);
                    Badge(w,"Not found");
                    w.file.Text=launcher;
                    Badge(w,"File found");
                    Image(w,"found");
                    w.from.Value=DateTime.Today.AddHours(23);
                    w.to.Value=DateTime.Today.AddHours(7);
                    w.Arm(true);
                    HasRate(w.job);
                    Thread.Sleep(100);
                    var child=Process.GetProcessById(int.Parse(File.ReadAllText("work\\child.id")));
                    Assert(Array.IndexOf(w.job.ProcessIds(),(uint)child.Id)>=0&&w.job.ProcessIds().Length>=2,"track batch and child PIDs");
                    var cutoff=w.plan.Until.Value;
                    w.TickAt(cutoff.AddMinutes(-1));
                    w.Sample(w.job);
                    for(int i=0;i<75;i++){Application.DoEvents();Thread.Sleep(10);}
                    Console.WriteLine("CPU package: "+w.cpuPower.Text);
                    var lockedStart=w.from.Value;
                    RingDrag(w,(int)lockedStart.TimeOfDay.TotalMinutes,720);
                    Assert(w.from.Value==lockedStart,"active schedule ring locked");
                    Image(w,"active");
                    w.TickAt(cutoff);
                    Assert(w.job==null&&child.WaitForExit(3000)&&w.plan!=null&&other.Alive,"end kills only owned batch and child, schedule stays armed");
                    w.TickAt(cutoff.AddHours(16));
                    HasRate(w.job);
                    var old=w.job;
                    w.TickAt(cutoff.AddHours(17));
                    Assert(w.job==old,"no duplicate at midnight");
                    w.Disarm();
                    Assert(!old.Alive&&w.plan==null&&other.Alive,"Stop all disarms");
                    w.from.Value=DateTime.Now.AddHours(2);
                    w.to.Value=DateTime.Now.AddHours(3);
                    w.Arm(false);
                    Assert(w.job==null&&w.plan!=null,"waiting for scheduled start");
                    w.wholeButton.PerformClick();
                    HasRate(w.job);
                    var continuous=w.job;
                    w.TickAt(DateTime.Now.AddHours(3));
                    w.TickAt(DateTime.Now.AddDays(2));
                    Assert(w.plan.WholeDay&&continuous==w.job&&w.job.Alive,"whole day keeps one process across cutoff");
                    w.scheduledButton.PerformClick();
                    Assert(!w.plan.WholeDay&&w.job==null&&!continuous.Alive,"switch back outside window");
                    w.Disarm();
                    w.from.Value=DateTime.Now.AddHours(-1);
                    w.to.Value=DateTime.Now.AddHours(2);
                    w.wholeButton.PerformClick();
                    w.schedule.PerformClick();
                    HasRate(w.job);
                    continuous=w.job;
                    w.scheduledButton.PerformClick();
                    Assert(continuous==w.job&&!w.plan.WholeDay,"switch back inside window without restart");
                    var heaterConfig=Path.GetFullPath("work\\heater.dat");
                    Action<bool> christmasMode=delegate(bool enabled){
                        using(var prefs=w.BuildPreferences(false,delegate(bool login,Opening mode){
                            w.SavePreferences(new LoginShortcut(Path.GetFullPath("work")),false,login,mode,heaterConfig);
                        })){
                            prefs.Opacity=0;prefs.Show();Application.DoEvents();
                            ((LoginSwitch)prefs.Controls.Find("Christmas",true)[0]).Checked=enabled;
                            prefs.AcceptButton.PerformClick();
                            Assert(w.christmas==enabled&&Settings.Load(heaterConfig).Christmas==enabled,"Christmas setting saved "+enabled);
                        }
                    };
                    var heaterCard=new Sensors.CardInfo{Name="NVIDIA GeForce RTX 3080",Uuid="demo",Temp="61 °C",Power="179.5 W",Matched=true};
                    w.PreviewAdapter(heaterCard);
                    w.CaptureReading(w.job,new System.Collections.Generic.List<Sensors.CardInfo>{heaterCard});

                    christmasMode(true);
                    var face=(HeaterFace)w.Controls.Find("Heater",false)[0];
                    Assert(face.Visible&&face.Title==heaterCard.Name+" Heater"&&!w.file.Visible&&w.job==continuous,"heater replaces launcher without restart");
                    w.job.Meter.Parse("Hashrate 0.00 TH/s");
                    w.TickAt(DateTime.Now);
                    Assert(face.Visible&&!w.file.Visible&&w.job==continuous,"heater persists at zero speed");
                    w.job.Meter.Parse("Hashrate 100.81 TH/s");
                    w.TickAt(DateTime.Now);
                    Assert(face.Visible&&w.job==continuous,"positive speed restores the heater");

                    christmasMode(false);
                    Assert(w.file.Visible&&w.job==continuous&&!face.Visible,"return to dashboard without restart");
                    christmasMode(true);
                    Assert(face.Controls.Count==2&&face.Watts=="179.5 W"&&face.Rate=="100.81 TH/s"&&face.Temperature=="61°C","heater has only settings, heating action and live readings");
                    Image(w,"christmas");
                    ((Button)face.Controls.Find("HeatingAction",true)[0]).PerformClick();
                    Assert(face.Visible&&w.job==null&&other.Alive,"stop heating returns to idle without stopping other jobs");
                    christmasMode(true);
                    using(var reopened=new Window(true,false,Settings.Load(heaterConfig))){
                        reopened.Opacity=0;reopened.ShowInTaskbar=false;reopened.Show();
                        Application.DoEvents();
                        Assert(reopened.Controls.Find("Heater",false)[0].Visible&&reopened.job==null&&reopened.plan==null,
                            "saved Christmas view opens before mining");
                    }
                    heaterCard.Temp="39 °C";heaterCard.Power="21 W";
                    w.PreviewAdapter(heaterCard);
                    christmasMode(true);
                    Image(w,"christmas-idle");
                    using(var preview=w.BuildPreferences(false,delegate{})){
                        preview.Opacity=0;preview.Show();Application.DoEvents();
                        var sw=(LoginSwitch)preview.Controls.Find("Christmas",true)[0];
                        Assert(preview.BackColor==HeaterFace.Pine,"saved holiday settings palette");
                        Image(preview,"holiday-settings");
                        sw.Checked=false;
                        Assert(!face.Visible&&w.file.Visible&&preview.BackColor!=HeaterFace.Pine,"instant standard preview");
                        sw.Checked=true;
                        Assert(face.Visible&&preview.BackColor==HeaterFace.Pine&&w.job==null,"instant idle holiday preview");
                        sw.Checked=false;
                        preview.CancelButton.PerformClick();
                        Assert(face.Visible&&w.christmas&&w.job==null,"cancel restores heater without starting");
                    }
                    var heaterAction=(Button)face.Controls.Find("HeatingAction",true)[0];
                    heaterAction.PerformClick();
                    HasRate(w.job);
                    Assert(w.job.Alive&&heaterAction.Text=="Stop heating","explicit start still works");
                    heaterAction.PerformClick();
                    Assert(face.Visible&&w.job==null&&w.plan==null,"explicit stop returns to idle heater");
                    christmasMode(false);
                    w.file.Text=launcher+".missing";
                    w.Arm(true);
                    Assert(w.job==null&&w.plan==null,"invalid path");
                }
                using(var ui=new Window(true,true)) {
                    ui.Opacity=0; ui.ShowInTaskbar=false;
                    ui.Show();
                    Application.DoEvents();
                    Assert(ui.settingsButton.Enabled&&ui.traySettings.Enabled,"both settings entry points");
                    var local=Path.GetFullPath("work\\preferences.dat");
                    var link=new LoginShortcut(Path.GetFullPath("work"));
                    Assert(!link.Enabled,"test startup folder empty");
                    File.WriteAllLines(local,new[]{launcher,"1380","420","","","whole-day"});
                    Assert(Settings.Load(local).OnOpen==Opening.Off,"old config never starts automatically");
                    ui.file.Text=launcher;
                    Badge(ui,"File found");
                    ui.ApplyOpening();
                    Assert(ui.plan==null&&ui.job==null,"off opens idle");
                    using(var settings=ui.BuildPreferences(false,delegate(bool login,Opening mode){
                        ui.SavePreferences(link,false,login,mode,local);
                    })){
                        settings.Opacity=0;settings.Show();
                        Image(settings,"settings");
                        Assert(settings.Controls.Find("MinerWildRig",true).Length==0,"miner picker removed");
                        var toggle=(LoginSwitch)settings.Controls[1].Controls[1];
                        var choices=settings.Controls[3].Controls;
                        Assert(!toggle.Checked&&((OpenRow)choices[0]).Checked,"defaults off");
                        var powerSwitch=(LoginSwitch)settings.Controls.Find("ShowW",true)[0];
                        var tempSwitch=(LoginSwitch)settings.Controls.Find("ShowC",true)[0];
                        Assert(powerSwitch.Checked&&!tempSwitch.Checked,"existing settings preserve default display");
                        tempSwitch.Checked=true;
                        toggle.Checked=true;
                        ((OpenRow)choices[2]).Checked=true;
                        ((OpenRow)choices[1]).Checked=true;
                        Assert(!((OpenRow)choices[0]).Checked&&!((OpenRow)choices[2]).Checked&&((OpenRow)choices[1]).Checked,"mutually exclusive startup settings");
                        Image(settings,"selected");
                        settings.AcceptButton.PerformClick();
                    }
                    Assert(ui.cpuTemp.Visible&&ui.cpuPower.Visible&&Settings.Load(local).ShowTemp,"both CPU slots shown and saved");
                    Image(ui,"both");
                    using(var dialog=ui.BuildPreferences(true,delegate(bool login,Opening mode){ui.SavePreferences(link,true,login,mode,local);})){
                        dialog.Opacity=0;dialog.ShowInTaskbar=false;dialog.Show();Application.DoEvents();
                        ((LoginSwitch)dialog.Controls.Find("ShowW",true)[0]).Checked=false;
                        dialog.AcceptButton.PerformClick();
                    }
                    Assert(ui.cpuTemp.Visible&&!ui.cpuPower.Visible&&!Settings.Load(local).ShowPower,"hide CPU watts independently");
                    Assert(ui.plan==null&&link.Enabled&&Settings.Load(local).OnOpen==Opening.Scheduled,"save sign-in and schedule without starting");
                    ui.from.Value=DateTime.Now.AddHours(1);
                    ui.to.Value=DateTime.Now.AddHours(2);
                    ui.ApplyOpening();
                    Assert(ui.plan!=null&&!ui.plan.WholeDay&&ui.job==null,"scheduled opening waits outside hours");
                    ui.SavePreferences(link,true,false,Opening.WholeDay,local);
                    Assert(!link.Enabled&&Settings.Load(local).OnOpen==Opening.WholeDay&&!ui.plan.WholeDay,"disable shortcut independently, preserve active schedule");
                    ui.Disarm();
                    ui.ApplyOpening();
                    HasRate(ui.job);
                    Assert(ui.plan.WholeDay,"whole day opening");
                    ui.Disarm();
                    ui.from.Value=DateTime.Now.AddHours(-1);
                    ui.SavePreferences(link,false,false,Opening.Scheduled,local);
                    ui.ApplyOpening();
                    HasRate(ui.job);
                    Assert(ui.plan.Until==null&&!ui.plan.WholeDay,"scheduled opening runs in window");
                    ui.Disarm();
                    ui.SavePreferences(link,false,false,Opening.Off,local);
                    ui.ApplyOpening();
                    Assert(ui.plan==null&&ui.job==null&&Settings.Load(local).OnOpen==Opening.Off,"return to manual opening");
                    ui.Close();
                    Application.DoEvents();
                    Assert(!ui.Visible&&!ui.IsDisposed,"close hides to tray");
                }
                File.Delete(exe);
                return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
}



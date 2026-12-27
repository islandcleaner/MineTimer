using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MineTimer {
    internal partial class Window {
        internal History history;
        string dataFolder,liveKey;
        Button historyButton;
        Trial running;
        PowerSession controller;
        string trialGpu,trialStatus="";
        DateTime lastValid;
        string lastValidGpu;
        internal List<ResultPoint> results=new List<ResultPoint>();
        internal string plotKey;
        event Action ReportChanged;
        static string DeviceKey(Sensors.CardInfo card){return card.Uuid??card.Name+" #"+card.Index;}
        static double DrawWatts(Sensors.CardInfo c){
            double v;
            return double.TryParse(c.Power.Split(' ')[0],NumberStyles.Float,CultureInfo.InvariantCulture,out v)?v:0;
        }
        internal string Scope {get{return HistoryKey+"|"+(job!=null&&liveKey!=null?liveKey:cards.Count==0?"Unknown":DeviceKey(cards[SelectedCard()]));}}
        internal void CaptureReading(MiningJob source,List<Sensors.CardInfo> all){
            var usable=all.FindAll(c=>!c.Virtual);
            var used=usable.FindAll(c=>c.Matched);
            if(used.Count==0){
                var nv=usable.FindAll(c=>!c.Windows);
                if(nv.Count==1)used=nv;
                else if(usable.Count==1)used=usable;
            }
            liveKey=used.Count==0?"Unassigned":String.Join("+",used.Select(DeviceKey).OrderBy(x=>x));
            double watts=used.Count>0&&used.All(c=>DrawWatts(c)>0)?used.Sum(c=>DrawWatts(c)):0;
            DateTime stamp;
            double th=Average.ParseRate(source.Meter.Read(out stamp));
            var now=DateTime.UtcNow;
            history.Record(Scope,now,th,watts);
            if(th>0&&watts>0&&used.Count==1&&(used[0].Matched||usable.Count==1)){
                lastValid=now;lastValidGpu=liveKey;
            }else lastValidGpu=null;
            if(running!=null){
                try{
                    if(liveKey!=trialGpu||used.Count!=1||(!used[0].Matched&&usable.Count>1))throw new InvalidOperationException("Active GPU changed.");
                    controller.Check();
                    if(running.Sample(now,stamp,th,watts)){
                        SavePoints();
                        if(results.Last().Cap==running.Last)EndTrial("Test complete.");
                        else {controller.Advance();running.Begin(DateTime.UtcNow);}
                    }
                }catch(Exception ex){EndTrial(ex.Message);}
            }
            if(ReportChanged!=null)ReportChanged();
        }
        void EndTrial(string reason){
            if(controller==null)return;
            var helper=controller;controller=null;running=null;
            int code=110;
            try{code=helper.Finish();}catch(Exception){}finally{helper.Dispose();}
            trialStatus=reason+(code==0?" Original limit restored.":code==110?" Check the GPU limit. Restoration unconfirmed.":" "+LimitError(code));
            if(code!=0&&!testing){
                string warning=trialStatus;
                // Finish stopping the job before displaying a restoration warning.
                if(!Disposing&&IsHandleCreated)BeginInvoke((Action)delegate{
                    if(!IsDisposed)Bubble.Warn(Form.ActiveForm,"Power test",warning);
                });
                else Bubble.Warn(null,"Power test",warning);
            }
            if(!Disposing&&ReportChanged!=null)ReportChanged();
        }
        string ResultsPath {get{
            var bytes=System.Text.Encoding.UTF8.GetBytes(plotKey);
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return Path.Combine(dataFolder,"power-"+BitConverter.ToString(sha.ComputeHash(bytes),0,12).Replace("-","")+".dat");
        }}
        internal void SavePoints(){
            Directory.CreateDirectory(dataFolder);
            string path=ResultsPath;
            using(var b=new BinaryWriter(File.Create(path+".tmp"))){
                b.Write(plotKey);b.Write(DateTime.Now.Ticks);b.Write(results.Count);
                foreach(var p in results){b.Write(p.Cap);b.Write(p.Rate);b.Write(p.Watts);}
            }
            if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
        }
        void LoadPoints(){
            if(plotKey==Scope||running!=null)return;
            plotKey=Scope;results=new List<ResultPoint>();trialStatus="";
            if(!File.Exists(ResultsPath))return;
            try{
                using(var b=new BinaryReader(File.OpenRead(ResultsPath))){
                    if(b.ReadString()!=plotKey)return;
                    var date=new DateTime(b.ReadInt64());
                    int count=b.ReadInt32();
                    if(count<1||count>1001)return;
                    for(int i=0;i<count;i++){
                        var p=new ResultPoint{Cap=b.ReadInt32()};
                        p.Add(b.ReadDouble(),b.ReadDouble(),1);results.Add(p);
                    }
                    trialStatus="Last recorded points · "+date.ToString("g");
                }
            }catch(Exception){results.Clear();trialStatus="Saved results unavailable.";}
        }
        SkinForm ReportForm(string title,int height){
            var form=new SkinForm{Text=title,StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.None,
                ClientSize=UI.R(0,0,602,height).Size,BackColor=Pale,FormBorderStyle=FormBorderStyle.FixedDialog,
                ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false};
            Note(form,title,20,9,555,38,23,Ink,true);
            return form;
        }
        // Both reports use a small paged table so long histories never create thousands of controls.
        Action<List<string[]>> Table(Form form,int top,int count,string[] titles){
            var box=Area(form,22,top,558,40+count*28,White);
            var labels=new Label[count,4];
            int[] x={12,165,318,439,547};
            for(int col=0;col<4;col++){
                int w=x[col+1]-x[col]-2;
                Note(box,titles[col],x[col],5,w,27,12,Muted,true);
                for(int j=0;j<count;j++)labels[j,col]=Note(box,"",x[col],34+j*28,w,27,13,Ink,false);
            }
            int page=0,y=top+48+count*28;
            var pos=Note(form,"",22,y,110,32,12,Muted,false);
            List<string[]> rows=new List<string[]>();
            Action draw=null;
            var newer=ActionButton(form,"‹",134,y,36,32,White,Blue,delegate{page--;draw();});
            var older=ActionButton(form,"›",176,y,36,32,White,Blue,delegate{page++;draw();});
            newer.AccessibleName="Previous page";older.AccessibleName="Next page";
            draw=delegate{
                int pages=Math.Max(1,(rows.Count+count-1)/count);
                page=Math.Max(0,Math.Min(pages-1,page));
                newer.Enabled=page>0;older.Enabled=page<pages-1;
                pos.Text=rows.Count==0?"No readings":(page+1)+" / "+pages;
                for(int j=0;j<count;j++){
                    int i=page*count+j;
                    for(int col=0;col<4;col++)labels[j,col].Text=i<rows.Count?rows[i][col]:"";
                }
            };
            return delegate(List<string[]> values){rows=values;draw();};
        }
        internal Form BuildHistory(){
            var form=ReportForm("Mining history",544);
            var keys=new HashSet<string>();
            string key=Scope;
            var data=history.Load(key,keys);
            var gpu=Note(form,"",20,48,550,24,13,Muted,false);
            var intervals=new[]{10,60,1440};
            int selected=0;
            var buttons=new Button[3];
            var table=Table(form,163,10,new[]{"Local start","Avg TH/s","Avg GPU W","Time sampled"});
            var summary=Note(form,"",21,120,560,34,13,Ink,true);
            Action refresh=delegate{
                for(int i=0;i<3;i++){buttons[i].BackColor=i==selected?Soft:White;buttons[i].ForeColor=i==selected?Blue:Muted;}
                var device=inventory.Find(c=>HistoryKey+"|"+DeviceKey(c)==key);
                gpu.Text="PRL  ·  "+(device==null?key.Substring(key.IndexOf('|')+1):device.Name)+"  ·  Last 90 days";
                var grouped=History.Group(data,intervals[selected]);
                var rows=new List<string[]>();
                foreach(var entry in grouped){
                    var a=entry.Value;
                    rows.Add(new[]{entry.Key.ToString(selected==2?"yyyy-MM-dd":"MMM dd   HH:mm"),Average.RateText(a.Rate),
                        a.PowerSeconds>0?a.Watts.ToString("0.0"):"—",((int)(a.Seconds/3600)).ToString("00")+TimeSpan.FromSeconds(a.Seconds).ToString(@"\:mm\:ss")});
                }
                summary.Text=history.Error!=""?history.Error:rows.Count==0?"Readings appear once the miner reports a hashrate.":"Mining time only  ·  Current interval may be incomplete.";
                table(rows);
            };
            for(int i=0;i<3;i++){
                int n=i;
                buttons[i]=ActionButton(form,new[]{"10 minutes","Hourly","Daily"}[i],22+i*138,80,132,36,White,Ink,delegate{selected=n;refresh();});
            }
            ActionButton(form,"Refresh",442,80,138,36,White,Blue,delegate{data=history.Load(key,keys);refresh();});
            ActionButton(form,"Switch GPU",273,491,142,33,White,Blue,delegate{
                var options=keys.Where(v=>v.StartsWith(HistoryKey+"|")).OrderBy(v=>v).ToList();
                if(options.Count==0)return;
                key=options[(options.IndexOf(key)+1)%options.Count];data=history.Load(key,keys);refresh();
            });
            form.CancelButton=ActionButton(form,"Done",430,491,150,33,Blue,White,form.Close);
            refresh();return form;
        }
    }
}

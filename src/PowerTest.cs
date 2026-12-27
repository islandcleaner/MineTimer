using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

namespace MineTimer {
    internal partial class Window {
        internal static Trial Defaults(Limit card){
            int low=card==null?140:(int)((card.Minimum+4999)/5000)*5;
            int high=card==null?180:(int)(card.Upper/5000)*5;
            int last=Math.Max(low+5,Math.Min(high,Math.Max(180,low+40)));
            int first=Math.Max(low,Math.Min(140,last-40));
            return new Trial(first,last,5,5);
        }
        internal Form BuildTest(Limit card){
            LoadPoints();
            var d=ReportForm("Power test",660);
            Note(d,"PRL  ·  "+(card==null?"Select a supported NVIDIA GPU":card.Name+"  ·  "+Limit.Watts(card.Minimum)+" – "+Limit.Watts(card.Upper)),20,46,565,24,13,Muted,false);
            var defaults=running??Defaults(card);
            var controls=Area(d,22,78,558,81,White);
            var inputs=new NumericUpDown[4];
            var values=new[]{defaults.First,defaults.Last,defaults.Step,defaults.Minutes};
            for(int i=0;i<4;i++){
                int left=15+135*i;
                Note(controls,new[]{"From (W)","To (W)","Step (W)","Minutes / step"}[i],left,6,131,25,12,Muted,true);
                var n=new NumericUpDown{Minimum=5,Maximum=i==3?1440:5000,Increment=5,Value=values[i],Font=Face(16,true),
                    Bounds=UI.R(left+2,35,119,32),AccessibleName=new[]{"Minimum watts","Maximum watts","Watt increment","Minutes per step"}[i]};
                controls.Controls.Add(n);inputs[i]=n;
            }
            var feedback=Note(d,"",21,162,560,42,13,Ink,false);
            var graph=Area(d,22,209,558,175,White);
            var caption=Note(d,"",22,386,558,28,12,Muted,true);
            var table=Table(d,417,4,new[]{"Limit","Avg draw","Avg TH/s","TH/s per W"});
            var statusLine=Note(d,"",21,615,562,36,12,Muted,false);
            Func<Trial> read=delegate{return new Trial((int)inputs[0].Value,(int)inputs[1].Value,(int)inputs[2].Value,(int)inputs[3].Value);};
            Action update=null;
            int shown=-1;List<ResultPoint> plotted=null;
            string startLabel=wholeDay?"Start test, then mine all day":"Start test, then resume schedule";
            var go=ActionButton(d,startLabel,309,577,271,35,Blue,White,delegate{
                if(running!=null){EndTrial("Canceled.");update();return;}
                try{
                    var t=read();
                    if(testing||job==null||!job.Alive||card==null||!card.Available||card.Id!=liveKey||card.Id!=lastValidGpu||DateTime.UtcNow-lastValid>TimeSpan.FromSeconds(25))
                        throw new InvalidOperationException("Start mining with one NVIDIA GPU and wait for speed and power readings.");
                    var fresh=Sensors.Limits().Find(l=>l.Id==card.Id);
                    if(fresh==null||!fresh.Available||fresh.Current<fresh.Minimum||fresh.Current>fresh.Maximum)
                        throw new InvalidOperationException("Cannot verify a restorable GPU power limit.");
                    if(!fresh.Allows((uint)t.First*1000)||!fresh.Allows((uint)t.Last*1000))
                        throw new InvalidOperationException("Choose limits within the GPU’s current supported range.");
                    string prompt=fresh.Name+"\n\n"+t.First+" – "+t.Last+" W in "+t.Step+" W steps, "+t.Minutes+" min each.\n\nThis changes the GPU limit for every app. MineTimer will attempt to restore "+Limit.Watts(fresh.Current)+" when finished or stopped. Your mining schedule still applies. Windows may ask for administrator approval.";
                    using(var confirmation=Bubble.Confirm("Start power test?",prompt,"Start test"))
                        if(confirmation.ShowDialog(d)!=DialogResult.OK)return;
                    if(job==null||!job.Alive||liveKey!=fresh.Id||lastValidGpu!=fresh.Id||DateTime.UtcNow-lastValid>TimeSpan.FromSeconds(25))throw new InvalidOperationException("Mining session changed.");
                    var session=new PowerSession();
                    try{session.Start(fresh,t);}catch{session.Finish();session.Dispose();throw;}
                    if(job==null||!job.Alive||liveKey!=fresh.Id){
                        int restored=session.Finish();session.Dispose();
                        throw new InvalidOperationException(restored==0?"Mining session ended.":"Check the power limit. Restoration unconfirmed.");
                    }
                    controller=session;trialGpu=fresh.Id;running=t;
                    running.Begin(DateTime.UtcNow);trialStatus="";
                    plotKey=Scope;results=new List<ResultPoint>();update();
                }catch(Exception ex){feedback.Text=ex.Message;feedback.ForeColor=Red;}
            });
            go.Name="StartPowerTest";
            d.CancelButton=ActionButton(d,"Close",222,577,78,35,White,Ink,d.Close);
            graph.Paint+=delegate(object sender,PaintEventArgs e){DrawPlot(e.Graphics,results);};
            update=delegate{
                bool busy=running!=null;
                foreach(var n in inputs)n.Enabled=!busy;
                go.Enabled=busy||card!=null&&card.Available&&card.Current>0;
                go.Text=busy?"Cancel test":startLabel;go.BackColor=busy?Hex(0xFCE3E5):Blue;go.ForeColor=busy?Red:White;
                feedback.ForeColor=Ink;
                if(busy){
                    double remain=Math.Max(0,(running.Since.AddMinutes(running.Minutes)-DateTime.UtcNow).TotalSeconds);
                    feedback.Text="Testing "+running.Current.Cap+" W   ·   "+TimeSpan.FromSeconds(remain).ToString(@"hh\:mm\:ss")+" left in step   ·   "+results.Count+" completed";
                }else try{
                    var t=read();int count=1+(t.Last-t.First)/t.Step;
                    feedback.Text=count+" steps   ·   "+count*t.Minutes+" minutes total   ·   First 30 seconds per step excluded";
                }catch(Exception ex){feedback.Text=ex.Message;feedback.ForeColor=Red;go.Enabled=false;}
                statusLine.Text=busy?(wholeDay?"You can close this window. Whole-day mining continues after the test.":"You can close this window. The scheduled end stops both mining and testing."):trialStatus!=""?trialStatus:
                    card==null||!card.Available||card.Current==0?"Driver does not report an adjustable limit and a restorable current setting.":"Start mining on this GPU first. The test restores its previous limit.";
                if(shown==results.Count&&plotted==results)return;
                shown=results.Count;plotted=results;
                var best=results.OrderByDescending(p=>p.Rate/p.Watts).FirstOrDefault();
                caption.Text=best==null?"Completed steps will appear here.":"Best efficiency   ·   "+best.Cap+" W limit   ·   "+Average.RateText(best.Rate/best.Watts)+" TH/s per watt";
                table(results.Select(p=>new[]{p.Cap+" W",p.Watts.ToString("0.0")+" W",Average.RateText(p.Rate),Average.RateText(p.Rate/p.Watts)}).ToList());
                graph.Invalidate();
            };
            foreach(var n in inputs)n.ValueChanged+=delegate{update();};
            ReportChanged+=update;
            bool closed=false;
            d.Disposed+=delegate{if(!closed){closed=true;ReportChanged-=update;}};
            update();return d;
        }
        static void DrawPlot(Graphics g,List<ResultPoint> points){
            using(var font=Face(12,true)){
                UI.Text(g,"Average TH/s",font,UI.R(12,5,113,23),Ink);
                UI.Text(g,"Measured GPU power (W)",font,UI.R(175,150,236,22),Muted);
                if(points.Count==0){
                    UI.Text(g,"Waiting for the first completed step",font,UI.R(35,65,488,38),Muted);return;
                }
                var sorted=points.OrderBy(p=>p.Watts).ToList();
                double min=sorted.First().Watts,max=sorted.Last().Watts;
                if(max-min<1){min-=1;max+=1;}
                double lo=points.Min(p=>p.Rate),hi=points.Max(p=>p.Rate);
                double pad=Math.Max((hi-lo)*.2,hi*.02);
                lo=Math.Max(0,lo-pad);hi+=pad;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var grid=new Pen(Hex(0xE5E5EA),1)){
                    for(int i=0;i<5;i++){
                        int y=UI.Px(33+i*23);
                        g.DrawLine(grid,UI.Px(95),y,UI.Px(523),y);
                        double value=hi-(hi-lo)*i/4;
                        UI.Text(g,value.ToString("G4"),font,UI.R(4,23+i*23,88,20),Muted);
                        UI.Text(g,(min+(max-min)*i/4).ToString("0.0"),font,UI.R(65+i*107,128,60,19),Muted);
                    }
                }
                var line=sorted.Select(p=>new PointF((float)(95+428*(p.Watts-min)/(max-min))*UI.Scale,(float)(33+92*(hi-p.Rate)/(hi-lo))*UI.Scale)).ToArray();
                using(var pen=new Pen(Blue,UI.Px(2)))if(line.Length>1)g.DrawLines(pen,line);
                using(var brush=new SolidBrush(Blue))foreach(var p in line){
                    float r=UI.Px(4);g.FillEllipse(brush,p.X-r,p.Y-r,r*2,r*2);
                }
            }
        }
    }
}

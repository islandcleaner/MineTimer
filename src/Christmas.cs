using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MineTimer {
    internal partial class Window {
        internal bool christmas;
        bool? christmasPreview;
        Button heatingAction;
        void ShowChristmasView(){
            RefreshHeater(job==null?null:job.Meter.Read());
        }
        HeaterFace heater;

        void HideHeater(){
            if(heater==null||!heater.Active)return;
            heater.Active=false;
            heater.Hide();
            foreach(Control c in Controls)if(c!=heater)c.Visible=true;
            ShowMode();
        }
        void ToggleHeating(){
            if(plan!=null){Disarm();return;}
            if(!System.IO.File.Exists(LauncherPath())){
                MinerSetup(this);
                ShowChristmasView();
                return;
            }
            Arm(true);
            if(job==null){
                ShowChristmasView();
                Bubble.Warn(this,"Could not start heating",foot.Text);
            }
        }
        void BuildHeater(){
            heater=new HeaterFace{Name="Heater",Bounds=UI.R(0,0,600,641),Visible=false};
            Controls.Add(heater);
            // Keep the idle thermometer live without running the mining scheduler.
            var poll=new Timer{Interval=10000};
            poll.Tick+=delegate{
                if(!reading&&job==null&&heater.Visible)Sample(null);
            };
            heater.VisibleChanged+=delegate{poll.Enabled=!testing&&heater.Visible&&job==null;};
            heater.Disposed+=delegate{poll.Dispose();};
            heater.IdleChanged=idle=>poll.Enabled=idle&&!testing&&heater.Visible;
            var cream=HeaterFace.Cream;
            var green=HeaterFace.Green;
            var berry=HeaterFace.Berry;
            var settings=ActionButton(heater,"Settings",22,17,108,36,green,cream,Preferences);
            ((SoftButton)settings).Symbol="gear";
            heatingAction=ActionButton(heater,"Start heating",446,17,132,36,berry,cream,ToggleHeating);
            heatingAction.Name="HeatingAction";
        }
        void RefreshHeater(string rate){
            if(!(christmasPreview??christmas)){HideHeater();return;}
            var card=cards.Find(c=>!c.Virtual&&DeviceKey(c)==liveKey)
                ??cards.Find(c=>!c.Virtual&&c.Index==gpuIndex)??cards.Find(c=>!c.Virtual);
            if(heater==null)BuildHeater();
            if(!heater.Active){
                heater.Active=true;
                foreach(Control c in Controls)if(c!=heater)c.Visible=false;
                heater.Location=AutoScrollPosition;
                heater.BringToFront();heater.Show();
            }

            bool idle=job==null;
            heater.IdleChanged(idle);
            heatingAction.Text=plan!=null?(idle?"Stop schedule":"Stop heating"):
                System.IO.File.Exists(LauncherPath())?"Start heating":"Set up miner";
            heatingAction.AccessibleDescription=plan!=null?"Stop mining and cancel the schedule.":"Start mining using the saved launcher.";
            heater.Title=(card==null?"GPU":card.Name)+" Heater";
            heater.Temperature=card==null?"—":card.Temp.Replace(" °","°");
            heater.Watts=card==null?"—":card.Power;
            heater.Rate=idle?"Idle":Average.ParseRate(rate)>0?rate:"Waiting for speed";
            double tempValue;
            double.TryParse(heater.Temperature.Replace("°C",""),out tempValue);
            heater.Degrees=Math.Min(100,Math.Max(0,tempValue));
            heater.AccessibleName=heater.Title+", Heater temperature "+heater.Temperature+", Output power "+heater.Watts+", Heat transfer rate (mining hashrate) "+heater.Rate;
            heater.Invalidate();
        }
    }

    // A quiet winter landscape surrounds a thermometer. The arc represents GPU
    // temperature, not room temperature or the requested driver power limit.
    internal sealed class HeaterFace : Panel {
        internal static readonly Color Pine=Color.FromArgb(10,48,43), Green=Color.FromArgb(32,86,74),
            Cream=Color.FromArgb(255,248,230), Berry=Color.FromArgb(183,39,57),
            Gold=Color.FromArgb(255,213,137), Frost=Color.FromArgb(194,226,212);
        internal string Title,Temperature,Rate,Watts;
        internal double Degrees;
        internal bool Active;
        internal Action<bool> IdleChanged;
        public HeaterFace(){DoubleBuffered=true;BackColor=Pine;AccessibleRole=AccessibleRole.Grouping;}
        static void Write(Graphics g,string s,int x,int y,int w,int h,int size,Color color,bool strong){
            if(String.IsNullOrEmpty(s))return;
            using(var f=UI.Face(size,strong))
                TextRenderer.DrawText(g,s,f,UI.R(x,y,w,h),color,TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|
                    TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
        static void Star(Graphics g,float x,float y,float r,Brush brush){
            var p=new PointF[8];
            for(int i=0;i<8;i++){
                double a=Math.PI*i/4,d=i%2==0?r:r*.25;
                p[i]=new PointF(x+(float)(d*Math.Cos(a)),y+(float)(d*Math.Sin(a)));
            }
            g.FillPolygon(brush,p);
        }
        static void Tree(Graphics g,int x,int y,int h,Brush brush,bool lights){
            for(int j=0;j<4;j++){
                int width=(int)(h*(.095+.043*j)),top=y-h+j*h/6,bottom=top+h/2;
                g.FillPolygon(brush,new[]{new Point(x,top),new Point(x-width,bottom),new Point(x,bottom-h/16),new Point(x+width,bottom)});
            }
            if(!lights)return;
            var rng=new Random(x);
            for(int i=0;i<20;i++){
                int dy=rng.Next(23,91);
                int px=x+rng.Next(-dy,dy)*h/570;
                int py=y-h+dy*h/100;
                g.FillEllipse(i%3==0?Brushes.Salmon:Brushes.Wheat,px,py,3,3);
            }
            using(var star=new SolidBrush(Gold))Star(g,x,y-h,7,star);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            var saved=g.Save();
            g.ScaleTransform(UI.Scale,UI.Scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var landscape=g.Save();
            g.TranslateTransform(0,-30);
            g.ScaleTransform(1,1.45f);
            using(var sky=new LinearGradientBrush(new Rectangle(0,67,600,285),Pine,Color.FromArgb(28,91,81),90f))
                g.FillRectangle(sky,0,67,600,282);
            var snow=new Random(25);
            using(var pale=new SolidBrush(Color.FromArgb(148,Frost)))
            using(var gold=new SolidBrush(Gold))
            using(var woods=new SolidBrush(Color.FromArgb(19,67,60)))
            using(var spruce=new SolidBrush(Pine)){
                for(int i=0;i<106;i++){
                    int x=snow.Next(600),y=snow.Next(74,346),r=snow.Next(1,4);
                    if(Math.Abs(x-300)<143 || (y<112&&Math.Abs(x-300)<241))continue;
                    g.FillEllipse(pale,x,y,r,r);
                }
                Star(g,213,45,5,gold);Star(g,387,45,5,gold);
                Star(g,115,136,7,gold);Star(g,477,162,5,gold);Star(g,542,112,8,gold);
                for(int x=0;x<600;x+=17)if(Math.Abs(x-300)>163)
                    Tree(g,x,349,snow.Next(40,106),woods,false);
                foreach(int side in new[]{0,1}){
                    var transform=g.Save();
                    if(side==1){g.TranslateTransform(600,0);g.ScaleTransform(-1,1);}
                    Tree(g,6,351,146,spruce,false);
                    Tree(g,96,356,side==0?100:129,spruce,false);
                    Tree(g,143,359,75,spruce,false);
                    Tree(g,54,355,side==0?184:155,spruce,true);
                    g.Restore(transform);
                }
                g.FillRectangle(spruce,0,348,600,35);
                g.FillEllipse(spruce,-120,319,340,90);
                g.FillEllipse(spruce,398,317,340,90);
            }
            g.Restore(landscape);
            g.TranslateTransform(300,314);
            g.ScaleTransform(1.45f,1.45f);
            g.TranslateTransform(-300,-238);
            using(var dial=new SolidBrush(Color.FromArgb(13,59,53)))g.FillEllipse(dial,179,117,242,242);
            using(var track=UI.Stroke(Color.FromArgb(58,110,94),10))
            using(var hue=new LinearGradientBrush(new Point(182,200),new Point(418,200),Gold,Color.FromArgb(255,91,78)))
            using(var heat=new Pen(hue,10){StartCap=LineCap.Round,EndCap=LineCap.Round}){
                g.DrawArc(track,184,122,232,232,142,256);
                if(Degrees>0)g.DrawArc(heat,184,122,232,232,142,(float)(Degrees*2.56));
            }
            using(var mark=UI.Stroke(Color.FromArgb(162,Frost),1.5f)){
                for(int i=0;i<=40;i++){
                    double a=(142+6.4*i)*Math.PI/180;
                    float x=(float)Math.Cos(a),y=(float)Math.Sin(a),r=i%5==0?95:101;
                    g.DrawLine(mark,300+r*x,238+r*y,300+105*x,238+105*y);
                }
            }
            using(var pen=UI.Stroke(Gold,2.7f)){
                for(int x=289;x<=311;x+=11)g.DrawBezier(pen,x,181,x-6,174,x+6,170,x,163);
            }
            g.Restore(saved);
            Write(g,"C H R I S T M A S",210,19,180,32,13,Gold,true);
            Write(g,Title,12,65,576,39,24,Cream,true);
            Write(g,Temperature,140,242,320,117,Temperature!=null&&Temperature.Length>5?68:92,Cream,true);
            Write(g,"Heater temperature",160,354,280,36,20,Frost,false);
            using(var line=new Pen(Green,UI.Px(1))){
                g.DrawLine(line,UI.Px(42),UI.Px(516),UI.Px(558),UI.Px(516));
                g.DrawLine(line,UI.Px(300),UI.Px(541),UI.Px(300),UI.Px(614));
            }
            Write(g,"Output power",25,536,264,26,16,Gold,true);
            Write(g,"Heat transfer rate",311,536,264,26,16,Gold,true);
            Write(g,Watts,25,564,264,56,33,Cream,true);
            Write(g,Rate,311,564,264,56,Rate!=null&&Rate.Length>12?23:33,Cream,true);
        }
    }
}


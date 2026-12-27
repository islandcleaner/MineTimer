using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MineTimer {
    internal partial class Window {
        enum Grip { None, Start, End, Arc }
        Grip dragging;
        int originalStart,originalEnd;
        double pressMinute;
        Point pressPoint;
        bool moved;
        static int Wrap(int minute){return (minute%1440+1440)%1440;}
        static double DialMinute(Point p){
            return (Math.Atan2(p.X/UI.Scale-119,107-p.Y/UI.Scale)*720/Math.PI+1440)%1440;
        }
        static double Distance(double a,double b){
            double d=Math.Abs(a-b);
            return Math.Min(d,1440-d);
        }
        Grip HitDial(Point p){
            if(wholeDay||plan!=null||!from.Enabled)return Grip.None;
            double x=p.X/UI.Scale-119,y=p.Y/UI.Scale-107;
            if(Math.Abs(Math.Sqrt(x*x+y*y)-74)>14)return Grip.None;
            double m=DialMinute(p);
            int a=Minutes(from),b=Minutes(to);
            double da=Distance(m,a),db=Distance(m,b);
            if(Math.Min(da,db)<=42)return da<db?Grip.Start:Grip.End;
            return (m-a+1440)%1440<Wrap(b-a)?Grip.Arc:Grip.None;
        }
        void ConnectDial(){
            scheduleCard.MouseDown+=delegate(object sender,MouseEventArgs e){
                if(e.Button!=MouseButtons.Left||dragging!=Grip.None)return;
                dragging=HitDial(e.Location);
                if(dragging==Grip.None)return;
                originalStart=Minutes(from);originalEnd=Minutes(to);
                pressPoint=e.Location;pressMinute=DialMinute(pressPoint);moved=false;
                scheduleCard.Capture=true;
                scheduleCard.Cursor=Cursors.Hand;
                scheduleCard.Invalidate();
            };
            scheduleCard.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(dragging!=Grip.None)DragDial(e.Location);
                else scheduleCard.Cursor=HitDial(e.Location)==Grip.None?Cursors.Default:Cursors.Hand;
            };
            scheduleCard.MouseUp+=delegate(object sender,MouseEventArgs e){
                if(e.Button!=MouseButtons.Left||dragging==Grip.None)return;
                DragDial(e.Location);
                ReleaseDial(false);
            };
            scheduleCard.MouseCaptureChanged+=delegate{
                if(!scheduleCard.Capture&&dragging!=Grip.None)ReleaseDial(false);
            };
        }
        void SetDial(int start,int end){
            if(Minutes(from)!=start)from.Value=DateTime.Today.AddMinutes(start);
            if(Minutes(to)!=end)to.Value=DateTime.Today.AddMinutes(end);
        }
        void DragDial(Point p){
            if(wholeDay||plan!=null||!from.Enabled)return;
            if(!moved&&Math.Abs(p.X-pressPoint.X)+Math.Abs(p.Y-pressPoint.Y)<UI.Px(2))return;
            double x=p.X/UI.Scale-119,y=p.Y/UI.Scale-107;
            if(x*x+y*y<25*25)return;
            moved=true;
            double delta=DialMinute(p)-pressMinute;
            int start=originalStart,end=originalEnd;
            // Keep the initial grab offset. Moving the arc retains exact typed minutes.
            if(dragging==Grip.Arc){
                int shift=5*(int)Math.Round(delta/5);
                start=Wrap(start+shift);end=Wrap(end+shift);
            }else if(dragging==Grip.Start)start=Wrap(5*(int)Math.Round((start+delta)/5));
            else end=Wrap(5*(int)Math.Round((end+delta)/5));
            if(start!=end)SetDial(start,end);
        }
        void ReleaseDial(bool cancel){
            dragging=Grip.None;
            if(cancel)SetDial(originalStart,originalEnd);
            scheduleCard.Capture=false;
            scheduleCard.Cursor=Cursors.Default;
            scheduleCard.Invalidate();
        }
        static PointF At(float degrees,float radius){
            double a=degrees*Math.PI/180;
            return new PointF((float)Math.Sin(a)*radius,(float)-Math.Cos(a)*radius);
        }
        static void Pin(Graphics g,float degrees,Color edge,bool active) {
            var p=At(degrees,74);
            if(active)using(var glow=new SolidBrush(Color.FromArgb(80,edge)))g.FillEllipse(glow,p.X-14,p.Y-14,28,28);
            using(var b=new SolidBrush(edge))g.FillEllipse(b,p.X-8,p.Y-8,16,16);
            g.FillEllipse(Brushes.White,p.X-4.6f,p.Y-4.6f,9.2f,9.2f);
        }
        void DrawSchedule(object sender,PaintEventArgs e){
            var g=e.Graphics;
            var saved=g.Save();
            g.ScaleTransform(UI.Scale,UI.Scale);
            g.TranslateTransform(119,107);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int start=Minutes(from),end=Minutes(to);
            float sweep=wholeDay?360:((end-start+1440)%1440)/4f;
            var ring=new RectangleF(-74,-74,148,148);
            using(var path=new Pen(Hex(0xE9EAF0),13))g.DrawEllipse(path,ring);
            using(var dot=new SolidBrush(Muted))
            using(var tick=UI.Stroke(Color.FromArgb(120,Muted),1.15f)){
                for(int i=0;i<24;i++){
                    if(i%6==0)continue;
                    if(i%3==0)g.DrawLine(tick,At(i*15,85),At(i*15,90));
                    else {
                        var p=At(i*15,87);
                        g.FillEllipse(dot,p.X-1,p.Y-1,2,2);
                    }
                }
            }
            if(sweep>0||(!wholeDay&&plan==null)){
                Color left=Appearance.Dark?Color.FromArgb(168,133,255):Color.FromArgb(115,72,229);
                Color right=Appearance.Dark?Color.FromArgb(81,213,255):Color.FromArgb(11,163,229);
                using(var grad=new LinearGradientBrush(new Point(-70,-55),new Point(70,55),left,right))
                using(var stroke=new Pen(grad,dragging==Grip.Arc?16:13)){
                    if(wholeDay)g.DrawEllipse(stroke,ring);
                    else {
                        if(sweep>0)g.DrawArc(stroke,-74,-74,148,148,start/4f-90,sweep);
                        Pin(g,start/4f,left,dragging==Grip.Start);
                        Pin(g,end/4f,right,dragging==Grip.End);
                    }
                }
            }
            g.Restore(saved);
            using(var f=Face(11,true)){
                for(int i=0;i<4;i++){
                    var p=At(i*90,93);
                    UI.Text(g,(6*i).ToString("00"),f,UI.R(108+p.X,98+p.Y,22,18),Muted);
                }
            }
        }
    }
}

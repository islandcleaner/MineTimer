using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;


namespace MineTimer {
    internal static class UI {
        public static float Scale=ReadScale();
        static float ReadScale() {
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX/96f;
        }
        public static int Px(float n){return (int)Math.Round(n*Scale);}
        public static Rectangle R(float x,float y,float w,float h){return new Rectangle(Px(x),Px(y),Px(x+w)-Px(x),Px(y+h)-Px(y));}
        public static Color C(int rgb){return Appearance.Get(rgb);}
        public static Font Face(float px,bool strong){return new Font(strong?"Segoe UI Semibold":"Segoe UI",px*Scale,FontStyle.Regular,GraphicsUnit.Pixel);}
        public static GraphicsPath Curve(RectangleF r,float radius){
            var path=new GraphicsPath();
            float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
            path.AddArc(r.Left,r.Top,d,d,180,90);
            path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        public static void Fill(Graphics g,Rectangle r,int radius,Color color){
            if(r.Width<1||r.Height<1)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Curve(new RectangleF(r.X,r.Y,r.Width-0.6f,r.Height-0.6f),Px(radius)))
            using(var brush=new SolidBrush(color))g.FillPath(brush,path);
        }
        public static void Text(Graphics g,string value,Font f,Rectangle r,Color c) {
            TextRenderer.DrawText(g,value,f,r,c,TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        }
        public static Pen Stroke(Color c,float weight) {
            return new Pen(c,weight){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        }
        // All glyphs use a 20-point canvas.
        public static void Glyph(Graphics g,string kind,int x,int y,Color color) {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(Px(x),Px(y));g.ScaleTransform(Scale,Scale);
            using(var pen=Stroke(color,1.75f)) using(var brush=new SolidBrush(color)) {
                if(kind=="history"){
                    g.DrawLines(pen,new[]{new Point(3,15),new Point(3,16),new Point(17,16)});
                    g.DrawLines(pen,new[]{new Point(3,11),new Point(8,6),new Point(12,10),new Point(17,4)});
                }else if(kind=="gear"){
                    pen.Width=2;
                    g.DrawEllipse(pen,3.5f,3.5f,13,13);
                    g.DrawEllipse(pen,7.5f,7.5f,5,5);
                    pen.Width=2.8f;
                    for(int i=0;i<8;i++){
                        double a=i*Math.PI/4;
                        float u=(float)Math.Cos(a),v=(float)Math.Sin(a);
                        g.DrawLine(pen,10+u*6.5f,10+v*6.5f,10+u*8.2f,10+v*8.2f);
                    }
                }else if(kind=="play"){
                    g.FillPolygon(brush,new[]{new Point(5,3),new Point(17,10),new Point(5,17)});
                }else if(kind=="stop"){
                    using(var rect=Curve(new RectangleF(4,4,12,12),2.5f))g.FillPath(brush,rect);
                }else if(kind=="check"){
                    pen.Width=2.2f;
                    g.DrawLines(pen,new[]{new Point(3,10),new Point(8,15),new Point(17,5)});
                }else if(kind=="time"){
                    g.DrawEllipse(pen,2,2,16,16);g.DrawLine(pen,10,5,10,10);g.DrawLine(pen,10,10,14,12);
                }else if(kind=="off"){
                    g.DrawEllipse(pen,2,2,16,16);g.DrawLine(pen,6,10,14,10);
                }else if(kind=="desktop"){
                    using(var rect=Curve(new RectangleF(1.5f,3,17,11),2))g.DrawPath(pen,rect);
                    g.DrawLine(pen,10,14,10,17);g.DrawLine(pen,6,17,14,17);
                }else if(kind=="speed"){
                    g.DrawArc(pen,2,3,16,16,150,240);g.DrawLine(pen,10,11,14,7);g.FillEllipse(brush,8,9,4,4);
                }else if(kind=="temp"){
                    g.DrawArc(pen,7.5f,1.5f,5,5,180,180);
                    g.DrawLine(pen,7.5f,4,7.5f,10.5f);g.DrawLine(pen,12.5f,4,12.5f,10.5f);
                    g.DrawArc(pen,5.6f,9.5f,8.8f,8.8f,-55,290);g.DrawLine(pen,10,8,10,14);g.FillEllipse(brush,8,12,4,4);
                }else if(kind=="chip"){
                    pen.Width=1.45f;
                    using(var chip=Curve(new RectangleF(4,4,12,12),2))g.DrawPath(pen,chip);
                    g.DrawRectangle(pen,7,7,6,6);
                    for(int i=7;i<=13;i+=3){
                        g.DrawLine(pen,2,i,4,i);g.DrawLine(pen,16,i,18,i);
                        g.DrawLine(pen,i,2,i,4);g.DrawLine(pen,i,16,i,18);
                    }
                }else if(kind=="power"){
                    g.FillPolygon(brush,new[]{new Point(12,1),new Point(3,12),new Point(9,12),new Point(8,19),new Point(17,8),new Point(11,8)});
                }else if(kind=="arrow"){
                    g.DrawLine(pen,2,10,17,10);g.DrawLines(pen,new[]{new Point(12,5),new Point(17,10),new Point(12,15)});
                }else if(kind=="moon"){
                    using(var moon=new GraphicsPath()){
                        moon.AddBezier(10,2,8,10,13,13,18,12);
                        moon.AddBezier(18,12,14,23,1,18,2,10);
                        moon.AddBezier(2,10,2,6,5,2,10,2);
                        g.FillPath(brush,moon);
                    }
                }else if(kind=="sun"){
                    g.FillEllipse(brush,5.5f,5.5f,9,9);
                    for(int i=0;i<8;i++){
                        double a=i*Math.PI/4;
                        float u=(float)Math.Cos(a),v=(float)Math.Sin(a);
                        g.DrawLine(pen,10+u*7,10+v*7,10+u*9,10+v*9);
                    }
                }else if(kind=="found"||kind=="missing"||kind=="cross"){
                    g.FillEllipse(brush,2,2,16,16);
                    pen.Color=Appearance.Surface;
                    if(kind=="found")g.DrawLines(pen,new[]{new Point(6,10),new Point(9,13),new Point(14,7)});
                    else if(kind=="cross"){g.DrawLine(pen,7,7,13,13);g.DrawLine(pen,13,7,7,13);}
                    else {g.DrawLine(pen,10,6,10,10);g.DrawLine(pen,10,13,10,13.3f);}
                }
            }
            g.Restore(state);
        }
    }
    internal sealed class Card : Panel {
        public int Radius=18;
        public Color Surround;
        public Card(){DoubleBuffered=true;}
        protected override void OnPaintBackground(PaintEventArgs e) {
            bool custom=Window.Underlay(this,e.Graphics);
            if(!custom)e.Graphics.Clear(Parent==null?Surround:Parent.BackColor);
            if(!custom||!(Parent is Window)||Width<UI.Px(500))UI.Fill(e.Graphics,ClientRectangle,Radius,BackColor);
            if(Radius>=16&&Width>=UI.Px(250)){
                using(var outline=UI.Curve(new RectangleF(.5f,.5f,Width-1.5f,Height-1.5f),UI.Px(Radius)))
                using(var p=new Pen(Appearance.Dark?Color.FromArgb(17,255,255,255):Color.FromArgb(13,33,35,65),1))e.Graphics.DrawPath(p,outline);
            }
        }
    }
    internal sealed class SoftButton : Button {
        bool hover,down;
        public string Symbol;
        public bool Segment;
        public SoftButton(){DoubleBuffered=true;}
        protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hover=down=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){down=true;base.OnMouseDown(e);Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){down=false;base.OnMouseUp(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;if(!Window.Underlay(this,g))g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            var fill=Enabled?BackColor:UI.C(0xE6E7EC);
            if(!Enabled&&BackColor==Appearance.Surface)fill=Appearance.Surface;
            if(Enabled&&hover) {
                float k=down?.88f:.96f;
                fill=Color.FromArgb((int)(fill.R*k),(int)(fill.G*k),(int)(fill.B*k));
            }
            var face=ClientRectangle;
            if(Segment && BackColor==Appearance.Surface) {
                UI.Fill(g,face,8,UI.C(0xD6D7DE));
                face.Height-=UI.Px(1);
            }
            bool primary=Enabled&&BackColor==UI.C(0x006AE5);
            if(primary){
                var a=hover?Color.FromArgb(92,83,228):Color.FromArgb(105,82,231);
                var b=Color.FromArgb(57,84,213);
                using(var shape=UI.Curve(new RectangleF(.4f,.4f,Width-1,Height-1),UI.Px(12)))
                using(var paint=new LinearGradientBrush(face,down?b:a,b,28f))g.FillPath(paint,shape);
            }else UI.Fill(g,face,Segment?8:12,fill);
            if(Focused&&ShowFocusCues){
                using(var p=UI.Curve(new RectangleF(2,2,Width-5,Height-5),UI.Px(9)))
                using(var pen=new Pen(ForeColor,1))g.DrawPath(pen,p);
            }
            var ink=primary?Color.White:Enabled?ForeColor:UI.C(0x777882);
            if(Symbol=="history"){UI.Glyph(g,Symbol,2,1,ink);return;}
            if(Symbol!=null) {
                int size=TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
                UI.Glyph(g,Symbol,(int)((Width-size)/UI.Scale/2)-13,(int)(Height/UI.Scale/2)-10,ink);
                face.X+=UI.Px(12);
            }
            UI.Text(g,Text,Font,face,ink);
        }
    }
    internal sealed class ClockInput : Control {
        DateTime value;
        bool minute;
        int tens=-1;
        DateTime typed;
        public event EventHandler ValueChanged;
        public DateTime Value{
            get{return value;}
            set{
                this.value=value;
                AccessibleDescription=value.ToString("HH:mm");
                Invalidate();
                if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);
            }
        }
        public ClockInput(){
            DoubleBuffered=true;
            TabStop=true;
            AccessibleRole=AccessibleRole.SpinButton;
            Font=UI.Face(22,true);
            Cursor=Cursors.Hand;
        }
        void Step(int n){tens=-1;Value=minute?value.AddMinutes(n):value.AddHours(n);}
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);Focus();tens=-1;
            if(e.X>=UI.Px(256))Step(e.Y<Height/2?1:-1);
            else minute=e.X>=UI.Px(202);
            Invalidate();
        }
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){tens=-1;minute=false;base.OnLostFocus(e);Invalidate();}
        protected override bool IsInputKey(Keys k){
            return k==Keys.Up||k==Keys.Down||k==Keys.Left||k==Keys.Right||base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right){minute=e.KeyCode==Keys.Right;tens=-1;Invalidate();}
            else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down)Step(e.KeyCode==Keys.Up?1:-1);
            else {base.OnKeyDown(e);return;}
            e.Handled=true;
        }
        protected override void OnKeyPress(KeyPressEventArgs e){
            if(e.KeyChar==':'){minute=true;tens=-1;Invalidate();}
            if(e.KeyChar<'0'||e.KeyChar>'9')return;
            int digit=e.KeyChar-'0';
            bool pair=tens>=0&&(DateTime.UtcNow-typed).TotalSeconds<2;
            int n=pair?tens*10+digit:digit;
            if(n>=(minute?60:24))n=digit;
            Value=value.Date.AddHours(minute?value.Hour:n).AddMinutes(minute?n:value.Minute);
            if(pair||digit>(minute?5:2)){minute=true;tens=-1;}
            else {tens=digit;typed=DateTime.UtcNow;}
            e.Handled=true;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;if(!Window.Underlay(this,g))g.Clear(Parent.BackColor);
            UI.Fill(g,ClientRectangle,13,UI.C(0xF3F4F8));
            bool night=value.Hour>=18||value.Hour<6;
            UI.Glyph(g,night?"moon":"sun",16,20,night?UI.C(0x5355C7):UI.C(0xDC8800));
            Color color=UI.C(Enabled?0x1C1C21:0x696A72);
            using(var f=UI.Face(15,true))TextRenderer.DrawText(g,Text,f,UI.R(45,0,95,60),color,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
            if(Focused)UI.Fill(g,UI.R(minute?204:169,11,31,38),7,UI.C(0xD4E6FF));
            UI.Text(g,value.ToString("HH"),Font,UI.R(169,0,31,58),color);
            UI.Text(g,":",Font,UI.R(198,-1,8,58),color);
            UI.Text(g,value.ToString("mm"),Font,UI.R(204,0,31,58),color);
            UI.Fill(g,UI.R(256,9,28,42),8,Appearance.Surface);
            g.ScaleTransform(UI.Scale,UI.Scale);
            using(var p=UI.Stroke(UI.C(0x777982),1.65f)){
                g.DrawLines(p,new[]{new Point(266,22),new Point(270,18),new Point(274,22)});
                g.DrawLines(p,new[]{new Point(266,38),new Point(270,42),new Point(274,38)});
            }
        }
    }
}

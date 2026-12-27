using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace MineTimer {
    // Single vector source for the application, taskbar, and status area.
    internal static class Mark {
        static Color ColorOf(int rgb){return Color.FromArgb(255,Color.FromArgb(rgb));}
        static void Facet(Graphics g,int color,params Point[] points){
            using(var brush=new SolidBrush(ColorOf(color)))g.FillPolygon(brush,points);
        }
        public static void Draw(Graphics g,int size){
            var saved=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size/100f,size/100f);
            using(var shape=new GraphicsPath()){
                shape.AddBezier(50,2,91,2,98,9,98,50);
                shape.AddBezier(98,50,98,91,91,98,50,98);
                shape.AddBezier(50,98,9,98,2,91,2,50);
                shape.AddBezier(2,50,2,9,9,2,50,2);
                using(var sky=new LinearGradientBrush(new Point(16,0),new Point(77,98),ColorOf(0x61D7FF),ColorOf(0x3922AF))){
                    sky.InterpolationColors=new ColorBlend{Positions=new[]{0f,.52f,1f},Colors=new[]{ColorOf(0x52C6FF),ColorOf(0x5360F4),ColorOf(0x491FB8)}};
                    g.FillPath(sky,shape);
                }
                using(var edge=new Pen(Color.FromArgb(80,255,255,255),1.6f))g.DrawPath(edge,shape);
            }
            // A broken timing ring and a cut crystal peak.
            using(var pen=new Pen(Color.White,size<28?8:6)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawArc(pen,17,17,66,66,166,208);
                g.DrawLine(pen,50,29,50,48);
                g.DrawLine(pen,50,48,63,37);
            }
            Point left=new Point(17,70),peak=new Point(40,43),valley=new Point(55,60),right=new Point(66,49),end=new Point(85,70);
            Facet(g,0xEDF9FF,left,peak,valley,right,end,new Point(50,84));
            Facet(g,0xFFFFFF,left,peak,new Point(44,71));
            Facet(g,0x89D9FF,peak,new Point(44,71),new Point(65,71));
            Facet(g,0xBFB3FF,new Point(66,49),new Point(65,71),end);
            Facet(g,0x68B2FF,left,new Point(44,70),new Point(50,84));
            Facet(g,0xA3EDFF,new Point(44,70),new Point(50,84),new Point(65,70));
            g.Restore(saved);
        }
    }
}

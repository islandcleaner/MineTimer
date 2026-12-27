using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace MineTimer {
    internal partial class Window {
        // Store a scaled copy, never the path or EXIF metadata of the original.
        Bitmap photo,canvas;
        int transparency=35;
        bool canvasDark;
        internal string PhotoPath {
            get {return testing?Path.GetFullPath(@"work\test-background.dat"):
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MineTimer","background.dat");}
        }
        internal static Bitmap FitPhoto(Image source,int width,int height){
            var result=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            try{
                using(var g=Graphics.FromImage(result)){
                    g.Clear(Color.Gray);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    float k=Math.Max(width/(float)source.Width,height/(float)source.Height);
                    float w=width/k,h=height/k;
                    g.DrawImage(source,new Rectangle(0,0,width,height),(source.Width-w)/2,(source.Height-h)/2,w,h,GraphicsUnit.Pixel);
                }
                return result;
            }catch{result.Dispose();throw;}
        }
        internal static Bitmap ImportPhoto(string path){
            using(var stream=File.OpenRead(path)){
                if(stream.Length>64*1024*1024)throw new ArgumentException("Choose an image smaller than 64 MB.");
                using(var image=Image.FromStream(stream,false,false)){
                    if((long)image.Width*image.Height>64000000)throw new ArgumentException("Choose a photo under 64 megapixels.");
                    if(Array.IndexOf(image.PropertyIdList,274)>=0){
                        byte orientation=image.GetPropertyItem(274).Value[0];
                        int[] rotations={0,0,4,2,6,5,1,7,3};
                        if(orientation<rotations.Length)image.RotateFlip((RotateFlipType)rotations[orientation]);
                    }
                    return FitPhoto(image,1200,1282);
                }
            }
        }
        internal void LoadPhoto(){
            if(!File.Exists(PhotoPath))return;
            try{
                using(var stream=File.OpenRead(PhotoPath)){
                    int percent=stream.ReadByte();
                    if(percent<0||percent>100||stream.Length>10000000)return;
                    using(var data=new MemoryStream()){
                        stream.CopyTo(data);data.Position=0;
                        using(var image=Image.FromStream(data))SetPhoto(image,percent);
                    }
                }
            }catch(Exception){ /* A damaged preference must never prevent scheduled startup. */ }
        }
        internal void SavePhoto(Bitmap image,int percent){
            string path=PhotoPath;
            if(image==null){File.Delete(path);SetPhoto(null,35);return;}
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+".tmp";
            try{
                using(var data=new MemoryStream()){
                    image.Save(data,ImageFormat.Png);data.Position=0;
                    using(var stream=File.Create(tmp)){stream.WriteByte((byte)percent);data.CopyTo(stream);}
                }
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
            SetPhoto(image,percent);
        }
        internal void SetPhoto(Image image,int percent){
            var next=image==null?null:new Bitmap(image);
            if(photo!=null)photo.Dispose();
            photo=next;transparency=percent;
            if(canvas!=null){canvas.Dispose();canvas=null;}
            Invalidate(true);
        }
        // Composite once per photo or theme change. Child controls copy only their own rectangle.
        Bitmap BackgroundFrame(){
            if(canvas!=null&&canvasDark==Appearance.Dark)return canvas;
            if(canvas!=null)canvas.Dispose();
            canvasDark=Appearance.Dark;
            canvas=FitPhoto(photo,UI.Px(600),UI.Px(641));
            using(var g=Graphics.FromImage(canvas)){
                Color tint=Appearance.Dark?Color.Black:Color.White;
                using(var wash=new LinearGradientBrush(new Rectangle(0,0,canvas.Width,canvas.Height),tint,tint,90f)){
                    var edge=Color.FromArgb(195,tint);
                    var mid=Color.FromArgb(Appearance.Dark?102:117,tint);
                    wash.InterpolationColors=new ColorBlend{Positions=new float[]{0,.105f,.19f,.83f,.95f,1},Colors=new[]{edge,edge,mid,mid,edge,edge}};
                    g.FillRectangle(wash,0,0,canvas.Width,canvas.Height);
                }
                foreach(Control c in Controls){
                    if(!MainCard(c))continue;
                    var bounds=c.Bounds;bounds.Offset(-AutoScrollPosition.X,-AutoScrollPosition.Y);
                    UI.Fill(g,bounds,18,Color.FromArgb(255*(100-transparency)/100,White));
                }
            }
            return canvas;
        }
        static bool MainCard(Control c){return c is Card&&c.Parent is Window&&c.Width>=UI.Px(500);}
        internal static bool Underlay(Control c,Graphics g){
            var parent=c.Parent;
            if(!(parent is Window||MainCard(parent)||parent is MetricPanel))return false;
            var window=c.FindForm() as Window;
            if(window==null||window.photo==null)return false;
            Point p=c.Location;
            while(parent!=window){p.Offset(parent.Location);parent=parent.Parent;}
            p.Offset(-window.AutoScrollPosition.X,-window.AutoScrollPosition.Y);
            g.DrawImage(window.BackgroundFrame(),c.ClientRectangle,new Rectangle(p,c.ClientSize),GraphicsUnit.Pixel);
            return true;
        }
        protected override void OnPaintBackground(PaintEventArgs e){
            if(photo==null){base.OnPaintBackground(e);return;}
            e.Graphics.Clear(BackColor);
            e.Graphics.DrawImageUnscaled(BackgroundFrame(),AutoScrollPosition);
        }
        internal Form BuildBackground(){
            var d=new SkinForm{Text="MineTimer settings",BackColor=Pale,StartPosition=FormStartPosition.CenterParent,
                AutoScaleMode=AutoScaleMode.None,ClientSize=UI.R(0,0,450,500).Size,MaximizeBox=false,MinimizeBox=false,
                ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            Note(d,"Background",21,10,390,42,24,Ink,true);
            var preview=new PictureBox{Bounds=UI.R(112,61,226,241),AccessibleName="Dashboard preview",SizeMode=PictureBoxSizeMode.StretchImage};
            d.Controls.Add(preview);
            var box=Area(d,22,314,406,111,White);
            var amount=Note(box,"",13,50,220,24,13,Ink,true);
            var slider=new TrackBar{Name="Transparency",AccessibleName="Card transparency",Minimum=0,Maximum=100,Value=transparency,
                TickStyle=TickStyle.None,SmallChange=5,LargeChange=10,AutoSize=false,Bounds=UI.R(10,76,386,30),BackColor=White};
            box.Controls.Add(slider);
            Bitmap original=photo==null?null:new Bitmap(photo);
            int previous=transparency;
            bool applied=false,released=false;
            Button reset=null;
            Action render=delegate{
                reset.Enabled=slider.Enabled=photo!=null;
                amount.Text=photo==null?"Choose a photo to adjust cards":"Card transparency   "+slider.Value+"%";
                if(WindowState==FormWindowState.Minimized||ClientSize.Width<1||ClientSize.Height<1)return;
                var size=UI.R(0,0,600,641).Size;
                using(var snapshot=new Bitmap(Math.Max(Width,size.Width),Math.Max(Height,size.Height))){
                    DrawToBitmap(snapshot,new Rectangle(Point.Empty,snapshot.Size));
                    Point start=PointToScreen(Point.Empty);
                    var crop=new Rectangle(start.X-Left,start.Y-Top,Math.Min(size.Width,ClientSize.Width),Math.Min(size.Height,ClientSize.Height));
                    var old=preview.Image;
                    preview.Image=snapshot.Clone(crop,snapshot.PixelFormat);
                    if(old!=null)old.Dispose();
                }
            };
            ActionButton(box,"Choose photo…",12,9,188,35,Soft,Blue,delegate{
                using(var filePicker=new OpenFileDialog{Title="Choose a background",Filter="Photos|*.jpg;*.jpeg;*.png;*.bmp",RestoreDirectory=true}){
                    if(filePicker.ShowDialog(d)!=DialogResult.OK)return;
                    try{
                        using(var image=ImportPhoto(filePicker.FileName))SetPhoto(image,slider.Value);
                        render();
                    }catch(Exception){Bubble.Warn(d,"Cannot open photo","Choose a readable JPG, PNG or BMP under 64 MB and 64 megapixels.");}
                }
            });
            reset=ActionButton(box,"Restore default",206,9,188,35,Pale,Ink,delegate{SetPhoto(null,35);slider.Value=35;render();});
            reset.Name="ResetPhoto";
            slider.ValueChanged+=delegate{
                if(photo==null)return;
                transparency=slider.Value;
                if(canvas!=null){canvas.Dispose();canvas=null;}
                Invalidate(true);render();
            };
            d.Shown+=delegate{render();};
            d.BackColorChanged+=delegate{if(d.Visible&&!d.IsDisposed)d.BeginInvoke((Action)delegate{if(!released&&d.Visible)render();});};
            d.Disposed+=delegate{
                if(released)return;
                released=true;
                if(!applied&&!IsDisposed)SetPhoto(original,previous);
                if(original!=null)original.Dispose();
                if(preview.Image!=null)preview.Image.Dispose();
            };
            d.CancelButton=ActionButton(d,"Cancel",203,442,105,39,White,Ink,d.Close);
            d.AcceptButton=ActionButton(d,"Apply",318,442,110,39,Blue,White,delegate{
                try{SavePhoto(photo,transparency);applied=true;d.Close();}
                catch(Exception ex){Bubble.Warn(d,"Cannot save background",ex.Message);}
            });
            return d;
        }
        sealed class DashboardLabel:Label {
            protected override void OnPaintBackground(PaintEventArgs e){if(!Underlay(this,e.Graphics))base.OnPaintBackground(e);}
        }
        sealed class MetricPanel:Panel {
            public MetricPanel(){DoubleBuffered=true;}
            protected override void OnPaintBackground(PaintEventArgs e){if(!Underlay(this,e.Graphics))base.OnPaintBackground(e);}
        }
    }
}

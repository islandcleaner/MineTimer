using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
namespace MineTimer {
    internal static class IconBuilder {
        static void Main(){
            int[] sizes={16,20,24,32,40,48,64,96,128,256};
            using(var writer=new BinaryWriter(File.Create(@"work\MineTimer.ico"))){
                writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
                var blobs=new byte[sizes.Length][];
                int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++){
                    int size=sizes[i];
                    using(var big=new Bitmap(size*4,size*4))
                    using(var small=new Bitmap(size,size))
                    using(var stream=new MemoryStream()){
                        using(var g=Graphics.FromImage(big))Mark.Draw(g,big.Width);
                        using(var g=Graphics.FromImage(small)){
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                            g.DrawImage(big,0,0,size,size);
                        }
                        small.Save(stream,ImageFormat.Png);
                        blobs[i]=stream.ToArray();
                    }
                    writer.Write((byte)size);writer.Write((byte)size);writer.Write((ushort)0);
                    writer.Write((ushort)1);writer.Write((ushort)32);
                    writer.Write(blobs[i].Length);writer.Write(offset);
                    offset+=blobs[i].Length;
                }
                foreach(var b in blobs)writer.Write(b);
            }
        }
    }
}

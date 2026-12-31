using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace TrayWakeGuard {
    internal static class Glyph {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        // A crescent and a state symbol remain distinct without relying on colour.
        public static Bitmap Paint(int size,int state) {
            var image=new Bitmap(size,size);
            using(var g=Graphics.FromImage(image)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(size/64f,size/64f);
                using(var bg=new SolidBrush(Color.FromArgb(21,37,67)))
                using(var dot=new SolidBrush(new[]{Color.FromArgb(170,190,212),Color.FromArgb(68,231,173),Color.FromArgb(255,193,86),Color.FromArgb(255,102,92)}[state]))
                using(var pen=new Pen(bg,4.6f)){
                    g.FillEllipse(bg,1,1,60,60);
                    g.FillEllipse(Brushes.White,9,9,42,42);
                    g.FillEllipse(bg,21,3,35,35);
                    g.FillEllipse(bg,30,30,34,34);
                    g.FillEllipse(dot,34,34,29,29);
                    pen.LineJoin=LineJoin.Round;
                    if(state==1) g.DrawLines(pen,new[]{new Point(40,48),new Point(46,54),new Point(56,42)});
                    if(state==0) g.DrawEllipse(pen,42,42,13,13);
                    if(state==2) {g.DrawLine(pen,44,42,44,55);g.DrawLine(pen,53,42,53,55);}
                    if(state==3) {g.DrawLine(pen,48,39,48,50);g.FillEllipse(bg,46,53,5,5);}
                }
            }
            return image;
        }
        public static Icon Make(int state) {
            using(var b=Paint(32,state)){
                IntPtr h=b.GetHicon();
                try {using(var i=Icon.FromHandle(h))return (Icon)i.Clone();}
                finally { DestroyIcon(h); }
            }
        }
#if ICON
        public static void Main(){
            int[] sizes={16,20,24,32,40,48,64,128,256};
            using(var f=System.IO.File.Create("src/awake.ico"))
            using(var w=new System.IO.BinaryWriter(f)){
                w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
                int offset=6+sizes.Length*16;
                foreach(int s in sizes) {
                    using(var mem=new System.IO.MemoryStream())
                    using(var bmp=Paint(s,1)){
                        bmp.Save(mem,System.Drawing.Imaging.ImageFormat.Png);
                        w.Write((byte)s);w.Write((byte)s);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                        w.Write((int)mem.Length);w.Write(offset);
                        long pos=f.Position; f.Position=offset;w.Write(mem.ToArray());offset+=(int)mem.Length;f.Position=pos;
                    }
                }
            }
        }
#endif
    }
}
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class EimeIcon {
    static void Main() {
        int[] sizes={16,20,24,32,40,48,64,128,256};
        using(var file=new BinaryWriter(File.Create("native/resource/eime.ico"))){
            file.Write((ushort)0);file.Write((ushort)1);file.Write((ushort)sizes.Length);
            int pos=6+16*sizes.Length;
            foreach(int n in sizes){
                using(var surface=new Bitmap(n,n,PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(surface))
                using(var path=new GraphicsPath())
                using(var pen=new Pen(Color.White,5))
                using(var m=new MemoryStream()){
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.ScaleTransform(n/48f,n/48f);
                    path.AddArc(0,0,28,28,180,90);path.AddArc(20,0,28,28,270,90);
                    path.AddArc(20,20,28,28,0,90);path.AddArc(0,20,28,28,90,90);path.CloseFigure();
                    g.FillPath(new SolidBrush(Color.FromArgb(0,107,89)),path);
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawArc(pen,10,12,24,24,90,180);
                    g.DrawLine(pen,22,12,34,12);g.DrawLine(pen,22,36,34,36);g.DrawLine(pen,11,24,26,24);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(194,237,131)),32,20.5f,7,7);
                    surface.Save(m,ImageFormat.Png);
                    file.Write((byte)n);file.Write((byte)n);file.Write((ushort)0);
                    file.Write((ushort)1);file.Write((ushort)32);
                    file.Write((int)m.Length);file.Write(pos);
                    var old=file.BaseStream.Position;
                    file.BaseStream.Position=pos;file.Write(m.ToArray());
                    file.BaseStream.Position=old;pos+=(int)m.Length;
                }
            }
        }
    }
}

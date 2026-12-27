using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
class IconMaker {
 static void Main(){
  var sizes=new[]{16,20,24,32,40,48,64,128,256};
  using(var w=new BinaryWriter(File.Create("ImageViewer.ico"))){
   w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
   int offset=6+16*sizes.Length;
   foreach(int n in sizes){
    using(var b=new Bitmap(n,n))using(var g=Graphics.FromImage(b))using(var m=new MemoryStream()){
     g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/256f,n/256f);
     var p=new GraphicsPath();
     p.AddArc(8,8,100,100,180,90);p.AddArc(148,8,100,100,270,90);p.AddArc(148,148,100,100,0,90);p.AddArc(8,148,100,100,90,90);p.CloseFigure();
     using(var brush=new LinearGradientBrush(new Point(40,10),new Point(200,250),Color.FromArgb(29,67,116),Color.FromArgb(10,21,50)))g.FillPath(brush,p);
     g.FillEllipse(Brushes.Gold,151,48,50,50);
     g.FillPolygon(Brushes.Turquoise,new[]{new Point(30,191),new Point(101,77),new Point(177,191)});
     g.FillPolygon(Brushes.White,new[]{new Point(87,191),new Point(164,113),new Point(226,191)});
     b.Save(m,ImageFormat.Png);
     w.Write((byte)n);w.Write((byte)n);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write((int)m.Length);w.Write(offset);
     long back=w.BaseStream.Position;w.BaseStream.Position=offset;w.Write(m.ToArray());offset+=(int)m.Length;w.BaseStream.Position=back;
    }
   }
  }
 }
}

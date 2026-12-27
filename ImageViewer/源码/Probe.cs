using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
class Probe {
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rectangle r);
 [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32")] static extern bool PostMessage(IntPtr h,int msg,int k,int l);
 [DllImport("user32")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
 [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 static void Main(string[] args){
 SetProcessDPIAware();
 var dir=Path.GetFullPath("构建/sample 空格");Directory.CreateDirectory(dir);
 string file=dir+"/照片 5.jpg";
 if(!File.Exists(file))using(var b=new Bitmap(4000,3000))using(var g=Graphics.FromImage(b)){
 var rand=new Random(7);
 for(int i=0;i<80000;i++)using(var brush=new SolidBrush(Color.FromArgb(rand.Next(16777216))))g.FillRectangle(brush,rand.Next(4000),rand.Next(3000),20,30);
 g.FillRectangle(Brushes.Magenta,900,500,2200,2000);
 b.Save(file,System.Drawing.Imaging.ImageFormat.Jpeg);
 for(int i=1;i<=14;i++)if(i!=5)File.Copy(file,dir+"/照片 "+i+".jpg");
 }
 Environment.SetEnvironmentVariable("MEDIA_MANAGER_DATA",Path.GetFullPath("构建/old"));
 Environment.SetEnvironmentVariable("MM_WINDOW_TEST","1");
 Environment.SetEnvironmentVariable("MM_PLACEMENT_TEST","normal");
 Environment.SetEnvironmentVariable("IV_PROFILE",Path.GetFullPath("构建/check103"));
 using(var px=new Bitmap(1,1))using(var gr=Graphics.FromImage(px))
 foreach(string exe in args){
 var sw=Stopwatch.StartNew();
 using(var p=Process.Start(new ProcessStartInfo(exe,(exe.EndsWith("ImageViewer.exe")?"--once ":"")+"\""+file+"\""){UseShellExecute=false})){
 IntPtr h=IntPtr.Zero;long found=-1;
 while(!p.HasExited&&sw.ElapsedMilliseconds<12000){
 if(h==IntPtr.Zero){p.Refresh();h=p.MainWindowHandle;if(h!=IntPtr.Zero){SetForegroundWindow(h);SetWindowPos(h,new IntPtr(-1),0,0,0,0,3);}}
 Rectangle r;
 if(h!=IntPtr.Zero&&GetWindowRect(h,out r)){
 gr.CopyFromScreen((r.X+r.Width)/2,(r.Y+r.Height)/2,0,0,px.Size);
 var col=px.GetPixel(0,0);
 if(col.R>230&&col.G<25&&col.B>230){
 if(found<0)found=sw.ElapsedMilliseconds;
 if(exe.EndsWith("ImageViewer.exe"))break;
 gr.CopyFromScreen((r.X+r.Width)/2+20,r.Y+65,0,0,px.Size);var head=px.GetPixel(0,0);
 if(Math.Abs(head.R-34)<2&&Math.Abs(head.G-34)<2){Console.WriteLine("header "+sw.ElapsedMilliseconds);break;}
 }
 }
 Thread.Sleep(4);
 }
 Console.WriteLine(Path.GetFileName(exe)+" "+found+" ms");
 if(h!=IntPtr.Zero){Thread.Sleep(exe.EndsWith("ImageViewer.exe")?1450:650);Rectangle rect;GetWindowRect(h,out rect);using(var shot=new Bitmap(rect.Width-rect.X,rect.Height-rect.Y))using(var g=Graphics.FromImage(shot)){var dc=g.GetHdc();PrintWindow(h,dc,2);g.ReleaseHdc(dc);shot.Save("构建/"+Path.GetFileName(exe)+".png");}}
 if(exe.EndsWith("ImageViewer.exe")&&h!=IntPtr.Zero){PostMessage(h,16,0,0);}
 if(!p.WaitForExit(14000))return;
 Thread.Sleep(350);
 }
 }
 }
}






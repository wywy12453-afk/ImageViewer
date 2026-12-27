using System;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.IO;
class ShadeProbe{
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint flags);
 [STAThread] static void Main(string[] args){
 SetProcessDPIAware();
 var screen=Screen.PrimaryScreen.Bounds;
 Environment.SetEnvironmentVariable("IV_PROFILE",Path.GetFullPath("构建/shade"));
 using(var bg=new Form{StartPosition=FormStartPosition.Manual,Bounds=screen,FormBorderStyle=FormBorderStyle.None,BackColor=Color.FromArgb(70,150,220),TopMost=true})
 using(var line=new Bitmap(screen.Width,1))using(var g=Graphics.FromImage(line)){
 bg.Bounds=screen;bg.Show();bg.Refresh();
 foreach(var exe in args){
 Application.DoEvents();Thread.Sleep(250);
 var sw=Stopwatch.StartNew();
 using(var p=Process.Start(new ProcessStartInfo(exe,"--once \""+Path.GetFullPath("构建/sample 空格/照片 5.jpg")+"\""){UseShellExecute=false})){
 string last="";bool raised=false;int count=0;
 while(sw.ElapsedMilliseconds<2700&&!p.HasExited){
 Application.DoEvents();
 if(!raised){p.Refresh();var h=p.MainWindowHandle;if(h!=IntPtr.Zero)raised=SetWindowPos(h,new IntPtr(-1),0,0,0,0,3);}
 g.CopyFromScreen(0,screen.Height/2,0,0,line.Size);
 string state=line.GetPixel(100,0).Name+" "+line.GetPixel(screen.Width-101,0).Name+" "+line.GetPixel(screen.Width/2,0).Name;
 if(state!=last){Console.WriteLine(sw.ElapsedMilliseconds+" "+state);last=state;}
 count++;Thread.Sleep(2);
 }
 Console.WriteLine(exe+" samples "+count);
 p.Refresh();if(!p.HasExited)p.CloseMainWindow();p.WaitForExit(4000);
 }
 }
 }
 }
}


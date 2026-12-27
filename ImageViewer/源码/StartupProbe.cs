using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

class StartupProbe {
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32")] static extern bool PostMessage(IntPtr h,int msg,int k,int l);
 [DllImport("user32")] static extern bool IsWindow(IntPtr h);
 [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32")] static extern bool EnumWindows(EnumProc cb,IntPtr data);
 [DllImport("user32")] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int len);
 delegate bool EnumProc(IntPtr h,IntPtr param);
 static IntPtr Window(int owner,string name){
   IntPtr result=IntPtr.Zero;
   EnumWindows((h,p)=>{
    int pid;GetWindowThreadProcessId(h,out pid);
    if(pid==owner&&IsWindowVisible(h)){
      var title=new System.Text.StringBuilder(512);GetWindowText(h,title,512);
      if(title.ToString()==name){result=h;return false;}
    }return true;
   },IntPtr.Zero);
   return result;
 }
 static Process Launch(string exe,string args){
   return Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false});
 }
 static void Pause(int ms){
   var s=Stopwatch.StartNew();while(s.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(4);}
 }
 [STAThread] static int Main(string[] a){
   SetProcessDPIAware();
   var exe=Path.GetFullPath(a[0]);
   var files=Directory.GetFiles(a[1],"*.jpg").OrderBy(p=>new FileInfo(p).Length).ToArray();
   bool hot=a[2]=="hot",first=a[2]=="first";
   if(!hot&&!first&&FileVersionInfo.GetVersionInfo(exe).FileMinorPart>=7)throw new ArgumentException("Use first or hot for resident builds.");
   bool quick=a.Length>4&&a[4]=="quick";
   var profile=Path.GetFullPath(quick?"构建/快速验证/profile":"构建/Speed-"+Guid.NewGuid());
   Directory.CreateDirectory(profile);
   Environment.SetEnvironmentVariable("IV_PROFILE",profile);
   var screen=Screen.PrimaryScreen.Bounds;
   int w=screen.Width,h=screen.Height;
   using(var bg=new Form{StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,Bounds=screen,BackColor=Color.FromArgb(70,150,220),TopMost=true})
   using(var display=Graphics.FromHwnd(IntPtr.Zero))using(var line=new Bitmap(w,1))using(var g=Graphics.FromImage(line)){
    bg.Show();bg.Refresh();Pause(250);
    Process server=null;int failed=0;
    try{
     if(hot){
       server=Launch(exe,"--resident");Pause(2200);
       if(server.HasExited)throw new Exception("Resident failed");
     }
     int[] indexes={files.Length/2,0,files.Length-1,files.Length/4,files.Length*3/4,files.Length/2};
     foreach(int i in indexes.Take(a.Length>3?int.Parse(a[3]):6)){
       var path=files[i];var name=Path.GetFileName(path);
       // Reference a narrow row of the decoded file. No image content is written or logged.
       var read=Stopwatch.StartNew();var bytes=File.ReadAllBytes(path);double io=read.Elapsed.TotalMilliseconds;
       read.Restart();
       Color[] target=new Color[49];
       using(var stream=new MemoryStream(bytes))using(var pic=Image.FromStream(stream,false,false))using(var b=new Bitmap(pic)){
         double dpi=display.DpiX/96.0;
         double scale=Math.Min((w-20*dpi)/b.Width,(h-104*dpi)/b.Height);
         for(int j=0;j<target.Length;j++){
           var c=b.GetPixel(b.Width/2+(int)((j-24)*w/96.0/scale),b.Height/2+(int)(42*dpi/scale));
           target[j]=c;
         }
       }
       double decode=read.Elapsed.TotalMilliseconds;
       long shade=-1,photo=-1,toolbar=-1;IntPtr handle=IntPtr.Zero;
       var ticks=Stopwatch.GetTimestamp();var sw=Stopwatch.StartNew();
       using(var p=Launch(exe,"\""+path+"\"")){
        if(first){server=Process.GetProcessById(p.Id);hot=true;first=false;}
        int owner=hot?server.Id:p.Id;
        while(sw.ElapsedMilliseconds<6000){
          Application.DoEvents();
          if(handle==IntPtr.Zero){
            handle=Window(owner,name);
            if(handle!=IntPtr.Zero)SetWindowPos(handle,new IntPtr(-1),0,0,0,0,3);
          }
          g.CopyFromScreen(0,h/2,0,0,line.Size);
          Color edge=line.GetPixel(80,0);
          if(shade<0&&Math.Abs(edge.B-132)<6&&Math.Abs(edge.R-42)<6)shade=sw.ElapsedMilliseconds;
          if(photo<0&&handle!=IntPtr.Zero&&shade>=0){
            int score=0;
            for(int j=0;j<target.Length;j++){
              var c=line.GetPixel(w/2+(int)((j-24)*w/96.0),0);
              var t=target[j];if(Math.Abs(c.R-t.R)+Math.Abs(c.G-t.G)+Math.Abs(c.B-t.B)<95)score++;
            }
            if(score>=28)photo=sw.ElapsedMilliseconds;
          }
          if(photo>=0&&sw.ElapsedMilliseconds-photo>(quick?4000:1400))break;
          if(photo>=0){
            g.CopyFromScreen(w/2-100,h-(int)(36*display.DpiX/96),0,0,new Size(200,1));
            int dark=0;
            for(int q=0;q<200;q+=5){var c=line.GetPixel(q,0);
             if(c.R<75&&c.B<80&&c.B>5)dark++;
            }
            if(dark>=12){toolbar=sw.ElapsedMilliseconds;break;}
          }
          Thread.Sleep(2);
        }
        Console.WriteLine("sample {0} read {1:F2} decode {2:F1} dim {3} image {4} toolbar {5}",i,io,decode,shade,photo,toolbar);
        var log=Environment.GetEnvironmentVariable("IV_PROBE_TIMES");
        if(log!=null)foreach(string s in File.ReadAllLines(log)){
         var pair=s.Split(' ');long delta=long.Parse(pair[0])-ticks;if(delta>=-300*Stopwatch.Frequency/1000)Console.WriteLine(pair[1]+" "+delta*1000/Stopwatch.Frequency);
        }
        if(photo<0||shade<0||(quick&&toolbar<0))failed++;
        if(handle!=IntPtr.Zero)PostMessage(handle,16,0,0);
        if(!hot&&!p.WaitForExit(4000))return 3;
        for(int j=0;j<100&&IsWindow(handle);j++)Pause(20);
        if(quick&&File.Exists(Path.Combine(profile,"last-close.txt")))Console.WriteLine(File.ReadAllText(Path.Combine(profile,"last-close.txt")));
        Pause(quick?320:hot?1000:300);
       }
     }
     if(hot){server.Refresh();Console.WriteLine("idle host private MiB "+server.PrivateMemorySize64/1048576);}
    }finally{
     if(server!=null&&!server.HasExited){
       using(var q=Launch(exe,"--stop-resident"))q.WaitForExit(3000);
       if(!server.WaitForExit(4000))Console.WriteLine("Failed to stop test resident");
     }
    }
    return failed;
   }
 }
}





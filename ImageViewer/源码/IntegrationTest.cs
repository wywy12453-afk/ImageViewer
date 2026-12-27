using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Drawing;
class IntegrationTest {

 static int Main(string[] args){
  string dir=Path.GetFullPath("构建/自测/"+Guid.NewGuid());
  Directory.CreateDirectory(dir);
  File.Copy("源码/Check.js",Path.Combine(dir,"Check.js"));
  Environment.SetEnvironmentVariable("IV_PROFILE",dir);
  Environment.SetEnvironmentVariable("TEMP",dir);
  string[] files=Array.ConvertAll(new[]{"12","5","1"},n=>"构建/sample 空格/照片 "+n+".jpg");
  bool zoom=args.Length>0&&args[0]=="zoom";
  bool blank=args.Length>0&&args[0]=="blank";
  bool early=args.Length>0&&args[0]=="early";
  bool limit=args.Length>0&&args[0]=="limit";
  bool low=args.Length>0&&args[0]=="low";
  if(low){
    files[1]=Path.Combine(dir,"test.jpg");
    File.Copy("构建/sample 空格/照片 5.jpg",files[1]);
    File.WriteAllText(Path.Combine(dir,"memory.txt"),"1000000000");
    File.WriteAllText(Path.Combine(dir,"Check.js"),"setTimeout(()=>send(photo.image&&limitMiB===953&&pressure>=2?'CHECK LOW PASS':'CHECK LOW ERROR'),800)");
  }
  if(blank||early||limit){
   Console.WriteLine(dir);
   if(early)File.WriteAllText(Path.Combine(dir,"early-tap"),"");
   File.WriteAllText(Path.Combine(dir,"Check.js"),blank?"send('test-blank')":limit?"send('test-limit')":
    "setTimeout(()=>send(!floating&&photo.image&&innerWidth<screen.width?'CHECK EARLY PASS':'CHECK EARLY FAIL'),450)");
  }
  if(zoom){
   files[1]=Path.Combine(dir,"bars.jpg");
   using(var b=new Bitmap(5304,7952))using(var g=Graphics.FromImage(b)){
    g.Clear(Color.FromArgb(19,27,39));
    g.FillRectangle(Brushes.Lime,1326,0,2652,b.Height);
    b.Save(files[1],System.Drawing.Imaging.ImageFormat.Jpeg);
   }
   File.WriteAllText(Path.Combine(dir,"Check.js"),"setTimeout(()=>send('test-zoom'),320)");
   Console.WriteLine(dir);
  }
  bool escape=args.Length>0&&(args[0]=="esc-window"||args[0]=="esc-float");
  if(escape){
    bool overlay=args[0]=="esc-float";
    File.WriteAllText(Path.Combine(dir,"Check.js"),
      "if(floating==="+(overlay?"true":"false")+" && photo.image){send('CHECK ESC');document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',cancelable:true}));}");
  }
  bool corner=args.Length>0&&args[0]=="corner";
  if(corner){
   File.Copy("源码/Corner.js",Path.Combine(dir,"Check.js"),true);
   Console.WriteLine(dir);
  }
  bool rapid=args.Length>0&&args[0]=="rapid";
  if(rapid){
    files=new string[48];
    for(int i=0;i<files.Length;i++){
      files[i]=Path.Combine(dir,"test"+i+".jpg");
      File.Copy("构建/sample 空格/照片 "+(i%14+1)+".jpg",files[i]);
    }
  }
  bool carousel=args.Length>0&&args[0]=="carousel";
  if(carousel){
    File.Copy("源码/Carousel.js",Path.Combine(dir,"Check.js"),true);
    Console.WriteLine(dir);
    files=new string[21];
    for(int i=0;i<files.Length;i++){
      files[i]=Path.Combine(dir,"slide-"+i+".jpg");
      int width=i%4==0?920:480;
      using(var b=new Bitmap(width,720))using(var g=Graphics.FromImage(b))
      using(var font=new Font("Segoe UI",130,FontStyle.Bold))
      using(var fill=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,width,720),
          Color.FromArgb(45+(i*23)%175,65+(i*37)%140,110+(i*53)%135),Color.FromArgb(25,42,70),60f)){
        g.FillRectangle(fill,0,0,width,720);
        g.DrawString((i+1).ToString("00"),font,Brushes.White,new RectangleF(0,0,width,720),new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center});
        b.Save(files[i],System.Drawing.Imaging.ImageFormat.Jpeg);
      }
    }
  }
  var client=new ImageViewerClient("构建/自测/ImageViewer.exe");
  using(var p=args.Length>0&&!rapid&&!carousel&&args[0]!="esc-window"?client.Open(files[1]):client.ShowList(files,carousel?10:1)){
   var result=Path.Combine(dir,"result.txt");
   for(int i=0;i<300&&!File.Exists(result)&&!p.HasExited;i++)Thread.Sleep(100);
   if((escape||corner)&&p.WaitForExit(3000)){
     bool pass=p.ExitCode==0&&File.Exists(result)&&File.ReadAllText(result)==(corner?"CHECK CORNER":"CHECK ESC");
     Console.WriteLine(args[0]+" "+pass);return pass?0:1;
   }
   p.Refresh();if(!p.HasExited)p.CloseMainWindow();p.WaitForExit(5000);
   if(escape||corner)return 1;
   if(!File.Exists(result))return 2;
   if(low){Console.WriteLine(File.ReadAllText(result));return File.ReadAllText(result)=="CHECK LOW PASS"?0:1;}
   if(blank||early||limit){
     var outcome=File.ReadAllText(result);
     Console.WriteLine(outcome);
     if(limit&&outcome=="CHECK LIMIT PASS"){
       Thread.Sleep(750);
       File.WriteAllText(Path.Combine(dir,"Check.js"),"send('CHECK RESTORE '+limitMiB)");
       File.WriteAllText(result,"");
       using(var q=client.Open(files[1])){
         for(int i=0;i<100&&new FileInfo(result).Length==0&&!q.HasExited;i++)Thread.Sleep(100);
         q.Refresh();if(!q.HasExited)q.CloseMainWindow();q.WaitForExit(3000);
         Console.WriteLine(File.ReadAllText(result));
         if(File.ReadAllText(result)!="CHECK RESTORE "+(18250000000L>>20))return 3;
       }
     }
     return outcome=="CHECK "+args[0].ToUpperInvariant()+" PASS"?0:1;
   }
   if(zoom){Console.WriteLine(File.ReadAllText(result));return File.ReadAllText(result).StartsWith("CHECK ZOOM PASS")?0:1;}
   Console.WriteLine(File.ReadAllText(result));return File.ReadAllText(result)==(carousel?"CHECK CAROUSEL PASS":rapid?"CHECK RAPID PASS":args.Length>0?"CHECK SINGLE PASS":"CHECK PASS")?0:1;
  }
 }
}






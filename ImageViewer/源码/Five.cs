#if CHECK
using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

partial class Viewer{
    sealed class RowSample{public double time;public byte[] rgb;}
    static byte[] PixelBand(Graphics g,Bitmap band,Rectangle r){
        var data=new byte[96*3];
        g.CopyFromScreen(r.Left+r.Width/2-band.Width/2,r.Top+r.Height*47/100,0,0,band.Size);
        for(int k=0;k<96;k++){
            var c=band.GetPixel(k*band.Width/96,0);
            data[3*k]=c.R;data[3*k+1]=c.G;data[3*k+2]=c.B;
        }
        return data;
    }
    static double Diff(byte[] a,byte[] b){
        double sum=0;
        for(int i=0;i<a.Length;i++)sum+=Math.Abs(a[i]-b[i]);
        return sum/a.Length;
    }
    async void Five(CoreWebView2 web){
        string file=Path.Combine(profile,"trace.txt");
        try{
            Rectangle r=Bounds;
            int n=paths.Length-1;
            var references=new byte[n+1][];
            for(int pass=0;pass<2;pass++){
                if(pass==1)await Task.Delay(2300);
                int count=2*n;
                var events=new double[count];
                var rows=new List<RowSample>();
                byte[] initial;
                using(var band=new Bitmap(Math.Min(1100,r.Width/3),1))using(var g=Graphics.FromImage(band))initial=PixelBand(g,band,r);
                var sw=Stopwatch.StartNew();
                var samples=Task.Run(()=>{
                    using(var b=new Bitmap(Math.Min(1100,r.Width/3),1))using(var g=Graphics.FromImage(b)){
                        while(sw.ElapsedMilliseconds<count*200+100&&!closing){
                            var rgb=PixelBand(g,b,r);
                            rows.Add(new RowSample{rgb=rgb,time=sw.Elapsed.TotalMilliseconds});
                            Thread.Sleep(3);
                        }
                    }
                });
                for(int i=0;i<count;i++){
                    int delay=(int)(i*200-sw.Elapsed.TotalMilliseconds);
                    if(delay>0)await Task.Delay(delay);
                    if(closing)return;
                    events[i]=sw.Elapsed.TotalMilliseconds;
                    await web.ExecuteScriptAsync("turn("+(i<n?1:-1)+")");
                }
                await samples;
                await Task.Delay(400);
                var mem=ViewerMemory.UsageMiB();
                File.AppendAllText(file,"PASS "+pass+" private/peak/count "+string.Join(",",mem)+"\r\n");
                for(int i=0;i<count;i++){
                    int page=i<n?i+1:count-i-1;
                    var start=events[i];
                    var stop=i+1<count?events[i+1]:start+200;
                    var last=rows.FindLast(item=>item.time<stop);
                    if(last==null)continue;
                    if(pass==1)references[page]=last.rgb;
                    var change=-1.0;int seen=0;
                    foreach(var s in rows){
                        if(s.time<start||s.time>=stop)continue;
                        if(Diff(s.rgb,last.rgb)<1.8){if(change<0)change=s.time-start;seen++;}
                        else {change=-1;seen=0;}
                    }
                    var before=rows.FindLast(item=>item.time<start);
                    File.AppendAllText(file,string.Format("{0} {1} start={2:0} stable={3:0} changed={4:0} samples={5}\r\n",
                      i,page,start,change,Diff(before==null?initial:before.rgb,last.rgb),seen));
                }
                File.AppendAllText(file,await web.ExecuteScriptAsync("summary()")+"\r\n");
                if(pass==0)firstRound=new Tuple<double[],List<RowSample>>(events,rows);
                else{
                    int matched=0;
                    for(int i=0;i<count;i++){
                        int page=i<n?i+1:count-i-1;
                        var stop=i+1<count?firstRound.Item1[i+1]:firstRound.Item1[i]+200;
                        var last=firstRound.Item2.FindLast(item=>item.time<stop);
                        if(last!=null&&Diff(last.rgb,references[page])<2)matched++;
                    }
                    File.AppendAllText(file,"first matched "+matched+" / "+count+"\r\n");
                    firstRound=null;
                }
            }
            File.AppendAllText(file,await web.ExecuteScriptAsync("inspectZoom()")+"\r\n");
            Close();
        }catch(Exception ex){File.AppendAllText(file,ex.GetType().Name);if(!closing)Close();}
    }
    Tuple<double[],List<RowSample>> firstRound;
}
#endif


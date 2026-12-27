#if CHECK
using System;
using System.IO;
using System.Drawing;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
partial class Viewer{
    async Task WaitForMode(CoreWebView2 web,bool overlay){
        for(int i=0;i<60;i++){
            if(floating==overlay&&await web.ExecuteScriptAsync(overlay?
                "floating&&innerWidth===screen.width&&photo.fit":
                "!floating&&innerWidth<screen.width&&!!photo.image")=="true")return;
            await Task.Delay(20);
        }
        throw new Exception("mode "+overlay);
    }
    async void BlankCheck(CoreWebView2 web){
        int round=0;
        var output=Path.Combine(profile,"result.txt");
        try{
            for(;round<20;round++){
                if(round>0)await web.ExecuteScriptAsync("toggleFloat()");
                await WaitForMode(web,true);
                int x=int.Parse(await web.ExecuteScriptAsync("Math.ceil(photo.surface.getBoundingClientRect().right)"))+1+round%11;
                int y=int.Parse(await web.ExecuteScriptAsync("Math.floor(innerHeight/2)"))+(round%5-2)*2;
                string point=x+","+y;
                if(await web.ExecuteScriptAsync("document.elementFromPoint("+point+")===photoStage")!="true")throw new Exception("not blank "+point);
                if(round==19)testHidden=true;
                foreach(string evt in new[]{"mousePressed","mouseReleased"}){
                    await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\""+evt+"\",\"x\":"+x+",\"y\":"+y+",\"button\":\"left\",\"clickCount\":1}");
                }
                await WaitForMode(web,false);
                if(!restored||closing||FormBorderStyle!=System.Windows.Forms.FormBorderStyle.Sizable||!IsWindowVisible(Handle))throw new Exception("restore");
                await Task.Delay(55);
            }
            if(!correctedHidden||!IsWindowVisible(Handle))throw new Exception("hidden window recovery");
            await web.ExecuteScriptAsync("$('photoViewer').close()");
            await Task.Delay(150);
            if(closing||await web.ExecuteScriptAsync("$('photoViewer').open&&!!photo.image")!="true")throw new Exception("unexpected close");
            File.WriteAllText(output,"CHECK BLANK PASS");
        }catch(Exception e){File.WriteAllText(output,"ERROR "+round+" "+e.Message);}
    }
    async void LimitCheck(CoreWebView2 web){
        var output=Path.Combine(profile,"result.txt");
        try{
            if(ViewerMemory.CapGB()!=8M)throw new Exception("default");
            using(var d=new MemorySettings()){
                d.TopMost=true;d.Show(this);await Task.Delay(250);
                d.input.Text="18.25";
                if(d.bar.Value!=18.25M||!d.save.Enabled)throw new Exception("input");
                await Task.Delay(130);
                using(var b=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){
                    using(var g=Graphics.FromImage(b))g.CopyFromScreen(d.PointToScreen(Point.Empty),Point.Empty,b.Size);
                    b.Save(Path.Combine(profile,"settings.png"));
                }
                d.input.Text="128";
                if(!d.save.Enabled||d.bar.Value!=128M)throw new Exception("expand");
                d.input.Text="0";
                if(d.save.Enabled)throw new Exception("range");
                d.reset.PerformClick();
                if(d.bar.Value!=8||!d.save.Enabled)throw new Exception("reset");
                d.bar.Focus();
                SendMessage(d.bar.Handle,0x201,new IntPtr(1),new IntPtr((12<<16)+d.bar.Width-2));
                SendMessage(d.bar.Handle,0x202,IntPtr.Zero,new IntPtr((12<<16)+d.bar.Width-2));
                if(d.input.Text!="64")throw new Exception("slider "+d.input.Text);
                d.input.Text="18.25";d.save.PerformClick();
                if(d.DialogResult!=System.Windows.Forms.DialogResult.OK)throw new Exception("save");
            }
            await Task.Delay(900);
            var state=await web.ExecuteScriptAsync("limitMiB===Math.floor(18.25e9/1048576)&&aheadBudget()>8*1024*1024*1024&&!!photo.image");
            if(ViewerMemory.CapGB()!=18.25M||state!="true")throw new Exception("cap "+state+" "+ViewerMemory.CapGB());
            ViewerMemory.Save(2M);
            await Task.Delay(900);
            if(ViewerMemory.CapGB()!=2M||await web.ExecuteScriptAsync("limitMiB===1907&&aheadBudget()<900*1024*1024")!="true")throw new Exception("lower");
            ViewerMemory.Save(128M);
            if(ViewerMemory.CapGB()!=128M)throw new Exception("128");
            ViewerMemory.Save(18.25M);
            await web.ExecuteScriptAsync("document.dispatchEvent(new KeyboardEvent('keydown',{ctrlKey:true,key:',',code:'Comma'}))");
            for(int i=0;i<40&&settings==null;i++)await Task.Delay(40);
            var opened=settings as MemorySettings;
            if(opened==null)throw new Exception("shortcut");
            var displayed=opened.input.Text;
            opened.Close();
            if(displayed!="18.25")throw new Exception("reopen "+displayed);
            File.WriteAllText(output,"CHECK LIMIT PASS");
        }catch(Exception e){File.WriteAllText(output,"ERROR "+e.Message);}
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l);
    static int BarWidth(Bitmap band,Graphics g,Rectangle r){
        g.CopyFromScreen(r.Left+r.Width/2,r.Top+r.Height/2,0,0,band.Size);
        int lo=0,hi=band.Width;
        while(lo<hi){
            int k=(lo+hi)/2;var c=band.GetPixel(k,0);
            if(c.G>165&&c.R<80)lo=k+1;else hi=k;
        }
        return lo;
    }
    async void ZoomCheck(CoreWebView2 web){
        string output=Path.Combine(profile,"result.txt");
        try{
            var r=Bounds;
            var log="";
            var begin=0;var end=0;var steps=0;var lost=0;
            var sw=new Stopwatch();
            var ready=new TaskCompletionSource<bool>();
            var sample=Task.Run(()=>{
                using(var b=new Bitmap(r.Width/2,1))using(var g=Graphics.FromImage(b)){
                    begin=end=BarWidth(b,g,r);
                    sw.Start();ready.SetResult(true);
                    while(sw.ElapsedMilliseconds<1000){
                        var x=BarWidth(b,g,r);
                        if(x!=end){
                            log+=" "+sw.ElapsedMilliseconds+"ms/"+x;
                            if(x<begin-1)lost++;
                            if(x>end+1)steps++;
                            end=x;
                        }
                        System.Threading.Thread.Sleep(2);
                    }
                }
            });
            await Task.WhenAny(ready.Task,sample);
            foreach(string type in new[]{"rawKeyDown","keyUp"})
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\""+type+"\",\"key\":\"ArrowUp\",\"code\":\"ArrowUp\",\"windowsVirtualKeyCode\":38}");
            await sample;
            var state=await web.ExecuteScriptAsync("[photo.scale,photo.surface.tagName,photo.fit,photo.heldKey]");
            bool pass=steps>=3&&begin>0&&lost==0&&Math.Abs(end-begin*1.25)<3;
            File.WriteAllText(output,"CHECK ZOOM "+(pass?"PASS":"FAIL")+" initial="+begin+" steps="+steps+" lost="+lost+" "+state+log);
        }catch(Exception e){File.WriteAllText(output,"ERROR "+e.Message);}
    }
}
#endif

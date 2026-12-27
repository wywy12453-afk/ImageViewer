using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:System.Reflection.AssemblyVersion("1.12.1.0")]
[assembly:System.Reflection.AssemblyProduct("ImageViewer")]
[assembly:System.Reflection.AssemblyDescription("ImageViewer 快速看图")]
// Send only a path, never a command line or a file's contents.
static class Entry {
    [Conditional("TIMINGS")]
    internal static void Mark(string name){
        // A probe build may record stage durations without logging file names.
#if TIMINGS
        string log=Environment.GetEnvironmentVariable("IV_PROBE_TIMES");
        if(log!=null)try{File.AppendAllText(log,Stopwatch.GetTimestamp()+" "+name+"\r\n");}catch{}
#endif
    }
    const int COPYDATA=0x4a;
    const int Open=0x495631, Quit=0x495632, Reload=0x495633;
    static Mutex host;
    internal static void ReleaseHost(){if(host!=null){host.Dispose();host=null;}}
    internal static bool Running(){return Send(null,false);}
    internal static void RefreshCache(){Send(null,false,true);}
    internal static void SetBackground(bool start){
        if(!start){
            if(!Send(null,true)&&Running())throw new IOException("后台未响应，请稍后再试。");
            return;
        }
        if(!Running())using(Process.Start(new ProcessStartInfo(Exe,"--resident"){UseShellExecute=false})){}
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Data {public IntPtr tag;public int size;public IntPtr buffer;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr root,IntPtr after,string cls,string name);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,int id,IntPtr w,ref Data data,int flags,int ms,out IntPtr result);
    internal static readonly string Exe=System.Reflection.Assembly.GetEntryAssembly().Location;
    internal static readonly string Name="ImageViewer.Start.17|"+Exe+"|"+Environment.GetEnvironmentVariable("IV_PROFILE");
    static bool Send(string path,bool quit,bool reload=false){
        var hwnd=FindWindowEx(new IntPtr(-3),IntPtr.Zero,null,Name);
        if(hwnd==IntPtr.Zero)return false;
        int pid;GetWindowThreadProcessId(hwnd,out pid);
        try{
            using(var p=Process.GetProcessById(pid))
                if(!string.Equals(p.MainModule.FileName,Exe,StringComparison.OrdinalIgnoreCase))return false;
        }catch{return false;}
        if(path==null&&!quit&&!reload)return true;
        Mark("peer");if(path!=null)AllowSetForegroundWindow(pid);
        Data packet=new Data{tag=(IntPtr)(reload?Reload:quit?Quit:Open),size=path==null?0:2*(path.Length+1),
                             buffer=path==null?IntPtr.Zero:Marshal.StringToHGlobalUni(path)};
        try{
            IntPtr reply;
            return SendMessageTimeout(hwnd,COPYDATA,IntPtr.Zero,ref packet,0x22,1200,out reply)!=IntPtr.Zero&&reply==(IntPtr)1;
        }finally{if(packet.buffer!=IntPtr.Zero)Marshal.FreeHGlobal(packet.buffer);}
    }
    internal static void Run(string[] args){
        try{
            Mark("main");
            bool only=args.Length==1;
#if CHECK
            if(only&&args[0]=="--quick"){Viewer.QuickSettings();return;}
#endif
            if(only&&(args[0]=="--memory"||args[0]=="--settings")){ViewerMemory.Join(false);Viewer.MemoryDialog();return;}
            bool resident=only&&args[0]=="--resident";
            bool quit=only&&args[0]=="--stop-resident";
            bool single=only&&!args[0].StartsWith("--");
#if CHECK
            single=false;
#endif
            if(single||resident||quit){
                var file=single?Path.GetFullPath(args[0]):null;
                if(Send(file,quit)||quit)return;
                if(resident||Viewer.CanUseResident(file)){
                    bool created;
                    string key=@"Local\ImageViewer.Warm."+Name.ToUpperInvariant().GetHashCode().ToString("X8");
                    using(var guard=new Mutex(false,key,out created)){
                        if(created){host=guard;ViewerMemory.Join();Bundle.Prepare();Viewer.RunBackground(file);return;}
                        for(int n=0;n<20;n++){Thread.Sleep(25);if(Send(file,false))return;}
                    }
                }
                if(resident)return;
            }
            if(args.Length==2&&args[0]=="--once")args=new[]{args[1]};
            ViewerMemory.Join();
            Viewer.RunStandalone(args);
          }catch(Exception e){
#if CHECK
              File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("IV_PROFILE"),"result.txt"),e.ToString());
#else
              MessageBox.Show(e.Message,"ImageViewer");
#endif
              Environment.ExitCode=2;
          }
    }
    internal class Listener:NativeWindow,IDisposable {
        readonly Action<string> open;
        readonly Action stop,reload;
        internal Listener(Action<string> openFile,Action requestStop,Action requestReload){
            open=openFile;stop=requestStop;reload=requestReload;
            CreateHandle(new CreateParams{Caption=Name,Parent=new IntPtr(-3)});
        }
        protected override void WndProc(ref Message m){
            if(m.Msg!=COPYDATA){base.WndProc(ref m);return;}
            m.Result=IntPtr.Zero;
            if(m.LParam==IntPtr.Zero)return;
            var data=(Data)Marshal.PtrToStructure(m.LParam,typeof(Data));
            if(data.tag==(IntPtr)Quit&&data.size==0){m.Result=(IntPtr)1;stop();return;}
            if(data.tag==(IntPtr)Reload&&data.size==0){m.Result=(IntPtr)1;reload();return;}
            if(data.tag!=(IntPtr)Open||data.size<8||data.size>65536||data.size%2!=0||data.buffer==IntPtr.Zero)return;
            var file=Marshal.PtrToStringUni(data.buffer,data.size/2-1);
            if(!Viewer.ValidSingle(file))return;
            open(file);m.Result=(IntPtr)1;
        }
        public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
    }
}

partial class Viewer {
    static string Disabled{get{return Path.Combine(profile,"standalone.flag");}}
    internal static bool ValidSingle(string path){
        try{
            return !string.IsNullOrEmpty(path)&&path.Length>3&&path[1]==':'&&path[2]=='\\'&&!path.Contains('\0')&&
                !path.Substring(2).Contains(':')&&ext.Contains(Path.GetExtension(path).ToLowerInvariant());
        }catch{return false;}
    }
    internal static bool CanUseResident(string file){return ValidSingle(file)&&!File.Exists(Disabled);}
    internal static void RunBackground(string file){
        SetProcessDPIAware();Application.EnableVisualStyles();
        Directory.CreateDirectory(profile);
        if(file==null&&File.Exists(Disabled))File.Delete(Disabled);
        using(var app=new Tray(file))Application.Run(app);
    }
    sealed class Tray:ApplicationContext {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName="ImageViewer.Desktop.Warm";
        static string Command{get{return "\""+Entry.Exe+"\" --resident";}}
        readonly NotifyIcon icon;
        ContextMenuStrip menu;
        readonly Entry.Listener receiver;
        readonly Control queue=new Control();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=100};
        Viewer spare;
        Microsoft.Web.WebView2.WinForms.WebView2 anchor;
        async void KeepRuntime(){
            try{
                anchor=new Microsoft.Web.WebView2.WinForms.WebView2{Size=new Size(1,1)};
                queue.Controls.Add(anchor);
                var handle=anchor.Handle;
                var env=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,CacheLocation.Active);
                if(!stopping)await anchor.EnsureCoreWebView2Async(env);
            }catch{}
        }
        bool stopping,reload;
        int active;
        static bool Auto(){
            using(var k=Registry.CurrentUser.OpenSubKey(RunKey))
                return k!=null&&string.Equals(k.GetValue(RunName) as string,Command,StringComparison.OrdinalIgnoreCase);
        }
        static void ToggleAuto(bool on){
            using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
                string old=k.GetValue(RunName) as string;
                if(old!=null&&!string.Equals(old,Command,StringComparison.OrdinalIgnoreCase)){
                    if(on)throw new Exception("请先从原路径的 ImageViewer 取消登录自启。");
                    return;
                }
                if(on)k.SetValue(RunName,Command);else k.DeleteValue(RunName,false);
            }
        }
        public Tray(string first){
            var handle=queue.Handle;
            receiver=new Entry.Listener(Open,()=>queue.BeginInvoke(new Action(Stop)),()=>queue.BeginInvoke(new Action(CacheChanged)));
            timer.Tick+=(s,e)=>{timer.Stop();if(!stopping&&spare==null&&active==0)Warm();};
            if(first!=null)Open(first);
            icon=new NotifyIcon{Text="ImageViewer · 快速看图",Icon=Icon.ExtractAssociatedIcon(Entry.Exe),Visible=true};
            icon.DoubleClick+=Pick;
            if(first==null)queue.BeginInvoke(new Action(Warm));
            if(first==null)queue.BeginInvoke(new Action(StartIdleServices));
        }
        void StartIdleServices(){
            if(stopping||menu!=null)return;
            BuildMenu();
            KeepRuntime();
        }
        void BuildMenu(){
            if(stopping)return;
            menu=new ContextMenuStrip();
            menu.Items.Add("打开图片…",null,Pick);
            menu.Items.Add("设置…",null,(s,e)=>MemoryDialog());
            menu.Items.Add(new ToolStripSeparator());
            var login=new ToolStripMenuItem("登录 Windows 时启动");
            login.Checked=Auto();
            login.Click+=(s,e)=>{try{ToggleAuto(!Auto());login.Checked=Auto();}catch(Exception ex){MessageBox.Show(ex.Message,"ImageViewer");}};
            menu.Items.Add(login);
            menu.Items.Add("关闭常驻模式",null,(s,e)=>{
                try{ToggleAuto(false);File.WriteAllText(Disabled,"");Stop();}
                catch(Exception ex){MessageBox.Show(ex.Message,"ImageViewer");}
            });
            menu.Items.Add("退出后台",null,(s,e)=>Stop());
            icon.ContextMenuStrip=menu;
        }
        void Warm(){
            if(stopping||spare!=null||active!=0)return;
            var next=new Viewer(null,0,true);
            spare=next;
            next.Prepare();
        }
        void Pick(object sender,EventArgs e){
            using(var dialog=new OpenFileDialog{Filter="图片|"+string.Join(";",ext.Select(x=>"*"+x))})
              if(dialog.ShowDialog()==DialogResult.OK&&!stopping)Open(dialog.FileName);
        }
        void Open(string file){
            if(stopping)return;
            Entry.Mark("received");active++;timer.Stop();
            if(spare!=null&&!Screen.AllScreens.Any(s=>s.Bounds==spare.Bounds)){
                spare.closing=true;spare.Dispose();spare=null;
            }
            var screen=spare==null?Screen.PrimaryScreen.Bounds.Size:spare.ClientSize;
            float dpi;using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96f;
            var decode=System.Threading.Tasks.Task.Run(()=>{try{return ReadyFrame(file,screen,dpi);}catch{return null;}});
            queue.BeginInvoke(new Action(async ()=>{
                var form=spare??new Viewer(null,0,true);
                spare=null;
                Entry.Mark("picked");
                var finished=decode.IsCompleted||await System.Threading.Tasks.Task.WhenAny(decode,System.Threading.Tasks.Task.Delay(250))==decode;
                form.OpenWarm(file,finished?await decode:null);
                Entry.Mark("decoded");
                form.FormClosed+=(s,e)=>{
                    active--;
                    if(active==0){
                        if(stopping)ExitThread();else if(reload)CacheChanged();else timer.Start();
                    }
                };
                Entry.Mark("show");form.Show();Entry.Mark("shown");
                form.Activate();
                if(menu==null)queue.BeginInvoke(new Action(StartIdleServices));
                if(!finished){
                    var late=await decode;
                    if(late!=null){
                        if(form.closing||form.interactive||form.IsDisposed)late.Dispose();
                        else {form.preview=late;form.Invalidate();}
                    }
                }
            }));
        }
        void CacheChanged(){
            if(stopping)return;
            reload=!CacheLocation.Equal(CacheLocation.Active,CacheLocation.Read());
            if(!reload||active>0)return;
            if(settings!=null){settings.FormClosed+=(s,e)=>queue.BeginInvoke(new Action(CacheChanged));return;}
            Stop();
            Entry.SetBackground(true);
        }
        void Stop(){
            if(stopping)return;
            stopping=true;timer.Stop();receiver.Dispose();icon.Visible=false;Entry.ReleaseHost();
            if(spare!=null){spare.closing=true;spare.Dispose();spare=null;}
            if(active==0){
                if(settings!=null)settings.FormClosed+=(s,e)=>queue.BeginInvoke(new Action(ExitThread));
                else ExitThread();
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();receiver.Dispose();if(spare!=null){spare.closing=true;spare.Dispose();}
                icon.Dispose();if(menu!=null)menu.Dispose();queue.Dispose();}
            base.Dispose(disposing);
        }
    }
}








using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Automation;

// Exercise the packaged EXE through Windows with one generated image in a private profile.
class SettingsProbe{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int index);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Box bounds);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int message,int w,int l);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int size);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr data);
    delegate bool EnumProc(IntPtr h,IntPtr param);
    struct Box {public int l,t,r,b;}
    static int pid;
    static IntPtr main;
    static string dir;
    static IntPtr Find(bool dialog){
        IntPtr found=IntPtr.Zero;
        EnumWindows((h,p)=>{
            int owner;GetWindowThreadProcessId(h,out owner);
            if(owner==pid&&IsWindowVisible(h)){
                var title=new StringBuilder(160);GetWindowText(h,title,160);
                if(dialog?title.ToString().EndsWith("设置"):title.ToString()=="sample.jpg"){
                    found=h;return false;
                }
            }
            return true;
        },IntPtr.Zero);
        return found;
    }
    static bool Wait(Func<bool> check,int ms=3500){
        var elapsed=Stopwatch.StartNew();
        while(elapsed.ElapsedMilliseconds<ms){if(check())return true;Thread.Sleep(45);}
        return false;
    }
    static void Confirm(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Foreground(){
        Confirm(Wait(()=>GetForegroundWindow()==main,1500)&&IsWindowVisible(main),"test window not in foreground");
    }
    static System.Windows.Rect Button(string title){
        var condition=new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new PropertyCondition(AutomationElement.NameProperty,title));
        AutomationElement button=null;
        Confirm(Wait(()=>{
            button=AutomationElement.FromHandle(main).FindFirst(TreeScope.Descendants,condition);
            return button!=null&&!button.Current.IsOffscreen;
        }),"not found "+title);
        return button.Current.BoundingRectangle;
    }
    static void Click(System.Windows.Rect bounds){
        Confirm(IsWindowVisible(main),"test window hidden");
        var p=new Point((int)(bounds.X+bounds.Width/2),(int)(bounds.Y+bounds.Height/2));
        IntPtr target=WindowFromPoint(p);
        Confirm(GetAncestor(target,2)==main&&ScreenToClient(target,ref p),"button not on test window");
        int xy=(p.Y<<16)|p.X;
        PostMessage(target,0x200,0,xy);
        PostMessage(target,0x201,1,xy);
        PostMessage(target,0x202,0,xy);
    }
    static void Dialog(string source){
        IntPtr d=IntPtr.Zero;
        Confirm(Wait(()=> (d=Find(true))!=IntPtr.Zero),source+" dialog missing");
        Confirm(Wait(()=>GetAncestor(d,3)==main||GetForegroundWindow()==d),source+" dialog owner");
        Thread.Sleep(120);
        PostMessage(d,0x10,0,0);
        Confirm(Wait(()=>Find(true)==IntPtr.Zero),source+" dialog still open");
        Console.WriteLine(source+" PASS");
    }
    static void TestHead(string mode){
        Thread.Sleep(500);
        var gear=Button("设置");var help=Button("快捷键");
        Confirm(gear.Width>0&&gear.Right<=help.Left&&Math.Abs(gear.Top-help.Top)<2,mode+" button alignment");
        var origin=Point.Empty;Box client;
        GetClientRect(main,out client);ClientToScreen(main,ref origin);
        int width=340,height=mode=="floating"?114:82;
        Confirm(GetAncestor(WindowFromPoint(new Point(origin.X+client.r-50,origin.Y+40)),2)==main,"test head hidden");
        using(var b=new Bitmap(width,height))using(var g=Graphics.FromImage(b)){
            g.CopyFromScreen(origin.X+client.r-width,origin.Y,0,0,b.Size);
            b.Save(Path.Combine(dir,mode+".png"));
        }
        Click(gear);Dialog(mode+" settings");
        Confirm(Button("设置").Equals(gear),"mode changed");
        Click(help);Thread.Sleep(160);Click(help);
    }
    static void Shortcut(){
        Thread.Sleep(200);SetForegroundWindow(main);Foreground();
        keybd_event(0x11,0x1d,0,UIntPtr.Zero);
        try{
            Thread.Sleep(85);
            Confirm(GetForegroundWindow()==main,"focus changed");
            keybd_event(0xbc,0x33,0,UIntPtr.Zero);
            Thread.Sleep(70);
            keybd_event(0xbc,0x33,2,UIntPtr.Zero);
        }finally{keybd_event(0x11,0x1d,2,UIntPtr.Zero);}
        Dialog("Ctrl+,");
    }
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();
        dir=Path.GetFullPath("构建/Settings-"+Guid.NewGuid());
        Directory.CreateDirectory(dir);Console.WriteLine(dir);
        Environment.SetEnvironmentVariable("IV_PROFILE",dir);
        string sample=Path.Combine(dir,"sample.jpg");
        File.Copy("构建/sample 空格/照片 5.jpg",sample);
        string exe=Path.GetFullPath(args[0]);
        bool legacy=args.Length>1&&args[1]=="legacy";
        using(var backdrop=new Form{BackColor=Color.FromArgb(72,87,99),ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,
               StartPosition=FormStartPosition.Manual,Bounds=Screen.PrimaryScreen.Bounds}){
        backdrop.Show();backdrop.Activate();backdrop.Refresh();Application.DoEvents();
        using(var process=Process.Start(new ProcessStartInfo(exe,"--once \""+sample+"\""){UseShellExecute=false})){
            pid=process.Id;
            try{
                Confirm(Wait(()=>(main=Find(false))!=IntPtr.Zero,6000),"viewer missing");
                Thread.Sleep(1100);
                SetWindowPos(main,new IntPtr(-1),0,0,0,0,3);
                SetForegroundWindow(main);Thread.Sleep(180);
                if(!legacy){
                    Box r;GetClientRect(main,out r);
                    if(r.r!=Screen.PrimaryScreen.Bounds.Width){Click(Button("悬浮"));Thread.Sleep(320);main=Find(false);}
                    TestHead("floating");
                    Click(Button("窗口"));Thread.Sleep(350);main=Find(false);
                    TestHead("window");
                    Click(Button("全屏"));Thread.Sleep(350);main=Find(false);
                    TestHead("full");
                    Click(Button("退出全屏"));Thread.Sleep(350);main=Find(false);
                }
                Shortcut();
                return 0;
            }catch(Exception e){Console.WriteLine("ERROR "+e.Message);return 1;}
            finally{
                var d=Find(true);if(d!=IntPtr.Zero)PostMessage(d,0x10,0,0);
                Thread.Sleep(150);
                var m=Find(false);if(m!=IntPtr.Zero)PostMessage(m,0x10,0,0);
                process.WaitForExit(3000);
            }
        }}
    }
}

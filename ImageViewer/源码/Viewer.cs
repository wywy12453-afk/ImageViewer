using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Web.Script.Serialization;

partial class Viewer:Form {
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("shlwapi",CharSet=CharSet.Unicode)] static extern int StrCmpLogicalW(string a,string b);
 [DllImport("shell32")] static extern void SHChangeNotify(int e,int f,IntPtr a,IntPtr b);
 static string[] ext=".jpg .jpeg .jfif .png .bmp .gif .tif .tiff .webp".Split(' ');
 internal static readonly string profile=Environment.GetEnvironmentVariable("IV_PROFILE")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"ImageViewer");
 static string layout=Path.Combine(profile,"window.txt");
 static RegistryKey Associations{
  get{
#if CHECK
   if(testAssociations!=null)return testAssociations;
#endif
   return Registry.CurrentUser;
  }
 }
 static bool Registered(){
  using(var k=Associations.OpenSubKey(@"Software\Classes\Applications\ImageViewer.exe\shell\open\command"))
   return k!=null&&string.Equals(k.GetValue("") as string,"\""+Application.ExecutablePath+"\" \"%1\"",StringComparison.OrdinalIgnoreCase);
 }
 static void Register(bool add,bool notify=true){
  const string key=@"Software\Classes\Applications\ImageViewer.exe";
  var root=Associations;
  const string id="ImageViewer.Desktop.Photo.1";
  const string classes=@"Software\Classes\";
  using(var existing=root.OpenSubKey(key))if(existing!=null&&!Equals(existing.GetValue("FriendlyAppName"),"ImageViewer 看图"))throw new Exception("已有其他程序使用该名称，未更改注册。");
  string command="\""+Application.ExecutablePath+"\" \"%1\"";
  using(var k=root.OpenSubKey(key+@"\shell\open\command")){
   if(k!=null && !command.Equals(k.GetValue("") as string,StringComparison.OrdinalIgnoreCase))throw new Exception("已有其他路径的 ImageViewer 注册，请先在原路径取消注册。");
  }
  if(add){
   using(var k=root.CreateSubKey(key))k.SetValue("FriendlyAppName","ImageViewer 看图");
   using(var k=root.CreateSubKey(key+@"\shell\open\command"))k.SetValue("",command);
   using(var k=root.CreateSubKey(key+@"\SupportedTypes"))foreach(var e in ext)k.SetValue(e,"");
  }else{
   using(var k=root.OpenSubKey(key))if(k==null||!Equals(k.GetValue("FriendlyAppName"),"ImageViewer 看图"))throw new Exception("未找到本程序注册记录。");
   root.DeleteSubKeyTree(key,false);
  }
  if(add){
   using(var k=root.CreateSubKey(classes+id))k.SetValue("","ImageViewer 图片");
   using(var k=root.CreateSubKey(classes+id+@"\shell\open\command"))k.SetValue("",command);
  }
  foreach(string e in ext){
   string sub=classes+e+@"\OpenWithProgids";
   using(var k=add?root.CreateSubKey(sub):root.OpenSubKey(sub,true)){
    if(k!=null){if(add)k.SetValue(id,new byte[0],RegistryValueKind.None);else k.DeleteValue(id,false);}
   }
  }
  if(!add)root.DeleteSubKeyTree(classes+id,false);
  if(root==Registry.CurrentUser)SHChangeNotify(0x8000000,0,IntPtr.Zero,IntPtr.Zero);
  if(notify)MessageBox.Show(add?"已加入当前用户的打开方式。默认应用请自行选择。":"已取消注册。");
 }
 internal static void RunStandalone(string[] a){
  SetProcessDPIAware();
  try{
   if(a.Length==1&&(a[0]=="--register"||a[0]=="--unregister")){Register(a[0]=="--register");return;}
   string[] paths=null;int start=0;
   if(a.Length>0&&a[0]=="--list"){
    if(a.Length!=2&&(a.Length!=4||a[2]!="--index"||!int.TryParse(a[3],out start)))throw new Exception("--list 文件 [--index 序号]");
    var dir=Path.GetDirectoryName(Path.GetFullPath(a[1]));
    paths=File.ReadAllLines(a[1]).Select(f=>Path.GetFullPath(Path.Combine(dir,f))).ToArray();
    if(start<0||start>=paths.Length)throw new Exception("起始序号超出列表范围");
   }else if(a.Length>0)paths=a.Select(Path.GetFullPath).ToArray();
   
   Application.EnableVisualStyles();
   bool scan=a.Length==1;
   if(paths==null){
    using(var d=new OpenFileDialog{Multiselect=true,Filter="图片|"+string.Join(";",ext.Select(e=>"*"+e))}){
     if(d.ShowDialog()!=DialogResult.OK)return;
     paths=d.FileNames;scan=paths.Length==1;
    }
   }
   Directory.CreateDirectory(profile);
   Bundle.Prepare();
   Application.Run(new Viewer(paths,start,scan));
  }catch(Exception e){MessageBox.Show(e.Message,"ImageViewer");Environment.ExitCode=2;}
 }
    void RestoreViewerPlacement(){
        try{
            if(!File.Exists(layout))return;
            var p=File.ReadAllLines(layout);
            int x,y,w,h;
            if(p.Length!=5||!int.TryParse(p[0],out x)||!int.TryParse(p[1],out y)||
                !int.TryParse(p[2],out w)||!int.TryParse(p[3],out h)||w<=0||h<=0||
                (p[4]!="normal"&&p[4]!="max"))return;
            var area=Screen.FromPoint(new Point(x,y)).WorkingArea;
            MinimumSize=new Size(Math.Min(MinimumSize.Width,area.Width),Math.Min(MinimumSize.Height,area.Height));
            w=Math.Max(MinimumSize.Width,Math.Min(w,area.Width));
            h=Math.Max(MinimumSize.Height,Math.Min(h,area.Height));
            StartPosition=FormStartPosition.Manual;
            Bounds=new Rectangle(Math.Max(area.Left,Math.Min(x,area.Right-w)),
                Math.Max(area.Top,Math.Min(y,area.Bottom-h)),w,h);
            if(p[4]=="max")WindowState=FormWindowState.Maximized;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void SaveViewerPlacement(){
        var state=fullscreen?previousWindow:WindowState;
        var r=fullscreen?previousBounds:state==FormWindowState.Normal?Bounds:RestoreBounds;
        if(r.Width<=0||r.Height<=0)return;
        var file=layout;
        var tmp=file+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllLines(tmp,new[]{r.X.ToString(),r.Y.ToString(),r.Width.ToString(),r.Height.ToString(),
                state==FormWindowState.Maximized?"max":"normal"});
            if(File.Exists(file))File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        finally{
            try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    Viewer(string[] list,int first,bool scan){
        paths=list;start=first;folder=scan;photo=list==null?null:list[first];
        Text=photo==null?"MediaManager 1.02":Path.GetFileName(photo);
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle=FormBorderStyle.Sizable;
        BackColor=Color.FromArgb(22,22,22);
        StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen.WorkingArea;
        float scale;
        using(var g=CreateGraphics()) scale=g.DpiX/96f;
        MinimumSize=new Size(Math.Min(area.Width,(int)(900*scale)),Math.Min(area.Height,(int)(600*scale)));
        Size=new Size(Math.Min(area.Width,(int)(1300*scale)),Math.Min(area.Height,(int)(860*scale)));
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
        RestoreViewerPlacement();

        DoubleBuffered=true;
        if(folder){
          int disable=1;
          DwmSetWindowAttribute(Handle,3,ref disable,4);
          DisplayMode(true,false);
        }
        Shown+=Start;
        FormClosing+=(s,e)=>{
            closing=true;SaveViewerPlacement();
            try{
                File.WriteAllText(Path.Combine(profile,"last-close.txt"),
                    DateTime.Now.ToString("s")+" "+Application.ProductVersion+" "+e.CloseReason+" "+closeSource+
                    " interactive="+interactive+" floating="+floating+" restored="+restored);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        };
        FormClosed+=(s,e)=>{if(preview!=null)preview.Dispose();};
    }
    string photo; string[] paths; int start; bool folder,closing,fullscreen;
    FormWindowState previousWindow; Rectangle previousBounds;
    WebView2 view;
    Image preview;
    const string origin="https://imageviewer.invalid/";
    static Image Read(string path,bool thumb){
      using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var im=Image.FromStream(f,false,false)){
        int rot=im.PropertyIdList.Contains(274)?im.GetPropertyItem(274).Value[0]:1;
        if(thumb&&im.RawFormat.Guid==ImageFormat.Jpeg.Guid&&im.PropertyIdList.Contains(513)){
          try{
            double r=Math.Min(1,512.0/Math.Max(im.Width,im.Height));
            var small=im.GetThumbnailImage(Math.Max(1,(int)(im.Width*r)),Math.Max(1,(int)(im.Height*r)),null,IntPtr.Zero);
            if(rot>1&&rot<=8)small.RotateFlip((RotateFlipType)new[]{0,0,4,2,6,5,1,7,3}[rot]);
            return small;
          }catch{}
        }
        double factor=thumb?Math.Min(1,Math.Min(512.0/im.Width,512.0/im.Height)):1;
        var b=new Bitmap(Math.Max(1,(int)(im.Width*factor)),Math.Max(1,(int)(im.Height*factor)),PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b))g.DrawImage(im,0,0,b.Width,b.Height);
        if(rot>1&&rot<=8)b.RotateFlip((RotateFlipType)new[]{0,0,4,2,6,5,1,7,3}[rot]);
        return b;
      }
    }
    string closeSource="windows",earlyZoom;
    bool restored,earlyRestore;
    Point? down;
    // The native first frame can be visible before the WebView accepts input.
    protected override void OnMouseDown(MouseEventArgs e){
      base.OnMouseDown(e);
      down=!interactive&&floating&&e.Button==MouseButtons.Left?(Point?)e.Location:null;
    }
    protected override void OnMouseMove(MouseEventArgs e){
      base.OnMouseMove(e);
      if(down.HasValue&&!IsTap(e.Location))down=null;
    }
    bool IsTap(Point p){
      return down.HasValue&&Math.Abs(p.X-down.Value.X)<=SystemInformation.DragSize.Width&&
             Math.Abs(p.Y-down.Value.Y)<=SystemInformation.DragSize.Height;
    }
    protected override void OnMouseUp(MouseEventArgs e){
      base.OnMouseUp(e);
      if(e.Button==MouseButtons.Left&&IsTap(e.Location)&&floating&&ClientRectangle.Contains(e.Location)){
        earlyRestore=true;FlushInput();
      }
      down=null;
    }
    void FlushInput(){
      if(!interactive||closing||(!earlyRestore&&earlyZoom==null))return;
      view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new{startInput=true,restore=earlyRestore,zoom=earlyZoom}));
      earlyRestore=false;earlyZoom=null;
    }
    // Only the active viewer claims Ctrl+comma. Neither the tray nor the
    // prewarmed hidden window should handle shortcuts from other programs.
    const int SettingsKeyId=0x4956;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    bool openingSettings,settingsKey;
    protected override void OnActivated(EventArgs e){
      base.OnActivated(e);
      if(!settingsKey&&Visible&&!closing)
        settingsKey=RegisterHotKey(Handle,SettingsKeyId,0x4002,(uint)Keys.Oemcomma);
    }
    void ReleaseSettingsKey(){
      if(settingsKey&&IsHandleCreated)UnregisterHotKey(Handle,SettingsKeyId);
      settingsKey=false;
    }
    protected override void OnDeactivate(EventArgs e){
      ReleaseSettingsKey();base.OnDeactivate(e);
    }
    protected override void OnHandleDestroyed(EventArgs e){
      ReleaseSettingsKey();base.OnHandleDestroyed(e);
    }
    protected override void WndProc(ref Message msg){
      if(msg.Msg==0x312&&msg.WParam.ToInt32()==SettingsKeyId&&settingsKey){
        if(Visible&&Enabled&&!closing)RequestSettings();
        return;
      }
      base.WndProc(ref msg);
    }
    void RequestSettings(){
      if(closing||openingSettings||IsDisposed)return;
      openingSettings=true;
      // Leave WebView2's input callback before starting the modal message loop.
      BeginInvoke(new Action(()=>{
        try{if(!closing&&!IsDisposed)MemoryDialog(this);}
        finally{openingSettings=false;}
      }));
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
      if(keyData==(Keys.Control|Keys.Oemcomma)){RequestSettings();return true;}
      if(keyData==Keys.Escape){closeSource="esc";Close();return true;}
      if(!interactive&&(keyData==Keys.Up||keyData==Keys.Down)){
        earlyZoom=keyData==Keys.Up?"in":"out";return true;
      }
      return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
      if(!floating)base.OnPaintBackground(e);
    }
    protected override void OnPaint(PaintEventArgs e){
      if(floating)e.Graphics.Clear(Color.FromArgb(102,0,0,0));
      if(preview==null)return;
      Entry.Mark("paint");
      float u=e.Graphics.DpiX/96, w=ClientSize.Width,h=ClientSize.Height;
      float bar=Math.Min(68*u,Math.Max(44*u,h*.07f))+18*u;
      if(floating)bar=84*u;
      float k=Math.Min((w-20*u)/preview.Width,(h-(floating?20:134)*u-bar)/preview.Height);
      if(floating&&Math.Abs(k-1)<.002)e.Graphics.DrawImageUnscaled(preview,(int)((w-preview.Width)/2),(int)((h-bar-preview.Height)/2));
      else if(k>0)e.Graphics.DrawImage(preview,(w-preview.Width*k)/2,(h-bar-preview.Height*k)/2,preview.Width*k,preview.Height*k);
      Entry.Mark("painted");
    }
    async void Preview(){
      try{
        var size=ClientSize;
        float dpi;using(var g=CreateGraphics())dpi=g.DpiX/96f;
        var pic=await Task.Run(()=>floating?ReadyFrame(photo,size,dpi):(Bitmap)Read(photo,false));
        if(closing||interactive){pic.Dispose();return;}
        preview=pic;Refresh();
#if CHECK
        File.WriteAllText(Path.Combine(profile,"preview.txt"),pic.Size.ToString());
#endif
      }catch{}
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
    [StructLayout(LayoutKind.Sequential)]
    struct Blur {public uint flags;public int enable;public IntPtr region;public int transition;}
    [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h,ref Blur info);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int x,int y,int w,int h);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    int modeSerial;
#if CHECK
    bool testHidden,correctedHidden;
#endif
    void EnsureRestored(int serial){
      if(serial!=modeSerial||closing||IsDisposed||!IsHandleCreated||!interactive||fullscreen||
          WindowState==FormWindowState.Minimized||IsIconic(Handle)||IsWindowVisible(Handle))return;
      // A style/placement change can leave the right native bounds but no
      // WS_VISIBLE. Only repair a window the user has just asked to restore.
      if(!Visible)Visible=true;
      if(!IsWindowVisible(Handle))ShowWindow(Handle,WindowState==FormWindowState.Maximized?3:5);
      if(view!=null&&!view.IsDisposed)view.Focus();
#if CHECK
      correctedHidden=IsWindowVisible(Handle);
#endif
    }
    async void RestoreFromPage(){
      restored=true;DisplayMode(false,false);
      int serial=modeSerial;
#if CHECK
      if(testHidden){testHidden=false;ShowWindow(Handle,0);}
#endif
      EnsureRestored(serial);
      await Task.Delay(120);
      EnsureRestored(serial);
    }
    bool floating;
    void DisplayMode(bool overlay,bool full){
      modeSerial++;
      if(!fullscreen&&(overlay||full)){
        previousWindow=WindowState;
        previousBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
        var screen=Screen.FromControl(this);
        WindowState=FormWindowState.Normal;
        FormBorderStyle=FormBorderStyle.None;
        Bounds=screen.Bounds;
      }
      if(overlay!=floating){
        floating=overlay;
        BackColor=overlay?Color.Black:Color.FromArgb(22,22,22);
        var blur=new Blur{flags=3,enable=overlay?1:0,region=CreateRectRgn(0,0,-1,-1)};
        DwmEnableBlurBehindWindow(Handle,ref blur);DeleteObject(blur.region);
        if(view!=null)view.DefaultBackgroundColor=overlay?Color.FromArgb(0,0,0,0):BackColor;
      }
      if(fullscreen&&!overlay&&!full){
        FormBorderStyle=FormBorderStyle.Sizable;
        Bounds=previousBounds;WindowState=previousWindow;
      }
      fullscreen=overlay||full;
    }
    bool interactive,prepared,ready,started,warm,sent;
    void OpenWarm(string path,Image image){
      warm=true;paths=new[]{path};start=0;photo=path;preview=image;Text=Path.GetFileName(path);
    }
    void Deliver(){
      if(!ready||!started||sent||closing)return;
      sent=true;
      view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new{@float=floating,limit=ViewerMemory.CapMiB()}));
      SendList(new[]{start});
    }
    void Start(object sender,EventArgs args){
      int mode=1,color=0x212121;
      DwmSetWindowAttribute(Handle,20,ref mode,4);
      DwmSetWindowAttribute(Handle,35,ref color,4);
      #if CHECK
      var background=new Form{FormBorderStyle=FormBorderStyle.None,BackColor=Color.FromArgb(70,150,220),StartPosition=FormStartPosition.Manual,Bounds=Screen.FromControl(this).Bounds,ShowInTaskbar=false};
      background.TopMost=true;background.Show();TopMost=true;Activate();FormClosed+=(s,e)=>background.Dispose();
      #endif
      if(floating&&!warm)Refresh();
      if(!warm)Preview();
      started=true;
#if CHECK
      if(File.Exists(Path.Combine(profile,"early-tap"))){
        int x=ClientSize.Width*4/5,y=ClientSize.Height/2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
      }
#endif
      if(!prepared)Prepare();
      Deliver();
    }
    async void Prepare(){
      if(prepared||closing)return;
      prepared=true;
      try{
        view=new WebView2{DefaultBackgroundColor=floating?Color.FromArgb(0,0,0,0):BackColor,Bounds=new Rectangle(-Width-50,0,ClientSize.Width,ClientSize.Height)};
        Controls.Add(view);
        var childHandle=view.Handle;
        var env=await CoreWebView2Environment.CreateAsync(null,CacheLocation.Active);
        if(closing)return;
        await view.EnsureCoreWebView2Async(env);
        if(closing)return;
        var web=view.CoreWebView2;
        view.KeyDown+=(s,e)=>{
          if(e.KeyCode==Keys.Oemcomma&&(e.Modifiers|Control.ModifierKeys)==Keys.Control){
            e.Handled=true;e.SuppressKeyPress=true;RequestSettings();
          }
        };
        web.Settings.AreDefaultContextMenusEnabled=false;
        web.Settings.IsStatusBarEnabled=false;
        web.Settings.AreDevToolsEnabled=false;
        web.Settings.IsZoomControlEnabled=false;
        web.NewWindowRequested+=(s,e)=>e.Handled=true;
        web.NavigationStarting+=(s,e)=>{if(e.Uri!=origin)e.Cancel=true;};
        web.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        web.WebResourceRequested+=Resource;
        web.WebMessageReceived+=(s,e)=>{
          if(closing||IsDisposed)return;
          var message=e.TryGetWebMessageAsString();
          if(message=="memory"){RequestSettings();return;}
          if(message=="pressure"){
            var usage=ViewerMemory.UsageMiB();
            web.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new{memory=usage}));
            return;
          }
          if(message=="ready"){Entry.Mark("prepared");ready=true;Deliver();}
#if CHECK
          if(message=="test-five"&&paths.Length==20)Five(web);
          if(message=="test-strip"&&paths.Length==21)CarouselShot(web);
          if(message=="test-corner")TestCorner(web);
          if(message=="test-zoom")ZoomCheck(web);
          if(message=="test-blank")BlankCheck(web);
          if(message=="test-limit")BeginInvoke(new Action(()=>LimitCheck(web)));
          if(message=="pixel"){
            using(var bmp=new Bitmap(Width,Height))using(var g=Graphics.FromImage(bmp)){
             g.CopyFromScreen(Left,Top,0,0,bmp.Size);
             var pixel=Bounds.ToString()+" "+bmp.GetPixel(40,60)+" "+bmp.GetPixel(100,200)+" "+bmp.GetPixel(Width/2,Height/2)+" "+bmp.GetPixel(Width/2,Height-55);File.WriteAllText(Path.Combine(profile,"pixel.txt"),pixel.ToString());
            }
          }
          if(message.StartsWith("CHECK"))File.WriteAllText(Path.Combine(profile,"result.txt"),message);
#endif
          if(message=="visible"){
            Entry.Mark("interactive");interactive=true;int transitions=0;DwmSetWindowAttribute(Handle,3,ref transitions,4);Invalidate();view.Dock=DockStyle.Fill;view.BringToFront();view.Focus();
            if(preview!=null){preview.Dispose();preview=null;}
            FlushInput();
            Expand();
#if CHECK
            web.ExecuteScriptAsync(File.ReadAllText(Path.Combine(profile,"Check.js")));
#endif
          }
          int id;
          if(message.StartsWith("folder:")&&int.TryParse(message.Substring(7),out id)&&id>=0&&id<paths.Length){
            try{Process.Start("explorer.exe","/select,\""+paths[id]+"\"");}catch{}
          }

          if(message=="float")DisplayMode(true,false);
          if(message=="fullscreen")DisplayMode(false,true);
          if(message=="restore")RestoreFromPage();
          if(message=="close:esc"||message=="close:corner"||message=="close:full"){
            closeSource=message.Substring(6);
            BeginInvoke(new Action(()=>{if(!closing)Close();}));
          }

        };
        web.Navigate(origin);
      }catch(Exception e){
        if(!closing){
          if(!started){prepared=false;if(view!=null){view.Dispose();view=null;}return;}
          MessageBox.Show(e.Message);Close();
        }
      }
    }
#if CHECK
    async void CarouselShot(CoreWebView2 web){
      try{
        using(var mem=new MemoryStream()){
          await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,mem);
          mem.Position=0;
          using(var b=new Bitmap(mem)){
            int w=Math.Min(1500,b.Width), h=Math.Min(315,b.Height);
            using(var row=b.Clone(new Rectangle((b.Width-w)/2,b.Height-h,w,h),b.PixelFormat))
              row.Save(Path.Combine(profile,"strip.png"),ImageFormat.Png);
          }
        }
      }catch(Exception ex){File.WriteAllText(Path.Combine(profile,"capture-error.txt"),ex.Message);}
    }
    async void TestCorner(CoreWebView2 web){
      try{
        int x=int.Parse(await web.ExecuteScriptAsync("innerWidth-1"));
        string pos=",\"x\":"+x+",\"y\":0";
        await Task.Delay(250);
        SaveTestCorner("normal");
        await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseMoved\""+pos+"}");
        await Task.Delay(220);
        SaveTestCorner("hover");
        foreach(string evt in new[]{"mousePressed","mouseReleased"}){
          await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\""+evt+"\""+pos+",\"button\":\"left\",\"clickCount\":1}");
        }
      }catch(Exception ex){if(!closing)File.WriteAllText(Path.Combine(profile,"error.txt"),ex.Message);}
    }
    void SaveTestCorner(string state){
      using(var b=new Bitmap(144,144))using(var g=Graphics.FromImage(b)){
        g.CopyFromScreen(Right-144,Top,0,0,b.Size);
        b.Save(Path.Combine(profile,state+".png"),ImageFormat.Png);
      }
    }
#endif
    void SendList(IEnumerable<int> ids){
      var data=ids.Select(i=>new{id=i,name=Path.GetFileName(paths[i])});
      view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(data));
    }
    async void Expand(){
      if(!folder){SendList(Enumerable.Range(0,paths.Length));return;}
      try{
        var list=await Task.Run(()=>{
          var items=Directory.EnumerateFiles(Path.GetDirectoryName(photo)).Where(p=>ext.Contains(Path.GetExtension(p).ToLowerInvariant())&&!p.Equals(photo,StringComparison.OrdinalIgnoreCase)).ToList();
          items.Insert(0,photo);return items.ToArray();
        });
        if(closing)return;
        paths=list;
        var ids=await Task.Run(()=>{var order=Enumerable.Range(0,list.Length).ToArray();Array.Sort(order,(a,b)=>StrCmpLogicalW(list[a],list[b]));return order;});
        if(!closing)SendList(ids);
      }catch{}
    }
    System.Threading.SemaphoreSlim workers=new System.Threading.SemaphoreSlim(2);
    async void Resource(object sender,CoreWebView2WebResourceRequestedEventArgs e){
      var wait=e.GetDeferral();
      try{
        var uri=e.Request.Uri;
        if(!uri.StartsWith(origin))throw new IOException();
        string key=uri.Substring(origin.Length),type;
        Stream stream;
        if(key.StartsWith("api/beta/viewer/")){
          int id=int.Parse(key.Split('/').Last());
          var path=paths[id];string suffix=Path.GetExtension(path).ToLowerInvariant();
          bool thumb=key.Contains("/thumb/");
          #if CHECK
          if(paths.Length==48&&!thumb&&id>13)await Task.Delay(520);
          #endif
          type=suffix==".jpg"||suffix==".jpeg"||suffix==".jfif"?"image/jpeg":"image/"+suffix.Substring(1);
          if((thumb&&suffix!=".webp")||suffix==".tif"||suffix==".tiff"){
            await workers.WaitAsync();
            try{
              if(closing)return;
              stream=await Task.Run(()=>{
                using(var pic=Read(path,thumb)){
                  var m=new MemoryStream();pic.Save(m,thumb?ImageFormat.Jpeg:ImageFormat.Png);m.Position=0;return m;
                }
              });
              type=thumb?"image/jpeg":"image/png";
            }finally{workers.Release();}
          }else stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        }else{
          if(key=="")key="index.html";
          if(key!=Path.GetFileName(key))throw new IOException();
          type=key.EndsWith(".css")?"text/css":key.EndsWith(".js")?"application/javascript":"text/html";
          stream=typeof(Viewer).Assembly.GetManifestResourceStream(key);
          if(stream==null)throw new IOException();
        }
        if(closing){stream.Dispose();return;}
        e.Response=view.CoreWebView2.Environment.CreateWebResourceResponse(stream,200,"OK","Content-Type: "+type+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
      }catch{if(!closing)e.Response=view.CoreWebView2.Environment.CreateWebResourceResponse(null,404,"Missing","");}
      finally{
        try{wait.Complete();}
        catch(InvalidOperationException){if(!closing)throw;}
        catch(COMException){if(!closing)throw;}
      }
    }
}


























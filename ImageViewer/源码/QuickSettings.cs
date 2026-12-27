#if CHECK
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.IO;
using Microsoft.Win32;
partial class Viewer {
    static RegistryKey testAssociations;
    internal static void QuickSettings(){
        if(profile!=Path.GetFullPath("构建/快速验证/profile"))throw new IOException("Test profile required");
        Directory.CreateDirectory(profile);
        CacheLocation.Save(CacheLocation.DefaultPath);
        SetProcessDPIAware();Application.EnableVisualStyles();ViewerMemory.Join(false);
        string report=Path.Combine(profile,"result.txt"),key=@"Software\ImageViewerTest-"+Guid.NewGuid().ToString("N");
        File.WriteAllText(report,"started");
        var sw=Stopwatch.StartNew();
        if(Entry.Running())throw new Exception("Prior isolated test is still active");
        using(testAssociations=Registry.CurrentUser.CreateSubKey(key)){
            try{
                using(var dialog=new MemorySettings()){
                    dialog.Shown+=async(s,e)=>{
                        try{
                            dialog.TopMost=true;await Task.Delay(300);
                            using(var b=new Bitmap(dialog.ClientSize.Width,dialog.ClientSize.Height)){
                                using(var g=Graphics.FromImage(b))g.CopyFromScreen(dialog.PointToScreen(Point.Empty),Point.Empty,b.Size);
                                b.Save(Path.Combine(profile,"panel.png"));
                            }
                            dialog.association.PerformClick();
                            if(!Registered())throw new Exception("register");
                            dialog.association.PerformClick();
                            if(Registered())throw new Exception("unregister");
                            dialog.background.PerformClick();
                            for(int i=0;i<60&&(!dialog.background.Enabled||!Entry.Running());i++)await Task.Delay(60);
                            if(!Entry.Running())throw new Exception("start");
                            await Task.Delay(450);
                            dialog.background.PerformClick();
                            for(int i=0;i<60&&(!dialog.background.Enabled||Entry.Running());i++)await Task.Delay(60);
                            if(Entry.Running())throw new Exception("stop");
                            var custom=CacheLocation.Under(Path.GetFullPath("构建/快速验证/缓存位置"));
                            dialog.SelectCache(CacheLocation.DefaultPath);
                            dialog.SelectCache(custom);
                            dialog.input.Text="16.25";
                            dialog.save.PerformClick();
                            if(!CacheLocation.Equal(CacheLocation.Read(),custom)||ViewerMemory.CapGB()!=16.25M)throw new Exception("settings");
                            File.WriteAllText(report,"PASS register / unregister / start / stop / memory / cache in "+sw.ElapsedMilliseconds+" ms");
                        }catch(Exception ex){File.WriteAllText(report,ex.ToString());Environment.ExitCode=1;}
                        finally{dialog.Close();}
                    };
                    dialog.ShowDialog();
                }
            }finally{
                if(Entry.Running())Entry.SetBackground(false);
                testAssociations.Close();testAssociations=null;
                Registry.CurrentUser.DeleteSubKeyTree(key,false);
            }
        }
    }
}
#endif

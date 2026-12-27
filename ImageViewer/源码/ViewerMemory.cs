using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Security.Principal;
using System.IO;
using System.Threading;
using System.Windows.Forms;

// Shared Windows commit limit. This job has no kill-on-close or breakaway flags.
static class ViewerMemory {
    [StructLayout(LayoutKind.Sequential)]
    struct Limits {
        public long ProcessTime,JobTime;
        public uint Flags;
        public ulong MinWorkingSet,MaxWorkingSet;
        public uint Active;
        public ulong Affinity;
        public uint Priority,Schedule;
        public ulong ReadOperations,WriteOperations,OtherOperations,ReadBytes,WriteBytes,OtherBytes;
        public ulong ProcessMemory,JobMemory,PeakProcess,PeakJob;
    }

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateJobObject(IntPtr security,string name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetInformationJobObject(IntPtr job,int kind,ref Limits value,int size);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool IsProcessInJob(IntPtr process,IntPtr job,out bool member);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool QueryInformationJobObject(IntPtr job,int kind,ref Limits result,int size,IntPtr returned);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool QueryInformationJobObject(IntPtr job,int kind,IntPtr result,int size,IntPtr returned);
    static IntPtr job;
    const ulong GB=1000000000UL, DefaultLimit=8*GB;
    static string jobName;
    static string Config {get{return Path.Combine(Viewer.profile,"memory.txt");}}
    static ulong ReadLimit(){
        ulong value;
        return File.Exists(Config)&&ulong.TryParse(File.ReadAllText(Config),out value)&&
           value>=GB?value:DefaultLimit;
    }
    static void Serialized(Action action){
        using(var guard=new Mutex(false,jobName+".Config")){
            try{if(!guard.WaitOne(3000))throw new IOException("内存设置正忙，请稍后重试。");}
            catch(AbandonedMutexException){}
            try{action();}finally{guard.ReleaseMutex();}
        }
    }
    static void SetCap(ulong bytes){
        var caps=new Limits{Flags=0x200,JobMemory=bytes};
        if(!SetInformationJobObject(job,9,ref caps,Marshal.SizeOf(caps)))throw new Win32Exception();
    }
    static ulong Limit(){
        var caps=new Limits();
        if(!QueryInformationJobObject(job,9,ref caps,Marshal.SizeOf(caps),IntPtr.Zero))throw new Win32Exception();
        return caps.JobMemory;
    }
    internal static long CapMiB(){return (long)(Limit()>>20);}
    internal static decimal CapGB(){return Math.Round((decimal)Limit()/GB,2);}
    internal static bool Valid(decimal gb){return gb>=1&&gb<=(decimal)ulong.MaxValue/GB&&gb==decimal.Round(gb,2);}
    internal static void Save(decimal gb){
        if(!Valid(gb))throw new ArgumentOutOfRangeException("gb");
        ulong next=(ulong)(gb*GB);
        Serialized(()=>{
            ulong previous=Limit();
            var usage=UsageMiB();
            long target=(long)(next>>20);
            if(next<previous&&(usage[0]<0||usage[0]+Math.Max(384,target/5)>target))
                throw new InvalidOperationException("当前用量较高，降低上限可能导致读图失败。请先关闭部分图片窗口，或选用更高的上限。原设置已保留。");
            Directory.CreateDirectory(Viewer.profile);
            string temp=Config+"."+Guid.NewGuid().ToString("N");
            try{
                File.WriteAllText(temp,next.ToString());
                SetCap(next);
                try{
                    if(File.Exists(Config))File.Replace(temp,Config,null);
                    else File.Move(temp,Config);
                }catch{SetCap(previous);throw;}
            }finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        });
    }
    internal static void Join(bool attach=true){
        if(job!=IntPtr.Zero)return;
        using(var identity=WindowsIdentity.GetCurrent()){
            string separate=Environment.GetEnvironmentVariable("IV_PROFILE");
            string suffix=string.IsNullOrWhiteSpace(separate)?"":"."+Path.GetFullPath(separate).TrimEnd('\\').ToUpperInvariant().GetHashCode().ToString("X8");
            jobName=@"Local\ImageViewer.Memory."+identity.User.Value+suffix;
        }
        Serialized(()=>{
            job=CreateJobObject(IntPtr.Zero,jobName);
            if(job==IntPtr.Zero)throw new Win32Exception();
            if(Limit()==0)SetCap(ReadLimit());
        });
        if(!attach)return;
        using(var process=Process.GetCurrentProcess()){
            bool member;
            if(!IsProcessInJob(process.Handle,job,out member)||
               (!member&&!AssignProcessToJobObject(job,process.Handle)))throw new Win32Exception();
        }
    }
    internal static long[] UsageMiB(){

        var caps=new Limits();
        if(!QueryInformationJobObject(job,9,ref caps,Marshal.SizeOf(caps),IntPtr.Zero))return new long[]{-1,-1,0};
        const int bytes=8+512*8;
        var ids=Marshal.AllocHGlobal(bytes);
        try{
            if(!QueryInformationJobObject(job,3,ids,bytes,IntPtr.Zero))return new long[]{-1,(long)(caps.PeakJob>>20),0};
            int count=Marshal.ReadInt32(ids,4);
            long total=0;
            for(int i=0;i<count;i++){
                try{
                    using(var process=Process.GetProcessById(Marshal.ReadInt32(ids,8+i*8)))
                        total+=process.PrivateMemorySize64;
                }catch(ArgumentException){}catch(InvalidOperationException){}catch(Win32Exception){}
            }
            return new[]{total>>20,(long)(caps.PeakJob>>20),(long)count,(long)(caps.JobMemory>>20)};
        }finally{Marshal.FreeHGlobal(ids);}
    }
}

partial class Viewer {
    static Form settings;
    internal static void MemoryDialog(Viewer owner=null){
        if(settings!=null){settings.Activate();return;}
        if(!Application.MessageLoop){SetProcessDPIAware();Application.EnableVisualStyles();}
        try{
            using(var dialog=new MemorySettings()){
                settings=dialog;
                if(owner==null)dialog.ShowDialog();
                else{
                    dialog.StartPosition=FormStartPosition.CenterParent;
                    dialog.ShowDialog(owner);
                }
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"ImageViewer");}
        finally{settings=null;}
    }
}

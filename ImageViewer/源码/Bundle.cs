using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

static class Bundle {
    [STAThread] static void Main(string[] args){
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
        Entry.Run(args);
    }
    static byte[] Resource(string name){
        using(var input=typeof(Bundle).Assembly.GetManifestResourceStream("bundle."+name))
        using(var reader=new BinaryReader(input))return reader.ReadBytes((int)input.Length);
    }
    static Assembly Resolve(object sender,ResolveEventArgs args){
        string name=new AssemblyName(args.Name).Name;
        if(name!="Microsoft.Web.WebView2.Core"&&name!="Microsoft.Web.WebView2.WinForms")return null;
        return Assembly.Load(Resource(name+".dll"));
    }
    // Only the process hosting a viewer needs the native WebView2 loader.
    // Use the exact bundled bytes, even if the cache was changed externally.
    static bool Matches(string file,byte[] data){
        if(!File.Exists(file)||new FileInfo(file).Length!=data.Length)return false;
        var bytes=File.ReadAllBytes(file);
        if(bytes.Length!=data.Length)return false;
        for(int i=0;i<data.Length;i++)if(bytes[i]!=data[i])return false;
        return true;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Prepare(){
        string folder=Path.Combine(CacheLocation.Active,"ImageViewerRuntime",typeof(Microsoft.Web.WebView2.Core.CoreWebView2Environment).Assembly.GetName().Version.ToString());
        const string name="WebView2Loader.dll";
        var data=Resource(name);
        string file=Path.Combine(folder,name);
        if(!Matches(file,data)){
            Directory.CreateDirectory(folder);
            var temp=file+"."+Guid.NewGuid().ToString("N");
            try{
                File.WriteAllBytes(temp,data);
                try{
                    if(!File.Exists(file))File.Move(temp,file);
                    else if(!Matches(file,data))File.Replace(temp,file,null);
                }catch(IOException){if(!Matches(file,data))throw;}
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(folder);
    }
}

static class CacheLocation {
    internal static string DefaultPath {get{return Path.Combine(Viewer.profile,"WebView2");}}
    static string Config {get{return Path.Combine(Viewer.profile,"cache-path.txt");}}
    internal static readonly string Active=Read();
    internal static string Read(){
        if(!File.Exists(Config))return DefaultPath;
        string path=File.ReadAllText(Config).Trim();
        return string.IsNullOrWhiteSpace(path)?DefaultPath:path;
    }
    internal static bool Equal(string a,string b){
        return string.Equals(a.TrimEnd('\\'),b.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
    }
    // Inspect only viewer-owned data, without traversing junctions.
    internal static long Size(string path){
        long bytes=0;
        var pending=new System.Collections.Generic.Stack<DirectoryInfo>();
        foreach(var folder in new[]{"EBWebView","ImageViewerRuntime","Lists"})
            pending.Push(new DirectoryInfo(Path.Combine(path,folder)));
        while(pending.Count!=0){
            var next=pending.Pop();
            if(!next.Exists||(next.Attributes&FileAttributes.ReparsePoint)!=0)continue;
            foreach(var file in next.EnumerateFiles())try{bytes+=file.Length;}catch(IOException){}
            foreach(var dir in next.EnumerateDirectories())pending.Push(dir);
        }
        return bytes;
    }
    internal static string Under(string folder){
        string path=Path.GetFullPath(folder).TrimEnd('\\');
        if(Equal(path,DefaultPath)||Path.GetFileName(path).Equals("ImageViewerCache",StringComparison.OrdinalIgnoreCase))return path;
        return path+"\\ImageViewerCache";
    }
    internal static void Save(string path){
        if(Equal(path,Read()))return;
        if(!Equal(path,DefaultPath)&&!Path.GetFileName(path).Equals("ImageViewerCache",StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择缓存文件夹。");
        Directory.CreateDirectory(path);
        string test=Path.Combine(path,Guid.NewGuid().ToString("N")+".tmp");
        using(var stream=new FileStream(test,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose))stream.WriteByte(1);
        Directory.CreateDirectory(Viewer.profile);
        if(Equal(path,DefaultPath)){File.Delete(Config);return;}
        string tmp=Config+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllText(tmp,path);
            if(File.Exists(Config))File.Replace(tmp,Config,null);else File.Move(tmp,Config);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}

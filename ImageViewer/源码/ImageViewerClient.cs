using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
public sealed class ImageViewerClient {
 readonly string exe;
 public ImageViewerClient(string executable){exe=Path.GetFullPath(executable);}
 Process Launch(string args){
  return Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false});
 }
 // The fast route returns after launch. The resident process may outlive its window.
 public void OpenFast(string path){using(var request=Launch("\""+Path.GetFullPath(path)+"\"")){}}
 public Process Open(string path){return Launch("--once \""+Path.GetFullPath(path)+"\"");}
 public Process ShowList(IEnumerable<string> files,int index=0){
  var list=files.Select(Path.GetFullPath).ToArray();
  if(index<0||index>=list.Length)throw new ArgumentOutOfRangeException("index");
  string profile=Environment.GetEnvironmentVariable("IV_PROFILE")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"ImageViewer");
  var config=Path.Combine(profile,"cache-path.txt");
  string cache=File.Exists(config)?File.ReadAllText(config).Trim():Path.Combine(profile,"WebView2");
  var lists=Directory.CreateDirectory(Path.Combine(cache,"Lists"));
  string temp=Path.Combine(lists.FullName,"ImageViewer-"+Guid.NewGuid()+".txt");
  Action clean=()=>{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}};
  try{
   File.WriteAllLines(temp,list);
   var p=Launch("--list \""+temp+"\" --index "+index);
   p.Exited+=(s,e)=>clean();p.EnableRaisingEvents=true;
   return p;
  }catch{clean();throw;}
 }
}



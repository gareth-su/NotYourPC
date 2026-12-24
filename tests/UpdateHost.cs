using System;
using System.IO;
using System.Text;
using System.Threading;
[assembly: System.Reflection.AssemblyProduct("NotYourPC")]
namespace NotYourPC {
internal static class UpdateHost {
    internal static byte[] FetchFixture(string url,int limit,CancellationToken cancel,Action<int> progress){
        cancel.ThrowIfCancellationRequested();
        const string path="https://github.com/gareth-su/NotYourPC/releases/download/v1.1.0/";
        if(url=="https://api.github.com/repos/gareth-su/NotYourPC/releases?per_page=100")
            return Encoding.UTF8.GetBytes("[{\"tag_name\":\"v1.1.0\",\"assets\":[{\"name\":\"NotYourPC.exe\"},{\"name\":\"NotYourPC.update\"}]}]");
        if(url==path+"NotYourPC.update")return File.ReadAllBytes("fixture.update");
        if(url!=path+"NotYourPC.exe")throw new InvalidDataException();
        var data=File.ReadAllBytes("fixture.exe");
        if(data.Length!=limit)throw new InvalidDataException();
        progress(50);progress(100);return data;
    }
    static int Main(string[] args){
        try{
            if(args.Length>0 && args[0]=="--apply-update"){
                if(File.Exists("slow-worker"))Thread.Sleep(900);
                return UpdateInstall.Apply(args);
            }
            if(UpdateInstall.RestartArgs(args)){
                if(args[0]=="--updated" && File.Exists("fail-boot"))return 42;
                UpdateInstall.Confirm(args);
                Thread.Sleep(1200);
                File.WriteAllText("result",args[0]+" "+ReleaseInfo.Version);return 0;
            }
            var update=UpdateFeed.Find(false,CancellationToken.None);
            int percent=0;
            var data=UpdateFeed.Download(update,CancellationToken.None,n=>percent=n);
            if(percent!=100 || update.Notes!="Test")throw new InvalidDataException();
            if(File.Exists("slow-worker")){
                try{UpdateInstall.Launch(update,data,200);}
                catch(TimeoutException){
                    for(int i=0;i<100 && Directory.GetFiles(".",".NotYourPC-*").Length>0;i++)Thread.Sleep(100);
                    File.WriteAllText("result","timeout "+ReleaseInfo.Version);return 0;
                }
                throw new Exception("Timeout unexpectedly approved");
            }
            UpdateInstall.Launch(update,data);
            if(File.Exists("alter-staged")){
                var path=Directory.GetFiles(".",".NotYourPC-*.exe.new")[0];
                data[0]^=1;File.WriteAllBytes(path,data);
            }
            return 0;
        }catch(Exception ex){File.WriteAllText("error",ex.ToString());return 1;}
    }
}
}

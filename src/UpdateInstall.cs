using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace NotYourPC {
// The temporary copy has no general source/destination arguments. It can only
// update its own parent in the same directory after a two-way handoff.
internal static class UpdateInstall {
    static string Signal(string token,string stage){return @"Local\NotYourPC.Update."+token+"."+stage;}
    static string Helper(string dir,string token){return Path.Combine(dir,".NotYourPC-"+token+".exe");}
    static bool Valid(string token){
        Guid value;return token!=null && token.Length==32 && Guid.TryParseExact(token,"N",out value);
    }
    static void WriteNew(string path,byte[] data){
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            file.Write(data,0,data.Length);file.Flush(true);
        }
    }
    static void Remove(string path){try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
    static Process Start(string path,string args){
        return Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)});
    }
    static bool Product(string file,string version){
        var info=FileVersionInfo.GetVersionInfo(file);
        return info.ProductName=="NotYourPC" && info.ProductVersion==version;
    }
    // Called after the user confirmed, with all protection entry points blocked.
    static void CleanupHelper(string path){
        Remove(path);
        if(!File.Exists(path))return;
        ThreadPool.QueueUserWorkItem(delegate{
            for(int i=0;i<150 && File.Exists(path);i++){Thread.Sleep(200);Remove(path);}
        });
    }
    internal static void Launch(UpdateOffer offer,byte[] data,int timeout=25000){
        offer.Check(data);
        string token=Guid.NewGuid().ToString("N");
        using(var parent=Process.GetCurrentProcess()){
            string target=parent.MainModule.FileName;
            if(!String.Equals(Path.GetFileName(target),"NotYourPC.exe",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("NotYourPC.exe");
            string helper=Helper(Path.GetDirectoryName(target),token);
            bool committed=false;
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(token,"ready")))
            using(var commit=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(token,"commit"))){
                try{
                    File.Copy(target,helper,false);
                    WriteNew(helper+".new",data);
                    WriteNew(helper+".offer",offer.Manifest);
                    using(var worker=Start(helper,"--apply-update "+parent.Id+" "+token+" "+offer.Version)){
                        var timer=Stopwatch.StartNew();
                        while(!ready.WaitOne(50)){
                            if(worker.HasExited)throw new IOException();
                            if(timer.ElapsedMilliseconds>=timeout)throw new TimeoutException();
                        }
                        committed=commit.Set();
                        if(!committed)throw new IOException();
                    }
                }finally{
                    if(!committed){Remove(helper+".new");Remove(helper+".offer");CleanupHelper(helper);}
                }
            }
        }
    }
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static byte[] ReadBounded(string path,int max){
        using(var stream=File.OpenRead(path)){
            if(stream.Length<=0||stream.Length>max)throw new InvalidDataException();
            using(var reader=new BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
        }
    }
    static bool Replace(string source,string target,string backup){
        for(int attempt=0;attempt<25;attempt++){
            try{File.Replace(source,target,backup);return true;}
            catch(IOException){if(!File.Exists(source)||!File.Exists(target))break;}
            catch(UnauthorizedAccessException){break;}
            Thread.Sleep(120);
        }
        return false;
    }
    enum Boot {Failed,Ready,Running}
    static Boot Restart(string target,string token,bool restored){
        using(var running=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(token,restored?"restored":"boot"))){
            Process app;
            try{app=Start(target,(restored?"--restored ":"--updated ")+token);}
            catch{return Boot.Failed;}
            using(app){
                var timer=Stopwatch.StartNew();
                while(timer.ElapsedMilliseconds<30000){
                    if(running.WaitOne(100))return Boot.Ready;
                    if(app.HasExited)return Boot.Failed;
                }
                // Never terminate or replace a running app. Keep the backup for manual recovery.
                return app.HasExited?Boot.Failed:Boot.Running;
            }
        }
    }
    internal static int Apply(string[] args){
        int parentId;
        if(args.Length!=4 || args[0]!="--apply-update" || !Int32.TryParse(args[1],out parentId) || !Valid(args[2]))return 2;
        string token=args[2],version=args[3];
        string helper=System.Reflection.Assembly.GetEntryAssembly().Location;
        string dir=Path.GetDirectoryName(helper),target=Path.Combine(dir,"NotYourPC.exe");
        string staged=helper+".new",backup=helper+".bak";
        if(!Same(helper,Helper(dir,token)))return 2;
        try{
            string oldHash;
            UpdateOffer offer;
            using(var parent=Process.GetProcessById(parentId))
            using(var ready=EventWaitHandle.OpenExisting(Signal(token,"ready")))
            using(var commit=EventWaitHandle.OpenExisting(Signal(token,"commit"))){
                if(!Same(parent.MainModule.FileName,target))return 2;
                oldHash=UpdateOffer.Digest(ReadBounded(target,UpdateOffer.Limit));
                if(oldHash!=UpdateOffer.Digest(ReadBounded(helper,UpdateOffer.Limit)))return 2;
                offer=UpdateOffer.Read(ReadBounded(helper+".offer",65536),version);
                offer.Check(ReadBounded(staged,UpdateOffer.Limit));
                if(!Product(staged,version)||File.Exists(backup))return 2;
                ready.Set();
                if(!commit.WaitOne(10000)||!parent.WaitForExit(30000))return 3;
            }
            try{
                if(oldHash!=UpdateOffer.Digest(ReadBounded(target,UpdateOffer.Limit)))return 4;
                offer.Check(ReadBounded(staged,UpdateOffer.Limit));
                if(Replace(staged,target,backup)){
                    offer.Check(ReadBounded(target,UpdateOffer.Limit));
                    Boot state=Restart(target,token,false);
                    if(state==Boot.Ready){Remove(backup);return 0;}
                    if(state==Boot.Running)return 5;
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
            if(File.Exists(backup)){
                if(oldHash!=UpdateOffer.Digest(ReadBounded(backup,UpdateOffer.Limit)))return 6;
                if(!File.Exists(target))File.Move(backup,target);
                else if(!Replace(backup,target,null))return 6;
            }
            if(oldHash!=UpdateOffer.Digest(ReadBounded(target,UpdateOffer.Limit)))return 6;
            return Restart(target,token,true)==Boot.Ready?1:6;
        }catch{return 7;}
        finally{Remove(staged);Remove(helper+".offer");}
    }
    internal static bool RestartArgs(string[] args){
        return args.Length==2 && (args[0]=="--updated"||args[0]=="--restored") && Valid(args[1]);
    }
    internal static void Confirm(string[] args){
        if(!RestartArgs(args))return;
        string token=args[1];
        EventWaitHandle signal;
        if(!EventWaitHandle.TryOpenExisting(Signal(token,args[0]=="--restored"?"restored":"boot"),out signal))return;
        using(signal)signal.Set();
        string path=Helper(Path.GetDirectoryName(System.Reflection.Assembly.GetEntryAssembly().Location),token);
        CleanupHelper(path);
    }
}
}

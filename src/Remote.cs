using System;
using System.IO;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Text;
namespace NotYourPC {
// Per-session bounded requests. No shell execution or unlock commands.
internal sealed class Remote:IDisposable {
#if TEST
    const string Name=@"Local\NotYourPC_laboratory_v1";
#else
    // Existing tray clients use the same protocol and single-instance signal.
    const string Name=@"Local\dontouchmypc_ipc_v1";
#endif
    readonly MemoryMappedFile file;
    readonly MemoryMappedViewAccessor data;
    public Remote(){
        file=MemoryMappedFile.CreateNew(Name,64);
        data=file.CreateViewAccessor();
    }
    public void Serve(bool busy,Action<int,int> start){
        int req=data.ReadInt32(0);if(req<=0||req==data.ReadInt32(4))return;
        int mode=data.ReadInt32(8),index=data.ReadInt32(12),pid=data.ReadInt32(16);
        int answer=busy?2:1;
        if(mode==1 && !busy){
            if(index< -1||index>=Scenes.Count||pid<0)answer=4;
            else try{start(index,pid);answer=3;}catch{answer=4;}
        }
        if(req==data.ReadInt32(0)){data.Write(20,answer);data.Write(4,req);}
    }
    public static bool Parse(string[] args,out int index,out int pid){
        index=-1;pid=0;
        if(args.Length==1&&args[0]=="--status")return true;
        if(args.Length==0||args[0]!="--protect"||args.Length%2==0)return false;
        for(int i=1;i<args.Length;i+=2){
            if(args[i]=="--preset" && index<0){index=Scenes.ParseSlot(args[i+1]);if(index<0)return false;}
            else if(args[i]=="--pid" && pid==0){if(!int.TryParse(args[i+1],out pid)||pid<=0)return false;}
            else return false;
        }
        return true;
    }
    static int Reply(string value,int status){
        try{using(var stream=Console.OpenStandardOutput()){byte[] bytes=Encoding.ASCII.GetBytes(value+"\r\n");stream.Write(bytes,0,bytes.Length);}}catch{}
        return status;
    }
    public static int Send(string[] args){
        int index,pid;
        if(!Parse(args,out index,out pid))return Reply("--status | --protect [--preset 1-6] [--pid PID]",64);
        try{
            using(var writer=new Mutex(false,Name+"_writer")){
                try{if(!writer.WaitOne(3000))return Reply("busy",3);}catch(AbandonedMutexException){}
                try{
                    using(var map=MemoryMappedFile.OpenExisting(Name))
                    using(var m=map.CreateViewAccessor()){
                        int token=(Guid.NewGuid().GetHashCode()&0x3fffffff)+1;
                        m.Write(0,0);m.Write(8,args[0]=="--status"?0:1);m.Write(12,index);m.Write(16,pid);m.Write(0,token);
                        var w=Stopwatch.StartNew();
                        while(m.ReadInt32(4)!=token && w.ElapsedMilliseconds<4000)Thread.Sleep(40);
                        if(m.ReadInt32(4)!=token){m.Write(0,0);return Reply("timeout",5);}
                        int answer=m.ReadInt32(20);
                        return Reply(new[]{"unknown","idle","session-active","accepted","rejected"}[answer],answer==4?4:answer==2&&args[0]!="--status"?3:0);
                    }
                }finally{writer.ReleaseMutex();}
            }
        }catch(FileNotFoundException){return Reply("not-running",2);}catch{return Reply("unavailable",5);}
    }
    public void Dispose(){data.Dispose();file.Dispose();}
}
}

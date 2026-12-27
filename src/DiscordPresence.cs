using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Local Discord desktop IPC. No OAuth, account tokens or server addresses.
internal sealed class DiscordPresence : IDisposable {
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly Thread worker;
    readonly string prefix;
    readonly int processId;
    readonly long start;
    internal readonly string Nickname;
    internal readonly int GamePid;
    readonly string build;
    volatile bool stopping;
    internal volatile string Status="Подключение к Discord…";
    internal readonly string ApplicationId;
    public static bool Valid(string id){
        ulong parsed;
        return id!=null && id.Length>=17 && id.Length<=20 && id[0]!='0'
            && System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[0-9]+\z") && ulong.TryParse(id,out parsed);
    }
    public DiscordPresence(string id,string nickname,int gamePid,TimeSpan elapsed,string version,string pipePrefix="discord-ipc-"){
        if(!Valid(id))throw new ArgumentException("Application ID");
        ApplicationId=id;prefix=pipePrefix;Nickname=nickname;GamePid=gamePid;build=version;
        using(var proc=Process.GetCurrentProcess())processId=proc.Id;
        start=(long)(DateTime.UtcNow-elapsed-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
        worker=new Thread(Run){IsBackground=true,Name="PrismStrap Discord"};
        worker.Start();
    }
    public void Dispose(){
        stopping=true;
        worker.Join(650);
    }
    void Send(Stream pipe,int opcode,object data){
        byte[] bytes=data as byte[] ?? Encoding.UTF8.GetBytes(json.Serialize(data));
        var packet=new byte[bytes.Length+8];
        Buffer.BlockCopy(BitConverter.GetBytes(opcode),0,packet,0,4);
        Buffer.BlockCopy(BitConverter.GetBytes(bytes.Length),0,packet,4,4);
        Buffer.BlockCopy(bytes,0,packet,8,bytes.Length);
        var write=pipe.BeginWrite(packet,0,packet.Length,null,null);
        if(!write.AsyncWaitHandle.WaitOne(400))throw new TimeoutException();
        pipe.EndWrite(write);
    }
    string Activity(Stream pipe,bool on){
        var nonce=Guid.NewGuid().ToString("N");
        object activity=on?new {type=0,details=String.IsNullOrEmpty(Nickname)?"Играет в Roblox":"Nickname: "+Nickname,
            state="Version: Beta · Build: "+build,timestamps=new {start=start}}:null;
        Send(pipe,1,new {cmd="SET_ACTIVITY",args=new {pid=processId,activity=activity},nonce=nonce});
        return nonce;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool PeekNamedPipe(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,IntPtr buffer,
        int size,IntPtr read,out int available,IntPtr left);
    byte[] Read(NamedPipeClientStream pipe,int count,bool idle){
        if(count<0 || count>1024*1024)throw new InvalidDataException();
        var bytes=new byte[count];
        int offset=0;
        var deadline=Stopwatch.StartNew();
        while(offset<count){
            if(stopping)throw new OperationCanceledException();
            int available;
            if(!PeekNamedPipe(pipe.SafePipeHandle,IntPtr.Zero,0,IntPtr.Zero,out available,IntPtr.Zero))
                throw new EndOfStreamException();
            if(available==0){
                if((!idle || offset!=0) && deadline.ElapsedMilliseconds>6000)throw new TimeoutException();
                Thread.Sleep(65);
                continue;
            }
            int n=pipe.Read(bytes,offset,Math.Min(available,count-offset));
            if(n==0)throw new EndOfStreamException();
            offset+=n;
            if(idle){deadline.Restart();idle=false;}
        }
        return bytes;
    }
    void Session(NamedPipeClientStream pipe){
        Send(pipe,0,new {v=1,client_id=ApplicationId});
        bool acknowledged=false;
        string nonce=null;
        try{
            while(!stopping){
                var header=Read(pipe,8,acknowledged);
                int op=BitConverter.ToInt32(header,0);
                var bytes=Read(pipe,BitConverter.ToInt32(header,4),false);
                if(op==3){Send(pipe,4,bytes);continue;}
                if(op==4)continue;
                if(op==2)throw new InvalidDataException();
                if(op!=1)throw new IOException();
                var msg=json.DeserializeObject(Encoding.UTF8.GetString(bytes)) as System.Collections.Generic.Dictionary<string,object>;
                if(msg==null)throw new InvalidDataException();
                object evt,reply,cmd;
                msg.TryGetValue("evt",out evt);msg.TryGetValue("nonce",out reply);msg.TryGetValue("cmd",out cmd);
                if((string)evt=="ERROR")throw new InvalidDataException();
                if((string)evt=="READY" && nonce==null && !stopping)nonce=Activity(pipe,true);
                else if(nonce!=null && (string)reply==nonce && (string)cmd=="SET_ACTIVITY"){
                    acknowledged=true;
                    Status="Discord подтвердил статус";
                }
            }
        }finally{
            if(stopping && nonce!=null)Activity(pipe,false);
        }
    }
    void Run(){
        while(!stopping){
            bool connected=false;
            for(int i=0;i<10 && !stopping && !connected;i++){
                try{
                    using(var pipe=new NamedPipeClientStream(".",prefix+i,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Anonymous)){
                        pipe.Connect(90);
                        connected=true;
                        Status="Ожидание ответа Discord…";
                        Session(pipe);
                    }
                }catch(InvalidDataException){Status="Discord отклонил запрос. Проверьте ID";}
                catch(Exception){if(connected)Status="Нет ответа. Повтор через 10 с";}
            }
            if(!connected)Status="Запустите Discord для Windows";
            for(int i=0;i<100 && !stopping;i++)Thread.Sleep(100);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Linq;
using System.Web.Script.Serialization;

public class Settings {
    public double menuScale=2.0/3.0;
    public double keyX=24,keyY=112,keyScale=1;
    public bool graph,keys,session,cross,dot=true,alerts=true;
    public string aimColor="65FBD5",tint="A9CBDD",baseColor="0B0B0B";
    public int shape;
    public double length=9,gap=4,stroke=2,bloom,grain,blur;
    public List<string> favorites=new List<string>();
    public bool effects=true,graphics=false,discord=true;
    public bool vignette,bars,eco,quickShot;
    public bool ecoCapture=true,ecoEffects=true;
    public double shade=.45,barHeight=.10;
    public bool replay=false,clipExport,streamer,stopwatch;
    public bool hideTrack=true,hideRpc=true,watchHud=true;
    public int bitrate=5;
    public int replaySeconds=30;
    public string discordId="";
    public bool rpcPreferenceSet;
    public double gamma=1.04,contrast=1.10,saturation=1.06,warmth=.10,sharpness=.28;
    public bool fps=true,player=true,unit=true,compact=false,ping=true;
    public string nick="";
    public double scale=1,opacity=.93,x=24,y=24;
    public int color=0;
    public List<string> modules=new List<string>();
}

partial class Engine {
    static string exe=Process.GetCurrentProcess().MainModule.FileName;
    static string root=AppDomain.CurrentDomain.BaseDirectory;
    static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PrismStrap");
    static string config=Path.Combine(folder,"settings.json");
    JavaScriptSerializer json=new JavaScriptSerializer();
    Settings s=new Settings();
    bool enabled=true,attached,menu,pressed,replayPressed;
    readonly RunTimer timer=new RunTimer();
    bool prevStart,prevLap,prevShot;
    readonly InstantReplay replay=new InstantReplay();
    int beat,pid,fps,started;
    IntPtr game,overlay;
    Process meter;
    MemoryMappedFile map;
    MemoryMappedViewAccessor view;
    FileInfo nameFile;
    DateTime lastRead;
    string username="",error="",notice="";
    volatile string track="";
    Dictionary<string,Func<int,string,string>> plugins=new Dictionary<string,Func<int,string,string>>();
    Stopwatch sessionTime=new Stopwatch();
    Queue<int> history=new Queue<int>();
    volatile int latency=-1;
    int probing,nextProbe;
    void Probe(){
        if(!s.ping || !enabled || beat<nextProbe || System.Threading.Interlocked.Exchange(ref probing,1)!=0)return;
        nextProbe=beat+400;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate{
            try{
                using(var ping=new System.Net.NetworkInformation.Ping()){
                    var reply=ping.Send("www.roblox.com",1500);
                    latency=reply.Status==System.Net.NetworkInformation.IPStatus.Success?(int)reply.RoundtripTime:-1;
                }
            }catch(System.Net.NetworkInformation.PingException){latency=-1;}
            catch(System.Net.Sockets.SocketException){latency=-1;}
            finally{System.Threading.Interlocked.Exchange(ref probing,0);}
        });
    }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    void Save(){
        dirty=false;
        try{
            Directory.CreateDirectory(folder);
            File.WriteAllText(config+".tmp",json.Serialize(s));
            if(File.Exists(config))File.Replace(config+".tmp",config,null);
            else File.Move(config+".tmp",config);
        }catch{notice="Ошибка сохранения";}
    }
    void ReadName(){
        username="";
        try{
            var path=Path.Combine(Path.GetDirectoryName(folder),@"Roblox\LocalStorage\appStorage.json");
            nameFile=new FileInfo(path);
            var m=Regex.Match(File.ReadAllText(path),"\"Username\"\\s*:\\s*\"([A-Za-z0-9_]{1,32})\"");
            lastRead=nameFile.LastWriteTimeUtc;
            if(m.Success)username=m.Groups[1].Value;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    string Nick{get{return s.streamer?"Streamer":String.IsNullOrWhiteSpace(s.nick)?username:s.nick.Trim().TrimStart('@');}}
    void StartMeter(bool elevate){
        StopMeter();
        started=beat;
        error="";
        try{
            string id=Guid.NewGuid().ToString("N");
            map=MemoryMappedFile.CreateNew("PrismStrap."+id,64);
            view=map.CreateViewAccessor();
            string path=exe;
            using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){

                meter=Process.Start(new ProcessStartInfo(path,"--meter "+id){UseShellExecute=true,Verb=elevate?"runas":"open"});
            }
        }catch(Exception e){error=e is System.ComponentModel.Win32Exception?"Нет доступа к ETW":e.Message;StopMeter();}
    }
    void StopMeter(){
        if(view!=null){view.Write(0,-1);view.Dispose();view=null;}
        if(map!=null){map.Dispose();map=null;}
        if(meter!=null){
            try{meter.WaitForExit(1600);}catch(InvalidOperationException){}
            meter.Dispose();meter=null;
        }
        fps=0;
    }
    static bool Updating(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        var flag=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PrismStrap","auto-update.txt");
        if(!File.Exists(flag)||File.ReadAllText(flag)!=root)return false;
        var project=Path.GetFullPath(Path.Combine(root,".."));
        var script=Path.Combine(project,"Update.ps1");
        if(!File.Exists(script))return false;
        var stamp=File.GetLastWriteTimeUtc(Path.Combine(root,"PrismStrap.exe"));
        foreach(var name in new[]{"src","native","Assets","Modules","Build.ps1","Update.ps1"}){
            var path=Path.Combine(project,name);
            foreach(var file in Directory.Exists(path)?Directory.GetFiles(path):new[]{path}){
                if(File.GetLastWriteTimeUtc(file)<=stamp)continue;
                var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                    "-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" -ParentId "+System.Diagnostics.Process.GetCurrentProcess().Id);
                info.UseShellExecute=false;info.CreateNoWindow=true;
                System.Diagnostics.Process.Start(info);return true;
            }
        }
        return false;
    }
    bool dirty;
    int saveAt;
    string[] available;
    byte[] VerifiedModule(string name){
        var assembly=Assembly.GetExecutingAssembly();
        using(var reader=new StreamReader(assembly.GetManifestResourceStream("ModuleHashes")))
        using(var stream=assembly.GetManifestResourceStream("Modules."+name))
        using(var r=new BinaryReader(stream))
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            byte[] data=r.ReadBytes((int)stream.Length);
            string expected=name+"="+BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
            string line;
            while((line=reader.ReadLine())!=null)if(line==expected)return data;
            throw new InvalidDataException("Ошибка SHA-256: "+name);
        }
    }
    void LoadModules(){
        var assembly=Assembly.GetExecutingAssembly();
        available=assembly.GetManifestResourceNames().Where(n=>n.StartsWith("Modules.")&&n.EndsWith(".dll")).Select(n=>n.Substring(8)).ToArray();
        foreach(string name in available){
            if(!s.modules.Contains(name)||plugins.ContainsKey(name))continue;
            try{
                var type=Assembly.Load(VerifiedModule(name)).GetType("PrismModule",true);
                var method=type.GetMethod("Render",BindingFlags.Public|BindingFlags.Static,null,new Type[]{typeof(int),typeof(string)},null);
                plugins[name]=(Func<int,string,string>)Delegate.CreateDelegate(typeof(Func<int,string,string>),method);
            }catch(Exception e){notice=e.GetBaseException().Message;s.modules.Remove(name);}
        }
    }
    List<string> Labels(){
        var labels=new List<string>();
        foreach(string name in s.modules.ToArray()){
            if(!plugins.ContainsKey(name))continue;
            try{
                string value=plugins[name](fps,Nick);
                if(!String.IsNullOrEmpty(value))labels.Add(value.Substring(0,Math.Min(32,value.Length)));
            }catch(Exception e){notice=e.Message;s.modules.Remove(name);dirty=true;}
        }
        return labels;
    }
    void Validate(){
        if(s==null)s=new Settings();
        if(s.modules==null)s.modules=new List<string>();
        if(s.favorites==null)s.favorites=new List<string>();
        if(s.nick==null)s.nick="";
        if(!Regex.IsMatch(s.aimColor??"","^[0-9a-fA-F]{6}$"))s.aimColor="65FBD5";
        if(!Regex.IsMatch(s.tint??"","^[0-9a-fA-F]{6}$"))s.tint="A9CBDD";
        if(!Regex.IsMatch(s.baseColor??"","^[0-9a-fA-F]{6}$"))s.baseColor="0B0B0B";
        if(s.scale<.7||s.scale>2)s.scale=1;
        if(s.opacity<.2||s.opacity>1)s.opacity=.93;
        if(!(s.menuScale>=.5&&s.menuScale<=1.5))s.menuScale=2.0/3.0;
        if(s.keyScale<.65||s.keyScale>1.6)s.keyScale=1;
        if(s.length<1||s.length>24||s.stroke<1||s.stroke>6||s.gap<0||s.gap>16||s.shape<0||s.shape>2){
            s.length=9;s.stroke=2;s.gap=4;s.shape=0;
        }
        if(s.bloom<0||s.bloom>1||s.blur<0||s.blur>1||s.grain<0||s.grain>1)s.bloom=s.blur=s.grain=0;
        if(!(s.shade>=0&&s.shade<=1))s.shade=.45;
        if(!(s.barHeight>=.02&&s.barHeight<=.25))s.barHeight=.10;
        if(s.bitrate!=3&&s.bitrate!=5&&s.bitrate!=8)s.bitrate=5;
        if(!s.stopwatch)timer.Pause();
        if(s.replaySeconds!=15&&s.replaySeconds!=30&&s.replaySeconds!=60)s.replaySeconds=30;
        ValidateFeatures();
    }
    // The native renderer returns a full settings snapshot only on edits.
    public class Change { public Settings settings {get;set;} public string action {get;set;} }
    void Apply(string payload){
        var change=json.Deserialize<Change>(payload);
        if(change.settings!=null){
            s=change.settings;Validate();LoadModules();dirty=true;saveAt=beat+26;
            filterError="";restarts=0;
        }
        try{
            switch(change.action){
                case "watchToggle":if(s.stopwatch)timer.Toggle();break;
                case "watchLap":if(s.stopwatch)timer.Lap();break;
                case "watchReset":timer.Reset();break;
                case "exportLatest":replay.ConvertLatest(s.bitrate);break;
                case "shotFolder":
                    Directory.CreateDirectory(InstantReplay.Pictures);
                    Process.Start(new ProcessStartInfo(InstantReplay.Pictures){UseShellExecute=true});
                    break;
                case "saveReplay":if(s.replay)replay.Save(s.clipExport?s.bitrate:0);break;
                case "replayFolder":
                    Directory.CreateDirectory(InstantReplay.Folder);
                    Process.Start(new ProcessStartInfo(InstantReplay.Folder){UseShellExecute=true});
                    break;
                case "hide":menu=false;SetForegroundWindow(game);break;
                case "hud":enabled=!enabled;break;
                case "verify":
                    foreach(var name in available)VerifiedModule(name);
                    notice="SHA-256 · проверено: "+available.Length;break;
                case "name":ReadName();break;
                case "admin":if(s.fps&&enabled)StartMeter(true);break;
                case "startup":
                    if(File.Exists(StartupLink))File.Delete(StartupLink);
                    else{
                        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                        dynamic link=shell.CreateShortcut(StartupLink);
                        link.TargetPath=exe;link.WorkingDirectory=root;link.Arguments="--auto";link.Save();
                    }
                    break;
                case "update":
                    if(File.Exists(UpdateFlag))File.Delete(UpdateFlag);
                    else if(File.Exists(Path.Combine(root,"..","Update.ps1")))File.WriteAllText(UpdateFlag,root);
                    else notice="Нужна папка проекта с Update.ps1";
                    break;
                case "previous":Music(-1);break;
                case "play":Music(1);break;
                case "next":Music(2);break;
                case "refresh":Music(0);break;
            }
        }catch(Exception e){notice=e.Message;}
        UpdateDiscord();
    }
    void Counter(){
        if(!enabled||!s.fps||!attached){
            if(view!=null)StopMeter();
            error="";return;
        }
        if(meter!=null&&meter.HasExited){
            error=meter.ExitCode==5?"Нужен доступ к ETW":"Ошибка ETW "+meter.ExitCode;
            StopMeter();
        }
        if(view==null&&error=="")StartMeter(false);
        if(view==null)return;
        view.Write(4,pid);view.Write(0,beat);
        fps=pid!=0&&view.ReadInt32(12)==pid&&beat-view.ReadInt32(16)<130?view.ReadInt32(8):0;
        if(fps>0&&s.graph){history.Enqueue(fps);if(history.Count>80)history.Dequeue();}
    }
    string Snapshot(){
        var t=sessionTime.Elapsed;
        string replayNotice=replay.TakeNotice();
        var state=json.Serialize(new {watch=timer.Time,running=timer.Running,laps=timer.Laps,best=timer.Best,
            build=BuildVersion,replayNotice,replayStatus=replay.Status,settings=s,enabled,available,labels=Labels(),fps,latency,nick=Nick,history,
            session=((int)t.TotalHours).ToString("00")+t.ToString(@"\:mm\:ss"),error,notice,track=s.streamer&&s.hideTrack?"Трек скрыт":track,filterError,
            status=s.streamer&&s.hideRpc?"Скрыто Streamer Mode":rpc!=null?rpc.Status:!s.discord?"Discord выключен":DiscordPresence.Valid(RpcId)?"Ожидание игры":"Не задан Application ID", startup=File.Exists(StartupLink),update=File.Exists(UpdateFlag),
            measuring=beat-started<320});
        notice="";return state;
    }
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)]
    delegate IntPtr Frame(IntPtr game,int mode,string data,out IntPtr window);
    static Frame Renderer(){
        return (Frame)Marshal.GetDelegateForFunctionPointer(GetProcAddress(GetModuleHandle(null),"PrismFrame"),typeof(Frame));
    }
    bool Identify(int id){
        if(pid==id&&attached)return true;
        try{
            using(var p=Process.GetProcessById(id)){
                if(!p.ProcessName.Equals("RobloxPlayerBeta",StringComparison.OrdinalIgnoreCase))return false;
            }
        }catch(ArgumentException){return false;}catch(System.ComponentModel.Win32Exception){return false;}
        timer.Reset();pid=id;attached=true;sessionTime.Restart();history.Clear();ReadName();return true;
    }
    int Run(int owner){
        Directory.CreateDirectory(folder);
        try{if(File.Exists(config))s=json.Deserialize<Settings>(File.ReadAllText(config));}
        catch{notice="Настройки сброшены";}
        Validate();LoadModules();
        var frame=Renderer();
        using(var stop=EventWaitHandle.OpenExisting(@"Local\PrismStop."+owner))
        using(var ready=EventWaitHandle.OpenExisting(@"Local\PrismReady."+owner))
        using(var parent=Process.GetProcessById(owner)){
            bool visible=false,send=true;
            int lost=0,lastActive=0;
            try{
                if(frame(IntPtr.Zero,-1,null,out overlay)!=IntPtr.Zero)return 3;
                ready.Set();
                while(!stop.WaitOne(visible?10:60)&&!parent.HasExited){
                    beat++;
                    IntPtr front=GetForegroundWindow();int active;
                    GetWindowThreadProcessId(front,out active);
                    if(front!=overlay&&active!=0&&(active!=lastActive||beat%20==1)){
                        lastActive=active;
                        if(Identify(active))game=front;
                    }
                    if(attached&&beat%16==1){
                        bool alive=false;
                        try{using(var p=Process.GetProcessById(pid))alive=!p.HasExited;}
                        catch(ArgumentException){}
                        lost=alive?0:lost+1;
                        if(lost>=3){
                            if(!File.Exists(StartupLink))break;
                            timer.Reset();pid=0;attached=false;sessionTime.Reset();history.Clear();game=IntPtr.Zero;lost=0;
                        }
                        UpdateDiscord();
                        if(beat%768==1&&(s.player||s.discord)&&nameFile!=null){
                            nameFile.Refresh();
                            if(!nameFile.Exists)username="";
                            else if(username.Length==0||nameFile.LastWriteTimeUtc!=lastRead)ReadName();
                        }
                    }
                    bool inGame=attached&&active==pid&&front==game;
                    bool down=(GetAsyncKeyState(0xA1)&0x8000)!=0;
                    if(!inGame&&front!=overlay)menu=false;
                    if((inGame||menu)&&down&&!pressed){
                        menu=!menu;send=true;
                        if(!menu)SetForegroundWindow(game);
                    }
                    pressed=down;
                    bool show=inGame||(menu&&front==overlay);
                    if(beat%16==1||send||visible!=show){Counter();send=true;}
                    if(dirty&&beat>=saveAt)Save();
                    if(inGame)Probe();
                    replay.Update(s.replay&&attached?game:IntPtr.Zero,pid,inGame&&!menu,s.replaySeconds,s.eco&&s.ecoCapture);
                    bool f4=s.quickShot&&(GetAsyncKeyState(0x73)&0x8000)!=0;
                    if(f4&&!prevShot&&inGame&&!menu&&(GetAsyncKeyState(0x12)&0x8000)==0)
                        replay.Screenshot(game,pid);
                    prevShot=f4;
                    bool f6=s.stopwatch&&(GetAsyncKeyState(0x75)&0x8000)!=0;
                    bool f7=s.stopwatch&&(GetAsyncKeyState(0x76)&0x8000)!=0;
                    if(inGame&&!menu&&s.stopwatch){
                        if(f6&&!prevStart){timer.Toggle();send=true;}
                        if(f7&&!prevLap){timer.Lap();send=true;}
                    }
                    prevStart=f6;prevLap=f7;
                    if(timer.Running&&beat%4==0)send=true;
                    bool f8=s.replay&&(GetAsyncKeyState(0x77)&0x8000)!=0;
                    if(s.replay&&inGame&&!menu&&f8&&!replayPressed)replay.Save(s.clipExport?s.bitrate:0);
                    replayPressed=f8;
                    if(show||visible||beat%8==0){
                        var response=frame(show?game:IntPtr.Zero,menu?1:0,show&&send?Snapshot():null,out overlay);
                        send=false;
                        if(response!=IntPtr.Zero){
                            var command=Marshal.PtrToStringUni(response);
                            if(command=="exit")break;
                            if(command=="failed")return 3;
                            Apply(command);send=true;
                        }
                    }
                    visible=show;
                    UpdateFilter(inGame&&!menu);
                }
                return 0;
            }finally{
                if(dirty)Save();
                try{replay.Dispose();}finally{StopFeatures();StopMeter();frame(IntPtr.Zero,-2,null,out overlay);}
            }
        }
    }
    [DllImport("shell32.dll")] static extern IntPtr CommandLineToArgvW([MarshalAs(UnmanagedType.LPWStr)]string cmd,out int count);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    static int Main(){
        try{
            int count;
            var raw=CommandLineToArgvW(Environment.CommandLine,out count);
            var args=Enumerable.Range(1,count-1).Select(i=>Marshal.PtrToStringUni(Marshal.ReadIntPtr(raw,i*IntPtr.Size))).ToArray();
            LocalFree(raw);
            if(args.Length==0)return Updating()?10:0;
            if(args[0]=="--meter")return Meter.Main(args.Skip(1).ToArray());
            if(args[0]=="--filter")return Filter.Main(args.Skip(1).ToArray());
            if(args[0]=="--hud")return new Engine().Run(int.Parse(args[1]));
            if(args[0]=="--test"){
                Directory.CreateDirectory(folder);
                var e=new Engine();e.Validate();e.LoadModules();
                e.s.modules.Add("Clock.dll");e.LoadModules();
                if(e.Labels().Count!=1)return 7;
                if(Math.Abs(e.s.menuScale-2.0/3.0)>.001)return 10;
                e.s.menuScale=.85;e.s.nick="Тест";e.s.keyX=181;e.s.keyScale=.85;
                e.Apply(e.json.Serialize(new Change{settings=e.s,action="verify"}));
                if(e.s.menuScale!=.85||e.Nick!="Тест"||e.s.keyX!=181||e.s.keyScale!=.85||!e.notice.StartsWith("SHA-256"))return 9;
                e.s.streamer=true;e.track="private-track";
                if(e.Nick!="Streamer"||e.Snapshot().Contains("private-track"))return 11;
                e.s.streamer=false;e.track="";e.s.stopwatch=true;
                e.Apply("{\"action\":\"watchToggle\"}");Thread.Sleep(30);
                e.Apply("{\"action\":\"watchLap\"}");
                if(!e.timer.Running||e.timer.Laps.Length!=1||e.timer.Best=="—")return 12;
                e.Apply("{\"action\":\"watchReset\"}");
                if(e.timer.Running||e.timer.Laps.Length!=0)return 13;
                e.s.stopwatch=false;
                e.SetProfile(3);e.s.bloom=.3;e.s.blur=.2;e.s.eco=true;
                if(!e.NeutralGrade||e.HeavyEffects)return 14;
                e.s.eco=false;
                if(e.NeutralGrade||!e.HeavyEffects||e.s.bloom!=.3||e.s.blur!=.2)return 15;
                e.s.bloom=e.s.blur=0;e.SetProfile(0);
                string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
                try{
                    using(var image=new System.Drawing.Bitmap(80,48)){
                        image.SetPixel(4,5,System.Drawing.Color.Red);
                        InstantReplay.WritePng(image,temp);
                    }
                    using(var saved=new System.Drawing.Bitmap(Directory.GetFiles(temp,"*.png").Single())){
                        if(saved.Width!=80||saved.Height!=48||saved.GetPixel(4,5).R!=255)return 16;
                    }
                }finally{Directory.Delete(temp,true);}
                e.notice="";e.s.menuScale=2.0/3.0;
                var frame=Renderer();IntPtr window;
                return frame(IntPtr.Zero,2,e.Snapshot(),out window)==IntPtr.Zero?0:8;
            }
            return 87;
        }catch(Exception e){
            try{Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"error.log"),e.ToString());}catch(IOException){}
            return 1;
        }
    }
}

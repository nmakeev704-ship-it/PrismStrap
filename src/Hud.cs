using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Web.Script.Serialization;

public class Settings {
    public double keyX=24,keyY=112,keyScale=1;
    public bool graph,keys,session,cross,dot=true,alerts=true;
    public string aimColor="65FBD5",tint="A9CBDD",baseColor="0B0B0B";
    public int shape;
    public double length=9,gap=4,stroke=2,bloom,grain,blur;
    public List<string> favorites=new List<string>();
    public bool graphics=false,discord=false;
    public string discordId="";
    public double gamma=1.04,contrast=1.10,saturation=1.06,warmth=.10,sharpness=.28;
    public bool fps=true,player=true,unit=true,compact=false,ping=true;
    public string nick="";
    public double scale=1,opacity=.93,x=24,y=24;
    public int color=0;
    public List<string> modules=new List<string>();
}
public partial class Prism {
    const double PanelWidth=1192,PanelHeight=760;
    volatile int latency=-1;
    int probing,nextProbe;
    void Probe(){
        if(!s.ping || !enabled || beat<nextProbe || System.Threading.Interlocked.Exchange(ref probing,1)!=0)return;
        nextProbe=beat+125;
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
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int style);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct ClientRect { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Origin { public int x,y; }
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out ClientRect rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Origin point);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    Rect bounds=SystemParameters.WorkArea;
    bool attached,boundsChanged,hudEditing;
    IntPtr lastWindow;
    int nextScan;
    FileInfo nameFile;
    DateTime lastRead;
    int lost,started;
    bool Locate(){
        ClientRect r;Origin o=new Origin();int owner;
        GetWindowThreadProcessId(game,out owner);
        if(game==IntPtr.Zero || owner!=pid || IsIconic(game) || !GetClientRect(game,out r)
            || !ClientToScreen(game,ref o) || r.right<100 || r.bottom<100)return false;
        var transform=HwndSource.FromHwnd(new WindowInteropHelper(panel).EnsureHandle()).CompositionTarget.TransformFromDevice;
        var current=new Rect(transform.Transform(new Point(o.x,o.y)),transform.Transform(new Point(o.x+r.right,o.y+r.bottom)));
        boundsChanged=lastWindow!=game || current!=bounds;
        if(!boundsChanged)return true;
        lastWindow=game;bounds=current;
        double scale=Math.Min(1,Math.Min(bounds.Width/(PanelWidth+88),bounds.Height/(PanelHeight+92)));
        panel.Width=PanelWidth*scale;panel.Height=PanelHeight*scale;
        panel.Left=bounds.Left+(bounds.Width-panel.Width)/2;
        panel.Top=bounds.Top+(bounds.Height-panel.Height)/2;
        return true;
    }
    static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PrismStrap");
    static string config=Path.Combine(folder,"settings.json");
    static string root=AppDomain.CurrentDomain.BaseDirectory;
    JavaScriptSerializer json=new JavaScriptSerializer();
    Settings s=new Settings();
    Func<string,byte[]> verify;
    Window panel,hud;
    bool enabled=true,edit,pressed,dragging;
    int pid,fps,beat;
    string username="",error="",notice="";
    IntPtr game;
    Process meter;
    MemoryMappedFile map;
    MemoryMappedViewAccessor view;
    Dictionary<string,Func<int,string,string>> plugins=new Dictionary<string,Func<int,string,string>>();
    Dictionary<string,string> issues=new Dictionary<string,string>();
    DispatcherTimer saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
    public static void Run(Func<string,byte[]> check){
        var app=new Application();
        var p=new Prism{verify=check};
        try{
            p.Init();
            app.MainWindow=p.panel;
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            app.Run();
        }finally{p.StopFeatures();p.StopMeter();}
    }
    void Init(){
        try{
            if(File.Exists(config)){
                var a=json.Deserialize<Settings>(File.ReadAllText(config));
                if(a==null || a.modules==null || a.nick==null || a.color<0 || a.color>=colors.Length ||
                    !(a.scale>=.7 && a.scale<=2 && a.opacity>=.2 && a.opacity<=1 && Math.Abs(a.x)<100000 && Math.Abs(a.y)<100000))throw new InvalidDataException();
                s=a;
            }
        }catch{notice="Настройки сброшены";}
        ValidateFeatures();InitExtras();
        saveTimer.Tick+=delegate{Save();};
        foreach(string name in s.modules.ToArray())LoadPlugin(name);
        ReadName();
        panel=new Window{Title="PrismStrap",Icon=LoadArt("Launcher.ico",32),Width=PanelWidth,Height=PanelHeight,WindowStyle=WindowStyle.None,
            AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.Manual,ShowInTaskbar=false,Topmost=true,FontFamily=new FontFamily("Segoe UI")};
        hud=new Window{Title="PrismStrap HUD",WindowStyle=WindowStyle.None,AllowsTransparency=true,
            Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowInTaskbar=false,
            ShowActivated=false,SizeToContent=SizeToContent.WidthAndHeight,Left=s.x,Top=s.y};
        hud.MouseLeftButtonDown+=delegate{
            if(!edit)return;
            dragging=true;
            try{hud.DragMove();}finally{dragging=false;s.x=hud.Left-bounds.Left;s.y=hud.Top-bounds.Top;Changed();}
        };
        hud.Closing+=(o,e)=>{if(!closing){e.Cancel=true;ShowPanel();}};
        InitKeyWindow();
        panel.Closing+=delegate{closing=true;keyTimer.Stop();keyWindow.Close();aim.Close();Save();hud.Close();};
        panel.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Escape)HidePanel();};
        Layout();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        timer.Tick+=delegate{Tick();};
        timer.Start();
    }
    bool closing;
    void Save(){
        saveTimer.Stop();
        try{
            Directory.CreateDirectory(folder);
            File.WriteAllText(config+".tmp",json.Serialize(s));
            if(File.Exists(config))File.Replace(config+".tmp",config,null);
            else File.Move(config+".tmp",config);
        }catch{notice="Ошибка сохранения";}
    }
    void Changed(){ saveTimer.Stop();saveTimer.Start();InvalidateWidgets();Refresh();}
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
    string Nick{get{return String.IsNullOrWhiteSpace(s.nick)?username:s.nick.Trim().TrimStart('@');}}
    void LoadPlugin(string name){
        if(!Regex.IsMatch(name??"",@"^[A-Za-z0-9_-]+\.dll$"))return;
        try{
            var type=Assembly.Load(verify(@"Modules\"+name)).GetType("PrismModule",true);
            var method=type.GetMethod("Render",BindingFlags.Public|BindingFlags.Static,null,new Type[]{typeof(int),typeof(string)},null);
            if(method==null || method.ReturnType!=typeof(string))throw new InvalidDataException("Неверный Render");
            plugins[name]=(Func<int,string,string>)Delegate.CreateDelegate(typeof(Func<int,string,string>),method);
            issues.Remove(name);
        }catch(Exception e){issues[name]=e.GetBaseException().Message;}
    }
    void StartMeter(bool elevate){
        StopMeter();
        started=beat;
        error="";
        try{
            string id=Guid.NewGuid().ToString("N");
            map=MemoryMappedFile.CreateNew("PrismStrap."+id,64);
            view=map.CreateViewAccessor();
            string path=Path.Combine(root,"Meter.exe");
            using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                verify("Meter.exe");
                meter=Process.Start(new ProcessStartInfo(path,id){UseShellExecute=true,Verb=elevate?"runas":"open"});
            }
        }catch(Exception e){error=e is System.ComponentModel.Win32Exception?"Нет доступа к ETW":e.Message;StopMeter();}
    }
    void StopMeter(){
        if(view!=null){view.Write(0,-1);view.Dispose();view=null;}
        if(map!=null){map.Dispose();map=null;}
        if(meter!=null){meter.Dispose();meter=null;}
        fps=0;
    }
    void ShowPanel(){
        if(!Locate())return;
        panel.BeginAnimation(Window.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(165)));panel.Show();panel.WindowState=WindowState.Normal;panel.Topmost=true;panel.Activate();
        Layout();
    }
    void HidePanel(){
        if(edit)InvalidateWidgets();
        edit=false;panel.Hide();
        if(game!=IntPtr.Zero)SetForegroundWindow(game);
        Refresh();
    }
    void Tick(){
        bool down=(GetAsyncKeyState(0xA1)&0x8000)!=0;
        var front=GetForegroundWindow();
        int active;GetWindowThreadProcessId(front,out active);
        bool toggle=down&&!pressed&&!dragging;
        pressed=down;
        if(++beat%6==1){
            // An active window belonging to the known player already proves it is alive.
            if(pid!=0 && active==pid)nextScan=beat+6;
            else if(beat>=nextScan){
                int found=0;
                foreach(var proc in Process.GetProcessesByName("RobloxPlayerBeta")){
                    using(proc){if(found!=active && (found==0 || proc.Id==pid || proc.Id==active))found=proc.Id;}
                }
                nextScan=beat+(found==0?24:48);
                if(pid!=found){sessionTime.Restart();history.Clear();historyRevision++;pid=found;game=IntPtr.Zero;ReadName();fps=0;started=beat;}
            }
            if(pid==0 && attached && ++lost>12){
                if(!File.Exists(StartupLink)){panel.Close();return;}
                attached=false;StopMeter();history.Clear();sessionTime.Reset();
            }
            if(pid!=0)lost=0;
            UpdateDiscord();
            if(beat%240==1 && pid!=0 && s.player && nameFile!=null){
                nameFile.Refresh();
                if(nameFile.Exists && nameFile.LastWriteTimeUtc!=lastRead)ReadName();
            }
            if(meter!=null && meter.HasExited){
                int code=meter.ExitCode;
                error=code==5?"Нужен доступ к ETW":"Ошибка ETW "+code;
                StopMeter();
                if(panel.IsVisible)Layout();
            }
            if(view!=null){
                view.Write(4,pid);view.Write(0,beat);
                fps=pid!=0 && view.ReadInt32(12)==pid && beat-view.ReadInt32(16)<40?view.ReadInt32(8):0;
            }
        }
        bool inGame=pid!=0 && active==pid;
        if(inGame)game=front;
        if(dragging)return;
        if(!(inGame || panel.IsActive || hud.IsActive || keyWindow.IsActive) || !Locate()){
            DisplayKeys(false);
            ShowAim(false);UpdateFilter(false);
            if(panel.IsVisible){if(edit)InvalidateWidgets();edit=false;panel.Hide();}
            if(hud.IsVisible)hud.Hide();
            return;
        }
        if(!attached){
            attached=true;sessionTime.Restart();
            if(s.fps)StartMeter(false);
        }
        if(toggle){
            if(panel.IsVisible)HidePanel();
            else{if(error!="")page=1;ShowPanel();}
        }
        ShowAim(inGame && !panel.IsVisible && s.cross && enabled);
        if(beat%6==1 && fps>0 && s.graph){history.Enqueue(fps);historyRevision++;if(history.Count>80)history.Dequeue();}
        DisplayKeys(s.keys && (edit || (enabled && inGame && !panel.IsVisible)));
        UpdateFilter(inGame && !panel.IsVisible);
        if(inGame)Probe();
        if(beat%6==1)Refresh();
        else if(boundsChanged && hud.IsVisible)PositionHud();
    }
    void Display(bool show){
        if(!show){if(hud.IsVisible)hud.Hide();return;}
        if(!hud.IsVisible || hudEditing!=edit){
            hudEditing=edit;
            hud.SizeToContent=SizeToContent.WidthAndHeight;
            if(!hud.IsVisible)hud.Show();
            var h=new WindowInteropHelper(hud).Handle;
            int style=GetWindowLong(h,-20)|0x08000000|0x80;
            SetWindowLong(h,-20,edit?style&~32:style|32);
        }
        PositionHud();
    }
    void PositionHud(){
        var area=bounds;
        double x=area.Left+Math.Max(0,Math.Min(s.x,area.Width-hud.ActualWidth));
        double y=area.Top+Math.Max(0,Math.Min(s.y,area.Height-hud.ActualHeight));
        if(hud.Left!=x)hud.Left=x;
        if(hud.Top!=y)hud.Top=y;
    }
}

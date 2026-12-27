using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;

// Only the capture worker touches the D3D context. Save takes a snapshot of
// immutable compressed frames, so disk writes never hold the capture lock.
internal sealed partial class InstantReplay : IDisposable {
    internal static string Folder {
        get {
            string path=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrEmpty(path))throw new DirectoryNotFoundException("Папка Видео недоступна");
            return Path.Combine(path,"PrismStrap");
        }
    }
    const int Budget=192*1024*1024;
    readonly object gate=new object();
    readonly Queue<ReplayFrame> frames=new Queue<ReplayFrame>();
    readonly Stopwatch clock=new Stopwatch();
    int bytes,width,height,seconds=30,generation,owner;
    IntPtr target;
    bool active;
    volatile bool ecoCapture;
    Thread capture,writer;
    string notice="",error="";

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);

    internal string Status {
        get {lock(gate){
            if(writer!=null&&writer.IsAlive)return "Сохранение…";
            if(error!="")return error;
            if(target==IntPtr.Zero)return "F8 · сохранить повтор";
            if(frames.Count==0)return active?"Захват окна…":"Вернитесь в игру";
            long elapsed=frames.Peek().Age(clock.ElapsedMilliseconds);
            return "F8 · "+Math.Min(seconds,elapsed/1000)+" / "+seconds+" с";
        }}
    }
    internal string TakeNotice(){lock(gate){var text=notice;notice="";return text;}}
    void Clear(){
        frames.Clear();bytes=width=height=0;clock.Reset();error="";
    }
    void Trim(long now){
        while(frames.Count>0&&(bytes>Budget||frames.Peek().Age(now)>seconds*1000)){
            bytes-=frames.Dequeue().Jpeg.Length;
        }
    }
    internal void Update(IntPtr window,int pid,bool foreground,int duration,bool eco=false){
        ecoCapture=eco;
        lock(gate){
            if(window==IntPtr.Zero)pid=0;
            bool changed=target!=window||owner!=pid;
            bool run=window!=IntPtr.Zero&&foreground;
            if(changed||run!=active){
                Interlocked.Increment(ref generation);clock.Stop();
                if(changed)Clear();
                target=window;owner=pid;active=run;
            }
            if(seconds!=duration){seconds=duration;Trim(clock.ElapsedMilliseconds);}
            if(!run||error!=""||(capture!=null&&capture.IsAlive))return;
            int id=generation;
            capture=new Thread(()=>Run(window,pid,id)){IsBackground=true,Name="PrismStrap Replay"};
            capture.Start();
        }
    }
    bool Current(IntPtr window,int pid,int id){
        int actual;
        GetWindowThreadProcessId(window,out actual);
        return actual==pid&&GetForegroundWindow()==window&&Volatile.Read(ref generation)==id;
    }
    void Run(IntPtr window,int pid,int id){
        try{
            if(!Current(window,pid,id))return;
            if(!GraphicsCaptureSession.IsSupported())throw new NotSupportedException();
            Record(window,pid,id);
        }catch(Exception e){
            lock(gate){
                if(generation==id){
                    error=e is UnauthorizedAccessException?"Нет доступа к захвату":"Захват недоступен";
                    notice=error+" · "+e.HResult.ToString("X8");
                }
            }
        }finally{
            lock(gate){if(generation==id)clock.Stop();}
        }
    }
    void Record(IntPtr window,int pid,int id){
        var item=Filter.Target(window);
        var size=item.Size;
        int w=size.Width,h=size.Height;
        if(w<2||h<2)throw new InvalidDataException();
        double scale=Math.Min(1,Math.Min(1280.0/w,720.0/h));
        int dw=Math.Max(2,(int)(w*scale)&~1),dh=Math.Max(2,(int)(h*scale)&~1);
        using(var device=new GradeDevice())
        using(var image=new Bitmap(dw,dh,PixelFormat.Format24bppRgb))
        using(var canvas=Graphics.FromImage(image))
        using(var output=new MemoryStream())
        using(var ready=new AutoResetEvent(false)){
            device.OpenReadback(w,h);
            var format=DirectXPixelFormat.B8G8R8A8UIntNormalized;
            using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device.CaptureDevice,format,2,size))
            using(var session=pool.CreateCaptureSession(item)){
                pool.FrameArrived+=(sender,args)=>{
                    try{ready.Set();}catch(ObjectDisposedException){}
                };
                session.IsCursorCaptureEnabled=false;
                if(!Current(window,pid,id))return;
                session.StartCapture();
                var wait=Stopwatch.StartNew();
                long next=0;
                while(Current(window,pid,id)){
                    if(!ready.WaitOne(80)){
                        if(wait.ElapsedMilliseconds>5000)throw new TimeoutException();
                        continue;
                    }
                    using(var frame=pool.TryGetNextFrame()){
                        if(frame==null)continue;
                        wait.Restart();
                        if(frame.ContentSize.Width!=w||frame.ContentSize.Height!=h){
                            // Reopen with the new texture size, without resizing a live resource.
                            Thread.Sleep(100);
                            return;
                        }
                        long now=Stopwatch.GetTimestamp();
                        if(now<next)continue;
                        long step=Stopwatch.Frequency/(ecoCapture?12:ReplayMovie.Fps);
                        next=now-next>=step?now+step:next+step;
                        using(var surface=frame.Surface){
                            device.ReadPixels(surface,delegate(IntPtr data,int pitch){
                                using(var src=new Bitmap(w,h,pitch,PixelFormat.Format32bppRgb,data))
                                    canvas.DrawImage(src,new Rectangle(0,0,dw,dh),0,0,w,h,GraphicsUnit.Pixel);
                            });
                        }
                    }
                    canvas.Flush();output.SetLength(0);
                    image.Save(output,ImageFormat.Jpeg);
                    var jpeg=output.ToArray();
                    lock(gate){
                        if(!Current(window,pid,id))return;
                        if(dw!=width||dh!=height){Clear();width=dw;height=dh;}
                        clock.Start();
                        long time=clock.ElapsedMilliseconds;
                        frames.Enqueue(new ReplayFrame(time,jpeg));bytes+=jpeg.Length;
                        Trim(time);
                    }
                }
            }
        }
    }
    internal void ConvertLatest(int bitrate){
        lock(gate){
            if(writer!=null&&writer.IsAlive){notice="Дождитесь сохранения";return;}
            writer=new Thread(()=>ConvertClip(null,bitrate)){Name="PrismStrap MP4"};
            writer.Start();
        }
    }
    void ConvertClip(string file,int bitrate){
        try{
            if(file==null)file=ClipExport.Latest(Folder);
            if(file==null){lock(gate){notice="Нет повторов AVI";}return;}
            lock(gate){notice="Экспорт MP4…";}
            ClipExport.Encode(file,bitrate);
            lock(gate){notice="MP4 сохранён · Видео / PrismStrap";}
        }catch(Exception e){
            lock(gate){notice="Ошибка MP4 · "+e.HResult.ToString("X8")+" · AVI сохранён";}
        }
    }
    internal void Save(int bitrate){
        lock(gate){
            if(error!=""&&frames.Count<2){notice=error;return;}
            if(writer!=null&&writer.IsAlive){notice="Повтор уже сохраняется";return;}
            long end=clock.ElapsedMilliseconds;
            Trim(end);
            if(frames.Count<2){notice="Буфер повтора ещё пуст";return;}
            var snapshot=frames.ToArray();
            int w=width,h=height;
            notice="Сохраняю повтор…";
            writer=new Thread(()=>Export(snapshot,w,h,end,bitrate)){Name="PrismStrap Save Replay"};
            writer.Start();
        }
    }
    void Export(ReplayFrame[] snapshot,int w,int h,long end,int bitrate){
        string temp=null;
        try{
            Directory.CreateDirectory(Folder);
            string file=Path.Combine(Folder,"Roblox-"+DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff")+".avi");
            temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                ReplayMovie.Write(stream,snapshot,w,h,end);
            File.Move(temp,file);
            if(bitrate>0)ConvertClip(file,bitrate);
            else lock(gate){notice="Повтор сохранён · Видео / PrismStrap";}
        }catch(Exception e){
            lock(gate){notice="Ошибка записи · "+e.HResult.ToString("X8");}
        }finally{
            if(temp!=null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    public void Dispose(){
        Update(IntPtr.Zero,0,false,seconds);
        if(capture!=null)capture.Join(1500);
        if(writer!=null)writer.Join();
        if(shot!=null)shot.Join();
    }
}

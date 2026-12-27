using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;

internal sealed partial class InstantReplay {
    Thread shot;
    internal static string Pictures {
        get{
            var path=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrEmpty(path))throw new DirectoryNotFoundException("Папка Изображения недоступна");
            return Path.Combine(path,"PrismStrap");
        }
    }
    static bool Focused(IntPtr window,int pid){
        int actual;
        GetWindowThreadProcessId(window,out actual);
        return pid>0 && actual==pid && GetForegroundWindow()==window;
    }
    internal void Screenshot(IntPtr window,int pid){
        lock(gate){
            if(shot!=null&&shot.IsAlive){notice="Снимок уже сохраняется";return;}
            shot=new Thread(()=>{
                try{
                    CaptureOne(window,pid);
                    lock(gate){notice="PNG сохранён · Изображения / PrismStrap";}
                }catch(OperationCanceledException){lock(gate){notice="Снимок отменён · окно изменилось";}}
                catch(Exception e){lock(gate){notice="Ошибка снимка · "+e.HResult.ToString("X8");}}
            }){Name="PrismStrap Screenshot"};
            shot.Start();
        }
    }
    static void CaptureOne(IntPtr window,int pid){
        if(!Focused(window,pid))throw new OperationCanceledException();
        var item=Filter.Target(window);
        var size=item.Size;
        int w=size.Width,h=size.Height;
        if(w<2||h<2)throw new OperationCanceledException();
        using(var device=new GradeDevice())
        using(var ready=new AutoResetEvent(false)){
            device.OpenReadback(w,h);
            using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device.CaptureDevice,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size))
            using(var session=pool.CreateCaptureSession(item)){
                pool.FrameArrived+=(sender,args)=>{try{ready.Set();}catch(ObjectDisposedException){}};
                session.IsCursorCaptureEnabled=false;
                session.StartCapture();
                if(!ready.WaitOne(2000))throw new TimeoutException();
                using(var frame=pool.TryGetNextFrame()){
                    if(frame==null||frame.ContentSize.Width!=w||frame.ContentSize.Height!=h||!Focused(window,pid))
                        throw new OperationCanceledException();
                    using(var surface=frame.Surface){
                        device.ReadPixels(surface,delegate(IntPtr data,int pitch){
                            using(var image=new Bitmap(w,h,pitch,PixelFormat.Format32bppRgb,data))
                                WritePng(image,Pictures);
                        });
                    }
                }
            }
        }
    }
    internal static void WritePng(Bitmap image,string folder){
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,"Roblox-"+DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff")+".png");
        string temp=file+Guid.NewGuid().ToString("N")+".tmp";
        try{
            image.Save(temp,ImageFormat.Png);
            File.Move(temp,file);
        }finally{
            try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

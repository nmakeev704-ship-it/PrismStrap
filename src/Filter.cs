using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;

internal static class Filter {
    [ComImport,Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWindowCapture { IntPtr CreateForWindow(IntPtr hwnd,ref Guid id); }
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Point {public int x,y;}
    [StructLayout(LayoutKind.Sequential)] struct Msg {
        public IntPtr hwnd;public uint code;public IntPtr wp,lp;public uint time;public Point point;public uint flags;
    }
    const string User="user32.dll";
    [DllImport(User)] static extern bool SetProcessDPIAware();
    [DllImport(User)] static extern IntPtr GetForegroundWindow();
    [DllImport(User)] static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
    [DllImport(User)] static extern bool GetClientRect(IntPtr h,out Rect rect);
    [DllImport(User)] static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport(User)] static extern bool ClientToScreen(IntPtr h,ref Point point);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out Rect value,int bytes);
    [DllImport(User,CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex,string name,string title,uint style,
        int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport(User)] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport(User)] static extern bool DestroyWindow(IntPtr w);
    [DllImport(User)] static extern bool IsWindowVisible(IntPtr w);
    [DllImport(User)] static extern bool PeekMessage(out Msg message,IntPtr window,uint first,uint last,uint flags);
    [DllImport(User)] static extern IntPtr DispatchMessage(ref Msg message);

    static volatile bool done;
    internal static GraphicsCaptureItem Target(IntPtr hwnd){
        var factory=(IWindowCapture)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
        var guid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var raw=factory.CreateForWindow(hwnd,ref guid);
        try{return (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(raw);}
        finally{Marshal.Release(raw);}
    }
    [MTAThread] internal static int Main(string[] args){
        try{
            SetProcessDPIAware();
            if(args.Length<12 || args.Length>14)return 87;
            int pid;
            var game=new IntPtr(long.Parse(args[0]));
            var hud=new IntPtr(long.Parse(args[1]));
            GetWindowThreadProcessId(game,out pid);
            if(pid!=int.Parse(args[2]) || pid<=0)return 87;
            using(var player=Process.GetProcessById(pid)){
                if(!player.ProcessName.Equals("RobloxPlayerBeta",StringComparison.OrdinalIgnoreCase))return 87;
            }
            float[] values=new float[12];
            for(int i=0;i<8;i++)values[2+i]=float.Parse(args[i+3],CultureInfo.InvariantCulture);
            // Slot 10 is frame time. Older callers omit the trailing haze value.
            if(args.Length==14)values[11]=float.Parse(args[13],CultureInfo.InvariantCulture);
            // The input pipe closes if the HUD exits or disables the filter.
            var stop=new Thread(delegate(){try{Console.ReadLine();}catch(IOException){}finally{done=true;}});
            stop.IsBackground=true;stop.Start();
            if(!GraphicsCaptureSession.IsSupported())return 10;
            return Run(game,hud,values,()=>GetForegroundWindow()==game,new IntPtr(long.Parse(args[11])),
                args.Length>=13?new IntPtr(long.Parse(args[12])):IntPtr.Zero);
        }catch(UnauthorizedAccessException){return 5;}
        catch(Exception e){Console.Error.WriteLine(e.Message);return 11;}
    }

    internal static int Run(IntPtr game,IntPtr hud,float[] values,Func<bool> active,IntPtr aim=default(IntPtr),IntPtr keys=default(IntPtr)){
        if(!active())return 0;
        Rect client,frame;
        var origin=new Point();
        if(!GetClientRect(game,out client) || !ClientToScreen(game,ref origin))return 12;
        if(DwmGetWindowAttribute(game,9,out frame,16)<0 && !GetWindowRect(game,out frame))return 12;
        var item=Target(game);
        var size=item.Size;
        int w=client.right,h=client.bottom;
        if(w<=0 || h<=0 || w>size.Width || h>size.Height)return 12;
        values[0]=Math.Min(size.Width-w,Math.Max(0,origin.x-frame.left));
        values[1]=Math.Min(size.Height-h,Math.Max(0,origin.y-frame.top));
        // Transparent to mouse and keyboard. No capture of the desktop or HUD.
        const uint noActivate=0x08000000, layered=0x80000, transparent=32, tool=128;
        var host=CreateWindowEx(noActivate|layered|transparent|tool,"STATIC","PrismStrap Color",0x80000000,
            origin.x,origin.y,w,h,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
        if(host==IntPtr.Zero)return 13;
        try{
            using(var device=new GradeDevice()){
                device.Open(host,w,h,size.Width,size.Height,values);
                Console.WriteLine(device.Composed?"DirectComposition":"GDI fallback");
                using(var ready=new AutoResetEvent(false))
                using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device.CaptureDevice,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized,2,size))
                using(var session=pool.CreateCaptureSession(item)){
                    session.IsCursorCaptureEnabled=false;
                    pool.FrameArrived+=(sender,eventArgs)=>{
                        try{ready.Set();}catch(ObjectDisposedException){/* Late callback during shutdown. */}
                    };
                    if(done || !active())return 0;
                    session.StartCapture();
                    var wait=Stopwatch.StartNew();
                    bool shown=false;
                    while(!done && active()){
                        Msg msg;
                        while(PeekMessage(out msg,IntPtr.Zero,0,0,1)){
                            if(msg.code==18)return 0;
                            DispatchMessage(ref msg);
                        }
                        if(!ready.WaitOne(32)){
                            if(wait.ElapsedMilliseconds>2500)return 14;
                            continue;
                        }
                        if(done || !active())break;
                        if(!GetClientRect(game,out client) || w!=client.right || h!=client.bottom)return 16;
                        var pos=new Point();
                        if(!ClientToScreen(game,ref pos) || pos.x!=origin.x || pos.y!=origin.y)return 15;
                        var first=pool.TryGetNextFrame();
                        if(first==null)continue;
                        var newer=pool.TryGetNextFrame();
                        if(newer!=null)first.Dispose();
                        using(var f=newer??first){
                            // The frame pool can include invisible resize borders outside the DWM bounds.
                            if(f.ContentSize.Width<w || f.ContentSize.Height<h ||
                                f.ContentSize.Width>size.Width || f.ContentSize.Height>size.Height)return 17;
                            using(var surface=f.Surface)device.Render(surface);
                        }
                        wait.Restart();
                        if(!shown && !done && active()){
                            if(!SetWindowPos(host,new IntPtr(-1),0,0,0,0,0x53))return 13;
                            Console.WriteLine("First frame presented");
                            if(hud!=IntPtr.Zero && IsWindowVisible(hud))
                                SetWindowPos(hud,new IntPtr(-1),0,0,0,0,0x13);

                            if(aim!=IntPtr.Zero && IsWindowVisible(aim))SetWindowPos(aim,new IntPtr(-1),0,0,0,0,0x13);
                            if(keys!=IntPtr.Zero && IsWindowVisible(keys))SetWindowPos(keys,new IntPtr(-1),0,0,0,0,0x13);
                            shown=true;
                        }
                    }
                }
            }
        }finally{DestroyWindow(host);}
        return 0;
    }
}

using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Runtime.InteropServices;

// Render only this test's opaque gray card. No Roblox session is needed.
class FilterSmoke {
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int x,int y,int width,int height,IntPtr source,int sx,int sy,uint flags);
    static int pixel=-1;
    [STAThread] static int Main(){
        SetProcessDPIAware();
        var card=new Form{Text="PrismStrap graphics test",StartPosition=FormStartPosition.CenterScreen,
            BackColor=Color.FromArgb(64,64,64),ClientSize=new Size(220,120),ShowInTaskbar=true,TopMost=false};
        int result=-1;
        card.Shown+=delegate{
            card.Show();
            var hwnd=card.Handle;
            var center=card.PointToScreen(new Point(110,60));
            var start=DateTime.UtcNow;
            var worker=new Thread(delegate(){
                try{
                    Thread.Sleep(450);
                    result=Filter.Run(hwnd,IntPtr.Zero,new float[]{0,0,2,1,1,0,0,.65f,.01f,.5f,0,0},()=>IsWindowVisible(hwnd));
                }catch(Exception e){Console.WriteLine(e);}
            });
            worker.IsBackground=true;worker.Start();
            var timer=new System.Windows.Forms.Timer{Interval=100};
            timer.Tick+=delegate{
                card.Invalidate();
                if(!worker.IsAlive || (DateTime.UtcNow-start).TotalSeconds>5){
                    timer.Stop();card.Close();return;
                }
                int pid;GetWindowThreadProcessId(WindowFromPoint(center),out pid);
                using(var self=System.Diagnostics.Process.GetCurrentProcess())if(pid!=self.Id)return;
                using(var bitmap=new Bitmap(1,1)){
                    using(var g=Graphics.FromImage(bitmap)){
                        var dc=GetDC(IntPtr.Zero);
                        var dst=g.GetHdc();
                        BitBlt(dst,0,0,1,1,dc,center.X,center.Y,0x40CC0020);
                        g.ReleaseHdc(dst);
                        ReleaseDC(IntPtr.Zero,dc);
                    }
                    int current=bitmap.GetPixel(0,0).R;
                    if(current!=pixel)Console.WriteLine("Gray input 64 -> "+current);
                    pixel=current;
                    if((DateTime.UtcNow-start).TotalSeconds>.65 && Math.Abs(pixel-128)<=2){timer.Stop();card.Close();}
                }
            };
            timer.Start();
        };
        Application.Run(card);
        Thread.Sleep(250);
        Console.WriteLine("Filter exit "+result);
        return (result==0 || result==15) && Math.Abs(pixel-128)<=2?0:1;
    }
}

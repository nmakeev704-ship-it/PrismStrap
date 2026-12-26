using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;

// x64 layout from evntrace.h and evntcons.h. No process handles to the game.
class Meter {
    const string Api="advapi32.dll";
    delegate void Callback(IntPtr record);
    static readonly Callback receive=OnFrame;
    static Guid dxgi=new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9");
    [DllImport(Api,CharSet=CharSet.Unicode)] static extern uint StartTraceW(out ulong session,string name,IntPtr properties);
    [DllImport(Api,CharSet=CharSet.Unicode)] static extern uint ControlTraceW(ulong session,string name,IntPtr properties,int command);
    [DllImport(Api)] static extern uint EnableTraceEx2(ulong session,ref Guid provider,uint enable,byte level,ulong any,ulong all,uint timeout,IntPtr options);
    [DllImport(Api,SetLastError=true)] static extern ulong OpenTraceW(IntPtr log);
    [DllImport(Api)] static extern uint ProcessTrace(ref ulong consumer,uint count,IntPtr start,IntPtr end);
    [DllImport(Api)] static extern uint CloseTrace(ulong consumer);
    static volatile int pid;
    static readonly Dictionary<long,Queue<long>> frames=new Dictionary<long,Queue<long>>();
    static void OnFrame(IntPtr e){
        if(pid==0 || Marshal.ReadInt32(e,12)!=pid || Marshal.ReadInt16(e,40)!=42) return;
        int offset=(Marshal.ReadInt16(e,4)&32)!=0?4:8;
        if(Marshal.ReadInt16(e,86)<offset+4)return;
        IntPtr data=Marshal.ReadIntPtr(e,96);
        if((Marshal.ReadInt32(data,offset)&1)!=0)return; // DXGI_PRESENT_TEST
        long chain=offset==4?Marshal.ReadInt32(data):Marshal.ReadInt64(data);
        lock(frames){
            Queue<long> q;
            if(!frames.TryGetValue(chain,out q))frames[chain]=q=new Queue<long>();
            q.Enqueue(Marshal.ReadInt64(e,16));
        }
    }
    static int Rate(long now){
        int max=0;
        lock(frames){
            foreach(var q in frames.Values){
                while(q.Count>0 && q.Peek()<=now-Stopwatch.Frequency)q.Dequeue();
                int count=0;
                foreach(long tick in q)if(tick<=now)count++;
                max=Math.Max(max,count);
            }
        }
        return max;
    }
    internal static int Main(string[] args){
        Guid id;
        if(args.Length!=1 || !Guid.TryParseExact(args[0],"N",out id))return 87;
        try{
            using(var map=MemoryMappedFile.OpenExisting("PrismStrap."+args[0]))
            using(var view=map.CreateViewAccessor())return Run(view,id);
        }catch(Exception){return 1;}
    }
    static int Run(MemoryMappedViewAccessor view,Guid id){
        string name="PrismStrap.DXGI."+id.ToString("N");
        IntPtr p=Marshal.AllocHGlobal(1024), log=Marshal.AllocHGlobal(512), str=Marshal.StringToHGlobalUni(name);
        Marshal.Copy(new byte[1024],0,p,1024);
        Marshal.Copy(new byte[512],0,log,512);
        Marshal.WriteInt32(p,1024);
        Marshal.WriteInt32(p,40,1); // QPC clock
        Marshal.WriteInt32(p,44,0x20000);
        Marshal.WriteInt32(p,48,16);
        Marshal.WriteInt32(p,64,256);
        Marshal.WriteInt32(p,68,1);
        Marshal.WriteInt32(p,116,120);
        ulong session,consumer=ulong.MaxValue;
        uint err=StartTraceW(out session,name,p);
        if(err!=0)return (int)err;
        Thread worker=null;
        try{
            err=EnableTraceEx2(session,ref dxgi,1,5,0,0,0,IntPtr.Zero);
            if(err!=0)return (int)err;
            Marshal.WriteIntPtr(log,8,str);
            // PROCESS_TRACE_MODE_* from evntcons.h, distinct from session flags.
            const int realTime=0x100, rawTimestamp=0x1000, eventRecord=0x10000000;
            Marshal.WriteInt32(log,28,realTime|rawTimestamp|eventRecord);
            Marshal.WriteIntPtr(log,424,Marshal.GetFunctionPointerForDelegate(receive));
            consumer=OpenTraceW(log);
            if(consumer==ulong.MaxValue)return Marshal.GetLastWin32Error();
            uint result=31;
            worker=new Thread(delegate(){result=ProcessTrace(ref consumer,1,IntPtr.Zero,IntPtr.Zero);});
            worker.IsBackground=true;
            worker.Start();
            int last=0,idle=0;
            while(worker.IsAlive){
                int beat=view.ReadInt32(0);
                if(beat<0 || (beat==last && ++idle>60))return 0;
                if(beat!=last)idle=0;
                last=beat;
                int next=view.ReadInt32(4);
                if(pid!=next){lock(frames){frames.Clear();pid=next;}}
                // ETW flushes partially filled buffers once per second.
                view.Write(8,Rate(Stopwatch.GetTimestamp()-Stopwatch.Frequency));
                view.Write(12,pid);
                view.Write(16,beat);
                Thread.Sleep(100);
            }
            return result==0?31:(int)result;
        }finally{
            ControlTraceW(session,null,p,1);
            if(consumer!=ulong.MaxValue)CloseTrace(consumer);
            if(worker!=null)worker.Join(1500);
            Marshal.FreeHGlobal(p);Marshal.FreeHGlobal(log);Marshal.FreeHGlobal(str);
        }
    }
}

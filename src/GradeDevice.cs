using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Graphics.DirectX.Direct3D11;

// Native Direct3D 11 on Windows x64. All resources belong to this helper.
// Slot numbers follow d3d11.h and dxgi.h (including inherited COM methods).
internal sealed class GradeDevice : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Viewport {public float x,y,width,height,minZ,maxZ;}
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(
        IntPtr adapter,int driver,IntPtr software,int flags,IntPtr levels,int count,int sdk,
        out IntPtr device,out int level,out IntPtr ctx);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr result);
    [DllImport("d3dcompiler_47.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern int D3DCompile(
        byte[] source, IntPtr size, string name, IntPtr defines,IntPtr includes,string entry,string target,
        int flags,int extra,out IntPtr blob,out IntPtr errors);
    [ComImport,Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDxgiAccess {IntPtr GetInterface(ref Guid id);}
    delegate int MakeResource(IntPtr self,int[] desc,IntPtr data,out IntPtr resource);
    delegate int MakeView(IntPtr self,IntPtr resource,IntPtr desc,out IntPtr view);
    delegate int MakeShader(IntPtr self,IntPtr data,IntPtr size,IntPtr linkage,out IntPtr shader);
    delegate IntPtr BlobInfo(IntPtr self);
    delegate void SetTargets(IntPtr ctx,int count,ref IntPtr target,IntPtr depth);
    delegate void SetViewport(IntPtr ctx,int count,ref Viewport viewport);
    delegate void SetTopology(IntPtr ctx,int topology);
    delegate void SetShader(IntPtr ctx,IntPtr shader,IntPtr instances,int count);
    delegate void Bind(IntPtr ctx,int slot,int count,ref IntPtr resource);
    delegate void Upload(IntPtr ctx,IntPtr dest,int index,IntPtr box,float[] data,int pitch,int depth);
    delegate void Copy(IntPtr ctx,IntPtr dest,IntPtr src);
    delegate void Draw(IntPtr ctx,int count,int start);
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgi,ref Guid iid,out IntPtr composition);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr window,uint key,byte alpha,uint flags);
    delegate int MakeSwap(IntPtr factory,IntPtr device,int[] desc,IntPtr output,out IntPtr swap);
    delegate int GetBuffer(IntPtr swap,int index,ref Guid id,out IntPtr buffer);
    delegate int MakeTarget(IntPtr comp,IntPtr hwnd,int top,out IntPtr root);
    delegate int MakeVisual(IntPtr comp,out IntPtr visual);
    delegate int SetObject(IntPtr self,IntPtr content);
    delegate int Commit(IntPtr comp);
    delegate int Present(IntPtr swap,int sync,int flags);
    IntPtr chain,composition,tree,visual;
    Present present;
    public bool Composed {get{return chain!=IntPtr.Zero;}}

    // Send the render target straight to DWM. No GPU readback or full-window
    // UpdateLayeredWindow on the normal Windows 10/11 path.
    bool OpenComposition(IntPtr dxgi,int w,int h,out IntPtr back){
        back=IntPtr.Zero;
        var factoryId=new Guid("50C83A1C-E072-4C48-87B0-3630FA36A6D0");
        var compositionId=new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
        IntPtr factory=IntPtr.Zero;
        try{
            Check(CreateDXGIFactory1(ref factoryId,out factory));
            // DXGI_SWAP_CHAIN_DESC1: BGRA8, double buffering, flip sequential.
            int[] desc={w,h,87,0,1,0,32,2,0,3,1,0};
            Check(Method<MakeSwap>(factory,24)(factory,device,desc,IntPtr.Zero,out chain));
            Check(Method<GetBuffer>(chain,9)(chain,0,ref textureId,out back));
            Check(DCompositionCreateDevice(dxgi,ref compositionId,out composition));
            Check(Method<MakeTarget>(composition,6)(composition,host,1,out tree));
            Check(Method<MakeVisual>(composition,7)(composition,out visual));
            Check(Method<SetObject>(visual,15)(visual,chain));
            Check(Method<SetObject>(tree,3)(tree,visual));
            Check(Method<Commit>(composition,3)(composition));
            present=Method<Present>(chain,8);
            if(!SetLayeredWindowAttributes(host,0,255,2))throw new InvalidOperationException();
            return true;
        }catch(Exception){
            Release(ref back);
            CloseComposition();
            return false;
        }finally{Release(ref factory);}
    }
    void CloseComposition(){
        Release(ref visual);Release(ref tree);Release(ref composition);Release(ref chain);
    }
    delegate int GetDc(IntPtr surface,int discard,out IntPtr dc);
    delegate int FreeDc(IntPtr surface,IntPtr dirty);
    [StructLayout(LayoutKind.Sequential)] struct Pair {public int x,y;}
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(
        IntPtr host,IntPtr dst,IntPtr pos,ref Pair size,IntPtr source,ref Pair origin,uint key,IntPtr blend,uint flags);
    IntPtr host,surfaceDC;
    Pair size;
    GetDc getDC;
    FreeDc releaseDC;
    SetTargets targets;
    static T Method<T>(IntPtr obj,int slot) where T:class {
        var address=Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(address,typeof(T));
    }
    static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
    static void Release(ref IntPtr p){if(p!=IntPtr.Zero){Marshal.Release(p);p=IntPtr.Zero;}}
    static Guid textureId=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    IntPtr device,ctx,target,vs,ps,constants,texture,srv;
    IntPtr previous,oldView;
    float[] values=new float[12];
    int frame;
    Upload upload;
    Bind bind;
    Copy copy;
    Draw draw;
    public IDirect3DDevice CaptureDevice {get; private set;}

    IntPtr Compile(byte[] source,string pass,int slot){
        IntPtr blob,errors,shader;
        int hr=D3DCompile(source,(IntPtr)source.Length,"Grade.hlsl",IntPtr.Zero,IntPtr.Zero,pass,
            pass=="VS"?"vs_5_0":"ps_5_0",0,0,out blob,out errors);
        try{
            if(hr<0 && errors!=IntPtr.Zero)
                throw new InvalidDataException(Marshal.PtrToStringAnsi(Method<BlobInfo>(errors,3)(errors)));
            Check(hr);
            Check(Method<MakeShader>(device,slot)(device,Method<BlobInfo>(blob,3)(blob),
                Method<BlobInfo>(blob,4)(blob),IntPtr.Zero,out shader));
            return shader;
        }finally{Release(ref errors);Release(ref blob);}
    }

    IntPtr CreateCaptureDevice(){
        int level;
        Check(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,
            out device,out level,out ctx));
        Guid dxgiId=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        IntPtr dxgi=IntPtr.Zero,rt=IntPtr.Zero;
        try{
            Check(Marshal.QueryInterface(device,ref dxgiId,out dxgi));
            Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out rt));
            CaptureDevice=(IDirect3DDevice)Marshal.GetObjectForIUnknown(rt);
            return dxgi;
        }catch{Release(ref dxgi);throw;}
        finally{Release(ref rt);}
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Mapped {public IntPtr data;public int pitch,depth;}
    delegate int MapResource(IntPtr ctx,IntPtr texture,int index,int access,int flags,out Mapped mapped);
    delegate void UnmapResource(IntPtr ctx,IntPtr texture,int index);
    MapResource map;
    UnmapResource unmap;

    public void OpenReadback(int w,int h){
        var dxgi=CreateCaptureDevice();
        Release(ref dxgi);
        // BGRA8 staging texture, CPU read access only.
        int[] desc={w,h,1,1,87,1,0,3,0,0x20000,0};
        Check(Method<MakeResource>(device,5)(device,desc,IntPtr.Zero,out texture));
        copy=Method<Copy>(ctx,47);
        map=Method<MapResource>(ctx,14);
        unmap=Method<UnmapResource>(ctx,15);
    }
    public void ReadPixels(IDirect3DSurface surface,Action<IntPtr,int> consume){
        var source=((IDxgiAccess)surface).GetInterface(ref textureId);
        try{copy(ctx,texture,source);}finally{Release(ref source);}
        Mapped pixels;
        Check(map(ctx,texture,0,1,0,out pixels));
        try{consume(pixels.data,pixels.pitch);}finally{unmap(ctx,texture,0);}
    }

    public void Open(IntPtr host,int w,int h,int frameWidth,int frameHeight,float[] settings){
        this.host=host;
        size=new Pair{x=w,y=h};
        IntPtr dxgi=CreateCaptureDevice(),back=IntPtr.Zero;
        try{
            if(!OpenComposition(dxgi,w,h,out back)){
                Check(Method<MakeResource>(device,5)(device,new int[]{w,h,1,1,87,1,0,0,32,0,512},IntPtr.Zero,out back));
                var surfaceId=new Guid("4AE63092-6327-4C1B-80AE-BFE12EA32B86");
                Check(Marshal.QueryInterface(back,ref surfaceId,out surfaceDC));
                getDC=Method<GetDc>(surfaceDC,11);
                releaseDC=Method<FreeDc>(surfaceDC,12);
            }
            Check(Method<MakeView>(device,9)(device,back,IntPtr.Zero,out target));
        }finally{Release(ref dxgi);Release(ref back);}
        byte[] code;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Grade.hlsl"))
        using(var reader=new BinaryReader(stream))code=reader.ReadBytes((int)stream.Length);
        vs=Compile(code,"VS",12);
        ps=Compile(code,"PS",15);
        Check(Method<MakeResource>(device,3)(device,new int[]{48,0,4,0,0,0},IntPtr.Zero,out constants));
        Check(Method<MakeResource>(device,5)(device,new int[]{frameWidth,frameHeight,1,1,87,1,0,0,8,0,0},IntPtr.Zero,out texture));
        Check(Method<MakeView>(device,7)(device,texture,IntPtr.Zero,out srv));
        Array.Copy(settings,values,settings.Length);
        upload=Method<Upload>(ctx,48);
        if(values[9]>0){
            Check(Method<MakeResource>(device,5)(device,new int[]{frameWidth,frameHeight,1,1,87,1,0,0,8,0,0},IntPtr.Zero,out previous));
            Check(Method<MakeView>(device,7)(device,previous,IntPtr.Zero,out oldView));
        }
        Method<Bind>(ctx,16)(ctx,0,1,ref constants);
        targets=Method<SetTargets>(ctx,33);
        var viewport=new Viewport{width=w,height=h,maxZ=1};
        Method<SetViewport>(ctx,44)(ctx,1,ref viewport);
        Method<SetTopology>(ctx,24)(ctx,4);
        Method<SetShader>(ctx,11)(ctx,vs,IntPtr.Zero,0);
        Method<SetShader>(ctx,9)(ctx,ps,IntPtr.Zero,0);
        bind=Method<Bind>(ctx,8);
        copy=Method<Copy>(ctx,47);
        draw=Method<Draw>(ctx,13);
    }

    public void Render(IDirect3DSurface surface){
        var src=((IDxgiAccess)surface).GetInterface(ref textureId);
        try{copy(ctx,texture,src);}finally{Release(ref src);}
        if(frame==0 || values[8]>0){
            values[10]=frame%1024;
            upload(ctx,constants,0,IntPtr.Zero,values,0,0);
        }
        if(frame==0 && previous!=IntPtr.Zero)copy(ctx,previous,texture);
        frame++;
        if(previous!=IntPtr.Zero)bind(ctx,1,1,ref oldView);
        targets(ctx,1,ref target,IntPtr.Zero);
        bind(ctx,0,1,ref srv);
        draw(ctx,3,0);
        var empty=IntPtr.Zero;
        bind(ctx,0,1,ref empty);
        if(previous!=IntPtr.Zero){
            bind(ctx,1,1,ref empty);
            // Keep the just-rendered texture as history instead of copying it.
            var temp=previous;previous=texture;texture=temp;
            temp=oldView;oldView=srv;srv=temp;
        }
        if(Composed){Check(present(chain,0,0));return;}
        IntPtr dc;
        var origin=new Pair();
        Check(getDC(surfaceDC,0,out dc));
        try{
            if(!UpdateLayeredWindow(host,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref origin,0,IntPtr.Zero,4))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }finally{Check(releaseDC(surfaceDC,IntPtr.Zero));}
    }
    public void Dispose(){
        if(CaptureDevice!=null)CaptureDevice.Dispose();
        Release(ref oldView);Release(ref previous);Release(ref srv);Release(ref texture);Release(ref constants);Release(ref vs);Release(ref ps);
        Release(ref target);Release(ref ctx);CloseComposition();Release(ref surfaceDC);Release(ref device);
    }
}

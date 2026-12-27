using System;
using System.IO;
using System.Text;

internal sealed class ReplayFrame {
    internal readonly long Time;
    internal readonly byte[] Jpeg;
    internal ReplayFrame(long milliseconds,byte[] jpeg){Time=milliseconds;Jpeg=jpeg;}
    internal long Age(long now){return Math.Max(0,now-Time);}
}

// Classic single-stream MJPEG AVI. Each frame is independently decodable.
// Resample the capture timestamps so a slow machine does not speed up the clip.
internal static class ReplayMovie {
    internal const int Fps=24;
    static void Tag(BinaryWriter b,string name){b.Write(Encoding.ASCII.GetBytes(name));}
    static long Begin(BinaryWriter b,string tag,string type){
        Tag(b,tag);
        long offset=b.BaseStream.Position;
        b.Write(0);Tag(b,type);
        return offset;
    }
    static void Finish(BinaryWriter b,long offset){
        long end=b.BaseStream.Position;
        b.BaseStream.Position=offset;
        b.Write(checked((int)(end-offset-4)));
        b.BaseStream.Position=end;
    }
    internal static void Write(Stream stream,ReplayFrame[] frames,int w,int h,long end){
        if(frames.Length==0||w<2||h<2||w>1280||h>720)throw new InvalidDataException();
        long duration=frames[0].Age(end);
        if(duration>60000)throw new InvalidDataException();
        int count=Math.Max(1,(int)((duration*Fps+999)/1000));
        int largest=0;
        foreach(var f in frames)largest=Math.Max(largest,f.Jpeg.Length);
        using(var b=new BinaryWriter(stream,Encoding.ASCII,true)){
            long avi=Begin(b,"RIFF","AVI ");
            long header=Begin(b,"LIST","hdrl");
            Tag(b,"avih");b.Write(56);
            b.Write(1000000/Fps);b.Write(largest*Fps);b.Write(0);b.Write(0x10); // AVIF_HASINDEX
            b.Write(count);b.Write(0);b.Write(1);b.Write(largest);
            b.Write(w);b.Write(h);b.Write(new byte[16]);

            long track=Begin(b,"LIST","strl");
            Tag(b,"strh");b.Write(56);Tag(b,"vids");Tag(b,"MJPG");
            b.Write(0);b.Write(0);b.Write(0);
            b.Write(1);b.Write(Fps);b.Write(0);b.Write(count);
            b.Write(largest);b.Write(-1);b.Write(0);
            b.Write(0);b.Write((short)w);b.Write((short)h);

            Tag(b,"strf");b.Write(40);b.Write(40);b.Write(w);b.Write(h);
            b.Write((short)1);b.Write((short)24);Tag(b,"MJPG");
            b.Write(w*h*3);b.Write(new byte[16]);
            Finish(b,track);Finish(b,header);

            long movie=Begin(b,"LIST","movi");
            var offsets=new int[count];
            var lengths=new int[count];
            int current=0;
            for(int i=0;i<count;i++){
                long time=frames[0].Time+i*1000L/Fps;
                while(current+1<frames.Length&&frames[current+1].Time<=time)current++;
                byte[] jpeg=frames[current].Jpeg;
                offsets[i]=checked((int)(stream.Position-movie-4));
                lengths[i]=jpeg.Length;
                Tag(b,"00dc");b.Write(jpeg.Length);b.Write(jpeg);
                if((jpeg.Length&1)!=0)b.Write((byte)0);
            }
            Finish(b,movie);
            Tag(b,"idx1");b.Write(count*16);
            for(int i=0;i<count;i++){
                Tag(b,"00dc");b.Write(0x10);b.Write(offsets[i]);b.Write(lengths[i]);
            }
            Finish(b,avi);
        }
    }
}

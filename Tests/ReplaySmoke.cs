using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

// A one-second clip with two source timestamps. No game, desktop or microphone.
class ReplaySmoke {
    static byte[] Frame(Color color){
        using(var image=new Bitmap(320,180))
        using(var data=new MemoryStream()){
            using(var g=Graphics.FromImage(image))g.Clear(color);
            image.Save(data,ImageFormat.Jpeg);
            return data.ToArray();
        }
    }
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidDataException("Replay: "+name);
    }
    static string Tag(BinaryReader r){return Encoding.ASCII.GetString(r.ReadBytes(4));}
    static void Main(){
        var frames=new[]{new ReplayFrame(5000,Frame(Color.Red)),new ReplayFrame(5500,Frame(Color.Blue))};
        using(var file=new MemoryStream()){
            ReplayMovie.Write(file,frames,320,180,6000);
            var r=new BinaryReader(file);
            file.Position=0;
            Check(Tag(r)=="RIFF"&&r.ReadInt32()==file.Length-8&&Tag(r)=="AVI ","header");
            file.Position=48;
            Check(r.ReadInt32()==24,"frame count");
            file.Position=12;
            Check(Tag(r)=="LIST","header list");
            int headerSize=r.ReadInt32();
            file.Position+=headerSize;
            Check(Tag(r)=="LIST","movie list");
            int size=r.ReadInt32();
            long start=file.Position;
            Check(Tag(r)=="movi","movie data");
            file.Position=start+size;
            Check(Tag(r)=="idx1"&&r.ReadInt32()==24*16,"index size");
            for(int i=0;i<24;i++){
                Check(Tag(r)=="00dc"&&r.ReadInt32()==16,"keyframe");
                int offset=r.ReadInt32(),length=r.ReadInt32();
                long next=file.Position;
                file.Position=start+offset;
                Check(Tag(r)=="00dc"&&r.ReadInt32()==length,"index offset");
                using(var data=new MemoryStream(r.ReadBytes(length)))
                using(var image=new Bitmap(data)){
                    var pixel=image.GetPixel(32,18);
                    Check(i<12?pixel.R>200:pixel.B>200,"frame timing");
                }
                file.Position=next;
            }
            Check(file.Position==file.Length,"index end");
            string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
            try{
                string avi=Path.Combine(dir,"Roblox-Test.avi");
                File.WriteAllBytes(avi,file.ToArray());
                ClipExport.Encode(ClipExport.Latest(dir),3);
                var mp4=File.ReadAllBytes(Path.ChangeExtension(avi,"mp4"));
                Check(mp4.Length>100&&Encoding.ASCII.GetString(mp4,4,4)=="ftyp","MP4 container");
                Check(new FileInfo(avi).Length==file.Length,"original retained");
                Console.WriteLine("MP4 export OK");
            }finally{Directory.Delete(dir,true);}
        }
        Console.WriteLine("Replay AVI index, JPEG decode and 24 FPS timing OK");
    }
}

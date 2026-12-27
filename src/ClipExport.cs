using System;
using System.IO;
using System.Linq;
using System.Threading;
using Windows.Foundation;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

// All waits run on a dedicated MTA writer, never on the HUD thread.
internal static class ClipExport {
    static T Wait<T>(IAsyncOperation<T> operation){
        using(var done=new ManualResetEventSlim()){
            operation.Completed=(op,status)=>done.Set();
            done.Wait();
            return operation.GetResults();
        }
    }
    internal static string Latest(string folder){
        if(!Directory.Exists(folder))return null;
        return Directory.EnumerateFiles(folder,"Roblox-*.avi")
            .Where(p=>String.Equals(Path.GetExtension(p),".avi",StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p=>File.GetLastWriteTimeUtc(p)).FirstOrDefault();
    }
    internal static void Encode(string path,int bitrate){
        string output=Path.ChangeExtension(path,"mp4");
        for(int i=2;File.Exists(output);i++)
            output=Path.ChangeExtension(path,null)+"-"+i+".mp4";
        string temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".mp4");
        using(File.Create(temp)){}
        try{
            var input=Wait(StorageFile.GetFileFromPathAsync(path));
            var destination=Wait(StorageFile.GetFileFromPathAsync(temp));
            var source=Wait(MediaEncodingProfile.CreateFromFileAsync(input)).Video;
            if(source==null||source.Width==0||source.Height==0)throw new InvalidDataException();
            var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
            profile.Audio=null;
            profile.Video.Width=source.Width;
            profile.Video.Height=source.Height;
            profile.Video.FrameRate.Numerator=ReplayMovie.Fps;
            profile.Video.FrameRate.Denominator=1;
            profile.Video.Bitrate=(uint)bitrate*1000000;
            var encoder=new MediaTranscoder();
            var job=Wait(encoder.PrepareFileTranscodeAsync(input,destination,profile));
            if(!job.CanTranscode)throw new NotSupportedException(job.FailureReason.ToString());
            using(var done=new ManualResetEventSlim()){
                var action=job.TranscodeAsync();
                action.Completed=(op,status)=>done.Set();
                done.Wait();
                action.GetResults();
            }
            if(new FileInfo(temp).Length==0)throw new InvalidDataException();
            File.Move(temp,output);
        }finally{
            try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

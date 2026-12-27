using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using Windows.Media.Control;
using System.Text.RegularExpressions;
using FilePath=System.IO.Path;

partial class Engine {
    string RpcId{get{return DiscordPresence.Valid(DefaultApplicationId)?DefaultApplicationId:s.discordId;}}
    DiscordPresence rpc;
    Process filter;
    string filterError="";
    bool requestedStop;
    int nextFilter,restarts;
    bool HeavyEffects{get{return s.effects&&!(s.eco&&s.ecoEffects);}}
    bool NeutralGrade{get{return s.gamma==1 && s.contrast==1 && s.saturation==1 && s.warmth==0 && s.sharpness==0 && (!s.effects||s.grain==0) && (!HeavyEffects||(s.bloom==0&&s.blur==0));}}
    static readonly double[][] profiles={
        new[]{1.04,1.10,1.06,.10,.28},
        new[]{1.09,1.18,.88,.34,.14},
        new[]{1.01,1.12,1.0,-.08,.64},
        new[]{1.0,1.0,1.0,0.0,0.0}
    };
    void ValidateFeatures(){
        // Older versions forced this flag off when there was no application ID.
        if(!DiscordPresence.Valid(s.discordId)){
            if(!s.rpcPreferenceSet)s.discord=true;
            s.discordId="";
        }
        s.rpcPreferenceSet=true;
        if(!(s.gamma>=.7 && s.gamma<=1.5 && s.contrast>=.7 && s.contrast<=1.35 &&
            s.saturation>=0 && s.saturation<=1.5 && Math.Abs(s.warmth)<=1 && s.sharpness>=0 && s.sharpness<=1)){
            s.graphics=false;SetProfile(0);
        }
    }
    void SetProfile(int i){
        var a=profiles[i];
        if(i==3)s.bloom=s.grain=s.blur=0;
        s.gamma=a[0];s.contrast=a[1];s.saturation=a[2];s.warmth=a[3];s.sharpness=a[4];
    }
    void UpdateDiscord(){
        string id=RpcId;
        string rpcNick=s.streamer?"Streamer":username;
        bool wanted=!(s.streamer&&s.hideRpc)&&attached && pid!=0 && s.discord && DiscordPresence.Valid(id);
        if(rpc!=null && (!wanted || rpc.ApplicationId!=id || rpc.GamePid!=pid || rpc.Nickname!=rpcNick)){rpc.Dispose();rpc=null;}
        if(wanted && rpc==null)rpc=new DiscordPresence(id,rpcNick,pid,sessionTime.Elapsed,BuildVersion);
    }
    void StopFeatures(){
        if(rpc!=null){rpc.Dispose();rpc=null;}
        if(filter!=null){
            RequestStop();
            filter.WaitForExit(1500);filter.Dispose();filter=null;
        }
    }
    void RequestStop(){
        if(requestedStop || filter==null)return;
        requestedStop=true;
        try{filter.StandardInput.Close();}catch(IOException){}
    }
    void UpdateFilter(bool active){
        if(filter!=null && filter.HasExited){
            int code=filter.ExitCode;
            filter.WaitForExit(1500);filter.Dispose();filter=null;
            if(!requestedStop && code!=0){
                switch(code){
                    case 5:filterError="Windows не разрешила захват окна";break;
                    case 10:filterError="Захват окна недоступен в этой версии Windows";break;
                    case 14:filterError="Нет кадров. Выберите оконный режим";break;
                    case 15:case 16:case 17:
                        if(++restarts>5)filterError="Размер кадра нестабилен. Откройте игру в окне";
                        break;
                    default:filterError="Фильтр недоступен · код "+code;break;
                }
            }
            nextFilter=beat+10;
        }
        if(!active || !s.graphics || NeutralGrade){
            RequestStop();
            if(!active)restarts=0;
            return;
        }
        if(filter!=null || filterError!="" || beat<nextFilter)return;
        try{
            var path=exe;
            var hudHandle=overlay;
            var args=String.Format(CultureInfo.InvariantCulture,"{0} {1} {2} {3:F3} {4:F3} {5:F3} {6:F3} {7:F3} {8:F3} {9:F3} {10:F3} {11}",
                game.ToInt64(),hudHandle.ToInt64(),pid,s.gamma,s.contrast,s.saturation,s.warmth,s.sharpness,HeavyEffects?s.bloom:0,s.effects?s.grain:0,HeavyEffects?s.blur:0,IntPtr.Zero.ToInt64());
            args+=" "+IntPtr.Zero.ToInt64().ToString(CultureInfo.InvariantCulture);
            using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){

                filter=Process.Start(new ProcessStartInfo(path,"--filter "+args){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true});
            }
            requestedStop=false;
        }catch(Exception e){filterError=e.GetBaseException().Message;}
    }
    string StartupLink{get{return FilePath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"PrismStrap.lnk");}}
    string UpdateFlag{get{return FilePath.Combine(folder,"auto-update.txt");}}
    static System.Threading.Tasks.Task<T> MediaTask<T>(Windows.Foundation.IAsyncOperation<T> operation){
        var result=new System.Threading.Tasks.TaskCompletionSource<T>();
        operation.Completed=(op,status)=>{
            try{result.TrySetResult(op.GetResults());}
            catch(Exception e){result.TrySetException(e);}
        };
        return result.Task;
    }
    async void Music(int action){
        Action<string> display=text=>track=text;
        try{
            var manager=await MediaTask(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var player=manager.GetCurrentSession();
            if(player==null){display("Запустите музыку в плеере Windows");return;}
            bool ok=true;
            if(action==-1)ok=await MediaTask(player.TrySkipPreviousAsync());
            if(action==1)ok=await MediaTask(player.TryTogglePlayPauseAsync());
            if(action==2)ok=await MediaTask(player.TrySkipNextAsync());
            if(!ok){display("Плеер не поддерживает эту команду");return;}
            if(action!=0)await System.Threading.Tasks.Task.Delay(350);
            var data=await MediaTask(player.TryGetMediaPropertiesAsync());
            string text=(String.IsNullOrEmpty(data.Artist)?"":data.Artist+" · ")+data.Title;
            display(String.IsNullOrWhiteSpace(text)?player.SourceAppUserModelId:text);
        }catch(Exception){display("Нет доступа к системному медиасеансу");}
    }
}

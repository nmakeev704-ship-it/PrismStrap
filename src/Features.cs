using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;

public partial class Prism {
    int moduleTab;
    TextBlock moduleStatus;
    Border rpcSwitch;
    DiscordPresence rpc;
    Process filter;
    string filterError="";
    bool requestedStop;
    int nextFilter,restarts;
    bool NeutralGrade{get{return s.gamma==1 && s.contrast==1 && s.saturation==1 && s.warmth==0 && s.sharpness==0 && s.bloom==0 && s.grain==0 && s.blur==0;}}
    static readonly double[][] profiles={
        new[]{1.04,1.10,1.06,.10,.28},
        new[]{1.09,1.18,.88,.34,.14},
        new[]{1.01,1.12,1.0,-.08,.64},
        new[]{1.0,1.0,1.0,0.0,0.0}
    };
    void ValidateFeatures(){
        if(!DiscordPresence.Valid(s.discordId)){
            s.discord=false;
            if(s.discordId==null || s.discordId.Length>20 || !System.Text.RegularExpressions.Regex.IsMatch(s.discordId,@"^[0-9]*$"))s.discordId="";
        }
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
        bool wanted=attached && pid!=0 && s.discord && DiscordPresence.Valid(s.discordId);
        if(rpc!=null && (!wanted || rpc.ApplicationId!=s.discordId)){rpc.Dispose();rpc=null;}
        if(wanted && rpc==null)rpc=new DiscordPresence(s.discordId);
    }
    void StopFeatures(){
        if(rpc!=null){rpc.Dispose();rpc=null;}
        if(filter!=null){
            RequestStop();
            filter.Dispose();filter=null;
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
            filter.Dispose();filter=null;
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
            var path=Path.Combine(root,"PrismFilter.exe");
            var hudHandle=new WindowInteropHelper(hud).Handle;
            var args=String.Format(CultureInfo.InvariantCulture,"{0} {1} {2} {3:F3} {4:F3} {5:F3} {6:F3} {7:F3} {8:F3} {9:F3} {10:F3} {11}",
                game.ToInt64(),hudHandle.ToInt64(),pid,s.gamma,s.contrast,s.saturation,s.warmth,s.sharpness,s.bloom,s.grain,s.blur,new WindowInteropHelper(aim).Handle.ToInt64());
            args+=" "+new WindowInteropHelper(keyWindow).Handle.ToInt64().ToString(CultureInfo.InvariantCulture);
            using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                verify("PrismFilter.exe");
                filter=Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true});
            }
            requestedStop=false;
        }catch(Exception e){filterError=e.GetBaseException().Message;}
    }
    void UpdateModuleStatus(){
        if(moduleStatus==null)return;
        if(moduleTab==0 || moduleTab==3){
            moduleStatus.Text=filterError!=""?filterError:!s.graphics?"Обработка окна Roblox через Direct3D 11":
                NeutralGrade?"Без эффектов · захват окна отключён":"Применится после закрытия меню · локальный захват окна";
            moduleStatus.Foreground=filterError!=""?B("F2BB69"):muted;
        }else if(moduleTab==1){
            var valid=DiscordPresence.Valid(s.discordId);
            rpcSwitch.IsEnabled=valid;rpcSwitch.Opacity=valid?1:.4;
            moduleStatus.Text=!valid?"Введите числовой Application ID":!s.discord?"Статус не публикуется":
                rpc==null?"Ожидание игры":rpc.Status;
            moduleStatus.Foreground=s.discord?accent:muted;
        }
        moduleStatus.ToolTip=moduleStatus.Text;
    }
    FrameworkElement ModuleTabs(){
        string[] labels={"Графика","Discord RPC","DLL-модули","Эффекты"};
        var strip=new Grid();
        for(int i=0;i<labels.Length;i++){
            int index=i;
            bool selected=i==moduleTab;
            strip.ColumnDefinitions.Add(new ColumnDefinition());
            var label=T(labels[i],20,selected?accent:muted,selected);
            label.TextAlignment=TextAlignment.Center;
            var button=Click(label,delegate{moduleTab=index;Layout();},selected?B("24282B"):card,47);
            Grid.SetColumn(button,i);strip.Children.Add(button);
        }
        var tabs=Outline(Box(strip,card,5),line,14);tabs.Width=800;return tabs;
    }
    void FeatureHeader(string title,Border toggle){
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(T(title,22,ink,true));
        moduleStatus=T("",17,muted);
        text.Children.Add(moduleStatus);
        var head=Outline(Box(Pair(text,toggle),card),line);
        head.Height=78;head.Padding=new Thickness(22,0,20,0);
        head.Margin=new Thickness(0,0,0,14);content.Children.Add(head);
    }
    void GraphicsOptions(){
        FeatureHeader("Цветокоррекция",Toggle(s.graphics,delegate{s.graphics=!s.graphics;filterError="";restarts=0;}));
        string[] labels={"Естественный","Кино","Чёткость","Без эффектов"};
        var bar=new Grid();
        var buttons=new Border[4];
        Action highlight=delegate{
            for(int i=0;i<4;i++){
                var a=profiles[i];
                bool selected=s.gamma==a[0] && s.contrast==a[1] && s.saturation==a[2] && s.warmth==a[3] && s.sharpness==a[4];
                buttons[i].BorderBrush=selected?accent:line;
                ((TextBlock)buttons[i].Child).Foreground=selected?accent:ink;
            }
        };
        for(int i=0;i<4;i++){
            int index=i;
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            var button=Button(labels[i],delegate{SetProfile(index);Changed();Layout();});
            button.Margin=new Thickness(i==0?0:5,0,i==3?0:5,0);
            buttons[i]=button;Grid.SetColumn(button,i);bar.Children.Add(button);
        }
        highlight();
        bar.Margin=new Thickness(0,0,0,14);content.Children.Add(bar);
        var sliders=new StackPanel();
        Action changed=delegate{highlight();Changed();};
        sliders.Children.Add(Adjustment("Гамма",.7,1.5,s.gamma,v=>s.gamma=v,changed));
        sliders.Children.Add(Adjustment("Контраст",.7,1.35,s.contrast,v=>s.contrast=v,changed));
        sliders.Children.Add(Adjustment("Насыщенность",0,1.5,s.saturation,v=>s.saturation=v,changed));
        sliders.Children.Add(Adjustment("Температура",-1,1,s.warmth,v=>s.warmth=v,changed));
        sliders.Children.Add(Adjustment("Резкость",0,1,s.sharpness,v=>s.sharpness=v,changed));
        var b=Outline(Box(sliders,card),line);
        b.Padding=new Thickness(22,4,22,4);content.Children.Add(b);
    }
    FrameworkElement Adjustment(string label,double min,double max,double value,Action<double> setter,Action changed){
        var number=T(value.ToString("F2"),19,accent,true);
        number.Width=86;number.TextAlignment=TextAlignment.Right;
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,Width=432,TickFrequency=.01,IsSnapToTickEnabled=true,
            SmallChange=.01,LargeChange=.1,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center,
            Height=32,Opacity=0,Cursor=System.Windows.Input.Cursors.Hand};
        System.Windows.Automation.AutomationProperties.SetName(slider,label);
        var track=new Grid{Width=432,Height=32,VerticalAlignment=VerticalAlignment.Center};
        var empty=Box(null,B("373737"),0,3);empty.Height=5;empty.Width=416;
        var fill=Box(null,accent,0,3);fill.Height=5;fill.HorizontalAlignment=HorizontalAlignment.Left;
        fill.Margin=new Thickness(8,0,0,0);
        var knob=Box(null,ink,0,10);knob.Width=knob.Height=16;knob.HorizontalAlignment=HorizontalAlignment.Left;
        track.Children.Add(empty);track.Children.Add(fill);track.Children.Add(knob);track.Children.Add(slider);
        Action sync=delegate{
            fill.Width=416*(slider.Value-min)/(max-min);
            knob.Margin=new Thickness(fill.Width,0,0,0);
        };
        sync();
        slider.GotKeyboardFocus+=delegate{knob.Background=accent;};
        slider.LostKeyboardFocus+=delegate{knob.Background=ink;};
        slider.ValueChanged+=delegate{
            double next=Math.Round(slider.Value,2);setter(next);
            number.Text=next.ToString("F2");sync();changed();
        };
        var row=Pair(T(label,20),H(track,number));row.Height=50;return row;
    }
    void DiscordOptions(){
        rpcSwitch=Toggle(s.discord,delegate{
            if(!s.discord && !DiscordPresence.Valid(s.discordId))return;
            s.discord=!s.discord;UpdateDiscord();
        });
        FeatureHeader("Discord Rich Presence",rpcSwitch);
        var input=new TextBox{Text=s.discordId,MaxLength=20,Width=305,Background=rail,Foreground=ink,CaretBrush=accent,
            BorderThickness=new Thickness(0),FontSize=20,VerticalAlignment=VerticalAlignment.Center,IsReadOnly=s.discord};
        input.TextChanged+=delegate{
            if(!s.discord && !System.Text.RegularExpressions.Regex.IsMatch(input.Text,@"\A[0-9]*\z")){
                input.Text=s.discordId;input.CaretIndex=input.Text.Length;return;
            }
            s.discordId=input.Text;Changed();
        };
        var field=Outline(Box(input,rail),B("505050"),10);field.Padding=new Thickness(11,0,11,0);field.Height=46;
        Row("Application ID",field,s.discord?"Для редактирования выключите RPC":"Только ID приложения, без токена");
        var info=new StackPanel();
        info.Children.Add(T("Статус в профиле",17,muted));
        var main=T("Играет в Roblox",24,ink,true);main.Margin=new Thickness(0,7,0,2);info.Children.Add(main);
        info.Children.Add(T("PrismStrap HUD  ·  время сеанса",19,accent));
        var box=Outline(Box(info,card,22),line);
        content.Children.Add(box);
        var note=T("Нужен Discord для Windows. Игровой ник и сервер не передаются.",17,muted);
        note.Margin=new Thickness(2,12,0,0);content.Children.Add(note);
    }
}

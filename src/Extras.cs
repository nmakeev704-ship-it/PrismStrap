using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Text.RegularExpressions;
using Windows.Media.Control;
using FilePath=System.IO.Path;

public partial class Prism {
    string StartupLink{get{return FilePath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"PrismStrap.lnk");}}
    string UpdateFlag{get{return FilePath.Combine(folder,"auto-update.txt");}}
    void SystemRows(){
        Row("Уведомления",Toggle(s.alerts,()=>s.alerts=!s.alerts),"Подтверждения переключений в меню");
        Row("Запуск вместе с Roblox",Toggle(File.Exists(StartupLink),delegate{
            try{
                if(File.Exists(StartupLink))File.Delete(StartupLink);
                else{
                    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    dynamic link=shell.CreateShortcut(StartupLink);
                    link.TargetPath=FilePath.Combine(root,"PrismStrap.exe");
                    link.WorkingDirectory=root;link.Save();
                }
            }catch(Exception){notice="Ошибка автозапуска";}
        }),"Ярлык в автозагрузке Windows · ожидание игры в фоне");
        Row("Локальное автообновление",Toggle(File.Exists(UpdateFlag),delegate{
            try{
                Directory.CreateDirectory(folder);
                if(File.Exists(UpdateFlag))File.Delete(UpdateFlag);
                else File.WriteAllText(UpdateFlag,root);
            }catch(Exception){notice="Ошибка записи";}
        }),"При запуске EXE · только для доверенных исходников");
    }
    Window aim;
    Border sample;
    Stopwatch sessionTime=new Stopwatch();
    Queue<int> history=new Queue<int>();
    TextBlock toast,trackLabel;
    DateTime until;
    string message="";
    int centerTab;
    static string Hex(string code,string fallback){return Regex.IsMatch(code??"",@"\A[0-9A-Fa-f]{6}\z")?code:fallback;}
    void InitExtras(){
        if(s.favorites==null)s.favorites=new List<string>();
        s.tint=Hex(s.tint,"A9CBDD");s.baseColor=Hex(s.baseColor,"0B0B0B");s.aimColor=Hex(s.aimColor,"65FBD5");
        if(!(s.length>=1&&s.length<=24&&s.stroke>=1&&s.stroke<=6&&s.gap>=0&&s.gap<=16&&s.shape>=0&&s.shape<=2)){
            s.length=9;s.stroke=2;s.gap=4;s.shape=0;
        }
        if(!(s.bloom>=0&&s.bloom<=1&&s.grain>=0&&s.grain<=1&&s.blur>=0&&s.blur<=1))s.bloom=s.grain=s.blur=0;
        ApplyTheme();
        aim=new Window{Width=104,Height=104,ShowActivated=false,ShowInTaskbar=false,Topmost=true,
            Background=Brushes.Transparent,WindowStyle=WindowStyle.None,AllowsTransparency=true,ResizeMode=ResizeMode.NoResize};
        aim.Closing+=(o,e)=>{if(!closing)e.Cancel=true;};
    }
    void ApplyTheme(){
        bg=rail=B(s.baseColor);
        var c=((SolidColorBrush)bg).Color;
        card=new SolidColorBrush(Color.FromRgb((byte)(c.R*.88+10),(byte)(c.G*.88+10),(byte)(c.B*.88+10)));
    }
    void Tell(string text){message=text;until=DateTime.UtcNow.AddSeconds(3);}
    void Notify(Border b,bool old){Tell((b.Tag??"Модуль")+(old?" · выкл.":" · вкл."));}
    void HudExtras(){
        Row("График FPS",Toggle(s.graph,()=>{s.graph=!s.graph;history.Clear();}),"Последние 80 замеров счётчика");
        Row("Время сессии",Toggle(s.session,()=>s.session=!s.session));
    }
    int historyRevision;
    void AddExtras(StackPanel p,Action sep,HudParts view){
        if(s.graph && s.fps){
            sep();
            var graph=new Canvas{Width=120,Height=32,Background=card};
            var curve=new System.Windows.Shapes.Polyline{Stroke=accent,StrokeThickness=1.7};
            view.curve=curve;
            graph.Children.Add(curve);
            graph.Children.Add(view.waiting=T("  Замер FPS…",14,muted));
            p.Children.Add(graph);
        }
        if(s.session){
            sep();
            p.Children.Add(view.session=T("",17,accent,true));
        }
    }
    void Effects(){
        FeatureHeader("Цветокоррекция",Toggle(s.graphics,delegate{s.graphics=!s.graphics;filterError="";}));
        Row("Bloom",Adjustment("",0,1,s.bloom,v=>s.bloom=v,Changed),"Свечение");
        Row("Film Grain",Adjustment("",0,1,s.grain,v=>s.grain=v,Changed),"Зерно");
        Row("Motion Blur",Adjustment("",0,1,s.blur,v=>s.blur=v,Changed),"Шлейф движения");
    }
    FrameworkElement Reticle(){
        var canvas=new Canvas{Width=104,Height=104};
        var color=B(s.aimColor);
        Action<double,double,double,double> segment=(a,b,c,d)=>{
            canvas.Children.Add(new Line{X1=a+52,Y1=b+52,X2=c+52,Y2=d+52,Stroke=color,StrokeThickness=s.stroke});
        };
        double r=s.gap+s.length;
        if(s.shape==0){
            segment(s.gap,0,r,0);segment(-s.gap,0,-r,0);segment(0,s.gap,0,r);segment(0,-s.gap,0,-r);
        }else if(s.shape==1){
            var circle=new Ellipse{Width=r*2,Height=r*2,Stroke=color,StrokeThickness=s.stroke};
            Canvas.SetLeft(circle,52-r);Canvas.SetTop(circle,52-r);canvas.Children.Add(circle);
        }
        if(s.dot || s.shape==2){
            double radius=s.shape==2?s.length*.5:s.stroke*.75;
            var dot=new Ellipse{Width=radius*2,Height=radius*2,Fill=color};
            Canvas.SetLeft(dot,52-radius);Canvas.SetTop(dot,52-radius);canvas.Children.Add(dot);
        }
        return canvas;
    }
    void ShowAim(bool show){
        if(!show){if(aim.IsVisible)aim.Hide();return;}
        if(aim.IsVisible && !boundsChanged)return;
        aim.Left=bounds.Left+(bounds.Width-104)/2;aim.Top=bounds.Top+(bounds.Height-104)/2;
        if(!aim.IsVisible){
            aim.Content=Reticle();
            var handle=new WindowInteropHelper(aim).EnsureHandle();
            SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000A0);
            aim.Show();
        }
    }
    void PreviewAim(){sample.Child=Reticle();Changed();}
    FrameworkElement Field(string value,int width,Action<string> apply,int max=64){
        var input=new TextBox{Text=value,Width=width,MaxLength=max,Foreground=ink,CaretBrush=accent,Background=rail,
            BorderThickness=new Thickness(0),FontSize=19,VerticalAlignment=VerticalAlignment.Center};
        input.TextChanged+=delegate{apply(input.Text);};
        var border=Outline(Box(input,rail),line,10);border.Padding=new Thickness(12,0,12,0);border.Height=46;return border;
    }
    void CrossEditor(Action<FrameworkElement,double,double> put){
        sample=Outline(Box(Reticle(),card),line);sample.Width=800;sample.Height=112;put(sample,357,122);
        put(H(T("Прицел   ",20),Toggle(s.cross,()=>s.cross=!s.cross),T("        Точка   ",20),Toggle(s.dot,()=>s.dot=!s.dot),
            T("        Цвет   #",19),Field(s.aimColor,116,v=>{s.aimColor=Hex(v,s.aimColor);PreviewAim();},6)),357,249);
        string[] labels={"Крест","Круг","Точка"};
        for(int i=0;i<3;i++){
            int n=i;var choice=Button(labels[i],()=>{s.shape=n;Changed();Layout();});choice.Width=258;
            if(s.shape==i)choice.BorderBrush=accent;put(choice,357+i*271,314);
        }
        var rows=new StackPanel();
        rows.Children.Add(Adjustment("Размер",1,24,s.length,v=>s.length=v,PreviewAim));
        rows.Children.Add(Adjustment("Толщина",1,6,s.stroke,v=>s.stroke=v,PreviewAim));
        rows.Children.Add(Adjustment("Отступ",0,16,s.gap,v=>s.gap=v,PreviewAim));
        var b=Outline(Box(rows,card,20),line);b.Width=800;put(b,357,382);
    }
    void Center(Action<FrameworkElement,double,double> put){
        string[] labels={"Модули","Темы","Музыка","Система"};
        for(int i=0;i<4;i++){
            int n=i;var tab=Button(labels[i],()=>{centerTab=n;Layout();});tab.Width=191;
            if(centerTab==i)tab.BorderBrush=accent;put(tab,357+i*203,126);
        }
        if(centerTab==0){
            var scroll=new ScrollViewer{Content=content,Width=800,Height=362,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            Action<string> search=null;
            search=query=>{
                content.Children.Clear();
                Action<string,int,int> add=(title,index,module)=>{
                    bool star=s.favorites.Contains(title);
                    if(query=="★"?!star:title.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)return;
                    var fav=Click(T(star?"★":"☆",25,accent),delegate{
                        if(star)s.favorites.Remove(title);else s.favorites.Add(title);
                        Changed();search(query);
                    },card,42);
                    Row(title,H(fav,Button("Открыть",delegate{page=index;moduleTab=module;Layout();})));
                };
                add("FPS · счётчик",1,0);add("График FPS",0,0);add("Keystrokes · WASD",0,0);add("Время сессии",0,0);
                add("Прицел · Crosshair",5,0);add("Графика",4,0);add("Bloom · Film Grain · Motion Blur",4,3);
                add("Discord RPC",4,1);add("Ping",0,0);add("Ник игрока",2,0);add("Внешний вид",3,0);
                string dir=FilePath.Combine(root,"Modules");
                if(Directory.Exists(dir))foreach(var path in Directory.GetFiles(dir,"*.dll"))add(FilePath.GetFileName(path),4,2);
                if(content.Children.Count==0)content.Children.Add(T(query=="★"?"Отметьте модуль звёздочкой":"Нет совпадений",19,muted));
                scroll.ScrollToTop();
            };
            var box=(Border)Field("",368,search);
            put(H(T("Поиск    ",20),box,T("   "),Button("★ Избранное",()=>{((TextBox)box.Child).Text="★";}),T("   "),Button("Все",()=>{((TextBox)box.Child).Text="";})),357,192);
            put(scroll,357,255);search("");return;
        }
        if(centerTab==1){
            string a=s.tint,b=s.baseColor;
            Row("Акцент",Field(a,210,v=>a=v,6),"HEX без #");
            Row("Фон меню и HUD",Field(b,210,v=>b=v,6),"Тёмный цвет HEX");
            Row("Своя тема",H(Button("Сбросить",()=>{s.tint="A9CBDD";s.baseColor="0B0B0B";ApplyTheme();Changed();Layout();}),T("   "),
                Button("Применить",delegate{
                    if(Hex(a,"")=="" || Hex(b,"")=="" || ((SolidColorBrush)B(b)).Color.G>100){Tell("Проверьте HEX и яркость фона");return;}
                    s.tint=a;s.baseColor=b;ApplyTheme();Changed();Layout();
                })));
        }else if(centerTab==2){
            trackLabel=T("Загрузка…",21,accent,true);trackLabel.MaxWidth=738;
            content.Children.Add(Outline(Box(trackLabel,card,24),line));
            Row("Windows",H(Button("Назад",()=>Music(-1)),T("  "),Button("Пуск / пауза",()=>Music(1)),T("  "),Button("Вперёд",()=>Music(2))));
            Row("Текущий медиасеанс",Button("Обновить",()=>Music(0)),"Управление активным плеером Windows");
            Music(0);
        }else SystemRows();
        put(new ScrollViewer{Content=content,Width=800,Height=418,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},357,201);
    }
    static System.Threading.Tasks.Task<T> MediaTask<T>(Windows.Foundation.IAsyncOperation<T> operation){
        var result=new System.Threading.Tasks.TaskCompletionSource<T>();
        operation.Completed=(op,status)=>{
            try{result.TrySetResult(op.GetResults());}
            catch(Exception e){result.TrySetException(e);}
        };
        return result.Task;
    }
    async void Music(int action){
        var label=trackLabel;
        Action<string> display=text=>label.Dispatcher.BeginInvoke(new Action(()=>label.Text=text));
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

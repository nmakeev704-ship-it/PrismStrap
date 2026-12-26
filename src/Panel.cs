using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Linq;
using System.Collections.Generic;

public partial class Prism {
    static BitmapImage LoadArt(string name,int width){
        using(var stream=typeof(Prism).Assembly.GetManifestResourceStream(name)){
            var image=new BitmapImage();
            image.BeginInit();
            image.StreamSource=stream;
            image.CacheOption=BitmapCacheOption.OnLoad;
            image.DecodePixelWidth=width;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
    static readonly BitmapImage brandMark=LoadArt("Logo.png",160);
    static readonly Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
    static Brush B(string hex){
        Brush b;
        if(!palette.TryGetValue(hex,out b)){
            b=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+hex);b.Freeze();
            if(palette.Count<128)palette.Add(hex,b);
        }
        return b;
    }
    static Brush ink=B("FAFAFA"),muted=B("B5B5B5"),line=B("303030"),card=B("131313"),bg=B("0B0B0B"),rail=B("0B0B0B");
    Brush[] colors={B("A9CBDD"),B("83E4D2"),B("B8A0FF"),B("FFD393")};
    Brush accent{get{return B(s.tint);}}
    string[] titles={"HUD","FPS","Player","Appearance","Module Manager","Crosshair","Центр"};
    string[] subtitles={"Размещение и видимость","Частота кадров Roblox","Игровой никнейм","Цвет и размер HUD","Графика, статус Discord и локальные расширения","Редактор прицела","Поиск, избранное и настройки"};
    int page=2;
    Ellipse lamp;
    TextBlock status,detail;
    Border preview;
    StackPanel content;
    TextBlock T(string text,double size=14,Brush brush=null,bool bold=false){
        return new TextBlock{Text=text,Foreground=brush??ink,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Medium,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    FrameworkElement Symbol(int id,Brush color,double size=26){
        string[] paths={
            "M2,2 H22 Q24,2 24,4 V16 Q24,18 22,18 H2 Q0,18 0,16 V4 Q0,2 2,2 Z M12,18 V22 M7,22 H17",
            "M2,2 H22 Q24,2 24,4 V20 Q24,22 22,22 H2 Q0,22 0,20 V4 Q0,2 2,2 Z M1,18 L7,12 12,16 M10,14 L16,7 23,15 M6,7 H6.5",
            "M12,1 A6.3,6.3 0 1 1 11.99,1 M2,23 C2,11 22,11 22,23",
            "M14,24 A12,12 0 1 1 24,12 C24,20 14,13 15,19 Q17,24 14,24 Z M6,10 h.6 M11,6 h.6 M17,8 h.6 M19,12 h.6",
            "M1,4 H9 C5,-3 18,-3 14,4 H21 V10 C28,6 28,18 21,14 V21 H14 C18,14 5,14 9,21 H1 V14 C8,18 8,6 1,10 Z",
            "M0,0 H22","M1,1 L20,20 M1,20 L20,1",
            "M0,22 V16 H4 V22 Z M7,22 V11 H11 V22 Z M14,22 V6 H18 V22 Z M21,22 V1 H25 V22 Z",
            "M12,3 A9,9 0 1 1 11.99,3 M12,0 V7 M12,17 V24 M0,12 H7 M17,12 H24",
            "M9,9 A7,7 0 1 1 8.99,9 M14,21 L21,28"
        };
        var shape=new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[id]),Stroke=id==7?null:color,Fill=id==7?color:null,
            StrokeThickness=id==5||id==6?2.6:2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        return new Viewbox{Width=size,Height=size,Child=shape,VerticalAlignment=VerticalAlignment.Center};
    }
    StackPanel H(params UIElement[] items){
        var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var item in items)p.Children.Add(item);return p;
    }
    Border Box(UIElement child,Brush fill,double pad=0,double radius=9){
        return new Border{Child=child,Background=fill,Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius)};
    }
    Border Click(UIElement child,Action action,Brush fill=null,double height=38){
        var b=Box(child,fill??card);b.Height=height;b.Padding=new Thickness(13,0,13,0);
        b.Cursor=System.Windows.Input.Cursors.Hand;
        b.MouseEnter+=delegate{b.Opacity=.76;};b.MouseLeave+=delegate{b.Opacity=1;};
        b.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;action();};
        b.MouseLeftButtonDown+=(o,e)=>e.Handled=true;
        return b;
    }
    Grid Pair(UIElement left,FrameworkElement right){
        var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Grid.SetColumn(right,1);g.Children.Add(left);g.Children.Add(right);return g;
    }
    Border Outline(Border b,Brush edge,double radius=14){
        b.BorderBrush=edge;b.BorderThickness=new Thickness(1);b.CornerRadius=new CornerRadius(radius);return b;
    }
    Border Toggle(bool on,Action change){
        var knob=Box(null,ink,0,14);knob.Width=knob.Height=26;
        knob.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
        Border b=null;b=Click(knob,delegate{change();Notify(b,on);Changed();Layout();},on?accent:B("424242"),32);
        b.Width=61;b.Padding=new Thickness(3);b.CornerRadius=new CornerRadius(18);return b;
    }
    Border Button(string label,Action action){
        var t=T(label,20,ink);t.TextAlignment=TextAlignment.Center;
        var b=Outline(Click(t,action,B("262626"),47),B("383838"),11);
        b.MinWidth=136;return b;
    }
    void Row(string label,FrameworkElement control,string hint=null){
        if(control.Tag==null)control.Tag=label;
        var left=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        left.Children.Add(T(label,22,ink,true));
        if(hint!=null){var t=T(hint,18,muted);t.ToolTip=hint;left.Children.Add(t);}
        bool dense=page==0 || page==3;
        var b=Outline(Box(Pair(left,control),card),line);b.Height=dense?71:hint==null?75:88;b.Padding=new Thickness(22,0,20,0);
        b.Margin=new Thickness(0,0,0,dense?6:14);content.Children.Add(b);
    }
    void Layout(){
        InvalidateWidgets();
        var canvas=new Canvas();
        Action<FrameworkElement,double,double> put=(item,x,y)=>{
            Canvas.SetLeft(item,x-1);Canvas.SetTop(item,y-1);canvas.Children.Add(item);
        };
        toast=T("",16,accent,true);toast.MaxWidth=304;put(toast,32,628);
        put(T("PrismStrap",36,ink,true),39,28);
        for(int i=0;i<titles.Length;i++){
            int index=i;
            var label=T(titles[i],22,ink,i==page);label.Margin=new Thickness(26,0,0,0);
            var tab=Click(H(Symbol(i==5?8:i==6?9:i,i==page?accent:ink,27),label),delegate{page=index;Layout();},i==page?B("202020"):bg,65);
            tab.Width=279;tab.Padding=new Thickness(20,0,0,0);
            put(Outline(tab,i==page?B("393939"):bg,13),24,119+i*72);
        }
        status=T("",20,ink,true);detail=T("",19,muted);
        lamp=new Ellipse{Width=13,Height=13,Margin=new Thickness(0,0,9,0)};
        status.MaxWidth=272;put(H(lamp,status),36,668);put(detail,35,696);
        put(T(titles[page],43,ink,true),356,17);
        put(T(subtitles[page],21,muted),357,72);
        var hide=Click(Symbol(5,ink,25),HidePanel,bg,48);hide.ToolTip="Скрыть меню";
        var close=Click(Symbol(6,ink,22),()=>panel.Close(),bg,48);close.ToolTip="Выйти из HUD";
        put(hide,1058,27);put(close,1117,27);
        preview=null;
        moduleStatus=null;rpcSwitch=null;
        content=new StackPanel();
        if(page==6){
            Center(put);
        }else if(page==5){
            CrossEditor(put);
        }else if(page==4){
            put(ModuleTabs(),357,126);
            if(moduleTab==0)GraphicsOptions();
            else if(moduleTab==1)DiscordOptions();
            else if(moduleTab==3)Effects();else Options();
            put(new ScrollViewer{Content=content,Width=800,Height=418,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},357,203);
        }else{
            preview=Outline(Box(null,rail),B("3A3A3A"),16);preview.Width=800;preview.Height=155;
            put(preview,357,126);
            Options();
            put(new ScrollViewer{Content=content,Width=800,Height=310,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},358,307);
        }
        var key=Outline(Box(T("RightShift",20,ink,true),B("232323")),line,11);key.Padding=new Thickness(11,0,11,0);key.Height=48;
        put(H(key,T("   Меню",20)),358,641);
        var action=Outline(Click(H(Symbol(0,ink,26),T("    Скрыть меню",22,ink,true)),HidePanel,B("212121"),62),B("393939"));
        action.Padding=new Thickness(20,0,0,0);action.Width=242;
        put(action,915,636);
        var outer=Outline(Box(canvas,bg),B("505050"),16);
        outer.Width=PanelWidth;outer.Height=PanelHeight;
        panel.Content=new Viewbox{Child=outer};
        Refresh();
    }
    void Options(){
        if(page==0){
            Row("HUD",Toggle(enabled,delegate{enabled=!enabled;if(!enabled){edit=false;StopMeter();}else if(s.fps)StartMeter(false);}),"Показывать поверх активного окна Roblox");
            Row("Keystrokes",Toggle(s.keys,()=>s.keys=!s.keys),"Отдельный виджет · WASD, пробел, ЛКМ и ПКМ");
            Row("Перемещение",Toggle(edit,()=>edit=!edit),"Перетащите клавиши или ватермарку по отдельности");
            Row("Размер клавиш",H(Range(.65,1.6,s.keyScale,v=>s.keyScale=v),T("    "),Button("Сбросить",delegate{s.keyX=24;s.keyY=112;s.keyScale=1;Changed();Layout();})),"Сброс возвращает размер и позицию Keystrokes");
            Row("Ping",Toggle(s.ping,()=>s.ping=!s.ping),"ICMP до www.roblox.com, не до игрового сервера");
            HudExtras();
            Row("Позиция ватермарки",Button("Сбросить",delegate{s.x=s.y=24;Changed();Layout();}),"Верхний левый угол окна игры");
        }else if(page==1){
            Row("Счётчик FPS",Toggle(s.fps,delegate{s.fps=!s.fps;if(!s.fps)StopMeter();else if(enabled)StartMeter(false);}));
            Row("Подпись FPS",Toggle(s.unit,()=>s.unit=!s.unit));
            Row("Windows ETW",Button("Дать доступ",delegate{if(s.fps){StartMeter(true);Layout();}else MessageBox.Show("Включите счётчик FPS.");}),error!=""?error+" · Запустите Meter.exe кнопкой справа":"Права администратора только для Meter.exe");
        }else if(page==2){
            Row("Показывать ник",Toggle(s.player,()=>s.player=!s.player));
            var input=new TextBox{Text=s.nick,Width=282,MaxLength=24,FontSize=20,Foreground=ink,CaretBrush=accent,
                Background=rail,BorderThickness=new Thickness(0),Padding=new Thickness(0),VerticalAlignment=VerticalAlignment.Center};
            input.TextChanged+=delegate{s.nick=input.Text;Changed();};
            var field=Outline(Box(input,rail),B("505050"),10);field.Padding=new Thickness(11,0,11,0);field.Height=46;
            Row("Свой ник",field,"Оставьте пустым для автоопределения");
            Row("Roblox",Button("Обновить",delegate{ReadName();Layout();}),username==""?"Ник не найден":username);
        }else if(page==3){
            var choices=H();
            for(int i=0;i<colors.Length;i++){
                int n=i;var swatch=Click(T(i==s.color?"✓":"",13,rail,true),delegate{s.color=n;s.tint=colors[n].ToString().Substring(3);Changed();Layout();},colors[i],25);
                swatch.Width=25;swatch.Padding=new Thickness(6,0,0,0);swatch.Margin=new Thickness(9,0,0,0);choices.Children.Add(swatch);
            }
            Row("Акцент",choices);
            Row("Масштаб",Range(.7,2,s.scale,v=>s.scale=v));
            Row("Непрозрачность",Range(.2,1,s.opacity,v=>s.opacity=v));
            Row("Компактный вид",Toggle(s.compact,()=>s.compact=!s.compact));
        }else{
            Row("Проверка SHA-256",Button("Проверить",Layout),"Включайте только проверенный вами код");
            var path=System.IO.Path.Combine(root,"Modules");
            if(Directory.Exists(path))foreach(string file in Directory.GetFiles(path,"*.dll")){
                string name=System.IO.Path.GetFileName(file);
                try{verify(@"Modules\"+name);}
                catch(Exception e){plugins.Remove(name);Row(name,T("Блок",13,B("FF938A")),e.Message);continue;}
                bool on=plugins.ContainsKey(name);
                Row(name,Toggle(on,delegate{
                    s.modules.Remove(name);
                    if(on)plugins.Remove(name);else{LoadPlugin(name);if(plugins.ContainsKey(name))s.modules.Add(name);}
                }),issues.ContainsKey(name)?issues[name]:"Хеш совпадает со сборкой");
            }
        }
    }
    FrameworkElement Range(double min,double max,double value,Action<double> set){
        var t=T(value.ToString("P0"),13,accent);t.Width=54;t.TextAlignment=TextAlignment.Right;
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,Width=148,VerticalAlignment=VerticalAlignment.Center,IsMoveToPointEnabled=true};
        slider.ValueChanged+=delegate{set(slider.Value);t.Text=slider.Value.ToString("P0");Changed();};
        return H(slider,t);
    }
    sealed class HudParts {
        internal Border root;
        internal TextBlock fps,unit,ping,session,name,waiting;
        internal System.Windows.Shapes.Polyline curve;
        internal int revision=-1,lastFps=-1,lastPing=int.MinValue;
        internal long lastTime=-1;
        internal int moduleVersion;
    }
    readonly List<string> moduleLabels=new List<string>();
    int moduleVersion;
    void RefreshModules(){
        if(plugins.Count==0 && moduleLabels.Count==0)return;
        int index=0;
        foreach(var entry in plugins.ToArray()){
            try{
                string text=entry.Value(fps,Nick);
                if(String.IsNullOrEmpty(text))continue;
                if(text.Length>32)text=text.Substring(0,32);
                if(index==moduleLabels.Count){moduleLabels.Add(text);moduleVersion++;}
                else if(moduleLabels[index]!=text){moduleLabels[index]=text;moduleVersion++;}
                index++;
            }catch(Exception e){issues[entry.Key]=e.Message;plugins.Remove(entry.Key);s.modules.Remove(entry.Key);saveTimer.Start();}
        }
        if(index<moduleLabels.Count){moduleLabels.RemoveRange(index,moduleLabels.Count-index);moduleVersion++;}
    }
    HudParts live,example;
    void InvalidateWidgets(){live=example=null;}
    Border Widget(){return CreateWidget().root;}
    HudParts CreateWidget(){
        var view=new HudParts{moduleVersion=moduleVersion};
        var p=H();
        double gap=s.compact?7:25;
        Action separate=delegate{if(p.Children.Count>0)p.Children.Add(new Border{Background=B("505050"),Width=1,Height=s.compact?17:36,Margin=new Thickness(gap,0,gap,0)});};
        if(s.player){
            var mark=new Image{Source=brandMark,Width=s.compact?25:42,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
            RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
            p.Children.Add(mark);
            separate();
            if(!s.compact)p.Children.Add(Symbol(2,ink,24));
            p.Children.Add(view.name=T("",s.compact?14:22,ink));
        }
        if(s.fps){
            separate();
            if(!s.compact)p.Children.Add(Symbol(1,ink));
            p.Children.Add(view.fps=T("",s.compact?14:22,ink));
            if(s.unit)p.Children.Add(view.unit=T(" FPS",s.compact?14:22,ink));
        }
        if(s.ping){
            separate();
            if(!s.compact)p.Children.Add(Symbol(7,ink,27));
            p.Children.Add(view.ping=T("",s.compact?14:22,ink));
        }
        AddExtras(p,separate,view);
        foreach(var value in moduleLabels){separate();p.Children.Add(T(value,14,accent,true));}
        if(p.Children.Count==0)return view;
        var w=Box(p,rail,0,s.compact?6:16);w.Padding=s.compact?new Thickness(7):new Thickness(20,11,20,11);
        w.BorderBrush=edit?accent:B("414141");w.BorderThickness=new Thickness(1);
        w.Opacity=s.opacity;w.LayoutTransform=new ScaleTransform(s.scale,s.scale);
        view.root=w;
        UpdateValues(view);
        return view;
    }
    void UpdateValues(HudParts v){
        string prefix=s.compact?"":"   ";
        if(v.name!=null){
            string nick=Nick;
            string text=prefix+(nick==""?"—":nick);
            if(v.name.Text!=text)v.name.Text=text;
        }
        if(v.fps!=null && (fps==0 || v.lastFps!=fps)){
            string value=fps>0?fps.ToString():!enabled?"HUD выключен":pid==0?"Ожидание Roblox":
                error!=""?"FPS · RightShift → Дать доступ":meter==null?"FPS выключен":
                beat-started<100?"Замер FPS…":"Нет кадров DXGI";
            if(v.fps.Text!=prefix+value)v.fps.Text=prefix+value;
            if(v.unit!=null && (v.lastFps<0 || (v.lastFps>0)!=(fps>0)))
                v.unit.Visibility=fps>0?Visibility.Visible:Visibility.Collapsed;
            v.lastFps=fps;
        }
        int ms=latency;
        if(v.ping!=null && v.lastPing!=ms){
            v.ping.Text=prefix+"Ping "+(ms<0?"—":ms.ToString())+" ms";v.lastPing=ms;
        }
        if(v.session!=null && sessionTime.ElapsedMilliseconds/1000!=v.lastTime){
            var t=sessionTime.Elapsed;
            v.lastTime=(long)t.TotalSeconds;
            v.session.Text=((int)t.TotalHours).ToString("00")+t.ToString(@"\:mm\:ss");
        }
        if(v.curve!=null && v.revision!=historyRevision){
            v.revision=historyRevision;
            var points=new PointCollection(history.Count);
            double x=0,peak=60;
            foreach(int n in history)peak=Math.Max(peak,n);
            foreach(int n in history){points.Add(new Point(x,30-n*28/peak));x+=1.5;}
            points.Freeze();v.curve.Points=points;
            v.waiting.Visibility=history.Count<2?Visibility.Visible:Visibility.Collapsed;
        }
    }
    Border CurrentWidget(ref HudParts parts){
        if(parts==null || parts.moduleVersion!=moduleVersion)parts=CreateWidget();
        else UpdateValues(parts);
        return parts.root;
    }
    void UpdateMenu(){
        status.Text=notice!=""?notice:error!=""?error:!enabled?"HUD выключен":pid==0?"Ожидание Roblox":"Roblox подключён";
        status.ToolTip=status.Text;
        lamp.Fill=notice!="" || error!="" || pid==0 || !enabled?B("F9C444"):B("73D4AA");
        detail.Text=error!=""?"FPS — Дать доступ":edit?"Перетащите HUD":fps>0?fps+" FPS  ·  DXGI":"PrismStrap   /   1.0";
        UpdateModuleStatus();
        if(toast!=null)toast.Text=s.alerts && DateTime.UtcNow<until?message:"";
        if(preview!=null){
            var cached=example;
            var widget=CurrentWidget(ref example);
            if(cached==example)return;
            if(widget==null)preview.Child=T("   Все элементы скрыты",14,muted);
            else{
                var grid=new Grid();
                var tile=new DrawingBrush(new GeometryDrawing(B("383838"),null,new EllipseGeometry(new Point(1,1),1,1))){
                    TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,24,24),Stretch=Stretch.None};
                grid.Background=tile;
                grid.Children.Add(new Viewbox{Child=widget,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(10)});
                preview.Child=grid;
            }
        }
    }
    void Refresh(){
        bool show=edit || (enabled && pid!=0 && game!=IntPtr.Zero && !panel.IsVisible && GetForegroundWindow()==game);
        bool menu=panel.IsVisible || !attached;
        if(show || (menu && preview!=null))RefreshModules();
        if(menu)UpdateMenu();
        var widget=show?CurrentWidget(ref live):null;
        if(widget!=null && hud.Content!=widget)hud.Content=widget;
        Display(widget!=null);
    }
}

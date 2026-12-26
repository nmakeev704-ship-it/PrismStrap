using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Prism {
    Window keyWindow;
    readonly DispatcherTimer keyTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(12)};
    readonly Border[] caps=new Border[7];
    readonly TextBlock[] counts=new TextBlock[2];
    readonly bool[] held=new bool[7];
    readonly Queue<long>[] clicks={new Queue<long>(),new Queue<long>()};
    static readonly int[] keyCodes={87,65,83,68,32,1,2};
    Brush keyIdle,keyActive,keyText,keyEdge;
    string keyStyle;
    bool keyEditing;

    void InitKeyWindow(){
        if(!(s.keyScale>=.65 && s.keyScale<=1.6))s.keyScale=1;
        if(!(s.keyX>=0 && s.keyX<100000 && s.keyY>=0 && s.keyY<100000)){s.keyX=24;s.keyY=112;}
        keyWindow=new Window{Title="PrismStrap Keystrokes",ShowActivated=false,ShowInTaskbar=false,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=true,
            AllowsTransparency=true,Background=Brushes.Transparent,WindowStartupLocation=WindowStartupLocation.Manual};
        keyWindow.Closing+=(o,e)=>{if(!closing)e.Cancel=true;};
        keyWindow.MouseLeftButtonDown+=delegate{
            if(!edit)return;
            dragging=true;
            try{keyWindow.DragMove();}
            finally{
                dragging=false;
                s.keyX=Math.Max(0,Math.Min(keyWindow.Left-bounds.Left,bounds.Width-keyWindow.Width));
                s.keyY=Math.Max(0,Math.Min(keyWindow.Top-bounds.Top,bounds.Height-keyWindow.Height));
                Changed();
            }
        };
        keyTimer.Tick+=delegate{
            if(edit || !keyWindow.IsVisible || GetForegroundWindow()!=game)return;
            long now=Stopwatch.GetTimestamp();
            for(int i=0;i<keyCodes.Length;i++)SampleKey(i,(GetAsyncKeyState(keyCodes[i])&0x8000)!=0,now);
        };
    }

    void SampleKey(int i,bool down,long now){
        if(i>=5){
            int button=i-5;
            var log=clicks[button];
            int before=log.Count;
            if(down && !held[i])log.Enqueue(now);
            while(log.Count>0 && now-log.Peek()>=Stopwatch.Frequency)log.Dequeue();
            if(before!=log.Count)counts[button].Text=log.Count+" CPS";
        }
        if(held[i]==down)return;
        held[i]=down;
        PaintKey(i);
    }
    void PaintKey(int i){
        var cap=caps[i];
        cap.Background=held[i]?keyActive:keyIdle;
        cap.BorderBrush=held[i]?keyActive:keyEdge;
        cap.SetValue(TextElement.ForegroundProperty,held[i]?keyText:ink);
        if(i>=5)counts[i-5].Foreground=held[i]?keyText:muted;
    }
    Border KeyBoard(){
        Array.Clear(held,0,held.Length);
        foreach(var q in clicks)q.Clear();
        keyActive=accent;
        var c=((SolidColorBrush)keyActive).Color;
        keyText=(c.R*299+c.G*587+c.B*114)>145000?Brushes.Black:Brushes.White;
        keyIdle=new LinearGradientBrush(((SolidColorBrush)card).Color,((SolidColorBrush)rail).Color,90);
        keyEdge=edit?keyActive:B("393939");
        var board=new Canvas{Width=166,Height=196,Background=edit?Brushes.Transparent:null};
        string[] labels={"W","A","S","D","␣","LMB","RMB"};
        int[] left={57,0,57,114,0,0,86}, top={0,53,53,53,106,141,141};
        for(int i=0;i<7;i++){
            var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            if(i==4){
                var bar=new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,1 V5 H59 V1"),
                    StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                    StrokeLineJoin=PenLineJoin.Round,HorizontalAlignment=HorizontalAlignment.Center};
                bar.SetBinding(System.Windows.Shapes.Path.StrokeProperty,new System.Windows.Data.Binding{
                    Path=new PropertyPath(TextElement.ForegroundProperty),Source=body});
                body.Children.Add(bar);
            }else{
                body.Children.Add(new TextBlock{Text=labels[i],FontFamily=new FontFamily("Segoe UI"),
                    TextAlignment=TextAlignment.Center,FontSize=i>=5?14:20,FontWeight=FontWeights.SemiBold});
            }
            if(i>=5){
                var count=T("0 CPS",11,muted,true);count.TextAlignment=TextAlignment.Center;
                counts[i-5]=count;body.Children.Add(count);
            }
            var cap=Outline(Box(body,card),keyEdge,i==4?9:12);
            cap.Width=i==4?166:i>=5?80:52;
            cap.Height=i==4?30:i>=5?55:48;
            caps[i]=cap;PaintKey(i);
            Canvas.SetLeft(cap,left[i]);Canvas.SetTop(cap,top[i]);board.Children.Add(cap);
        }
        return Box(board,Brushes.Transparent);
    }
    void DisplayKeys(bool visible){
        if(!visible){
            if(keyWindow.IsVisible)keyWindow.Hide();
            keyTimer.Stop();return;
        }
        double scale=Math.Min(s.keyScale,Math.Min(bounds.Width/166,bounds.Height/196));
        if(keyWindow.IsVisible && !edit && !keyEditing && !boundsChanged && keyStyle==s.tint+s.baseColor
            && keyWindow.Width==166*scale && keyWindow.Opacity==s.opacity)return;
        if(!keyWindow.IsVisible || keyStyle!=s.tint+s.baseColor || keyEditing!=edit){
            keyStyle=s.tint+s.baseColor;keyEditing=edit;
            keyWindow.Content=new Viewbox{Child=KeyBoard()};
            keyWindow.Cursor=edit?Cursors.SizeAll:Cursors.Arrow;
            var handle=new WindowInteropHelper(keyWindow).EnsureHandle();
            int style=GetWindowLong(handle,-20)|0x08000080;
            SetWindowLong(handle,-20,edit?style&~32:style|32);
            if(edit)keyTimer.Stop();else keyTimer.Start();
        }
        keyWindow.Width=166*scale;keyWindow.Height=196*scale;
        keyWindow.Opacity=s.opacity;
        keyWindow.Left=bounds.Left+Math.Max(0,Math.Min(s.keyX,bounds.Width-keyWindow.Width));
        keyWindow.Top=bounds.Top+Math.Max(0,Math.Min(s.keyY,bounds.Height-keyWindow.Height));
        if(!keyWindow.IsVisible)keyWindow.Show();
    }
}

using System;
using System.Diagnostics;
using System.Collections.Generic;

internal sealed class RunTimer {
    readonly Stopwatch clock=new Stopwatch();
    readonly List<string> laps=new List<string>();
    long last,best;
    int count;
    internal bool Running{get{return clock.IsRunning;}}
    static string Format(long ms){
        var t=TimeSpan.FromMilliseconds(ms);
        return ((int)t.TotalHours).ToString("00")+t.ToString(@"\:mm\:ss\.ff");
    }
    internal string Time{get{return Format(clock.ElapsedMilliseconds);}}
    internal string Best{get{return best==0?"—":Format(best);}}
    internal string[] Laps{get{return laps.ToArray();}}
    internal void Toggle(){if(Running)clock.Stop();else clock.Start();}
    internal void Pause(){clock.Stop();}
    internal void Reset(){clock.Reset();last=best=count=0;laps.Clear();}
    internal void Lap(){
        long now=clock.ElapsedMilliseconds,delta=now-last;
        if(!Running||delta<=0)return;
        if(best==0||delta<best)best=delta;
        last=now;
        laps.Insert(0,"#"+(++count)+"   "+Format(delta));
        if(laps.Count>5)laps.RemoveAt(5);
    }
}

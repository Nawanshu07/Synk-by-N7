using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Transparent overlay on the tiled background, underneath all mouse targets.
sealed class GraphDots : FrameworkElement {
    const int Pitch=22;
    const double Radius=100, WaveRange=152;
    readonly Brush background;
    readonly Brush[] tones=new Brush[32];
    readonly Stopwatch clock=Stopwatch.StartNew();
    double moved=-1, clicked=-1;
    Point center,target,origin;
    bool running;

    public GraphDots(Canvas viewport,SolidColorBrush ground,SolidColorBrush dot,SolidColorBrush accent) {
        IsHitTestVisible=false;
        background=ground;
        for(int i=0;i<tones.Length;i++) {
            var color=dot.Color+(accent.Color-dot.Color)*(i/31f);
            tones[i]=new SolidColorBrush(color);
            tones[i].Freeze();
        }
        viewport.PreviewMouseMove+=(s,e)=>React(e.GetPosition(viewport),false);
        viewport.PreviewMouseLeftButtonDown+=(s,e)=>React(e.GetPosition(viewport),true);
        viewport.MouseLeave+=delegate {moved=Math.Min(moved,Now-.22);};
        IsVisibleChanged+=delegate {if(!IsVisible) Stop();};
        Unloaded+=delegate {Stop();};
    }
    double Now {get{return clock.Elapsed.TotalSeconds;}}
    internal void React(Point point,bool click) {
        if(!IsVisible || !SystemParameters.ClientAreaAnimation) return;
        if(!running || (point-target).Length>Radius) center=point;
        target=point;
        moved=Now;
        if(click) {origin=point;clicked=moved;}
        if(running) return;
        running=true;
        CompositionTarget.Rendering+=Frame;
    }
    void Stop() {
        if(!running) return;
        running=false;
        CompositionTarget.Rendering-=Frame;
        moved=clicked=-1;
        InvalidateVisual();
    }
    void Frame(object sender,EventArgs e) {
        if(!SystemParameters.ClientAreaAnimation || Now-moved>.44 && Now-clicked>.52) {Stop();return;}
        center+=(target-center)*.35;
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc) {
        if(!running) return;
        double now=Now;
        double strength=Math.Min(1,Math.Max(0,(.44-(now-moved))/.3));
        double wave=(now-clicked)/.52;
        // Only visit the two local patches, even on a maximized display.
        if(strength>0) Patch(dc,center,Radius,strength,wave,false);
        if(wave<1) Patch(dc,origin,WaveRange,strength,wave,true);
    }
    void Patch(DrawingContext dc,Point p,double radius,double strength,double wave,bool ring) {
        int left=(int)Math.Ceiling((p.X-radius-11)/Pitch);
        int top=(int)Math.Ceiling((p.Y-radius-11)/Pitch);
        for(int x=left*Pitch+11;x<=p.X+radius;x+=Pitch)
        for(int y=top*Pitch+11;y<=p.Y+radius;y+=Pitch) {
            var dot=new Point(x,y);
            var offset=dot-center;
            double distance=offset.Length;
            if(ring && strength>0 && distance<Radius) continue;
            double near=Math.Max(0,1-distance/Radius);
            double hover=strength*near*near*(3-2*near);
            double pulse=0;
            if(wave<1) {
                var radial=dot-origin;
                double d=radial.Length;
                double band=(d-124*wave)/28;
                pulse=Math.Pow(Math.Max(0,1-band*band),2)*(1-wave);
                offset*=5*hover/Math.Max(12,distance);
                offset+=radial*(7*pulse/Math.Max(12,d));
            } else offset*=5*hover/Math.Max(12,distance);
            double amount=Math.Min(1,.79*hover+pulse);
            if(amount<.015) continue;
            dc.DrawEllipse(background,null,dot,2.3,2.3);
            dc.DrawEllipse(tones[(int)(amount*31)],null,dot+offset,1+amount,1+amount);
        }
    }
}

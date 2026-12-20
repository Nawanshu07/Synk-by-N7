using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Data;
using PathShape=System.Windows.Shapes.Path;

partial class App {
    FrameworkElement wireOwner;
    PathShape preview;
    Link moving;
    Point wireStart;
    int sourceId,targetId;
    bool falsePort,wireDragged;
    Border snapped;

    void Wire(Link link) {
        var brush=Paint(Flow.IsIf(actions,link.From)?(link.Otherwise?No:Yes):"#9F9997");
        var wire=new PathShape {Stroke=brush,StrokeThickness=2.5,IsHitTestVisible=false};
        wires.Add(link,wire);
        Put(wire,0,0);
        // Keep a fixed hit area. Hover and pulse animations only change the visible stroke.
        var hit=new PathShape {Stroke=Brushes.Transparent,StrokeThickness=18,Cursor=Cursors.Hand,
            ToolTip="Drag to reroute · Drop on blank space to disconnect"};
        hit.SetBinding(PathShape.DataProperty,new Binding("Data"){Source=wire});
        hit.MouseEnter+=delegate {wire.StrokeThickness=4;};
        hit.MouseLeave+=delegate {wire.StrokeThickness=2.5;};
        hit.MouseRightButtonUp+=(s,e)=>{e.Handled=true;WireMenu(link);};
        hit.MouseLeftButtonDown+=(s,e)=>StartWire(hit,e,link.From,link.Otherwise,-1,link);
        Put(hit,0,0);
    }
    // Animate a non-interactive copy. The real wire and its hit area are ready immediately.
    void AnimateWire(Link link,Geometry retired=null) {
        if(!SystemParameters.ClientAreaAnimation) return;
        bool attaching=retired==null;
        var route=PathGeometry.CreateFromGeometry(retired??wires[link].Data);
        // Only the first figure is the cable. The arrow stays on the real connection.
        if(route.Figures.Count==0) return;
        if(route.Figures.Count>1) route.Figures.RemoveAt(1);
        // WPF can discard open, unfilled figures when flattening them. Sample the
        // original curve once, including straight links with zero-height bounds.
        double length=0;
        var previous=route.Figures[0].StartPoint;
        for(int i=1;i<=24;i++) {
            Point point,tangent;
            route.GetPointAtFractionLength(i/24.0,out point,out tangent);
            length+=(point-previous).Length;
            previous=point;
        }
        if(length<1 || double.IsNaN(length) || double.IsInfinity(length)) return;
        double width=attaching?3.2:2.6;
        double dash=length/width+1;
        string color=Flow.IsIf(actions,link.From)?(link.Otherwise?No:Yes):"#FF844F";
        var stroke=new PathShape {Data=route,Stroke=Paint(color),StrokeThickness=width,
            StrokeDashArray=new DoubleCollection{dash,dash},StrokeDashCap=PenLineCap.Round,
            IsHitTestVisible=false};
        System.Windows.Controls.Panel.SetZIndex(stroke,1);
        Put(stroke,0,0);
        var sweep=new DoubleAnimation(attaching?dash:0,attaching?0:dash,
            TimeSpan.FromMilliseconds(attaching?185:205)) {
            EasingFunction=new QuadraticEase {EasingMode=attaching?EasingMode.EaseOut:EasingMode.EaseInOut}
        };
        var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(attaching?120:205)) {
            BeginTime=TimeSpan.FromMilliseconds(attaching?165:0)
        };
        fade.Completed+=delegate {world.Children.Remove(stroke);};
        stroke.BeginAnimation(PathShape.StrokeDashOffsetProperty,sweep);
        stroke.BeginAnimation(UIElement.OpacityProperty,fade);
        if(attaching) {
            wires[link].BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.3,1,
                TimeSpan.FromMilliseconds(205)){FillBehavior=FillBehavior.Stop});
        }
        var dot=inputs[link.To];
        dot.RenderTransformOrigin=new Point(.5,.5);
        var scale=new ScaleTransform();
        dot.RenderTransform=scale;
        var pop=new DoubleAnimationUsingKeyFrames {
            BeginTime=TimeSpan.FromMilliseconds(attaching?100:0),FillBehavior=FillBehavior.Stop
        };
        pop.KeyFrames.Add(new SplineDoubleKeyFrame(attaching?1.32:.76,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90)),
            new KeySpline(.2,0,.3,1)));
        pop.KeyFrames.Add(new SplineDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(225)),
            new KeySpline(.2,0,.25,1)));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,pop);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
    }
    void WireMenu(Link link) {
        BeginMenu();
        Row("\uE74D","Disconnect",()=>Disconnect(link));
        DisplayMenu(NodeTitle(link.From)+" → "+NodeTitle(link.To));
    }
    void Disconnect(Link link) {
        if(!connections.Remove(link)) return;
        var route=wires[link].Data;
        Draw(false);
        AnimateWire(link,route);
        Get<TextBlock>("Feedback").Text="Disconnected · Drag from an output to reconnect";
    }
    int InputNear(Point pt,int exclude) {
        int best=-1;
        double distance=Math.Max(26,15/zoom);
        foreach(int id in inputs.Keys) {
            if(id==exclude) continue;
            double d=(Pin(id,true,false)-pt).Length;
            if(d<=distance){distance=d;best=id;}
        }
        if(best>=0) return best;
        for(int id=positions.Count-1;id>0;id--)
            if(id!=exclude && inputs.ContainsKey(id) && InsideCard(id,pt)) return id;
        return -1;
    }
    bool InsideCard(int id,Point pt) {
        return Math.Abs(positions[id].X-pt.X)<=HalfWidth && Math.Abs(positions[id].Y-pt.Y)<=HalfHeight;
    }
    int OutputNear(Point pt,int exclude,out bool otherwise) {
        int best=-1;otherwise=false;
        double distance=Math.Max(26,15/zoom);
        for(int id=0;id<positions.Count;id++) {
            if(id==exclude) continue;
            bool bottom=Flow.IsIf(actions,id) && pt.Y>positions[id].Y;
            double d=(Pin(id,false,bottom)-pt).Length;
            if(d<=distance){distance=d;best=id;otherwise=bottom;}
        }
        return best;
    }
    void Port(int id,bool input,bool otherwise) {
        bool branch=!input && Flow.IsIf(actions,id);
        string color=branch?(otherwise?No:Yes):input?"#C9BEB6":"#FF945E";
        var dot=new Border {Width=17,Height=17,CornerRadius=new CornerRadius(9),Background=Paint("#292629"),
            BorderBrush=Paint(color),BorderThickness=new Thickness(2),IsHitTestVisible=false};
        if(!input) {
            var plus=Icon(-1,9);plus.Foreground=Paint(color);
            dot.Child=plus;
        }
        var pin=new Border {Width=34,Height=34,Background=Brushes.Transparent,Child=dot,Cursor=Cursors.Cross,
            ToolTip=input?(connections.Count(l=>l.To==id)>1?"Click to manage incoming wires · Drag a wire to move it":"Drop a wire here · Drag a connected input to move it"):
                (connections.Any(l=>l.From==id && l.Otherwise==otherwise)?"Click or drag to add a parallel branch":"Drag to a node or click to add an action")};
        pins[pin]=()=>Pin(id,input,otherwise)-new Vector(17,17);
        Put(pin,0,0);
        System.Windows.Controls.Panel.SetZIndex(pin,4);
        if(input) inputs[id]=dot;
        pin.MouseEnter+=delegate {dot.BorderThickness=new Thickness(3);};
        pin.MouseLeave+=delegate {dot.BorderThickness=new Thickness(2);};
        pin.MouseRightButtonUp+=(s,e)=>{e.Handled=true;if(input) InputMenu(id);else NodeMenu(id);};
        pin.MouseLeftButtonDown+=(s,e)=>{
            var inbound=input?connections.Where(l=>l.To==id).ToArray():null;
            if(input && inbound.Length==1) {
                var link=inbound[0];
                StartWire(pin,e,link.From,link.Otherwise,-1,link);
            } else StartWire(pin,e,input?-1:id,otherwise,input?id:-1,null);
        };
    }
    void InputMenu(int id) {
        var inbound=connections.Where(l=>l.To==id).ToList();
        if(inbound.Count==0) {Get<TextBlock>("Feedback").Text="Drag this input to an output.";return;}
        BeginMenu();
        foreach(var link in inbound) {
            string name=NodeTitle(link.From)+(Flow.IsIf(actions,link.From)?(link.Otherwise?" · False":" · True"):"");
            Row("\uE74D","Disconnect "+name,()=>Disconnect(link));
        }
        DisplayMenu("Incoming connections");
    }
    void StartWire(FrameworkElement owner,MouseButtonEventArgs e,int from,bool otherwise,int to,Link existing) {
        e.Handled=true;
        if(wireOwner!=null || !owner.CaptureMouse()) return;
        wireOwner=owner;wireStart=e.GetPosition(viewport);wireDragged=false;
        sourceId=from;falsePort=otherwise;targetId=to;moving=existing;
        owner.MouseMove+=MoveWire;
        owner.MouseLeftButtonUp+=EndWire;
        owner.LostMouseCapture+=LostWire;
    }
    // A loose end follows the cursor. Only snapped connections route around cards.
    static Geometry LooseWire(Point start,Point end) {
        double bend=(end.X-start.X)*.44;
        var line=new StreamGeometry();
        using(var c=line.Open()) {
            c.BeginFigure(start,false,false);
            c.BezierTo(new Point(start.X+bend,start.Y),new Point(end.X-bend,end.Y),end,true,true);
        }
        return line;
    }
    void MoveWire(object sender,MouseEventArgs e) {
        if(e.LeftButton!=MouseButtonState.Pressed) {CancelWire();return;}
        if(!wireDragged && (e.GetPosition(viewport)-wireStart).Length<4) return;
        if(!wireDragged) {
            wireDragged=true;
            if(moving!=null) wires[moving].Opacity=.22;
            preview=new PathShape {Stroke=Paint(sourceId>=0 && Flow.IsIf(actions,sourceId)?(falsePort?No:Yes):"#FF844F"),
                StrokeThickness=2.8,IsHitTestVisible=false};
            Put(preview,0,0);
            System.Windows.Controls.Panel.SetZIndex(preview,3);
        }
        Point pt=e.GetPosition(world);
        bool bottom=false;
        int fixedInput=targetId>=0?targetId:moving!=null && wireOwner is Border?moving.To:-1;
        int from=fixedInput>=0?OutputNear(pt,fixedInput,out bottom):-1;
        int to=from<0 && targetId<0?InputNear(pt,sourceId):-1;
        Border next=to<0?null:inputs[to];
        if(next!=snapped) {
            if(snapped!=null) snapped.Background=Paint("#292629");
            snapped=next;
            if(snapped!=null) snapped.Background=Paint("#FF6539");
        }
        if(from>=0) preview.Data=ConnectionCurve(from,bottom,fixedInput);
        else if(to>=0) preview.Data=ConnectionCurve(sourceId,falsePort,to);
        else if(targetId>=0) preview.Data=LooseWire(pt,Pin(targetId,true,false));
        else preview.Data=LooseWire(Pin(sourceId,false,falsePort),pt);
    }
    void LostWire(object sender,MouseEventArgs e) {CancelWire();}
    void CancelWire() {
        if(wireOwner==null) return;
        wireOwner.MouseMove-=MoveWire;
        wireOwner.MouseLeftButtonUp-=EndWire;
        wireOwner.LostMouseCapture-=LostWire;
        if(wireOwner.IsMouseCaptured) wireOwner.ReleaseMouseCapture();
        if(preview!=null) world.Children.Remove(preview);
        if(moving!=null) wires[moving].Opacity=1;
        if(snapped!=null) snapped.Background=Paint("#292629");
        snapped=null;preview=null;moving=null;wireOwner=null;
    }
    void EndWire(object sender,MouseButtonEventArgs e) {
        e.Handled=true;
        Point pt=e.GetPosition(world),local=e.GetPosition(viewport);
        var owner=wireOwner;
        var link=moving;
        CancelWire();
        if(!new Rect(viewport.RenderSize).Contains(local)) return;
        if(!wireDragged && (local-wireStart).Length<4) {
            if(link!=null) WireMenu(link);
            else if(targetId>=0) InputMenu(targetId);
            else {Anchor(owner);AppendMenu(sourceId,falsePort);}
            return;
        }
        if(targetId>=0) {
            bool bottom;
            int from=OutputNear(pt,targetId,out bottom);
            if(from>=0) FinishWire(from,bottom,targetId);
            return;
        }
        if(link!=null && owner is Border) {
            bool bottom;
            int from=OutputNear(pt,link.To,out bottom);
            if(from>=0) {ChangeWire(from,bottom,link.To,link);return;}
        }
        int dest=InputNear(pt,sourceId);
        if(dest<0 && InsideCard(sourceId,pt)) return;
        if(link!=null && dest<0) {
            if(viewport.InputHitTest(local)==viewport) Disconnect(link);
            return;
        }
        if(link!=null && dest==link.To) return;
        ChangeWire(sourceId,falsePort,dest,link);
    }
    void FinishWire(int index,bool otherwise,int dest) {
        ChangeWire(index,otherwise,dest,null);
    }
    void ChangeWire(int index,bool otherwise,int dest,Link replace) {
        var feedback=Get<TextBlock>("Feedback");
        if(dest<0) {feedback.Text="Drop on an action or an If / Else card.";return;}
        try {
            Flow.Connect(actions,connections,index,otherwise,dest,replace);
        } catch(Exception ex) {feedback.Text=ex.Message;return;}
        var oldRoute=replace==null?null:wires[replace].Data;
        Draw(false);
        if(replace!=null) AnimateWire(replace,oldRoute);
        AnimateWire(connections.Last());
        feedback.Text="Connected · Save flow to keep changes";
    }
}

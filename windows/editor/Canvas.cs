using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PathShape=System.Windows.Shapes.Path;

partial class App {
    readonly List<FrameworkElement> nodes=new List<FrameworkElement>();
    readonly Dictionary<Link,PathShape> wires=new Dictionary<Link,PathShape>();
    readonly Dictionary<FrameworkElement,Func<Point>> pins=new Dictionary<FrameworkElement,Func<Point>>();
    readonly Dictionary<int,Border> inputs=new Dictionary<int,Border>();
    const string Yes="#63D6AC", No="#FB948C";
    const double HalfWidth=100,HalfHeight=45;
    string NodeTitle(int id) {
        if(Flow.IsInput(actions,id)) return SourceTitle(SourceAt(id));
        return Flow.IsIf(actions,id)?"If / Else":verbs[actions[id-1].Kind];
    }
    string ConditionSummary(Step step) {
        var text=Flow.Checks[step.Check]+" "+IfDetail(step);
        if(step.Clauses!=null) foreach(var clause in step.Clauses)
            text+=Environment.NewLine+(clause.Or?"OR ":"AND ")+Flow.Checks[clause.Check]+" "+IfDetail(clause.AsStep());
        return text;
    }
    void FitGraph() {
        if(positions.Count==0) return;
        double left=positions.Min(p=>p.X),right=positions.Max(p=>p.X);
        double top=positions.Min(p=>p.Y),bottom=positions.Max(p=>p.Y);
        zoom=Math.Max(.18,Math.Min(1,Math.Min(viewport.ActualWidth/(right-left+272),viewport.ActualHeight/(bottom-top+224))));
        panX=Center().X-(left+right)*zoom/2;
        panY=Center().Y-(top+bottom)*zoom/2;
        Transform();
    }
    Point Pin(int id,bool input,bool otherwise) {
        var p=positions[id];
        return new Point(p.X+(input?-HalfWidth:HalfWidth),p.Y+(!input && Flow.IsIf(actions,id)?(otherwise?22:-22):0));
    }
    Geometry ConnectionCurve(int from,bool otherwise,int to) {
        var start=Pin(from,false,otherwise);
        var end=Pin(to,true,false)-new Vector(9,0);
        bool bypass=end.X-start.X>220 && Math.Abs(end.Y-start.Y)<45 &&
            positions.Any(p=>p.X>start.X && p.X<end.X && Math.Abs(p.Y-(start.Y+end.Y)/2)<HalfHeight);
        return Curve(start,end,bypass);
    }
    static Geometry Curve(Point a,Point b,bool bypass) {
        double bend=b.X>=a.X?(b.X-a.X)*.44:Math.Min(84,(a-b).Length*.4);
        var g=new StreamGeometry();
        using(var c=g.Open()) {
            c.BeginFigure(a,false,false);
            if(bypass) {
                // A direct branch that skips a card needs its own visible path.
                double lane=Math.Min(a.Y,b.Y)-72;
                c.BezierTo(new Point(a.X+50,a.Y),new Point(a.X+30,lane),new Point(a.X+80,lane),true,true);
                c.LineTo(new Point(b.X-80,lane),true,false);
                c.BezierTo(new Point(b.X-30,lane),new Point(b.X-50,b.Y),b,true,true);
            } else if(b.X<a.X-80 && Math.Abs(a.Y-b.Y)<105) {
                var mid=new Point((a.X+b.X)*.5,Math.Min(a.Y,b.Y)-99);
                c.BezierTo(new Point(a.X+86,a.Y),new Point(a.X+86,mid.Y),mid,true,true);
                c.BezierTo(new Point(b.X-86,mid.Y),new Point(b.X-86,b.Y),b,true,true);
            } else c.BezierTo(new Point(a.X+bend,a.Y),new Point(b.X-bend,b.Y),b,true,true);
            c.BeginFigure(new Point(b.X-8,b.Y-5),false,false);
            c.LineTo(b,true,false);c.LineTo(new Point(b.X-8,b.Y+5),true,false);
        }
        return g;
    }
    void Place() {
        for(int i=0;i<nodes.Count;i++) {
            Canvas.SetLeft(nodes[i],positions[i].X-HalfWidth);
            Canvas.SetTop(nodes[i],positions[i].Y-HalfHeight);
        }
        foreach(var pair in pins) {
            var p=pair.Value();
            Canvas.SetLeft(pair.Key,p.X);Canvas.SetTop(pair.Key,p.Y);
        }
        foreach(var pair in wires) {
            var link=pair.Key;
            pair.Value.Data=ConnectionCurve(link.From,link.Otherwise,link.To);
        }
    }
    Button Card(int id,bool empty,bool source,bool branch) {
        var step=id>0 ? actions[id-1]:null;
        string title=empty?"Add trigger":NodeTitle(id);
        int icon=empty||branch ? -1 : source ? TriggerIcon(SourceAt(id).Trigger):ActionIcon(step.Kind);
        string detail=empty?"Start a workflow":source?SourceDetail(SourceAt(id)):branch?ConditionSummary(step):ActionDetail(step);
        string tint=branch?"#C6AAFF":icon<0?"#FF955F":colors[icon];
        string edge=source||empty?"#9B5236":branch?"#675781":"#494B54";
        var face=new Border {Width=HalfWidth*2,Height=HalfHeight*2,
            CornerRadius=new CornerRadius(19),BorderBrush=Paint(edge),BorderThickness=new Thickness(1.4),
            Background=Paint(source?"#342621":branch?"#2D2837":"#27282D")};
        var body=new Grid {Margin=new Thickness(17,0,16,0)};
        face.Child=body;
        FrameworkElement glyph=Icon(icon,19);
        if(branch) glyph=new PathShape {Data=Geometry.Parse("M1,10 H7 C12,10 8,3 14,3 H20 M17,0 L20,3 17,6 M7,10 C12,10 8,17 14,17 H20 M17,14 L20,17 17,20"),
            Stroke=Paint(tint),StrokeThickness=1.8,Width=22,Height=22,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        else if(icon==0 || icon==6 || icon==1 || icon==2)
            glyph=new ContentControl {Width=25,Height=25,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Content="icon",
                ContentTemplate=(DataTemplate)window.FindResource(icon==1?"ClockArt":icon==2?"LockArt":"FolderArt")};
        body.Children.Add(new Border {Width=36,Height=36,CornerRadius=new CornerRadius(10),Background=Paint("#19"+tint.Substring(1)),
            Child=glyph,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center});
        var labels=new StackPanel {Margin=new Thickness(46,0,branch?39:0,0),VerticalAlignment=VerticalAlignment.Center};
        var caption=Label(title,14,"#F5F5F8");
        caption.SetResourceReference(TextBlock.FontSizeProperty,"NodeSize");
        caption.FontWeight=FontWeights.SemiBold;
        labels.Children.Add(caption);
        string summary=detail;
        if(branch) {
            summary=IfDetail(step);
            if(step.Clauses!=null && step.Clauses.Count>0)
                summary=step.Clauses.All(c=>c.Or)?(step.Clauses.Count+1)+" · OR":
                    step.Clauses.All(c=>!c.Or)?(step.Clauses.Count+1)+" · AND":"AND / OR";
            for(int k=0;k<2;k++) {
                var output=Label(k==0?"True":"False",11.5,k==0?Yes:No);
                output.HorizontalAlignment=HorizontalAlignment.Right;
                output.Margin=new Thickness(0,k==0?0:44,0,k==0?44:0);
                body.Children.Add(output);
            }
        }
        var sub=Label(summary.Replace("\r"," ").Replace("\n"," "),12,"#C2C3CD");
        sub.SetResourceReference(TextBlock.FontSizeProperty,"DetailSize");
        sub.Margin=new Thickness(0,4,0,0);
        labels.Children.Add(sub);
        body.Children.Add(labels);
        var button=new Button {Padding=new Thickness(0),Content=face,Cursor=Cursors.Hand,
            ToolTip=detail==""?title:title+Environment.NewLine+detail,Template=(ControlTemplate)window.FindResource("NodeFace")};
        System.Windows.Automation.AutomationProperties.SetName(button,title);
        button.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true; NodeMenu(id);};
        button.Click+=delegate {if(!dragged) OpenNode(id);dragged=false;};
        button.MouseEnter+=delegate {face.BorderBrush=Paint("#FF8957");};
        button.MouseLeave+=delegate {face.BorderBrush=Paint(edge);};
        if(!empty) {
            button.PreviewMouseLeftButtonDown+=(s,e)=>BeginDrag(e,id);
            button.PreviewMouseMove+=(s,e)=>MoveDrag(e,id);
            button.PreviewMouseLeftButtonUp+=(s,e)=>{if(dragged){button.ReleaseMouseCapture();e.Handled=true;dragged=false;}};
            button.LostMouseCapture+=delegate {dragged=false;};
        }
        return button;
    }
    void Draw(bool animate) {
        if(trigger<0) positions.Clear();
        while(positions.Count<actions.Count+1) positions.Add(new Location {X=positions.Count*300});
        CancelWire();
        world.Children.Clear();nodes.Clear();pins.Clear();inputs.Clear();wires.Clear();
        foreach(var edge in connections) Wire(edge);
        for(int i=0;i<positions.Count;i++) {
            int index=i;
            bool empty=trigger<0;
            bool input=!empty && Flow.IsInput(actions,i);
            bool branch=!empty && Flow.IsIf(actions,i);
            var button=Card(index,empty,input,branch);
            System.Windows.Controls.Panel.SetZIndex(button,2);
            nodes.Add(button);Put(button,0,0);
            if(animate && editing==index) Fade(button);
            if(!empty) {
                if(!input) Port(index,true,false);
                Port(index,false,false);
                if(branch) Port(index,false,true);
            }
        }
        Place();
        bool ready=actions.Any(s=>s.Kind<Flow.If);
        Get<Button>("Save").IsEnabled=Get<Button>("Test").IsEnabled=ready;
        Show("AddStart",trigger>=0); Show("AddIf",trigger>=0); Show("AddStep",trigger>=0);
    }
    void Pulse(Link link) {
        if(!SystemParameters.ClientAreaAnimation) return;
        var match=wires.FirstOrDefault(x=>x.Key.From==link.From && x.Key.To==link.To && x.Key.Otherwise==link.Otherwise);
        if(match.Value==null) return;
        var wire=match.Value;
        wire.BeginAnimation(PathShape.StrokeThicknessProperty,new DoubleAnimation(7,2.5,TimeSpan.FromMilliseconds(680)){FillBehavior=FillBehavior.Stop});
    }
}

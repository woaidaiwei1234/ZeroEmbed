using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;

namespace ZeroEmbed {
    // A and B keep their real sample locations. Both axes are relative to
    // each command transition. No resampling or padding across the next step.
    internal sealed class StepChart : FrameworkElement {
        StepResponse[] signals=new StepResponse[2];
        readonly string[] colors={"#5CE7D4","#FFBD79"};
        readonly Typeface face=new Typeface(U.Mono,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
        int band=2;
        double? cursor;
        public void Show(StepResponse a,StepResponse b,int tolerance) {
            signals=new[]{a,b};band=tolerance;InvalidateVisual();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            cursor=e.GetPosition(this).X;InvalidateVisual();base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(MouseEventArgs e) {
            cursor=null;InvalidateVisual();base.OnMouseLeave(e);
        }
        void Label(DrawingContext dc,string s,double x,double y,string color,double align=0) {
            var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,12,
                U.Paint(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(t,new Point(x-align*t.Width,y-t.Height/2));
        }
        static double Percent(StepResponse edge,int index) {
            var pct=(edge.Source[index].Values[edge.Feedback]-edge.Start)/(edge.Target-edge.Start)*100;
            return Math.Min(1000,Math.Max(-1000,pct));
        }
        protected override void OnRender(DrawingContext dc) {
            double w=ActualWidth,h=ActualHeight;
            if(w<250 || h<100)return;
            const string pale="#B4C4DA";
            if(signals[0]==null && signals[1]==null) {
                Label(dc,"请选择包含指令跳变的记录",w/2,h/2,pale,0.5);return;
            }
            var plot=new Rect(58,36,w-83,h-64);
            double length=1,lo=0,hi=110;
            foreach(var edge in signals) if(edge!=null) {
                length=Math.Max(length,edge.Duration);
                for(int i=edge.First;i<edge.End;i++) {
                    var v=Percent(edge,i);lo=Math.Min(lo,v);hi=Math.Max(hi,v);
                }
            }
            double spacing=25;
            while((hi-lo)/spacing>Math.Max(4,Math.Floor(plot.Height/28)))spacing*=2;
            lo=Math.Floor(lo/spacing)*spacing;hi=Math.Ceiling((hi+2)/spacing)*spacing;
            Func<double,double> x=ms=>plot.X+plot.Width*ms/length;
            Func<double,double> y=value=>plot.Bottom-(value-lo)/(hi-lo)*plot.Height;
            var grid=new Pen(U.Paint("#334161"),1);
            dc.DrawRectangle(U.Paint("#233F51"),null,new Rect(x(0),y(100+band),plot.Width,y(100-band)-y(100+band)));
            int ticks=(int)Math.Round((hi-lo)/spacing);
            for(int i=0;i<=ticks;i++) {
                double v=lo+(hi-lo)*i/ticks;
                dc.DrawLine(grid,new Point(x(0),y(v)),new Point(plot.Right,y(v)));
                Label(dc,Math.Round(v)+"%",x(0)-8,y(v),pale,1);
            }
            for(int i=0;i<=4;i++) {
                double t=length*i/4;
                dc.DrawLine(grid,new Point(x(t),plot.Y),new Point(x(t),plot.Bottom));
                Label(dc,(t/1000).ToString("0.###",CultureInfo.InvariantCulture)+" s",x(t),plot.Bottom+15,pale,i==4?1:.5);
            }
            var line=new Pen(U.Paint("#94AACF"),1) {DashStyle=DashStyles.Dash};
            dc.DrawLine(line,new Point(plot.X,y(100)),new Point(plot.Right,y(100)));
            double pointer=cursor.HasValue?Math.Min(plot.Right,Math.Max(plot.Left,cursor.Value)):0;
            if(pointer>0)dc.DrawLine(line,new Point(pointer,plot.Y),new Point(pointer,plot.Bottom));
            for(int n=0;n<2;n++) {
                var edge=signals[n];if(edge==null)continue;
                var shape=new StreamGeometry();int nearest=edge.First;
                double best=double.MaxValue;
                Func<int,Point> at=i=>new Point(x(edge.Source[i].Ms-edge.Edge),y(Percent(edge,i)));
                using(var path=shape.Open()) {
                    path.BeginFigure(at(edge.First),false,false);
                    for(int i=edge.First;i<edge.End;++i) {
                        Point p=at(i);
                        double d=Math.Abs(p.X-pointer);
                        if(d<best) {nearest=i;best=d;}
                        if(i>edge.First)path.LineTo(p,true,false);
                    }
                }
                shape.Freeze();
                var ink=U.Paint(colors[n]);
                dc.DrawGeometry(null,new Pen(ink,2){LineJoin=PenLineJoin.Round},shape);
                if(pointer>0 || edge.First==edge.End-1)dc.DrawEllipse(ink,null,at(nearest),3.5,3.5);
                string label=n==0?"A   ":"B   ";
                if(pointer>0) label+=(edge.Source[nearest].Ms-edge.Edge)+" ms   "+
                    edge.Source[nearest].Values[edge.Feedback].ToString("G5",CultureInfo.InvariantCulture);
                else label+=string.Format(CultureInfo.InvariantCulture,"{0:G5} → {1:G5}",edge.Start,edge.Target);
                Label(dc,label,plot.Left+n*plot.Width*.52,14,colors[n]);
            }
        }
    }
}

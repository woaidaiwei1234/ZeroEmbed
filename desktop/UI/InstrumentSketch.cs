using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed class InstrumentSketch : FrameworkElement {
        int kind;
        double value;
        readonly Pen signal = new Pen(U.Paint("#5AE3C0"), 2.4);
        readonly Pen trace = new Pen(U.Paint("#7598B0"), 1.5);
        readonly Pen amber = new Pen(U.Paint("#FFB55E"), 2);
        public void Set(int mode, double parameter) {
            kind = mode; value = parameter;
            InvalidateVisual();
        }
        void Write(DrawingContext dc, double x, double y, string text, string color = "#C2DAE9") {
            var font = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(U.Mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 14,
                U.Paint(color), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(font, new Point(x, y));
        }
        static void Line(DrawingContext dc, Pen pen, double x, double y, double x2, double y2) {
            dc.DrawLine(pen, new Point(x,y), new Point(x2,y2));
        }
        protected override void OnRender(DrawingContext dc) {
            double scale = Math.Min(ActualWidth / 440, ActualHeight / 130);
            if (kind < 0 || scale <= 0) return;
            dc.PushTransform(new TranslateTransform((ActualWidth - 440 * scale) / 2, (ActualHeight - 130 * scale) / 2));
            dc.PushTransform(new ScaleTransform(scale,scale));
            switch (kind) {
                case 0:
                    for (int i = 0; i < 3; i++) {
                        double x = 10 + i * 140, edge = x + value * 140;
                        if (value > 0) Line(dc, signal, x, 30, edge, 30);
                        if (value < 1) Line(dc, signal, edge, 90, x + 140, 90);
                        if (value > 0 && value < 1) {
                            Line(dc, signal, x, 90, x, 30);
                            Line(dc, signal, edge, 30, edge, 90);
                        }
                    }
                    Line(dc, trace, 10, 112, 150, 112);
                    Line(dc, trace, 10, 106, 10, 118);
                    Line(dc, trace, 150, 106, 150, 118);
                    Write(dc, 160, 104, "T = 1 / f");
                    Line(dc, amber, 10, 16, 10 + value * 140, 16);
                    Write(dc, 164, 7, "Ton = " + (value * 100).ToString("0.##") + "% T", "#FFD198");
                    break;
                case 1:
                    Write(dc, 10, 5, "8N1    0x53    LSB first");
                    int[] bits = {1,0,1,1,0,0,1,0,1,0,1,1};
                    for (int i = 0; i < bits.Length; ++i) {
                        double x = 10 + 35 * i, y = bits[i] == 1 ? 40 : 85;
                        var line = i == 1 || i == 10 ? amber : signal;
                        Line(dc,line,x,y,x+35,y);
                        if (i > 0 && bits[i] != bits[i-1]) Line(dc,line,x,40,x,85);
                        if (i > 1 && i < 10) Write(dc,x+12,98,bits[i].ToString());
                    }
                    Write(dc,32,98,"start","#FFD198");
                    Write(dc,364,98,"stop","#FFD198");
                    break;
                case 2:
                    Line(dc,trace,23,6,23,110);
                    Line(dc,trace,23,110,422,110);
                    for (int i = 0; i < 16; ++i) {
                        double x = 23 + 24 * i, y = 110 - 6 * i;
                        Line(dc,signal,x,y,x+24,y);
                        if (i < 15) Line(dc,signal,x+24,y,x+24,y-6);
                    }
                    Line(dc,amber,23+384*value,110,23+384*value,12);
                    Write(dc,42,8,"Vin / Vref = " + value.ToString("0.####"));
                    break;
                case 3:
                case 4:
                case 7:
                    bool led = kind == 4;
                    double y0 = 60;
                    Line(dc,signal,25,y0,88,y0);
                    dc.DrawRectangle(null,signal,new Rect(88,47,88,26));
                    Write(dc,118,22,kind == 3 ? "R1" : led ? "R" : "NTC");
                    if (kind == 7) {
                        Line(dc,amber,103,85,154,32);
                        Line(dc,amber,154,32,172,32);
                    }
                    Line(dc,signal,176,y0,269,y0);
                    if (!led) {
                        dc.DrawRectangle(null,signal,new Rect(269,47,84,26));
                        Write(dc,300,22,kind == 3 ? "R2" : "R");
                        dc.DrawEllipse(amber.Brush,null,new Point(220,60),4,4);
                        Line(dc,amber,220,60,220,97);
                        Write(dc,197,102,kind == 3 ? "Vout" : "ADC","#FFD198");
                    } else {
                        Line(dc,signal,269,60,280,60);
                        dc.DrawGeometry(null,signal,Geometry.Parse("M280 40 L315 60 L280 80 Z M315 39 V81 M315 60 H353"));
                        dc.DrawGeometry(null,amber,Geometry.Parse("M311 35 L329 17 M321 17 H329 V25 M326 42 L344 24 M336 24 H344 V32"));
                        Write(dc,280,93,"LED");
                    }
                    Line(dc,signal,353,y0,404,y0);
                    Line(dc,trace,404,y0,404,82);
                    for (int i = 0; i < 3; ++i) Line(dc,trace,389+5*i,82+5*i,419-5*i,82+5*i);
                    dc.DrawEllipse(signal.Brush,null,new Point(25,60),3.5,3.5);
                    Write(dc,10,30,"Vin");
                    break;
                case 5:
                    Line(dc,trace,20,20,20,110);
                    Line(dc,trace,20,110,417,110);
                    for (int i = 0; i < 380; ++i)
                        Line(dc,signal,20+i,19+91*Math.Exp(-i/76.0),21+i,19+91*Math.Exp(-(i+1)/76.0));
                    Line(dc,amber,96,110,96,19+91/Math.E);
                    Write(dc,103,60,"1τ  63.2%","#FFD198");
                    Write(dc,333,30,"5τ  99.3%");
                    break;
                case 6:
                    for (int i = 0; i < 8; i++) {
                        double x = 12+i*52;
                        bool address = i < 7;
                        dc.DrawRoundedRectangle(null,address ? signal : amber,new Rect(x,34,45,47),6,6);
                        Write(dc,x+17,49,address ? (((int)value >> (6-i)) & 1).ToString() : "0");
                        Write(dc,x+12,92,address ? "A"+(6-i) : "R/W");
                    }
                    Write(dc,12,3,"7-bit address + write");
                    break;
            }
            dc.Pop();
            dc.Pop();
        }
    }
}

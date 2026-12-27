using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed class Scope : FrameworkElement {
        static readonly string[] Colors = { "#54E3BA", "#FFBD68", "#69AEFF", "#E6A1FF", "#FF827E", "#D2E86D", "#7CE6F6", "#F9DDCE" };
        static readonly Typeface Normal = new Typeface(U.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Mono = new Typeface(U.Mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Value = new Typeface(U.Mono, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        readonly bool[] hidden = new bool[8];
        readonly double[] mins = new double[8], maxes = new double[8];
        Sample[] data = new Sample[0];
        string[] labels = new string[0];
        Rect plot;
        Point? hover;
        long start, end;
        long? marker;
        int divisions = 5, seconds = 5;
        double legend, rowHeight;
        public int Seconds {
            get { return seconds; }
            set { seconds = value; UpdateBounds(); }
        }
        public double High { get; private set; }
        public double Low { get; private set; }
        public int First { get; private set; }
        public bool Locked { get; private set; }
        public bool Enabled(int channel) { return !hidden[channel]; }
        public void Toggle(int channel) {
            if (hidden[channel] || Enumerable.Range(0, labels.Length).Count(Enabled) > 1)
                hidden[channel] = !hidden[channel];
            UpdateBounds();
        }
        public void HoldY(bool locked) {
            Locked = locked && data.Length > 0;
            UpdateBounds();
        }
        public void Reset() {
            marker = null;
            Locked = false;
            Array.Clear(hidden, 0, hidden.Length);
            Set(new Sample[0], new string[0]);
        }
        public void Set(Sample[] values, string[] names) {
            if (!labels.SequenceEqual(names)) {
                Array.Clear(hidden, 0, hidden.Length);
                marker = null;
            }
            data = values;
            labels = names;
            UpdateBounds();
        }
        public int Nearest(long ms) {
            int lo = First, hi = data.Length - 1;
            while (lo < hi) {
                int mid = (lo + hi) / 2;
                if (data[mid].Ms < ms) lo = mid + 1;
                else hi = mid;
            }
            if (lo > First && data[lo].Ms - ms > ms - data[lo - 1].Ms) --lo;
            return lo;
        }
        void UpdateBounds() {
            InvalidateVisual();
            if (data.Length == 0) return;
            end = data[data.Length - 1].Ms;
            start = end - seconds * 1000;
            First = 0;
            while (First < data.Length - 1 && data[First].Ms < start) ++First;
            double lower = double.PositiveInfinity, upper = double.NegativeInfinity;
            for (int c = 0; c < labels.Length; ++c) {
                mins[c] = double.PositiveInfinity;
                maxes[c] = double.NegativeInfinity;
                for (int i = First; i < data.Length; ++i) {
                    double v = data[i].Values[c];
                    if (v < mins[c]) mins[c] = v;
                    if (v > maxes[c]) maxes[c] = v;
                }
                if (!hidden[c]) {
                    lower = Math.Min(lower, mins[c]);
                    upper = Math.Max(upper, maxes[c]);
                }
            }
            if (Locked) return;
            double mid = (lower + upper) / 2;
            double span = Math.Max(upper - lower, Math.Max(Math.Abs(mid) * 1e-10, 1e-15));
            if (upper == lower) span = Math.Max(Math.Abs(mid) * 0.2, 1);
            double step = span / 4.5;
            double unit = Math.Pow(10, Math.Floor(Math.Log10(step)));
            double f = step / unit;
            step = unit * (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10);
            Low = Math.Floor((mid - 0.54 * span) / step) * step;
            High = Math.Ceiling((mid + 0.54 * span) / step) * step;
            if (lower > 0 && Low < 0) Low = 0;
            if (upper < 0 && High > 0) High = 0;
            divisions = Math.Max(1, (int)Math.Round((High - Low) / step));
        }

        static Pen Stroke(string color, double width = 1, bool dashed = false) {
            var pen = new Pen(U.Paint(color), width) { LineJoin = PenLineJoin.Round };
            if (dashed) pen.DashStyle = new DashStyle(new double[] {3, 4}, 0);
            pen.Freeze();
            return pen;
        }
        static string Num(double value) {
            return value.ToString(Math.Abs(value) > 99999 || (Math.Abs(value) < .001 && value != 0)
                ? "0.##E+0" : "0.###", CultureInfo.InvariantCulture);
        }
        void Caption(DrawingContext dc, string text, double x, double y, string color, double size,
            double align = 0, bool mono = true, bool bold = false, double limit = 0) {
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                bold ? Value : mono ? Mono : Normal, size, U.Paint(color), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            if (limit > 0) { ft.MaxTextWidth = limit; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis; }
            dc.DrawText(ft, new Point(Math.Round(x - ft.Width * align), Math.Round(y - ft.Height / 2)));
        }
        double X(long ms) { return plot.Left + (ms - start) * plot.Width / (end - start); }
        double Y(double v) {
            double p = (High - v) / (High - Low);
            return plot.Top + Math.Max(-1, Math.Min(2, p)) * plot.Height;
        }
        int IndexAt(double x) { return Nearest(start + (long)Math.Round((x - plot.Left) * (end - start) / plot.Width)); }

        protected override void OnRender(DrawingContext dc) {
            double w = ActualWidth, h = ActualHeight;
            if (w < 300 || h < 80) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (data.Length == 0) {
                Caption(dc, "等待数值行", w / 2, h * .42, "#D6F4F4", 17, .5, false);
                Caption(dc, "每行 1 到 8 个数值，例如  12.5,8.4,3.3  并换行", w / 2, h * .42 + 31, "#9EB7C7", 13, .5, false);
                return;
            }
            legend = w - (w > 930 ? 183 : 152);
            bool wideLabels = Math.Abs(High) >= 1e5 || Math.Abs(Low) >= 1e5 || High - Low < .01;
            double left = wideLabels ? 73 : 54;
            plot = new Rect(left, 14, legend - left - 24, h - 50);
            DrawGrid(dc);
            int hot = hover.HasValue && plot.Contains(hover.Value) ? IndexAt(hover.Value.X) : data.Length - 1;
            dc.PushClip(new RectangleGeometry(new Rect(plot.Left, plot.Top - 2, plot.Width + 5, plot.Height + 4)));
            for (int c = 0; c < labels.Length; ++c) if (!hidden[c]) DrawTrace(dc, c, hot);
            dc.Pop();
            DrawLegend(dc, hot);
            if (marker.HasValue && marker.Value >= start && marker.Value <= end) {
                double x = X(marker.Value);
                dc.DrawLine(Stroke("#CEDDE3", 1, true), new Point(x, plot.Top), new Point(x, plot.Bottom));
                long delta = Math.Abs(data[hot].Ms - marker.Value);
                var label = new Rect(plot.Left + 6, plot.Top + 6, 126, 23);
                dc.DrawRoundedRectangle(U.Paint("#F02D495D"), null, label, 4, 4);
                Caption(dc, "Δt " + delta + " ms", label.Left + 10, label.Top + 12, "#F1FAFF", 13);
            }
            if (hover.HasValue && plot.Contains(hover.Value)) {
                double x = X(data[hot].Ms);
                dc.DrawLine(Stroke("#75BBCCDE"), new Point(x, plot.Top), new Point(x, plot.Bottom));
                double center = Math.Min(plot.Right - 46, Math.Max(plot.Left + 46, x));
                dc.DrawRoundedRectangle(U.Paint("#324F64"), null, new Rect(center - 46, plot.Bottom + 6, 92, 22), 4, 4);
                Caption(dc, (data[hot].Ms - end) + " ms", center, plot.Bottom + 17, "#FFFFFF", 12, .5);
            }
        }
        void DrawGrid(DrawingContext dc) {
            var main = Stroke("#2A4557");
            var sub = Stroke("#1A3648", 1, true);
            int columns = seconds % 5 == 0 ? (plot.Width > 850 && seconds >= 10 ? 10 : 5) : 4;
            for (int i = 0; i <= columns * 2; ++i) {
                double x = Math.Round(plot.Left + plot.Width * i / (columns * 2)) + .5;
                dc.DrawLine(i % 2 == 0 ? main : sub, new Point(x, plot.Top), new Point(x, plot.Bottom));
                if (i % 2 == 0) {
                    double secondsAgo = -seconds * (1.0 - i / (2.0 * columns));
                    Caption(dc, secondsAgo.ToString("0.#", CultureInfo.InvariantCulture) + " s", x, plot.Bottom + 18, "#9AB3C3", 12, .5);
                }
            }
            for (int i = 0; i <= divisions * 2; i++) {
                double y = Math.Round(plot.Top + i * plot.Height / (2 * divisions)) + .5;
                dc.DrawLine(i % 2 == 0 ? main : sub, new Point(plot.Left, y), new Point(plot.Right, y));
                if (i % 2 == 0 && (plot.Height / divisions > 17 || i % 4 == 0)) {
                    double v = High - (High - Low) * i / (2 * divisions);
                    if (Math.Abs(v) < Math.Abs(High - Low) * 1e-8) v = 0;
                    Caption(dc, Num(v), plot.Left - 10, y, "#9AB3C3", 12, 1);
                }
            }
        }
        void DrawTrace(DrawingContext dc, int c, int hot) {
            var path = new StreamGeometry();
            using (var g = path.Open()) {
                g.BeginFigure(new Point(X(data[First].Ms), Y(data[First].Values[c])), false, false);
                // Preserve narrow spikes when many samples share a screen pixel.
                for (int i = First + 1; i < data.Length;) {
                    int lo = i, hi = i, j = i + 1;
                    double x = X(data[i].Ms);
                    if (data.Length - First > 2 * plot.Width) {
                        while (j < data.Length && (int)X(data[j].Ms) == (int)x) {
                            if (data[j].Values[c] < data[lo].Values[c]) lo = j;
                            if (data[j].Values[c] > data[hi].Values[c]) hi = j;
                            ++j;
                        }
                    }
                    g.LineTo(new Point(x, Y(data[Math.Min(lo, hi)].Values[c])), true, false);
                    if (lo != hi) g.LineTo(new Point(x, Y(data[Math.Max(lo, hi)].Values[c])), true, false);
                    i = j;
                }
            }
            path.Freeze();
            dc.DrawGeometry(null, Stroke(Colors[c], 2), path);
            var dot = new Point(X(data[hot].Ms), Y(data[hot].Values[c]));
            dc.DrawEllipse(U.Paint(Colors[c]), Stroke("#0D2030", 1.2), dot, 4, 4);
        }
        void DrawLegend(DrawingContext dc, int hot) {
            double w = ActualWidth, h = ActualHeight;
            dc.DrawLine(Stroke("#294253"), new Point(legend, 9), new Point(legend, h - 23));
            rowHeight = Math.Min(87, (h - 22) / labels.Length);
            double x = legend + 17;
            for (int c = 0; c < labels.Length; ++c) {
                double top = 8 + c * rowHeight;
                bool compact = rowHeight < 53;
                double y = top + rowHeight * (compact ? .5 : .36);
                string color = hidden[c] ? "#758A97" : Colors[c];
                dc.DrawRoundedRectangle(U.Paint(color), null, new Rect(x, y - 4, 8, 8), 2, 2);
                Caption(dc, labels[c], x + 15, y, color, compact ? 12 : 14, 0, false, false, w - x - 93);
                string value = hidden[c] ? "—" : Num(data[hot].Values[c]);
                Caption(dc, value, w - 17, y, color, compact || value.Length > 5 ? 14 : 22, 1, true, true);
                if (!compact) {
                    string range = Num(mins[c]) + "   –   " + Num(maxes[c]);
                    Caption(dc, range, x + 15, top + rowHeight * .72, "#A0B8CA", 12, 0, true, false, w - x - 26);
                    if (c != labels.Length - 1)
                        dc.DrawLine(Stroke("#233F51"), new Point(x, top + rowHeight), new Point(w - 17, top + rowHeight));
                }
            }
            if (h - labels.Length * rowHeight > 48)
                Caption(dc, "点击通道可隐藏", x, h - 23, "#90AABC", 12, 0, false);
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            hover = e.GetPosition(this);
            Cursor = hover.Value.X >= legend ? Cursors.Hand : Cursors.Cross;
            InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e) { hover = null; InvalidateVisual(); }
        protected override void OnMouseDown(MouseButtonEventArgs e) {
            if (data.Length == 0) return;
            Point p = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Right) marker = null;
            else if (p.X >= legend && p.Y >= 8 && rowHeight > 0) {
                int channel = (int)((p.Y - 8) / rowHeight);
                if (channel < labels.Length) Toggle(channel);
            } else if (plot.Contains(p)) marker = data[IndexAt(p.X)].Ms;
            InvalidateVisual();
        }
    }
}

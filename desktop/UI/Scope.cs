using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed class Scope : FrameworkElement {
        static readonly string[] Colors = { "#5AE7CC", "#FFBD68", "#8CAFFF", "#E6A1FF", "#FF827E", "#D2E86D", "#7CE6F6", "#F9DDCE" };
        static readonly Typeface Normal = new Typeface(U.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Mono = new Typeface(U.Mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Value = new Typeface(U.Mono, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        readonly bool[] hidden = new bool[8];
        public readonly WaveWindow Window = new WaveWindow();
        public event Action Inspecting;
        public event Action ViewChanged;
        Sample[] data = new Sample[0];
        string[] labels = new string[0];
        Rect plot;
        Point? hover, drag;
        long dragStart;
        bool moved;
        Sample marker;
        int divisions = 5, seconds = 5;
        double legend, rowHeight;
        long start { get { return Window.Start; } }
        long end { get { return Window.End; } }
        public int Seconds {
            get { return seconds; }
            set { seconds = value; Window.Set(data, seconds * 1000L); UpdateBounds(); }
        }
        public Scope() { Focusable = true; }
        public double High { get; private set; }
        public double Low { get; private set; }
        public int First { get { return Window.First; } }
        public int Last { get { return Window.Last; } }
        public long? Marker { get { return marker == null ? (long?)null : marker.Ms; } }
        public string[] Labels { get { return labels; } }
        public bool Locked { get; private set; }
        public bool Miniature { get; set; }
        public bool Enabled(int channel) { return !hidden[channel]; }
        public void Toggle(int channel) {
            if (hidden[channel] || Enumerable.Range(0, labels.Length).Count(Enabled) > 1)
                hidden[channel] = !hidden[channel];
            UpdateBounds();
        }
        public void HoldY(bool locked) {
            Locked = locked && Window.Count > 0;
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
            Window.Set(values, seconds * 1000L);
            UpdateBounds();
        }
        public void Mark(Sample sample) { marker = sample; InvalidateVisual(); }
        public int Nearest(long ms) { return Window.Nearest(ms); }
        public void MarkNearest(long ms) {
            if(ms<Window.Start || ms>Window.End)Fit();
            int n=Nearest(ms);
            Mark(n<0?null:data[n]);
        }
        void Inspect() {
            if (data.Length != 0 && Inspecting != null) Inspecting();
        }
        public void Zoom(double scale, double pivot = -1) {
            Inspect();
            if (pivot < 0)
                pivot = marker != null && marker.Ms >= start && marker.Ms <= end
                    ? (marker.Ms - start) / (double)(end - start) : .5;
            Window.Zoom(scale, pivot);
            UpdateBounds();
        }
        public void Fit() { Inspect(); Window.Fit(); UpdateBounds(); }
        public void Pan(long ms) { Inspect(); Window.Pan(ms); UpdateBounds(); }
        void UpdateBounds() {
            InvalidateVisual();
            if (ViewChanged != null) ViewChanged();
            if (Window.Count == 0 || Locked) return;
            double lower = double.PositiveInfinity, upper = double.NegativeInfinity;
            for (int c = 0; c < labels.Length; ++c) {
                if (!hidden[c]) {
                    lower = Math.Min(lower, Window.Stats[c].Min);
                    upper = Math.Max(upper, Window.Stats[c].Max);
                }
            }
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
            if (w < 300 || h < (Miniature ? 42 : 80)) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (data.Length == 0) {
                if (Miniature) {
                    Caption(dc, "暂无有效数值", w / 2, h * .45, "#B2C0DA", 13, .5, false);
                    return;
                }
                Caption(dc, "等待数值行", w / 2, h * .42, "#D6F4F4", 17, .5, false);
                Caption(dc, "每行 1 到 8 个数值，例如  12.5,8.4,3.3  并换行", w / 2, h * .42 + 31, "#9EB7C7", 13, .5, false);
                return;
            }
            if (Miniature && Window.Count == 1) {
                Caption(dc, "连续读取时可查看这一行的变化趋势", w / 2, h * .43, "#B2C0DA", 13, .5, false);
                return;
            }
            legend = Miniature ? w - 11 : w - (w > 930 ? 183 : 152);
            bool wideLabels = Math.Abs(High) >= 1e5 || Math.Abs(Low) >= 1e5 || High - Low < .01;
            double left = wideLabels ? 73 : 54;
            plot = new Rect(left, Miniature ? 6 : 14, legend - left - 24, h - (Miniature ? 35 : 50));
            DrawGrid(dc);
            if (Window.Count == 0) {
                Caption(dc, "这段时间没有采样 · 拖动平移或双击查看全部", plot.Left + plot.Width / 2,
                    plot.Top + plot.Height / 2, "#CCDBF9", 14, .5, false);
                return;
            }
            int hot = hover.HasValue && plot.Contains(hover.Value) ? IndexAt(hover.Value.X) : Last;
            dc.PushClip(new RectangleGeometry(new Rect(plot.Left, plot.Top - 2, plot.Width + 5, plot.Height + 4)));
            for (int c = 0; c < labels.Length; ++c) if (!hidden[c]) DrawTrace(dc, c, hot);
            dc.Pop();
            if (Miniature) return;
            DrawLegend(dc, hot);
            if (marker != null && marker.Ms >= start && marker.Ms <= end) {
                double x = X(marker.Ms);
                dc.DrawLine(Stroke("#CEDDE3", 1, true), new Point(x, plot.Top), new Point(x, plot.Bottom));
                long delta = Math.Abs(data[hot].Ms - marker.Ms);
                string elapsed = "Δt " + delta + " ms" + (delta > 0 ? "   1/Δt " + Num(1000.0 / delta) + " Hz" : "");
                double width = Math.Min(plot.Width - 10, 22 + elapsed.Length * 7.5);
                var label = new Rect(plot.Left + 6, plot.Top + 6, width, 25);
                dc.DrawRoundedRectangle(U.Paint("#F0374561"), null, label, 6, 6);
                Caption(dc, elapsed, label.Left + 10, label.Top + 12, "#F1FAFF", 13, 0, true, false, width - 18);
            }
            if (hover.HasValue && plot.Contains(hover.Value)) {
                double x = X(data[hot].Ms);
                dc.DrawLine(Stroke("#75BBCCDE"), new Point(x, plot.Top), new Point(x, plot.Bottom));
                double center = Math.Min(plot.Right - 57, Math.Max(plot.Left + 57, x));
                dc.DrawRoundedRectangle(U.Paint("#324F64"), null, new Rect(center - 57, plot.Bottom + 6, 114, 22), 4, 4);
                Caption(dc, data[hot].Ms + " ms", center, plot.Bottom + 17, "#FFFFFF", 12, .5);
            }
        }
        void DrawGrid(DrawingContext dc) {
            var main = Stroke("#33415C");
            var sub = Stroke("#23314A", 1, true);
            int columns = Window.Manual ? (plot.Width > 900 ? 8 : 5)
                : seconds % 5 == 0 ? (plot.Width > 850 && seconds >= 10 ? 10 : 5) : 4;
            columns = (int)Math.Min(end - start, columns);
            if (Miniature) columns = Math.Min(3, columns);
            for (int i = 0; i <= columns * 2; ++i) {
                double x = Math.Round(plot.Left + plot.Width * i / (columns * 2)) + .5;
                dc.DrawLine(i % 2 == 0 ? main : sub, new Point(x, plot.Top), new Point(x, plot.Bottom));
                if (i % 2 == 0) {
                    double ms = start + (end - start) * i / (2.0 * columns) - (Window.Manual ? 0 : end);
                    string text = (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture) + " s";
                    Caption(dc, text, x, plot.Bottom + 18, "#B2C0DA", 12, .5);
                }
            }
            for (int i = 0; i <= divisions * 2; i++) {
                double y = Math.Round(plot.Top + i * plot.Height / (2 * divisions)) + .5;
                dc.DrawLine(i % 2 == 0 ? main : sub, new Point(plot.Left, y), new Point(plot.Right, y));
                if (i % 2 == 0 && (plot.Height / divisions > 17 || (plot.Height / divisions > 8.5 && i % 4 == 0)
                    || (plot.Height / divisions <= 8.5 && (i == 0 || (plot.Height > 20 && i == divisions * 2))))) {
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
                for (int i = First + 1; i <= Last;) {
                    int lo = i, hi = i, j = i + 1;
                    double x = X(data[i].Ms);
                    if (Window.Count > 2 * plot.Width) {
                        while (j <= Last && (int)X(data[j].Ms) == (int)x) {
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
            dc.DrawLine(Stroke("#344057"), new Point(legend, 9), new Point(legend, h - 23));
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
                    string range = Num(Window.Stats[c].Min) + "   –   " + Num(Window.Stats[c].Max);
                    if (marker != null && marker.Ms >= start && marker.Ms <= end)
                        range = "Δ " + Num(data[hot].Values[c] - marker.Values[c]);
                    Caption(dc, range, x + 15, top + rowHeight * .72, "#A0B8CA", 12, 0, true, false, w - x - 26);
                    if (c != labels.Length - 1)
                        dc.DrawLine(Stroke("#2B3952"), new Point(x, top + rowHeight), new Point(w - 17, top + rowHeight));
                }
            }
            if (h - labels.Length * rowHeight > 48)
                Caption(dc, "单击通道切换显示", x, h - 23, "#90AABC", 12, 0, false);
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e) {
            Point p = e.GetPosition(this);
            if (data.Length == 0 || !plot.Contains(p)) return;
            Zoom(Math.Pow(1.4, -e.Delta / 120.0), (p.X - plot.Left) / plot.Width);
            e.Handled = true;
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            Point point = e.GetPosition(this);
            hover = point;
            if (drag.HasValue && IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) {
                double distance = point.X - drag.Value.X;
                if (!moved && Math.Abs(distance) > SystemParameters.MinimumHorizontalDragDistance) {
                    Inspect();
                    dragStart = start;
                    moved = true;
                }
                if (moved) {
                    Cursor = Cursors.SizeWE;
                    Window.Pan(dragStart - start - (long)Math.Round(distance * (end - start) / plot.Width));
                    UpdateBounds();
                    return;
                }
            }
            Cursor = point.X >= legend ? Cursors.Hand : Cursors.Cross;
            InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e) { hover = null; InvalidateVisual(); }
        protected override void OnMouseDown(MouseButtonEventArgs e) {
            if (data.Length == 0) return;
            Focus();
            Point p = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Right) marker = null;
            else if (e.ChangedButton != MouseButton.Left) return;
            else if (p.X >= legend && p.Y >= 8 && rowHeight > 0) {
                int channel = (int)((p.Y - 8) / rowHeight);
                if (channel < labels.Length) Toggle(channel);
            } else if (plot.Contains(p)) {
                if (e.ClickCount >= 2) { marker = null; Fit(); }
                else if (CaptureMouse()) { drag = p; moved = false; }
            }
            e.Handled = true;
            InvalidateVisual();
        }
        protected override void OnMouseUp(MouseButtonEventArgs e) {
            if (e.ChangedButton != MouseButton.Left || !drag.HasValue) return;
            if (!moved && Window.Count > 0) marker = data[IndexAt(drag.Value.X)];
            ReleaseMouseCapture();
            InvalidateVisual();
            e.Handled = true;
        }
        protected override void OnLostMouseCapture(MouseEventArgs e) { drag = null; moved = false; Cursor = Cursors.Cross; }
        protected override void OnKeyDown(KeyEventArgs e) {
            long step = Math.Max(1, (end - start) / 5);
            switch (e.Key) {
                case Key.OemPlus: case Key.Add: Zoom(.5); break;
                case Key.OemMinus: case Key.Subtract: Zoom(2); break;
                case Key.Left: Pan(-step); break;
                case Key.Right: Pan(step); break;
                case Key.Home: Fit(); break;
                case Key.Escape: Mark(null); break;
                default: return;
            }
            e.Handled = true;
        }
    }
}

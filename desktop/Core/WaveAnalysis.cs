using System;

namespace ZeroEmbed {
    internal struct WaveStats {
        public readonly double Min, Max, Mean, Rms;
        public double PeakToPeak { get { return Max - Min; } }
        public WaveStats(Sample[] points, int first, int last, int channel) {
            double total = 0, squares = 0;
            Min = double.PositiveInfinity;
            Max = double.NegativeInfinity;
            for (int i = first; i <= last; ++i) {
                double v = points[i].Values[channel];
                if (v < Min) Min = v;
                if (v > Max) Max = v;
                total += v;
                squares += v * v;
            }
            Mean = total / (last - first + 1);
            Rms = Math.Sqrt(squares / (last - first + 1));
        }
    }

    // Bounds refer to all points in the closed time interval, including
    // multiple samples decoded from a single serial read at the same ms.
    internal sealed class WaveWindow {
        Sample[] data = new Sample[0];
        long duration;
        public long Start { get; private set; }
        public long End { get; private set; }
        public int First { get; private set; }
        public int Last { get; private set; }
        public int Count { get { return Last - First + 1; } }
        public readonly WaveStats[] Stats = new WaveStats[8];
        public bool Manual { get; private set; }
        public WaveWindow() { Last = -1; }
        public void Set(Sample[] points, long span) {
            data = points;
            duration = Math.Max(1, span);
            Follow();
        }
        public void Follow() {
            Manual = false;
            End = data.Length > 0 ? data[data.Length - 1].Ms : 0;
            Start = End - duration;
            Recalculate();
        }
        long Extent { get { return Math.Max(1, data[data.Length - 1].Ms - data[0].Ms); } }
        public void Fit() {
            if (data.Length > 0) MoveTo(data[0].Ms, Extent);
        }
        public void Pan(long delta) {
            if (data.Length > 0) MoveTo(Start + delta, End - Start);
        }
        public void Zoom(double scale, double pivot) {
            if (data.Length == 0) return;
            long width = End - Start;
            long next = (long)Math.Max(1, Math.Min(Extent, Math.Round(width * scale)));
            pivot = Math.Max(0, Math.Min(1, pivot));
            MoveTo(Start + (long)Math.Round((width - next) * pivot), next);
        }
        void MoveTo(long start, long span) {
            Manual = true;
            span = Math.Min(Extent, span);
            Start = Math.Min(data[data.Length - 1].Ms - span, Math.Max(data[0].Ms, start));
            End = Start + span;
            Recalculate();
        }
        int LowerBound(long ms) {
            int lo = 0, hi = data.Length;
            while (lo < hi) {
                int mid = (lo + hi) / 2;
                if (data[mid].Ms < ms) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
        void Recalculate() {
            First = LowerBound(Start);
            Last = LowerBound(End + 1) - 1;
            if (Count == 0) return;
            for (int c = 0; c < data[First].Values.Length; ++c)
                Stats[c] = new WaveStats(data, First, Last, c);
        }
        public int Nearest(long ms) {
            if (Count == 0) return -1;
            int right = Math.Min(Last, Math.Max(First, LowerBound(ms)));
            if (right > First && data[right].Ms - ms > ms - data[right - 1].Ms) --right;
            return right;
        }
        public Sample[] Slice() {
            var samples = new Sample[Count];
            Array.Copy(data, First, samples, 0, Count);
            return samples;
        }
    }

    internal sealed class WaveTrigger {
        readonly int channel;
        readonly string label;
        readonly double threshold;
        readonly bool rising;
        double? previous;

        public WaveTrigger(int channel, string label, double threshold, bool rising) {
            if (channel < 0 || channel >= 8 || double.IsNaN(threshold) || Math.Abs(threshold) > 1e15)
                throw new FormatException("触发阈值需在 ±1E15 以内。");
            this.channel = channel;
            this.label = label;
            this.threshold = threshold;
            this.rising = rising;
        }
        public bool Compatible(string[] labels) { return channel < labels.Length && labels[channel] == label; }
        public bool Match(double[] values, string[] labels) {
            if (!Compatible(labels)) { previous = null; return false; }
            double v = values[channel];
            bool matched = previous.HasValue && (rising ? previous.Value < threshold && v >= threshold
                                                       : previous.Value > threshold && v <= threshold);
            previous = v;
            return matched;
        }
        public override string ToString() {
            return label + (rising ? " ↑ " : " ↓ ") + threshold.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

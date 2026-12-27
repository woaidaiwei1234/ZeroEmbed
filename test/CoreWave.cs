using System;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestWaveNavigate() {
            var points = Enumerable.Range(0, 201).Select(i => new Sample(100 + 100L * i, new[] { (double)i })).ToArray();
            var view = new WaveWindow();
            view.Set(points, 5000);
            Eq(15100L, view.Start);
            Eq(20100L, view.End);
            Eq(150, view.First);
            Eq(200, view.Last);
            Eq(51, view.Count);
            view.Zoom(.5, .2);
            Eq(15600L, view.Start);
            Eq(18100L, view.End);
            Eq(180, view.Nearest(19000));
            Eq(155, view.Nearest(15100));
            Eq(26, view.Count);
            Eq(155.0, view.Stats[0].Min);
            Eq(180.0, view.Stats[0].Max);
            Eq(167.5, view.Stats[0].Mean);
            view.Pan(-30000);
            Eq(100L, view.Start);
            Eq(2600L, view.End);
            view.Pan(50000);
            Eq(20100L, view.End);
            view.Fit();
            Eq(201, view.Count);
            Eq(0, view.First);
            Eq(200, view.Last);
            view.Follow();
            Eq(51, view.Count);
        }
        static void TestWaveDuplicatesAndRms() {
            var view = new WaveWindow();
            view.Set(new[] {
                new Sample(1287, new[] {-3.0, 6.0}),
                new Sample(1287, new[] { 4.0, 8.0}),
                new Sample(1287, new[] { 0.0, 0.0})
            }, 5000);
            view.Fit();
            Eq(1L, view.End - view.Start);
            Eq(3, view.Count);
            Near(Math.Sqrt(25.0 / 3), view.Stats[0].Rms);
            Near(Math.Sqrt(100.0 / 3), view.Stats[1].Rms);
            Near(7, view.Stats[0].PeakToPeak);
            for (int i = 0; i < 40; ++i) view.Zoom(.5, .7);
            Eq(3, view.Count);
            view.Set(new Sample[0], 1000);
            view.Fit();
            view.Pan(1000);
            Eq(0, view.Count);
            Eq(-1, view.Nearest(1000));
        }
        static void TestWaveEmptySpanAndSpike() {
            var view = new WaveWindow();
            view.Set(new[] {
                new Sample(0, new[] {0.0}), new Sample(5000, new[] {2.0}),
                new Sample(5000, new[] {100.0}), new Sample(5000, new[] {-10.0}),
                new Sample(6000, new[] {3.0})
            }, 6000);
            view.Zoom(.25, .5);
            Eq(0, view.Count);
            Eq(-1, view.Nearest(3000));
            view.Pan(1800);
            Eq(3, view.Count);
            Eq(1, view.First);
            Eq(3, view.Last);
            Eq(110.0, view.Stats[0].PeakToPeak);
            Eq(100.0, view.Slice()[1].Values[0]);
            view.Fit();
            Eq(5, view.Count);
            Eq(1, view.Nearest(5000));
            Eq(4, view.Nearest(5900));
        }
        static void TestWaveThresholdEdges() {
            var rule = new WaveTrigger(1, "rpm", 10, true);
            string[] names = { "T", "rpm" };
            Check(!rule.Match(new[] { 0.0, 10.0 }, names));
            Check(!rule.Match(new[] { 0.0, 11.0 }, names));
            Check(!rule.Match(new[] { 0.0, 9.0 }, names));
            Check(rule.Match(new[] { 0.0, 10.0 }, names));
            Check(!rule.Match(new[] { 0.0, 10.0 }, names));
            Check(!rule.Compatible(new[] { "rpm", "T" }));
            var down = new WaveTrigger(0, "T", -5.5, false);
            Check(!down.Match(new[] { -4.0 }, names));
            Check(down.Match(new[] { -5.6 }, names));
            Reject(() => new WaveTrigger(0, "T", double.NaN, true));
            Reject(() => new WaveTrigger(9, "T", 1, true));
        }
    }
}

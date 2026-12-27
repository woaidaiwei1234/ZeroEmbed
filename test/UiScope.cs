using System;
using System.Linq;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestScopeInspectAndResume() {
            OnBench(delegate {
                var s = Get<Scope>("LiveScope");
                Click("LiveZoomIn");
                Check(s.Window.Manual);
                Eq(2500L, s.Window.End - s.Window.Start);
                var first = s.Window.First;
                s.Pan(-500);
                Check(s.Window.First < first);
                long end = s.Window.End;
                var log = Get<ListBox>("Log");
                int count = log.Items.Count;
                Await(() => log.Items.Count > count + 3);
                Eq(end, s.Window.End);
                Click("LiveFit");
                Check(s.Window.Count >= 201);
                Dialog("LiveStats", d => {
                    Check(Find<TextBlock>(d, "StatsSummary").Text.Contains("点"));
                    Check(Find<TextBlock>(d, "StatsMax0").Text.Contains("87"));
                });
                Click("Freeze");
                Check(!s.Window.Manual);
                Eq(5000L, s.Window.End - s.Window.Start);
                Click("Nav1");
                var r = Get<Scope>("ReplayScope");
                Click("ReplayZoomIn");
                Check(r.Window.Manual);
                Click("ReplayFit");
                Shot("replay-analysis");
                Click("Rewind");
                Check(!r.Window.Manual);
            });
        }
        static void TestScopeTrigger() {
            OnBench(delegate {
                var s = Get<Scope>("LiveScope");
                Dialog("Trigger", d => {
                    var threshold = Find<TextBox>(d, "Threshold");
                    threshold.Text = "nan";
                    ClickDialog(d);
                    Check(d.IsVisible);
                    threshold.Text = "60";
                    ClickDialog(d);
                });
                Await(() => s.Marker.HasValue);
                var before = s.Window.Slice();
                Check(before.Length > 1);
                Check(before.Last().Values[0] >= 60 && before[before.Length - 2].Values[0] < 60);
                Eq(s.Window.End, s.Marker.Value);
                Click("LiveZoomIn");
                Eq(s.Window.End, s.Marker.Value);
                Shot("trigger");
                Click("Freeze");
                Check(!s.Marker.HasValue);
                Check(!s.Window.Manual);
            });
        }
        static void TestScopeBounds() {
            var trace = Enumerable.Range(0, 10001).Select(i => new Sample(i * 2,
                new double[] { i == 8013 ? 138 : 4, i == 5 ? -810 : -40 })).ToArray();
            var s = new Scope();
            s.Seconds = 5;
            s.Set(trace, new[] {"A", "B"});
            Eq(7500, s.First);
            Check(s.High >= 138 && s.Low <= -40 && s.Low > -810);
            Eq(8013, s.Nearest(16026));
            Eq(7500, s.Nearest(14000));
            Eq(10000, s.Nearest(21000));
            s.Toggle(1);
            Check(s.Low >= 0);
            s.Toggle(0);
            Check(s.Enabled(0));
            s.Set(new[] {new Sample(400, new[] {-5.0})}, new[] {"Only"});
            Check(s.Low < -5 && s.High > -5);
        }
    }
}

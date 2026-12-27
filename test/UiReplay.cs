using System;
using System.Linq;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiReplayFanStep() {
            OnBench(delegate {
                Click("Nav1");
                window.LoadReplay(System.IO.Path.GetFullPath("samples/fan-step.csv"));
                Await(() => Get<Button>("OpenReplay").IsEnabled);
                Click("ReplayFit");
                var view = Get<Scope>("ReplayScope");
                Eq(161, view.Window.Count);
                Eq(0L, view.Window.Start);
                Eq(8000L, view.Window.End);
                Check(view.Window.Stats[1].Max > 85);
                Check(((LogRow)Get<ListBox>("Frames").Items[0]).Body.Contains("cmd_pct:25"));
                Shot("fan-step");
            });
        }
        static void TestUiReplayCsv() {
            OnBench(delegate {
                Click("Nav1");
                var tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "测量 " + Guid.NewGuid().ToString("N") + ".csv");
                try {
                    System.IO.File.WriteAllText(tmp, "ms,电流,转速\n0,0.25,1200\n400,0.42,1170\n1000,0.3,1195\n");
                    window.LoadReplay(tmp);
                    Await(() => Get<ListBox>("Frames").Items.Count == 3);
                    Check(Get<TextBlock>("ReplayName").Text.Contains("CSV"));
                    Check(!Get<Button>("ReplaySave").IsEnabled);
                    Check(Get<TextBlock>("FrameKind").Text.Contains("重建"));
                    Click("Prev");
                    Eq(1, Get<ListBox>("Frames").SelectedIndex);
                    System.IO.File.WriteAllText(tmp, "ms,A\n-10,2\n");
                    window.LoadReplay(tmp);
                    Await(() => Get<Button>("OpenReplay").IsEnabled);
                    Eq(3, Get<ListBox>("Frames").Items.Count);
                    Click("Recapture");
                    Check(Get<Button>("ReplaySave").IsEnabled);
                    Check(Get<TextBlock>("FrameKind").Text.Contains("原始"));
                    Click("Nav0");
                    Eq(0, Get<ListBox>("Log").Items.Cast<LogRow>().Count(r => !r.Rx));
                } finally { System.IO.File.Delete(tmp); }
            });
        }
        static void TestUiReplay() {
            OnBench(delegate {
                Click("Send");
                Click("Nav1");
                var list = Get<ListBox>("Frames");
                int size = list.Items.Count;
                Check(size >= 201);
                Eq(size - 1, list.SelectedIndex);
                Click("Prev");
                Eq(size - 2, list.SelectedIndex);
                Click("Next");
                Eq(size - 1, list.SelectedIndex);
                Shot("replay");
                Click("Rewind");
                Eq(0, list.SelectedIndex);
                Click("Play");
                Await(() => list.SelectedIndex >= 2);
                Click("Play");
                Click("FrameToBytes");
                Check(Get<TextBox>("ByteInput").Text.Length > 0);
                Click("Nav0");
                Eq(1, Get<ListBox>("Log").Items.Cast<LogRow>().Count(r => !r.Rx));
                Click("Nav1");
                Eq(size, list.Items.Count);
                Click("Recapture");
                Check(list.Items.Count > size);
                window.Width = 960;
                window.Height = 640;
                Shot("replay-small");
            });
        }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        Playback playback;
        string replayOrigin;
        Scope replayScope;
        Telemetry replayPlot;
        TextBlock replayName, timeReadout;
        ListBox frames;
        ComboBox speed;
        Button play, prev, next, rewind, frameInspect, saveReplay, replayCsv;
        Slider scrub;
        bool playing, seeking;
        long playStart;
        int shown;
        readonly Stopwatch playClock = new Stopwatch();

        FrameworkElement ReplayView() {
            var page = U.Grid("a 12 1.05* 12 *", "*");
            var top = U.Grid("*", "* a");
            replayName = U.Text("尚未载入记录", 14, "Ink", true);
            top.Put(replayName.Space(2, 0, 10));
            saveReplay = U.Btn("另存", () => WriteCapture(playback.Records, replayOrigin), "std", "save");
            replayCsv = U.Btn("导出 CSV", ExportReplayCsv);
            top.Put(U.Line(U.Btn("取当前记录", TakeSnapshot, "std", "refresh").Id("Recapture"),
                saveReplay.Space(8), replayCsv.Space(8), U.Btn("打开记录", OpenCapture, "main", "folder").Space(8)), 0, 1);
            page.Put(top);
            var display = U.Grid("* a", "*");
            replayScope = new Scope { Seconds = 5 };
            display.Put(replayScope);
            var transport = U.Grid("*", "a * a");
            play = U.Btn("播放", PlayPause, "scope", "play").Id("Play");
            speed = U.Choice(2, 81, "0.25 ×", "0.5 ×", "1 ×", "2 ×", "4 ×");
            speed.MinHeight = 29;
            speed.Background = U.Paint("#193345");
            speed.Foreground = U.Paint("#E6F3FC");
            speed.BorderBrush = U.Paint("#284457");
            speed.SelectionChanged += (s,e) => { if (playing) AnchorPlayback(); };
            prev = U.Btn("上一条", () => Seek(shown - 1), "scope").Id("Prev");
            next = U.Btn("下一条", () => Seek(shown + 1), "scope").Id("Next");
            rewind = U.Btn("回到开头", () => Seek(1), "scope").Id("Rewind");
            transport.Put(U.Line(rewind, prev.Space(6), play.Space(6), next.Space(6), speed.Space(8)));
            timeReadout = U.Text("", 13, "#CDE0ED", false, true);
            scrub = new Slider { VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true,
                IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 1, LargeChange = 10,
                Minimum = 1, Maximum = 1, Value = 1 };
            scrub.ValueChanged += (s,e) => { if (!seeking) Seek((int)scrub.Value); };
            transport.Put(scrub.Space(14, 0, 14), 0, 1);
            transport.Put(timeReadout, 0, 2);
            display.Put(transport.Space(16, 2, 18, 14), 1);
            page.Put(U.Box(display, "#0D2232", 0, 10, false), 2);
            var table = U.Grid("a 1 *", "*");
            var tools = U.Grid("*", "* a");
            tools.Put(U.Line(U.Text("原始记录", 16, "Ink", true), U.Pill("只读回放").Space(10)));
            frameInspect = U.Btn("检查字节", () => InspectSelected(frames), "ghost", "code").Id("FrameToBytes");
            tools.Put(U.Line(U.Btn("复制 HEX", () => CopySelected(frames), "ghost", "copy"), frameInspect.Space(6)), 0, 1);
            table.Put(tools.Space(17, 7, 13, 7));
            table.Put(U.Rule(), 1);
            frames = MakeLog().Id("Frames");
            frames.SelectionChanged += (s,e) => { if (!seeking && frames.SelectedIndex >= 0) Seek(frames.SelectedIndex + 1); };
            frames.MouseDoubleClick += (s,e) => InspectSelected(frames);
            table.Put(WholeRows(frames).Space(10, 3, 6, 3), 2);
            page.Put(U.Box(table, "Panel", 0), 4);
            SetPlaybackEnabled(false);
            return page;
        }
        void PreparePlayback() {
            if (playback == null && capture.Count > 0) TakeSnapshot();
            else StopPlayback();
        }
        void SetPlaybackEnabled(bool enabled) {
            foreach (Control item in new Control[] { play, rewind, prev, next, speed, scrub, frameInspect, saveReplay, replayCsv })
                item.IsEnabled = enabled;
        }
        void TakeSnapshot() {
            if (capture.Count == 0) { Notify("当前会话还没有记录。", true); return; }
            UseCapture(new CaptureFile(capture.Snapshot(), origin), "会话快照");
        }
        void OpenCapture() {
            var open = new OpenFileDialog { Filter = "ZeroEmbed 记录|*.zcap", CheckFileExists = true };
            if (open.ShowDialog(this) != true) return;
            RunSafe(() => UseCapture(CaptureFile.Open(open.FileName), Path.GetFileName(open.FileName)));
        }
        void UseCapture(CaptureFile file, string label) {
            var packets = file.Records;
            replayOrigin = file.Source;
            label = (replayOrigin == "demo" ? "模拟  " : replayOrigin == "serial" ? "串口  " :
                replayOrigin == "tcp" ? "TCP  " : "") + label;
            StopPlayback();
            playback = new Playback(packets);
            seeking = true;
            shown = 0;
            replayPlot = new Telemetry();
            replayScope.Reset();
            scrub.Maximum = packets.Length;
            frames.ItemsSource = packets.Select(p => new LogRow(p, true)).ToArray();
            replayName.Text = label + "    /    " + packets.Length.ToString("N0") + " 条";
            replayName.ToolTip = label;
            seeking = false;
            SetPlaybackEnabled(true);
            DisplayAt(packets.Length);
        }
        void ExportReplayCsv() {
            RunSafe(delegate {
                var parsed = playback.PlotThrough(playback.Records.Length);
                var all = parsed.Snapshot();
                if (all.Length == 0) throw new FormatException("这份记录没有可导出的数值行。");
                var path = ChooseSave("CSV 数值|*.csv", "replay-" + Timestamp() + ".csv");
                if (path == null) return;
                SafeFile.Text(path, w => Telemetry.WriteCsv(w, all, parsed.Names), true);
                Notify("已导出回放中的 " + all.Length + " 行数值。");
            });
        }
        void StopPlayback() {
            if (!playing) return;
            playClock.Stop();
            playing = false;
            U.Content(play, "播放", "play");
        }
        void AnchorPlayback() {
            playStart = playback.Records[shown - 1].Ms - playback.Records[0].Ms;
            playClock.Restart();
        }
        void PlayPause() {
            if (playing) { StopPlayback(); return; }
            if (shown == playback.Records.Length) DisplayAt(1);
            playing = true;
            AnchorPlayback();
            U.Content(play, "暂停", "pause");
        }
        void TickReplay() {
            if (!playing) return;
            double rate = new[] { .25, .5, 1, 2, 4 }[speed.SelectedIndex];
            int n = playback.Through(playStart + (long)(playClock.ElapsedMilliseconds * rate));
            if (n != shown) DisplayAt(n);
            if (n == playback.Records.Length) StopPlayback();
        }
        void Seek(int n) {
            if (playback == null) return;
            StopPlayback();
            DisplayAt(Math.Max(1, Math.Min(n, playback.Records.Length)));
        }
        void DisplayAt(int n) {
            seeking = true;
            if (n < shown) { shown = 0; replayPlot.Clear(); }
            while (shown < n) {
                Packet p = playback.Records[shown++];
                if (p.Rx) replayPlot.Feed(p.Ms, p.Data);
            }
            replayScope.Set(replayPlot.Snapshot(), replayPlot.Names);
            scrub.Value = shown;
            frames.SelectedIndex = shown - 1;
            frames.ScrollIntoView(frames.SelectedItem);
            long t = playback.Records[shown - 1].Ms - playback.Records[0].Ms;
            timeReadout.Text = (t / 1000.0).ToString("0.000") + " / " + (playback.Duration / 1000.0).ToString("0.000") + " s";
            prev.IsEnabled = rewind.IsEnabled = shown > 1;
            next.IsEnabled = shown < playback.Records.Length;
            replayCsv.IsEnabled = true;
            seeking = false;
        }
    }
}

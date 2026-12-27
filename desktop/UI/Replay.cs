using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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
        TextBlock replayName, timeReadout, frameKind;
        ListBox frames;
        ComboBox speed;
        Button play, prev, next, rewind, frameInspect, saveReplay, replayCsv, openReplay, recapture;
        Button nextPart, prevPart, lastFile;
        StackPanel parts;
        TextBlock partLabel;
        RecordingPart part;
        Slider scrub;
        bool playing, seeking;
        long playStart;
        int shown;
        readonly Stopwatch playClock = new Stopwatch();

        FrameworkElement ReplayView() {
            var page = U.Grid("a 12 1.05* 12 *", "*");
            var top = U.Grid("*", "* a");
            replayName = U.Text("尚未载入记录", 14, "Ink", true).Id("ReplayName");
            top.Put(replayName.Space(2, 0, 10));
            saveReplay = U.Btn("另存", () => WriteCapture(playback.Records, replayOrigin), "std", "save").Id("ReplaySave");
            replayCsv = U.Btn("导出 CSV", ExportReplayCsv);
            recapture = U.Btn("取当前记录", TakeSnapshot, "std", "refresh").Id("Recapture");
            openReplay = U.Btn("打开记录", OpenCapture, "main", "folder").Id("OpenReplay")
                .Hint("打开或拖入 .zcap 会话或首列为 ms 的波形 CSV");
            merge = U.Btn("合并分卷", MergeRecording, "tonal", "csv").Id("ExportSeries")
                .Hint("选择 .zcap 首卷，把所有分卷的数值行连续导出为 CSV");
            top.Put(U.Line(recapture, saveReplay.Space(8), replayCsv.Space(8), merge.Space(8), openReplay.Space(8)), 0, 1);
            page.Put(top);
            var display = U.Grid("42 * a", "*");
            replayScope = new Scope { Seconds = 5, Name = "ReplayScope" };
            replayScope.Inspecting += StopPlayback;
            var info = U.Grid("*", "* a").Space(17, 6, 16);
            info.Put(U.Line(U.Icon("history", "#5AE7CC", 18), U.Text("回放波形", 15, "#F1F4FF", true).Space(8),
                U.Text("滚轮缩放  ·  拖动平移", 12, "#B2C0DA").Space(14)));
            info.Put(WaveTools(replayScope, "Replay"), 0, 1);
            display.Put(info);
            display.Put(replayScope, 1);
            var transport = U.Grid("*", "a * a");
            play = U.Btn("播放", PlayPause, "scope", "play").Id("Play");
            speed = U.Choice(2, 81, "0.25 ×", "0.5 ×", "1 ×", "2 ×", "4 ×");
            speed.MinHeight = 29;
            speed.Background = U.Paint("#2A344D");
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
            display.Put(transport.Space(16, 2, 18, 14), 2);
            page.Put(U.Card(display, "#141C30"), 2);
            var table = U.Grid("a 1 *", "*");
            var tools = U.Grid("*", "* a");
            frameKind = U.Text("原始记录", 16, "Ink", true).Id("FrameKind");
            lastFile = U.Btn("最近录制", () => LoadReplay(lastRecording), "ghost", "history").Id("LastRecording");
            nextPart = U.Btn("", () => LoadReplay(part.Relative(1)), "ghost", "right").Id("NextPart").Hint("下一卷");
            prevPart = U.Btn("", () => LoadReplay(part.Relative(-1)), "ghost", "left").Id("PrevPart").Hint("上一卷");
            partLabel = U.Text("", 13, "Accent", true).Id("PartLabel");
            parts = U.Line(prevPart, partLabel, nextPart);
            tools.Put(U.Line(frameKind, U.Pill("只读回放").Space(10), parts.Space(8), lastFile.Space(8)));
            UpdateVolumeButtons();
            frameInspect = U.Btn("检查字节", () => InspectSelected(frames), "ghost", "code").Id("FrameToBytes");
            tools.Put(U.Line(U.Btn("复制 HEX", () => CopySelected(frames), "ghost", "copy"), frameInspect.Space(6)), 0, 1);
            table.Put(tools.Space(17, 7, 13, 7));
            table.Put(U.Rule(), 1);
            frames = MakeLog().Id("Frames");
            frames.SelectionChanged += (s,e) => { if (!seeking && frames.SelectedIndex >= 0) Seek(frames.SelectedIndex + 1); };
            frames.MouseDoubleClick += (s,e) => InspectSelected(frames);
            table.Put(WholeRows(frames).Space(10, 3, 6, 3), 2);
            page.Put(U.Card(table), 4);
            page.AllowDrop = true;
            page.PreviewDragOver += (s,e) => {
                e.Effects = openReplay.IsEnabled && e.Data.GetDataPresent(DataFormats.FileDrop)
                    ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            page.PreviewDrop += (s,e) => {
                var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length == 1) LoadReplay(paths[0]);
                else Notify("请拖入一份 .zcap 或 .csv 文件。", true);
                e.Handled = true;
            };
            SetPlaybackEnabled(false);
            return page;
        }
        void PreparePlayback() {
            if (playback == null && capture.Count > 0 && openReplay.IsEnabled) TakeSnapshot();
            else StopPlayback();
        }
        void SetPlaybackEnabled(bool enabled) {
            foreach (Control item in new Control[] { play, rewind, prev, next, speed, scrub, frameInspect, saveReplay, replayCsv })
                item.IsEnabled = enabled;
        }
        void TakeSnapshot() {
            if (capture.Count == 0) { Notify("当前会话还没有记录。", true); return; }
            UseCapture(capture.Snapshot(), origin, "会话快照");
        }
        void OpenCapture() {
            var open = new OpenFileDialog { Filter = "会话或波形|*.zcap;*.csv|原始会话|*.zcap|波形数据|*.csv", CheckFileExists = true };
            if (open.ShowDialog(this) != true) return;
            LoadReplay(open.FileName);
        }
        void UpdateVolumeButtons() {
            if (lastFile == null) return;
            lastFile.Visibility = lastRecording == null ? Visibility.Collapsed : Visibility.Visible;
            lastFile.ToolTip = lastRecording;
            lastFile.IsEnabled = openReplay.IsEnabled;
            parts.Visibility = part != null && part.Total > 1 ? Visibility.Visible : Visibility.Collapsed;
            if (part == null) return;
            partLabel.Text = part.Index + " / " + part.Total + " 卷";
            prevPart.IsEnabled = openReplay.IsEnabled && part.Index > 1;
            nextPart.IsEnabled = openReplay.IsEnabled && part.Index < part.Total;
        }
        internal async void LoadReplay(string path) {
            if (!openReplay.IsEnabled) return;
            openReplay.IsEnabled = recapture.IsEnabled = false;
            UpdateVolumeButtons();
            StopPlayback();
            try {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                string name = Path.GetFileName(path);
                if (ext == ".csv") UseCapture(await Task.Run(() => WaveCsv.Open(path)), "csv", name);
                else if (ext == ".zcap") {
                    var file = await Task.Run(() => Tuple.Create(CaptureFile.Open(path), RecordingPart.Resolve(path)));
                    UseCapture(file.Item1.Records, file.Item1.Source, name, file.Item2);
                } else throw new FormatException("请选择 .zcap 会话或波形 CSV。");
            } catch (Exception e) { Notify(e.GetBaseException().Message, true); }
            finally { openReplay.IsEnabled = recapture.IsEnabled = true; UpdateVolumeButtons(); }
        }
        void UseCapture(Packet[] packets, string sourceName, string label, RecordingPart piece = null) {
            part = piece;
            UpdateVolumeButtons();
            replayOrigin = sourceName;
            label = (replayOrigin == "demo" ? "模拟  " : replayOrigin == "serial" ? "串口  " :
                replayOrigin == "tcp" ? "TCP  " : replayOrigin == "csv" ? "CSV  " : "") + label;
            StopPlayback();
            playback = new Playback(packets);
            seeking = true;
            shown = 0;
            replayPlot = new Telemetry(sourceName == "csv" ? null : plot.Protocol);
            replayScope.Reset();
            scrub.Maximum = packets.Length;
            frames.ItemsSource = packets.Select(p => new LogRow(p, replayOrigin != "csv")).ToArray();
            replayName.Text = label + "    /    " + packets.Length.ToString("N0") + " 条";
            replayName.ToolTip = label;
            seeking = false;
            SetPlaybackEnabled(true);
            bool synthetic = replayOrigin == "csv";
            frameKind.Text = synthetic ? "CSV 重建数据" : "原始记录";
            saveReplay.IsEnabled = !synthetic;
            saveReplay.ToolTip = synthetic ? "CSV 没有原始通信字节，请用导出 CSV。" : "将原始记录另存为新文件";
            ToolTipService.SetShowOnDisabled(saveReplay, true);
            DisplayAt(packets.Length);
        }
        void ExportReplayCsv() {
            RunSafe(delegate {
                var parsed = playback.PlotThrough(playback.Records.Length, replayPlot.Protocol);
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
            if (replayPlot.Frames != null) {
                frameKind.Text = replayPlot.Frames.Good + " 帧  /  " + replayPlot.Frames.Bad + " 错";
                frameKind.ToolTip = "二进制协议 • 未配对字节 " + replayPlot.Frames.Pending;
            }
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

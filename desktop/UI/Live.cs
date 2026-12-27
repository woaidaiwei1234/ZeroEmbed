using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace ZeroEmbed {
    internal sealed class LogRow {
        public Packet Packet { get; private set; }
        public string Stamp { get { return Packet.Stamp; } }
        public string Direction { get { return Packet.Direction; } }
        public bool Rx { get { return Packet.Rx; } }
        public string Body { get; private set; }
        public string Size { get { return Packet.Data.Length + " B"; } }
        public LogRow(Packet packet, bool hex, string decoded = null) {
            Packet = packet;
            if (decoded != null && !hex) Body = decoded;
            else {
                bool trim = packet.Data.Length > 512;
                var shown = trim ? new Packet(packet.Ms, packet.Rx, packet.Data.Take(512).ToArray()) : packet;
                Body = shown.Show(hex) + (trim ? " …" : "");
            }
        }
        public override string ToString() { return Stamp + " " + Direction + " " + Body; }
    }

    internal sealed partial class Bench {
        readonly Capture capture = new Capture();
        readonly Telemetry plot = new Telemetry();
        readonly Scope scope = new Scope();
        readonly Stopwatch simulated = new Stopwatch();
        readonly Stopwatch uptime = Stopwatch.StartNew();
        readonly TextBox outgoing = U.Input("PING", true, 196608).Id("Outgoing");
        readonly TextBox logFilter = U.Input("", false, 128).Id("Filter");
        readonly TextBlock scopeCount = U.Text("", 12, "#9DB9CB");
        readonly Grid livePanel = U.Grid("1.18* 14 *", "*");
        readonly ListBox log = MakeLog().Id("Log");
        readonly ComboBox presentation = U.Choice(0, 88, "UTF-8", "HEX");
        readonly ComboBox sendType = U.Choice(0, 83, "文本", "HEX").Id("SendType");
        readonly ComboBox ending = U.Choice(0, 87, "LF", "CRLF", "CR", "无行尾").Id("Ending");
        readonly ComboBox flow = U.Choice(0, 79, "全部", "接收", "发送");
        readonly Queue<LogRow> recent = new Queue<LogRow>();
        readonly Decoder decoder = Encoding.UTF8.GetDecoder();
        FrameworkElement terminal, plotBox;
        Button freeze, expand, pauseLog, send, cycle, lockY, presets;
        Sample[] frozen;
        string[] frozenNames;
        int awaitingRows;
        long lastDraw, lastSim, rx, tx, lastSampleCount, lastStatus;
        bool paused, online, full, dataChanged;
        Link connection;
        Demo demo;
        static ListBox MakeLog() {
            var list = new ListBox { BorderThickness = new Thickness(0), Padding = new Thickness(0), Background = Brushes.Transparent,
                Template = (ControlTemplate)Application.Current.Resources["logTemplate"],
                ItemTemplate = (DataTemplate)Application.Current.Resources["packet"], FontSize = 14 };
            VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Item);
            var style = new Style(typeof(ListBoxItem), (Style)Application.Current.Resources[typeof(ListBoxItem)]);
            style.Setters.Add(new Setter(HeightProperty, 25.0));
            list.ItemContainerStyle = style;
            return list;
        }
        static Grid WholeRows(ListBox list) {
            var holder = U.Grid("*", "*");
            list.VerticalAlignment = VerticalAlignment.Center;
            list.UseLayoutRounding = false;
            holder.Put(list);
            holder.SizeChanged += (s,e) => {
                if (holder.ActualHeight > 25)
                    list.Height = Math.Floor(holder.ActualHeight / 25.0) * 25.0;
            };
            return holder;
        }
        FrameworkElement LiveView() {
            scope.Id("LiveScope");
            scope.Inspecting += delegate { if (frozen == null && plot.Count > 0) Freeze(); };
            scope.ViewChanged += delegate { if (frozen != null) UpdateScopeTitle(); };
            plot.Parsed += CheckTrigger;
            var plotArea = U.Grid("52 *", "*");
            var top = U.Grid("*", "a * a").Space(18, 4, 15);
            var duration = U.Choice(1, 72, "2 s", "5 s", "10 s", "30 s", "60 s").Id("Duration");
            duration.MinHeight = 29;
            duration.Background = U.Paint("#2A344D");
            duration.Foreground = U.Paint("#E6F3FC");
            duration.BorderBrush = U.Paint("#284457");
            duration.Hint("显示最近时长，横轴为相对时间");
            duration.SelectionChanged += (s,e) => scope.Seconds = new[] {2,5,10,30,60}[duration.SelectedIndex];
            top.Put(U.Line(U.Icon("wave", "#58E6C0", 18), U.Text("实时波形", 16, "#EAF6FF", true).Space(9)));
            top.Put(scopeCount.Space(15, 0, 8), 0, 1);
            freeze = U.Btn("冻结", Freeze, "scope", "pause").Id("Freeze").Hint("只冻结波形，后台继续采集");
            lockY = U.Btn("锁定 Y 轴", LockScale, "scope").Id("Scale");
            expand = U.Btn("", ExpandScope, "scope", "expand").Id("ExpandScope").Hint("展开或还原波形");
            triggerButton = U.Btn("", TriggerDialog, "scope", "trigger").Id("Trigger").Hint("设置单次阈值触发");
            top.Put(U.Line(duration, WaveTools(scope, "Live").Space(7), lockY.Space(7), triggerButton.Space(7), freeze.Space(7),
                U.Btn("导出 CSV", SaveCsv, "scope", "save").Id("SaveCsv").Space(7).Hint("导出当前保留的数值行，冻结时导出冻结快照"),
                U.Btn("", SavePlot, "scope", "photo").Space(7).Hint("保存波形图为 PNG"), expand.Space(7)), 0, 2);
            plotArea.Put(top);
            plotArea.Put(scope, 1);
            plotBox = U.Card(plotArea, "#141C30");
            livePanel.Put(plotBox);
            terminal = U.Card(TerminalView());
            livePanel.Put(terminal, 2);
            return livePanel;
        }
        FrameworkElement TerminalView() {
            var panel = U.Grid("54 1 * 1 61", "*");
            var bar = U.Grid("*", "a * a").Space(17, 0, 13);
            var label = U.Text("收发记录", 16, "Ink", true).Space(8);
            bar.Put(U.Line(U.Icon("console", "Accent", 20), label, presentation.Space(15).Hint("显示格式"),
                flow.Space(8).Hint("按方向过滤")));
            var search = U.Grid("*", "*");
            search.MaxWidth = 248;
            search.HorizontalAlignment = HorizontalAlignment.Stretch;
            search.Put(logFilter.Hint("筛选最近 800 条显示记录  Ctrl+F"));
            logFilter.Padding = new Thickness(30, 5, 8, 5);
            var hint = U.Text("筛选记录", 12, "Muted").Space(31);
            hint.IsHitTestVisible = false;
            search.Put(hint);
            var magnifier = U.Icon("search", "Muted", 13).Space(10);
            magnifier.HorizontalAlignment = HorizontalAlignment.Left;
            magnifier.IsHitTestVisible = false;
            search.Put(magnifier);
            bar.Put(search.Space(12, 9, 12, 9), 0, 1);
            pauseLog = U.Btn("暂停显示", Pause, "ghost", "pause").Id("PauseLog").Hint("暂停滚动，收发继续");
            bar.Put(U.Line(pauseLog, U.Btn("保存", SaveCapture, "ghost", "save").Hint("保存当前会话  Ctrl+S").Space(5),
                U.Btn("清空", ClearLog, "ghost", "trash").Id("ClearLog").Space(5)), 0, 2);
            panel.Put(bar);
            panel.Put(U.Rule(), 1);
            panel.Put(WholeRows(log.Hint("双击或回车，将所选记录送入字节与校验。右键复制。")).Space(10, 3, 6, 3), 2);
            panel.Put(U.Rule(), 3);
            var sendBar = U.Grid("*", "a * a").Space(14, 0, 14);
            send = U.Btn("发送", SendText, "main", "send").Id("Send").Hint("按 Enter 发送一次");
            presets = U.Btn("常用", OpenPresets, "tonal", "links").Id("Presets").Hint("填入示例或本次使用过的指令");
            cycle = U.Btn("定时", CycleDialog, "std", "clock").Id("Cycle").Hint("间隔发送有限次数，再点一次停止");
            sendBar.Put(U.Line(presets, sendType.Space(8)));
            sendBar.Put(outgoing.Space(8, 0, 8).Hint("发送内容，支持 UTF-8 文本或十六进制字节"), 0, 1);
            sendBar.Put(U.Line(ending.Hint("文本行尾"), cycle.Space(8), send.Space(8)), 0, 2);
            panel.Put(sendBar, 4);
            outgoing.KeyDown += (s, e) => {
                if (e.Key == Key.Enter && send.IsEnabled) { e.Handled = true; SendText(); }
            };
            sendType.SelectionChanged += (s, e) => ending.IsEnabled = sendType.SelectedIndex == 0;
            presentation.SelectionChanged += (s, e) => RebuildLog();
            flow.SelectionChanged += (s, e) => RebuildLog();
            logFilter.TextChanged += (s, e) => {
                hint.Visibility = logFilter.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                RebuildLog();
            };
            log.MouseDoubleClick += (s, e) => InspectSelected(log);
            log.KeyDown += (s, e) => {
                if (e.Key == Key.Enter) { InspectSelected(log); e.Handled = true; }
                else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { CopySelected(log); e.Handled = true; }
            };
            log.PreviewMouseRightButtonUp += (s, e) => { CopySelected(log); e.Handled = true; };
            return panel;
        }

        void InspectSelected(ListBox list) {
            var selected = list.SelectedItem as LogRow;
            if (selected != null) InspectBytes(selected.Packet.Data);
        }
        void CopySelected(ListBox list) {
            var selected = list.SelectedItem as LogRow;
            if (selected != null) Copy(Bytes.Hex(selected.Packet.Data));
        }
        void Freeze() {
            if (frozen == null && plot.Count == 0) { Notify("收到数值行后即可冻结。", true); return; }
            Disarm();
            if (frozen == null) TakeFreeze();
            else {
                frozen = null;
                frozenNames = null;
                scope.Mark(null);
                U.Content(freeze, "冻结", "pause");
            }
            RefreshLive(true);
        }
        void LockScale() {
            scope.HoldY(!scope.Locked);
            U.Content(lockY, scope.Locked ? "自动 Y 轴" : "锁定 Y 轴");
        }
        void ExpandScope() {
            full = !full;
            terminal.Visibility = full ? Visibility.Collapsed : Visibility.Visible;
            Grid.SetRowSpan(plotBox, full ? 3 : 1);
            U.Content(expand, "", full ? "shrink" : "expand");
            if (!full) RebuildLog();
        }
        void Pause() {
            paused = !paused;
            U.Content(pauseLog, paused ? "继续显示" : "暂停显示", paused ? "play" : "pause");
            if (!paused) RebuildLog();
        }
        void ClearLog() {
            if (capture.Count > 0 && demo == null && MessageBox.Show(this, "清空当前内存中的波形和收发记录？已保存的文件不会改变。",
                Title, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            ResetData();
            Notify("已清空采集缓存。");
        }
        void ResetData() {
            Disarm();
            capture.Clear();
            recent.Clear();
            decoder.Reset();
            plot.Clear();
            scope.Reset();
            frozen = null;
            log.Items.Clear();
            awaitingRows = 0;
            lastRateTime = 0;
            lastSampleCount = tx = rx = 0;
            if (paused) Pause();
            U.Content(freeze, "冻结", "pause");
            U.Content(lockY, "锁定 Y 轴");
            RefreshLive(true);
        }
        void Record(Packet p) {
            capture.Add(p);
            if (demo != null && recorder != null && !finishing) recorder.TryWrite(p);
            if (p.Rx) {
                rx += p.Data.Length;
                plot.Feed(p.Ms, p.Data);
                ProcessReply(p);
                PointReceive(p);
                if (checkWait != null) checkWait.Receive(p);
            } else tx += p.Data.Length;
            string decoded = null;
            if (p.Rx) {
                char[] chars = new char[Encoding.UTF8.GetMaxCharCount(p.Data.Length)];
                int count = decoder.GetChars(p.Data, 0, p.Data.Length, chars, 0, false);
                decoded = Packet.Display(new string(chars, 0, Math.Min(512, count))) + (count > 512 ? " …" : "");
            }
            recent.Enqueue(new LogRow(p, false, decoded));
            while (recent.Count > 800) recent.Dequeue();
            ++awaitingRows;
            dataChanged = true;
        }
        bool Matches(LogRow row) {
            if (flow.SelectedIndex == 1 && !row.Rx || flow.SelectedIndex == 2 && row.Rx) return false;
            return logFilter.Text.Length == 0 || row.Body.IndexOf(logFilter.Text, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        void AppendRow(LogRow sourceRow) {
            var row = presentation.SelectedIndex == 1 ? new LogRow(sourceRow.Packet, true) : sourceRow;
            if (Matches(row)) log.Items.Add(row);
        }
        void ToEnd() {
            if (log.Items.Count > 0) log.ScrollIntoView(log.Items[log.Items.Count - 1]);
            awaitingRows = 0;
        }
        void RebuildLog() {
            log.Items.Clear();
            foreach (var row in recent) AppendRow(row);
            ToEnd();
        }
        void RefreshLive(bool force) {
            if (active != 0) return;
            if (!paused && !full && awaitingRows > 0) {
                if (awaitingRows > 100) RebuildLog();
                else {
                    while (log.Items.Count > 0 && ((LogRow)log.Items[0]).Packet.Ms < recent.Peek().Packet.Ms)
                        log.Items.RemoveAt(0);
                    foreach (var row in recent.Skip(Math.Max(0, recent.Count - awaitingRows))) AppendRow(row);
                    while (log.Items.Count > 800) log.Items.RemoveAt(0);
                    ToEnd();
                }
            }
            if (frozen == null && (force || lastSampleCount != plot.Count + plot.Replaced)) {
                scope.Set(plot.Snapshot(), plot.Names);
                lastSampleCount = plot.Count + plot.Replaced;
            }
            UpdateScopeTitle();
            dataChanged = false;
        }
        void SavePlot() {
            RunSafe(delegate {
                if (plot.Count == 0 && frozen == null) throw new FormatException("暂无波形。");
                var name = ChooseSave("PNG 图像|*.png", "wave-" + Timestamp() + ".png");
                if (name == null) return;
                var image = new RenderTargetBitmap((int)plotBox.ActualWidth * 2, (int)plotBox.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
                image.Render(plotBox);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                SafeFile.New(name, encoder.Save);
                Notify("已保存波形图。");
            });
        }
        void SaveCsv() {
            RunSafe(delegate {
                var samples = frozen ?? plot.Snapshot();
                var names = frozen == null ? plot.Names : frozenNames;
                if (samples.Length == 0) throw new FormatException("暂无数值行。");
                var name = ChooseSave("CSV 数值|*.csv", "samples-" + Timestamp() + ".csv");
                if (name == null) return;
                SafeFile.Text(name, w => Telemetry.WriteCsv(w, samples, names), true);
                Notify("已导出 " + samples.Length + " 行数据。");
            });
        }
        void SaveCapture() { WriteCapture(capture.Snapshot(), origin); }
        bool WriteCapture(Packet[] packets, string from, bool fullOnly = false) {
            bool saved = false;
            RunSafe(delegate {
                if (packets.Length == 0) throw new FormatException("暂无收发记录。");
                var file = new CaptureFile(packets, from);
                var picker = new SaveFileDialog {
                    Filter = "ZeroEmbed 完整记录|*.zcap" + (fullOnly ? "" : "|仅接收字节 RX|*.bin|仅发送字节 TX|*.bin|时间戳与 HEX|*.txt"),
                    FileName = from + "-" + Timestamp(), OverwritePrompt = false, AddExtension = true,
                    Title = "保存保留的记录，文件类型可选"
                };
                if (picker.ShowDialog(this) != true) return;
                string name = picker.FileName;
                string ext = new[] {".zcap", ".bin", ".bin", ".txt"}[picker.FilterIndex - 1];
                if (!name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("所选类型需要 " + ext + " 扩展名。");
                if (picker.FilterIndex == 1) SafeFile.Text(name, file.Write);
                else if (picker.FilterIndex == 4) SafeFile.Text(name, file.WriteLog, true);
                else {
                    byte[] bytes = file.Bytes(picker.FilterIndex == 2);
                    SafeFile.New(name, stream => stream.Write(bytes, 0, bytes.Length));
                }
                saved = true;
                Notify("已保存 " + Path.GetFileName(name));
            });
            return saved;
        }
    }
}

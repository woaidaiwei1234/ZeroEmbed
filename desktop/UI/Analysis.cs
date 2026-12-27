using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        Button triggerButton;
        WaveTrigger trigger;
        string thresholdText = "";
        int triggerChannel, triggerEdge;

        StackPanel WaveTools(Scope chart, string prefix) {
            var smaller = U.Btn("", () => chart.Zoom(2), "scope", "zoomout").Id(prefix + "ZoomOut").Hint("缩小  −");
            var larger = U.Btn("", () => chart.Zoom(.5), "scope", "zoomin").Id(prefix + "ZoomIn").Hint("放大  +");
            var fit = U.Btn("", chart.Fit, "scope", "fit").Id(prefix + "Fit").Hint("查看全部采样  双击 / Home");
            foreach (var b in new[] { smaller, larger, fit }) b.Padding = new Thickness(7, 4, 7, 4);
            var stats = U.Btn("统计", () => ShowStats(chart), "scope", "stats").Id(prefix + "Stats")
                .Hint("统计当前时间范围内的原始采样，可单独导出 CSV");
            return U.Line(larger, smaller.Space(3), fit.Space(3), stats.Space(7));
        }

        void ShowStats(Scope chart) {
            if (chart.Window.Count == 0) { Notify("当前时间范围内没有数值样本。", true); return; }
            var points = chart.Window.Slice();
            var labels = chart.Labels;
            var csvLabels = WaveCsv.Headers(labels, labels.Length);
            var table = U.Grid("38 " + string.Join(" ", Enumerable.Repeat("39", labels.Length)), "1.45* * * * * *");
            string[] titles = { "通道", "最小值", "最大值", "平均值", "峰峰值", "有效值" };
            for (int i = 0; i < titles.Length; ++i) table.Put(U.Text(titles[i], 13, "Muted", true).Space(8), 0, i);
            var lines = new StringBuilder(string.Join("\t", titles)).AppendLine();
            for (int c = 0; c < labels.Length; ++c) {
                if (c % 2 == 0) table.Put(U.Box(null, "Field", 0, 6, false), c + 1, 0, titles.Length);
                var r = chart.Window.Stats[c];
                var outputs = new[] { r.Min, r.Max, r.Mean, r.PeakToPeak, r.Rms };
                table.Put(U.Text(labels[c], 14, "Accent", true).Hint(labels[c]).Space(8), c + 1);
                lines.Append(csvLabels[c]);
                for (int j = 0; j < outputs.Length; ++j) {
                    string fullValue = outputs[j].ToString("R", CultureInfo.InvariantCulture);
                    var text = U.Text(outputs[j].ToString("G6", CultureInfo.InvariantCulture), 14, "Ink", false, true);
                    if (j == 1) text.Id("StatsMax" + c);
                    table.Put(text.Hint(fullValue).Space(8), c + 1, j + 1);
                    lines.Append('\t').Append(fullValue);
                }
                lines.AppendLine();
            }
            var info = U.Text(string.Format("{0:N0} 点  ·  {1} 路  ·  {2} – {3} ms",
                points.Length, labels.Length, points[0].Ms, points.Last().Ms), 16, "Ink", true).Id("StatsSummary");
            var note = U.Note("以打开窗口时的可见时间段为准，包含隐藏通道。平均值与有效值按采样点计算。");
            var save = U.Btn("导出这段 CSV", () => RunSafe(delegate {
                string path = ChooseSave("CSV 数值|*.csv", "range-" + Timestamp() + ".csv");
                if (path == null) return;
                SafeFile.Text(path, w => Telemetry.WriteCsv(w, points, labels), true);
                Notify("已导出 " + points.Length + " 个采样点。");
            }), "tonal", "csv").Id("SaveRange");
            var heading = U.Grid("a", "* a");
            heading.Put(info);
            heading.Put(save, 0, 1);
            Dialog("波形 · 区间统计", "复制表格", U.Stack(heading, table.Space(0, 12), note.Space(0, 14)),
                delegate { Copy(lines.ToString()); return true; }, 746);
        }

        void TriggerDialog() {
            if (trigger != null) { Disarm(); Notify("已取消单次触发。"); return; }
            if (!online || plot.Count == 0) { Notify("请连接设备并接收数值行。", true); return; }
            if (frozen != null) { Notify("请先继续实时波形，再设置触发。", true); return; }
            var names = plot.Names;
            var channel = U.Choice(Math.Min(triggerChannel, names.Length - 1), double.NaN, names).Id("TriggerChannel");
            var edge = U.Choice(triggerEdge, double.NaN, "上升沿  ↑", "下降沿  ↓").Id("TriggerEdge");
            var threshold = U.Input(thresholdText.Length > 0 ? thresholdText : (demo != null ? "60" : "0")).Id("Threshold");
            var form = U.Grid("a", "* 12 * 12 *");
            form.Put(U.Field("通道", channel));
            form.Put(U.Field("触发条件", edge), 0, 2);
            form.Put(U.Field("阈值", threshold), 0, 4);
            var note = U.Note("当数值从阈值一侧到达或越过阈值时，自动冻结一次并标记该采样点。后台接收和文件录制继续。再次点击闪电按钮即可取消。");
            Dialog("波形 · 单次触发", "等待触发", U.Stack(form, note.Space(0, 18)), delegate {
                double level;
                if (!online || plot.Count == 0 || !names.SequenceEqual(plot.Names))
                    throw new FormatException("采集通道已改变，请重新打开设置。");
                if (!double.TryParse(threshold.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out level))
                    throw new FormatException("请填写有效的阈值，小数点使用英文句点。");
                trigger = new WaveTrigger(channel.SelectedIndex, names[channel.SelectedIndex], level, edge.SelectedIndex == 0);
                thresholdText = threshold.Text;
                triggerChannel = channel.SelectedIndex;
                triggerEdge = edge.SelectedIndex;
                trigger.Match(plot.Snapshot().Last().Values, names);
                triggerButton.Background = U.Paint("#925000");
                triggerButton.Hint("等待 " + trigger + "，点击取消触发");
                Notify("等待单次触发 · " + trigger);
                RefreshLive(true);
                return true;
            });
        }
        void Disarm() {
            if (trigger == null) return;
            trigger = null;
            triggerButton.ClearValue(BackgroundProperty);
            triggerButton.Hint("设置单次阈值触发");
            UpdateScopeTitle();
        }
        void CheckTrigger(Sample sample, string[] labels) {
            if (trigger == null) return;
            if (!trigger.Compatible(labels)) { Disarm(); Notify("通道布局已改变，已取消触发。", true); return; }
            if (!trigger.Match(sample.Values, labels)) return;
            string rule = trigger.ToString();
            Disarm();
            // Parsed is raised after enqueue, before decoding any later line from
            // the same read. Freeze exactly at the edge, not at the next redraw.
            TakeFreeze();
            scope.Mark(sample);
            Notify("已触发 " + rule + " · " + sample.Ms + " ms，波形已冻结。");
        }
        void TakeFreeze() {
            frozen = plot.Snapshot();
            frozenNames = plot.Names;
            scope.Set(frozen, frozenNames);
            U.Content(freeze, "继续", "play");
            UpdateScopeTitle();
        }
        void UpdateScopeTitle() {
            if (frozen != null) {
                scopeCount.Text = "已冻结   ·   " + scope.Window.Count.ToString("N0") + " 点";
            } else if (trigger != null) scopeCount.Text = "等待 " + trigger;
            else if (plot.Frames != null) scopeCount.Text = plot.Frames.Good + " 帧 / " + plot.Frames.Bad + " 错";
            else scopeCount.Text = plot.Count == 0 ? "等待数据" : plot.Names.Length + " 路   /   " +
                (demo != null ? (1000.0 / demo.Period).ToString("0.#") + " Hz" : plot.Count.ToString("N0") + " 点");
            scopeCount.ToolTip = scopeCount.Text + "\n已忽略 " + plot.Skipped + " 行，移出 " + plot.Replaced + " 点。";
        }
    }
}

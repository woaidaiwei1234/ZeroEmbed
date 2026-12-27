using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        DiskRecording recorder;
        string linkError, lastRecording;
        bool finishing;
        long lastRateTime, lastRx, lastTx;
        long rxSpeed, txSpeed;
        Button merge;
        internal bool Recording { get { return recorder != null; } }

        void ToggleRecording() {
            if (Recording) { EndRecording(); return; }
            RunSafe(delegate {
                string name = ChooseSave("ZeroEmbed 分卷录制 · 原始数据上限 1 GiB|*.zcap",
                    origin + "-rec-" + Timestamp() + ".zcap");
                if (name != null) BeginRecording(name);
            });
        }
        internal void BeginRecording(string first) {
            if (!online || Recording) throw new InvalidOperationException("请先连接设备，并确保上一次录制已结束。");
            recorder = new DiskRecording(first, origin);
            linkError = null;
            if (connection != null) connection.Recording = recorder;
            U.Content(recordButton, "停止录制", "stop");
            recordButton.SetResourceReference(BackgroundProperty, "Alert");
            recordButton.SetResourceReference(ForegroundProperty, "Error");
            recordButton.SetResourceReference(BorderBrushProperty, "Alert");
            recordButton.Hint("停止录制  Ctrl+R\n" + recorder.FirstFile);
            UpdateCounters();
            Notify("已开始分卷录制。原始数据上限 1 GiB，断开连接时自动结束。");
        }
        void EndRecording() {
            if (!Recording || finishing) return;
            finishing = true;
            if (connection != null) connection.Recording = null;
            recorder.Complete();
            recordButton.IsEnabled = false;
            U.Content(recordButton, "写入中", "save");
        }
        void CheckRecording() {
            if (recorder == null || !recorder.Finished) return;
            var trace = recorder;
            if (connection != null) connection.Recording = null;
            recorder = null;
            trace.Dispose();
            finishing = false;
            recordButton.IsEnabled = online;
            U.Content(recordButton, "录制", "record");
            recordButton.ClearValue(BackgroundProperty);
            recordButton.ClearValue(ForegroundProperty);
            recordButton.ClearValue(BorderBrushProperty);
            recordButton.Hint("连续写入 .zcap 分卷  Ctrl+R");
            if (trace.Count > 0) {
                lastRecording = trace.FirstFile;
                UpdateVolumeButtons();
            }
            if (trace.Error != null) Notify("录制停止 · " + trace.Error + " 请检查磁盘上的分卷。", true);
            else if (linkError != null) Notify(linkError + " 录制已停止，已写入 " + trace.Count + " 条。", true);
            else if (trace.Count == 0) Notify("期间没有收发数据，未创建文件。");
            else Notify(string.Format("录制完成 · {0:N0} 条，{1} 卷 · {2}",
                trace.Count, trace.Part, Path.GetFileName(trace.FirstFile)));
            UpdateCounters();
        }
        static string SizeText(long bytes) {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KiB";
            return (bytes / 1048576.0).ToString("0.#") + " MiB";
        }
        void UpdateCounters() {
            long now = uptime.ElapsedMilliseconds;
            long delta = now - lastRateTime;
            if (lastRateTime == 0 || !online || rx < lastRx || tx < lastTx || delta >= 1000) {
                bool valid = lastRateTime != 0 && online && rx >= lastRx && tx >= lastTx && delta >= 1000;
                rxSpeed = valid ? (rx - lastRx) * 1000 / delta : 0;
                txSpeed = valid ? (tx - lastTx) * 1000 / delta : 0;
                lastRateTime = now;
                lastRx = rx;
                lastTx = tx;
            }
            string text = Recording ? "REC " + recorder.Part + " · " + SizeText(recorder.BytesWritten) + "    " : "";
            totals.Text = text + "RX " + SizeText(rx) + "  " + SizeText(rxSpeed) + "/s    TX " +
                SizeText(tx) + "  " + SizeText(txSpeed) + "/s";
            totals.ToolTip = string.Format("接收 {0:N0} B  ·  发送 {1:N0} B  ·  内存保留 {2:N0} 条", rx, tx, capture.Count)
                + (Recording ? "\n" + recorder.FirstFile : "");
        }
        void MergeRecording() {
            RunSafe(delegate {
                if (Recording) throw new InvalidOperationException("请先停止录制，等最后一卷写入完成。");
                var open = new OpenFileDialog { Filter = "ZeroEmbed 首卷|*.zcap", CheckFileExists = true,
                    Title = "选择未带分卷编号的首个 .zcap 文件" };
                if (open.ShowDialog(this) != true) return;
                string output = ChooseSave("CSV 数值|*.csv", Path.GetFileNameWithoutExtension(open.FileName) + "-all.csv");
                if (output == null) return;
                if (!output.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("请选择 .csv 文件。");
                ExportRecording(open.FileName, output);
            });
        }
        internal async void ExportRecording(string first, string output) {
            if (!merge.IsEnabled) return;
            merge.IsEnabled = false;
            U.Content(merge, "合并中…");
            try {
                var protocol = plot.Protocol;
                var stats = await Task.Run(() => RecordingSeries.Export(first, output, protocol));
                Notify(string.Format("已导出 {0:N0} 行，跳过 {1:N0} 个无效项。", stats.Rows, stats.Skipped));
            } catch (Exception ex) { Notify(ex.GetBaseException().Message, true); }
            finally { U.Content(merge, "合并分卷", "csv"); merge.IsEnabled = true; }
        }
    }
}

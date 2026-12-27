using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        byte[] requestBytes;
        RtuCollector reading;
        long deadline, sentMs, rejectedMs, nextPoll, reads;
        int intervalMs;
        bool updatingResponse, requestWritten, polling;

        void RtuStatus(string text, bool error = false) {
            rtuStatus.Text = text;
            rtuStatus.ToolTip = text;
            rtuStatus.SetResourceReference(TextBlock.ForegroundProperty, error ? "Error" : "Muted");
        }
        void ResetResult(string text, bool error, bool keepHistory = false) {
            if (!keepHistory) exportable = null;
            values = null;
            registerList.ItemsSource = null;
            rtuCount.Text = exportable == null ? "" : exportable.Count + " 次可导出";
            saveHistory.IsEnabled = exportable != null;
            RtuStatus(text, error);
            UpdateTrend();
        }
        void RtuExample() {
            if (IsReading()) return;
            unit.Text = "1";
            start.Text = "0";
            quantity.Text = "5";
            function.SelectedIndex = 2;
            PreviewRequest();
            responseText.Text = "01 03 0A 00 45 00 23 00 10 00 28 00 01 B8 EC";
            DecodeResponse();
        }
        void PreviewRequest() {
            if (reading!=null || polling) return;
            requestBytes = null;
            requestText.Text = "";
            pollInfo.Text = "";
            ResetResult("等待新响应，或重新解析左侧内容。", false);
            try {
                requestBytes = Rtu.Request(Calc.Int(unit.Text, 1, 247), function.SelectedIndex + 1,
                    Calc.Int(start.Text, 0, 65535), Calc.Int(quantity.Text, 1, 2000));
                requestText.Text = Bytes.Hex(requestBytes);
            } catch (FormatException ex) {
                rtuWarning.Text = ex.Message;
                rtuWarning.SetResourceReference(TextBlock.ForegroundProperty, "Error");
            }
            ShowRegisters();
            ReadingControls();
        }
        bool IsReading() { return polling || reading != null || pointRun; }
        void ReadingControls() {
            PointControls();
            if (poll == null) return;
            bool busy = IsReading();
            int interval;
            bool valid = int.TryParse(pollInterval.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out interval)
                && interval >= 100 && interval <= 60000;
            foreach (var input in new Control[] {unit, function, start, quantity, pollInterval, example})
                input.IsEnabled = !busy;
            responseText.IsReadOnly = busy;
            decode.IsEnabled = !busy && requestBytes != null;
            poll.IsEnabled = online && decode.IsEnabled;
            autoPoll.IsEnabled = polling || (valid && poll.IsEnabled);
            if (requestBytes != null) {
                rtuWarning.Text = !valid ? "连续读取间隔应为 100 – 60000 ms。" :
                    !online ? "当前未连接，可粘贴完整的 HEX 响应进行离线解析。" :
                    pointRun ? "正在等待点表的最后一条响应，当前不可重复发送。" :
                    polling ? "轮询中 · 等待响应后再计时，离页或出错即停。" :
                    reading != null ? "正在等待本次读取完成，不会发送下一个请求。" :
                    "仅发送 RTU 读取帧。超时 2 秒，离开页面自动停止连续读取。";
                rtuWarning.ToolTip = rtuWarning.Text;
                rtuWarning.SetResourceReference(TextBlock.ForegroundProperty, !valid ? "Error" : polling ? "Success" : "Muted");
            }
            U.Content(autoPoll, polling ? "停止读取" : "连续读取", polling ? "stop" : "play");
            if (polling) {
                autoPoll.SetResourceReference(BackgroundProperty, "Alert");
                autoPoll.SetResourceReference(ForegroundProperty, "Error");
            } else {
                autoPoll.ClearValue(BackgroundProperty);
                autoPoll.ClearValue(ForegroundProperty);
            }
        }
        void TogglePoll() {
            if (polling) { StopPolling(); return; }
            if (IsReading() || !online || requestBytes == null || active != 2) return;
            intervalMs = Calc.Int(pollInterval.Text, 100, 60000);
            polling = true;
            BeginRead();
        }
        void Poll() {
            if (IsReading() || !online || requestBytes == null) return;
            BeginRead();
        }
        void BeginRead() {
            if (repeat != null) { polling = false; Notify("请先停止定时发送。", true); return; }
            reads = 0;
            pollInfo.Text = "";
            ResetResult("正在等待站号 " + requestBytes[0] + " 的响应…", false);
            SetResponse("");
            IssueRequest();
        }
        void IssueRequest() {
            if (reading != null) return;
            reading = new RtuCollector(requestBytes);
            requestWritten = false;
            deadline = uptime.ElapsedMilliseconds + 2000;
            if (reads == 0) ReadingControls();
            if (!Transmit(requestBytes, reading)) StopReading();
        }
        void BusPacket(long ms, bool rx, byte[] frame) {
            if (bus.Items.Count == 100) bus.Items.RemoveAt(0);
            bus.Items.Add(new LogRow(new Packet(ms, rx, frame), true));
            bus.ScrollIntoView(bus.Items[bus.Items.Count - 1]);
        }
        void RequestSent(long ms) {
            sentMs = ms;
            requestWritten = true;
            BusPacket(ms, false, requestBytes);
        }
        void SetResponse(string text) {
            updatingResponse = true;
            responseText.Text = text;
            updatingResponse = false;
        }
        void ProcessReply(Packet packet) {
            if (reading == null || !requestWritten || packet.Ms < sentMs) return;
            if (packet.Ms - sentMs > 2000) { TimeoutRead(); return; }
            var previousError = reading.LastRejected;
            var frame = reading.Feed(packet.Data);
            if (previousError != reading.LastRejected) rejectedMs = packet.Ms;
            if (frame == null) return;
            reading = null;
            BusPacket(packet.Ms, true, frame);
            SetResponse(Bytes.Hex(frame));
            var reply = Rtu.Decode(requestBytes, frame);
            if (reply.Error != 0) { FailedRead(ExceptionText(reply)); return; }
            ++reads;
            if (values == null) values = new RegisterHistory(requestBytes);
            values.Append(packet.Ms, reply.Values);
            ShowRegisters();
            RtuStatus("CRC 校验通过 · 站号 " + requestBytes[0] + " · 功能 " + requestBytes[1].ToString("D2"));
            rtuStatus.SetResourceReference(TextBlock.ForegroundProperty, "Success");
            pollInfo.Text = string.Format("成功 {0:N0} 次  ·  最近 {1} ms", reads, packet.Ms - sentMs);
            if (polling) nextPoll = uptime.ElapsedMilliseconds + intervalMs;
            else ReadingControls();
        }
        void StopPolling() {
            if (!polling) return;
            polling = false;
            // A request already on the wire stays reserved until its response
            // or timeout. Never queue a replacement on top of that transaction.
            ReadingControls();
            Notify(reading == null ? "连续读取已停止。" : "连续读取已停止，正在等待已发出的最后一帧。");
        }
        void StopReading() {
            if (polling || reading != null) {
                reading = null;
                polling = false;
                ResetResult("本次读取已停止。", true, true);
            }
            ReadingControls();
        }
        void FailedRead(string reason) {
            reading = null;
            bool continuous = polling;
            polling = false;
            ResetResult(reason, true, true);
            ReadingControls();
            if (continuous) {
                pollInfo.Text = "已停止 · 成功 " + reads + " 次";
                Notify("连续读取已停止 · " + reason, true);
            }
        }
        void TimeoutRead() {
            var badFrame = reading.LastRejected;
            if (badFrame != null) BusPacket(rejectedMs, true, badFrame);
            SetResponse(badFrame == null ? "" : Bytes.Hex(badFrame));
            FailedRead("2 秒内没有匹配的完整响应。" + (reading.LastError ?? "请核对站号、波特率和设备模式。"));
        }
        void CheckReading(long ms) {
            if (reading != null) {
                if (ms >= deadline) TimeoutRead();
                return;
            }
            if (polling && active == 2 && online && ms >= nextPoll) IssueRequest();
        }
        static string ExceptionText(Reply reply) {
            return "异常 0x" + reply.Error.ToString("X2") + "  " + reply.Reason;
        }
        void DecodeResponse() {
            if (IsReading() || requestBytes == null) return;
            pollInfo.Text = "离线解析";
            ResetResult("", false);
            try {
                var reply = Rtu.Decode(requestBytes, Bytes.ParseHex(responseText.Text));
                if (reply.Error != 0) { RtuStatus(ExceptionText(reply), true); return; }
                values = new RegisterHistory(requestBytes);
                values.Append(0, reply.Values);
                ShowRegisters();
                RtuStatus("离线解析 · CRC 校验通过");
                rtuStatus.SetResourceReference(TextBlock.ForegroundProperty, "Success");
            } catch (FormatException ex) { RtuStatus(ex.Message, true); }
        }
    }
}

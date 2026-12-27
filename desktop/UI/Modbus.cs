using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        TextBox unit, start, quantity, requestText, responseText;
        Button poll, decode;
        ComboBox function;
        ListBox registerList;
        TextBlock rtuStatus, rtuCount, rtuWarning;
        byte[] requestBytes;
        RtuCollector reading;
        long deadline;
        bool updatingResponse, requestWritten;

        FrameworkElement RtuView() {
            var page = U.Grid("a 14 *", "*");
            var config = U.Grid("a a", "0.7* 12 1.6* 12 * 12 * 16 a");
            unit = U.Input("1").Id("Unit");
            function = U.Choice(2, double.NaN, "01  读线圈", "02  读离散输入", "03  读保持寄存器", "04  读输入寄存器").Id("Function");
            start = U.Input("0").Id("Address");
            quantity = U.Input("5").Id("Quantity");
            poll = U.Btn("读取一次", Poll, "main", "send").Id("Poll");
            poll.Height = 35;
            poll.VerticalAlignment = VerticalAlignment.Bottom;
            config.Put(U.Field("站号", unit));
            config.Put(U.Field("读取功能", function), 0, 2);
            config.Put(U.Field("起始地址  ·  从 0 起", start), 0, 4);
            config.Put(U.Field("数量", quantity), 0, 6);
            config.Put(poll, 0, 8);
            rtuWarning = U.Note("").Space(0, 9, 0, 0);
            config.Put(rtuWarning, 1, 0, 9);
            page.Put(U.Box(config, "Panel", 19));
            var split = page.Put(U.Grid("*", "1.04* 14 1.12*"), 2);
            var left = U.Grid("a a a a a a a", "*");
            var outHead = U.Grid("*", "* a");
            outHead.Put(U.Text("请求帧", 16, "Ink", true));
            outHead.Put(U.Btn("复制", () => Copy(requestText.Text), "ghost", "copy"), 0, 1);
            left.Put(outHead);
            requestText = U.Input("").Id("Request");
            requestText.IsReadOnly = true;
            requestText.FontSize = 16;
            requestText.Padding = new Thickness(12, 11, 12, 11);
            requestText.Background = U.Paint("#102C3B");
            requestText.Foreground = U.Paint("#75E5C9");
            requestText.CaretBrush = U.Paint("#75E5C9");
            left.Put(requestText.Space(0, 6), 1);
            left.Put(U.Note("站号、功能、地址、数量各按协议组帧，末尾两字节为 CRC，低字节在前。", "Muted", 12).Space(0, 6), 2);
            var inHead = U.Grid("*", "* a");
            inHead.Put(U.Text("响应帧", 16, "Ink", true));
            inHead.Put(U.Btn("填入示例", RtuExample, "ghost"), 0, 1);
            left.Put(inHead.Space(0, 15), 3);
            responseText = U.Area("", false, 2048).Id("Response");
            responseText.Height = 114;
            left.Put(responseText.Space(0, 6), 4);
            decode = U.Btn("解析响应", DecodeResponse, "std", "code").Id("Decode");
            var actions = U.Line(decode, U.Btn("检查字节", () => RunSafe(() => InspectBytes(Bytes.ParseHex(responseText.Text))), "ghost").Space(6));
            left.Put(actions.Space(0, 12), 5);
            left.Put(U.Note("可以粘贴一条完整的 HEX 响应离线解析。在线读取等待 2 秒，串口桥请使用 RTU 原始透传。").Space(0, 16), 6);
            split.Put(U.Box(U.Scroll(left), "Panel", 20));

            var right = U.Grid("a a a * a", "*");
            var heading = U.Grid("*", "* a");
            heading.Put(U.Text("地址与数值", 16, "Ink", true));
            rtuCount = U.Text("", 13, "Accent", true);
            heading.Put(rtuCount, 0, 1);
            right.Put(heading);
            rtuStatus = U.Note("").Id("RtuStatus");
            right.Put(rtuStatus.Space(0, 8, 0, 14), 1);
            var columns = U.Text("地址       十六进制      无符号      有符号", 13, "Muted", false, true);
            right.Put(U.Box(columns, "Field", 9, 5, false), 2);
            registerList = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(),
                FontFamily = U.Mono, FontSize = 14 }.Id("Registers");
            ScrollViewer.SetHorizontalScrollBarVisibility(registerList, ScrollBarVisibility.Auto);
            right.Put(registerList.Space(0, 6, 0, 5), 3);
            right.Put(U.Note("配套节点站号 1，地址 0 – 2 为三路读数，3 为周期（ms），4 为采集开关。01 和 02 返回各值是否非零。", "Muted", 12), 4);
            split.Put(U.Box(right, "Panel", 20), 0, 2);
            foreach (var box in new[] {unit, start, quantity}) box.TextChanged += (s, e) => PreviewRequest();
            function.SelectionChanged += (s, e) => PreviewRequest();
            responseText.TextChanged += (s, e) => {
                if (!updatingResponse) RtuResult("响应已修改，点击解析响应进行校验。", false);
            };
            RtuExample();
            return page;
        }
        void RtuResult(string messageText, bool error) {
            registerList.ItemsSource = null;
            rtuCount.Text = "";
            rtuStatus.Text = messageText;
            rtuStatus.SetResourceReference(TextBlock.ForegroundProperty, error ? "Error" : "Muted");
        }
        void RtuExample() {
            if (reading != null) return;
            unit.Text = "1";
            start.Text = "0";
            quantity.Text = "5";
            function.SelectedIndex = 2;
            PreviewRequest();
            responseText.Text = "01 03 0A 00 45 00 23 00 10 00 28 00 01 B8 EC";
            DecodeResponse();
            rtuStatus.Text = "离线示例，" + rtuStatus.Text;
        }
        void PreviewRequest() {
            if (reading != null) return;
            requestBytes = null;
            requestText.Text = "";
            RtuResult("等待新响应，或重新解析左侧内容。", false);
            try {
                requestBytes = Rtu.Request(Calc.Int(unit.Text, 1, 247), function.SelectedIndex + 1,
                    Calc.Int(start.Text, 0, 65535), Calc.Int(quantity.Text, 1, 2000));
                requestText.Text = Bytes.Hex(requestBytes);
                rtuWarning.Text = "只构造读取请求。点击「读取一次」才会向上方所选连接发送。";
                rtuWarning.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            } catch (FormatException ex) {
                rtuWarning.Text = ex.Message;
                rtuWarning.SetResourceReference(TextBlock.ForegroundProperty, "Error");
            }
            poll.IsEnabled = decode.IsEnabled = requestBytes != null;
        }
        bool IsReading() { return reading != null; }
        void SetReading(bool activeRequest) {
            foreach (var item in new Control[] {unit, function, start, quantity, responseText, poll, decode})
                item.IsEnabled = !activeRequest;
            U.Content(poll, activeRequest ? "等待读取" : "读取一次", "send");
        }
        void Poll() {
            if (requestBytes == null || reading != null) return;
            if (repeat != null) { Notify("请先停止定时发送。", true); return; }
            if (!online) { Notify("请先连接设备，或粘贴响应离线解析。", true); return; }
            reading = new RtuCollector(requestBytes);
            requestWritten = false;
            deadline = uptime.ElapsedMilliseconds + 2000;
            responseText.Clear();
            RtuResult("正在等待站号 " + requestBytes[0] + " 的响应…", false);
            SetReading(true);
            if (!Transmit(requestBytes, reading)) StopReading();
        }
        void ProcessReply(byte[] data) {
            if (reading == null || !requestWritten) return;
            var frame = reading.Feed(data);
            if (frame == null) return;
            reading = null;
            SetReading(false);
            updatingResponse = true;
            responseText.Text = Bytes.Hex(frame);
            updatingResponse = false;
            DecodeResponse();
        }
        void StopReading() {
            if (reading == null) return;
            reading = null;
            SetReading(false);
            RtuResult("本次读取已停止。", true);
        }
        void CheckReading(long ms) {
            if (reading != null && ms >= deadline) {
                var error = reading.LastError;
                StopReading();
                RtuResult("2 秒内没有匹配的完整响应。" + (error ?? "请核对站号、波特率和设备模式。"), true);
            }
        }
        void DecodeResponse() {
            if (reading != null || requestBytes == null) return;
            try {
                var reply = Rtu.Decode(requestBytes, Bytes.ParseHex(responseText.Text));
                if (reply.Error != 0) { RtuResult("异常 0x" + reply.Error.ToString("X2") + "  " + reply.Reason, true); return; }
                RtuResult("CRC 校验通过，站号、功能与数据长度一致。", false);
                rtuStatus.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                int address = Rtu.Read16(requestBytes, 2);
                var values = new List<string>();
                foreach (int v in reply.Values) {
                    values.Add(string.Format(CultureInfo.InvariantCulture, "{0,-9}0x{1:X4}     {1,7}     {2,7}",
                        address++, v, (short)v));
                }
                registerList.ItemsSource = values;
                rtuCount.Text = values.Count + (requestBytes[1] < 3 ? " 位" : " 个寄存器");
            } catch (FormatException ex) { RtuResult(ex.Message, true); }
        }
    }
}

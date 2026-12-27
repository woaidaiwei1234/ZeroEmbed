using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        readonly List<Tuple<string, int, int>> history = new List<Tuple<string, int, int>>();
        string origin = "demo";
        string linkName;
        byte[] repeat;
        int left, spacing;
        long nextSend;
        bool wasHardware;
        void StartDemo() {
            ResetData();
            demo = new Demo();
            for (int ms = 0; ms <= 8000; ms += demo.Period)
                Record(new Packet(ms, true, demo.Tick(ms)));
            lastSim = 8000;
            simulated.Reset();
            if (IsLoaded) simulated.Start();
            wasHardware = false;
            origin = "demo";
            history.Clear();
            SetSource("模拟设备", true);
            outgoing.Text = "PING";
            sendType.SelectedIndex = 0;
            ending.SelectedIndex = projectEnding;
            RefreshLive(true);
            UpdateStatus();
        }
        void SetSource(string caption, bool usable) {
            online = usable;
            source.Text = caption;
            source.ToolTip = caption;
            source.SetResourceReference(TextBlock.ForegroundProperty, online ? "Success" : "Muted");
            sourceBadge.WithBg(online ? "Online" : "Field");
            ((FrameworkElement)((StackPanel)sourceBadge.Child).Children[0]).Opacity = online ? 1 : .25;
            disconnect.IsEnabled = demo != null || connection != null;
            recordButton.IsEnabled = online && !finishing;
            send.IsEnabled = cycle.IsEnabled = online;
            if(!online && pointRun)StopPoints("连接中断，已停止轮询。",true);
            if(pointOnce!=null && online)LoadPointMap();
            if(pointOnce!=null)PointControls();
            if (!online) { CancelChecks(); StopCycle(); StopReading(); Disarm(); }
            else if (poll != null) {
                bus.Items.Clear();
                SetResponse("");
                PreviewRequest();
            }
        }
        void Disconnect() {
            if (connection != null) {
                connection.Dispose();
                SetSource("正在断开", false);
                disconnect.IsEnabled = false;
            } else {
                simulated.Stop();
                demo = null;
                EndRecording();
                SetSource("未连接", false);
                RefreshLive(true);
                Notify("连接已断开，可继续查看或保存记录。");
            }
        }
        bool CanReplace() {
            if (Recording) { Notify("请先停止录制，再切换设备。", true); return false; }
            if (!wasHardware || capture.Count == 0) return true;
            MessageBoxResult answer = MessageBox.Show(this,
                "新会话将清空当前内存记录。先保存这次采集吗？", "ZeroEmbed", MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question, MessageBoxResult.Yes);
            return answer == MessageBoxResult.No || (answer == MessageBoxResult.Yes && WriteCapture(capture.Snapshot(), origin, true));
        }
        void ConnectDevice(string label, Func<Link> start) {
            if (connection != null || !CanReplace()) return;
            var opened = start();
            simulated.Stop();
            demo = null;
            linkName = label;
            connection = opened;
            SetSource("连接中…", false);
        }
        void Handle(LinkEvent ev) {
            if (ev.Kind == LinkKind.Opened) {
                if (!disconnect.IsEnabled) return;
                ResetData();
                outgoing.Clear();
                history.Clear();
                logFilter.Clear();
                wasHardware = true;
                origin = linkName.StartsWith("COM", StringComparison.Ordinal) ? "serial" : "tcp";
                SetSource(linkName, true);
                Notify("已连接 " + linkName + "，没有自动发送指令。");
            } else if (ev.Kind == LinkKind.Closed) {
                connection.Dispose();
                connection = null;
                if (Recording && ev.Message != "已断开") linkError = ev.Message;
                EndRecording();
                SetSource("未连接", false);
                Notify(ev.Message, ev.Message != "已断开");
            } else if (wasHardware) {
                // Events already queued before the write cannot be replies to it.
                if (reading != null && ev.WriteToken == reading) RequestSent(ev.Packet.Ms);
                CheckSent(ev.WriteToken, ev.Packet.Ms);
                PointSent(ev.WriteToken,ev.Packet.Ms);
                Record(ev.Packet);
            }
        }
        void UpdateStatus() {
            UpdateCounters();
            if (feedback.IsActive && uptime.ElapsedMilliseconds >= hideFeedback) {
                feedback.IsActive = false;
                message.Opacity = 1;
            }
            if (DateTime.UtcNow < noticeUntil) return;
            if (repeat != null) {
                message.Text = "定时发送中，剩余 " + left + " 次，返回收发区可停止。";
                message.SetResourceReference(TextBlock.ForegroundProperty, "Orange");
            } else if (capture.Dropped > 0) {
                message.Text = "缓存已移出 " + capture.Dropped.ToString("N0") + " 条较早记录，保存仅含保留部分。";
                message.SetResourceReference(TextBlock.ForegroundProperty, "Orange");
            } else {
                string[] hints = {
                    "滚轮缩放，拖动平移，双击查看全部。单击测量，右键清除。",
                    "回放不会发送数据。当前连接仍在后台接收。",
                    "从零开始填写协议地址。发送前请确认站号与设备说明。",
                    "数据只在本机转换。送入发送框后仍需手动发送。",
                    "位号从右侧的 0 起算。此处只做本地运算。",
                    "文件仅在本地解析，原文件保持不变。",
                    "输入使用标注单位，结果需结合器件手册复核。",
                    "F2 选择连接，Ctrl+1 返回波形，Ctrl+S 保存当前采集。",
                    "打开配置仅预览，应用后按 F2 手动连接。Ctrl+9 返回此页。",
                    "离线检查不会发送指令。在线运行需先确认清单，切换页面会取消余下步骤。",
                    "仅分析接收方向的完整日志行。可截取选中事件周围的双向原始数据。",
                    "按指令跳变对齐。检查指令与反馈是否同量纲，时序表保留电脑收包时间。",
                    "点表使用当前连接。每次只提交一条读请求，切页后停止提交后续请求。"
                };
                message.Text = hints[Math.Max(active, 0)];
                message.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            }
            message.ToolTip = message.Text;
        }
        void AdvanceDemo(long target) {
            // Limit catch-up after sleep without leaving a gap in the default 5 s view.
            if (target - lastSim > 10000)
                lastSim += (target - lastSim - 10000) / demo.Period * demo.Period;
            while (lastSim + demo.Period <= target) {
                lastSim += demo.Period;
                byte[] row = demo.Tick(lastSim);
                if (row != null) Record(new Packet(lastSim, true, row));
            }
        }
        void Tick() {
            long now = uptime.ElapsedMilliseconds;
            if (demo != null) AdvanceDemo(simulated.ElapsedMilliseconds + 8000);
            else {
                LinkEvent ev;
                int batch = 0;
                while (connection != null && ++batch <= 256 && connection.TryRead(out ev)) Handle(ev);
            }
            if (repeat != null && now >= nextSend) RepeatOnce();
            CheckReading(now);
            TickChecks(now);
            TickPoints(now);
            CheckRecording();
            if (active == 1) TickReplay();
            if (dataChanged && now - lastDraw >= 60) {
                RefreshLive(false);
                lastDraw = now;
            }
            if (now - lastStatus >= 250) { UpdateStatus(); lastStatus = now; }
        }
        bool Transmit(byte[] data, object writeToken = null) {
            if (online && demo != null) {
                long now = 8000 + simulated.ElapsedMilliseconds;
                AdvanceDemo(now);
                int oldPeriod = demo.Period;
                Record(new Packet(now, false, data));
                if (reading != null && writeToken == reading) RequestSent(now);
                CheckSent(writeToken, now);
                PointSent(writeToken,now);
                byte[] response = demo.Receive(data, now);
                if (response.Length > 0)
                    foreach (var part in new Packet(now, true, response).Chunks()) Record(part);
                // Preserve monotonic timestamps if a command changes the demo period.
                if (demo.Period != oldPeriod) lastSim = now;
                RefreshLive(true);
                return true;
            }
            if (online && connection != null && connection.TrySend(data, writeToken)) return true;
            Notify(online ? "发送队列已满，请降低发送频率。" : "请先选择连接。", true);
            return false;
        }
        byte[] Compose() {
            return Bytes.Outgoing(outgoing.Text, sendType.SelectedIndex == 1,
                new[] { "\n", "\r\n", "\r", "" }[ending.SelectedIndex]);
        }
        void SendText() {
            RunSafe(delegate {
                if (IsReading()) throw new FormatException("请等待本次 Modbus 读取结束。");
                var data = Compose();
                if (!Transmit(data)) return;
                if (outgoing.Text.Length == 0 || outgoing.Text.Length > 1024) return;
                var command = Tuple.Create(outgoing.Text, sendType.SelectedIndex, ending.SelectedIndex);
                history.Remove(command);
                history.Insert(0, command);
                if (history.Count > 12) history.RemoveAt(history.Count - 1);
            });
        }
        void Fill(string data, int type, int endingIndex) {
            if (repeat != null) StopCycle();
            Navigate(0);
            if (full) ExpandScope();
            outgoing.Text = data;
            sendType.SelectedIndex = type;
            ending.SelectedIndex = endingIndex;
            outgoing.Focus();
            outgoing.CaretIndex = outgoing.Text.Length;
            Notify("内容已填入发送框，尚未发送。");
        }
        void StopCycle() {
            repeat = null;
            U.Content(cycle, "定时", "clock");
            cycle.Style = (Style)Application.Current.Resources["std"];
            send.IsEnabled = online;
        }
        void RepeatOnce() {
            if (!Transmit(repeat)) { StopCycle(); return; }
            if (--left == 0) {
                StopCycle();
                Notify("本轮定时指令已提交。");
            } else nextSend = uptime.ElapsedMilliseconds + spacing;
        }
    }
}

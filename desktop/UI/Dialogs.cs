using System;
using System.IO.Ports;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        string lastCom, baudText = "115200", hostText = "127.0.0.1", portText = "37121";
        int lastMode, bitChoice, stopChoice, parityChoice;
        void Dialog(string caption, string confirm, UIElement content, Func<bool> accept, double width = 484) {
            var popup = new Window {
                Title = caption, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false, SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height,
                Background = (Brush)FindResource("Panel"), FontFamily = U.Font, FontSize = 14,
                UseLayoutRounding = true, Width = Math.Min(width, SystemParameters.WorkArea.Width)
            };
            var error = U.Note("", "Error");
            var ok = U.Btn(confirm, delegate {
                try { if (accept()) popup.DialogResult = true; }
                catch (Exception ex) { error.Text = ex.Message; }
            }, "main").Id("Accept");
            var cancel = U.Btn("取消", null);
            cancel.IsCancel = true;
            var actions = U.Line(cancel, ok.Space(10));
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            popup.Content = U.Scroll(U.Stack(content, error.Space(0, 10), actions.Space(0, 14)).Space(24, 20, 24, 22));
            popup.ShowDialog();
        }

        void ConnectionDialog() {
            if (Recording) { Notify("请先停止录制，再切换设备。", true); return; }
            if (connection != null) { Notify("切换设备前请先断开当前连接。", true); return; }
            var mode = U.Choice(lastMode, double.NaN, "串口   UART / USB 转串口", "TCP 客户端   原始流 / Modbus TCP", "内置模拟设备").Id("Mode");
            var port = U.Choice(-1, double.NaN).Id("SerialPort");
            var found = new System.Collections.Generic.Dictionary<string,string>();
            var status = U.Note("");
            Action refresh = delegate {
                try {
                    string selected = port.SelectedItem as string ?? lastCom;
                    found=PortCatalog.List();
                    var names = found.Keys.OrderBy(x => x.Length).ThenBy(x => x).ToArray();
                    if(usbIdentity.Length>0) selected=CurrentProject().Match(found);
                    port.ItemsSource = names;
                    if (names.Length > 0) port.SelectedIndex = Math.Max(Array.IndexOf(names, selected), usbIdentity.Length>0 || !string.IsNullOrEmpty(selected)?-1:0);
                    status.Text = names.Length == 0 ? "未发现串口。接入设备后刷新，或切换至模拟设备。" :
                        usbIdentity.Length>0 ? (selected==null?"未唯一匹配 USB 标识，请手动选择串口。":"已匹配适配器 "+usbIdentity+"，请核对板卡。"):
                        "连接前请核对电平、串口参数与设备端设置。部分板卡在打开串口时会复位。";
                } catch (Exception ex) { status.Text = ex.Message; }
            };
            var serialGrid = U.Grid("a a a a a", "* 12 * 12 *");
            var ports = U.Grid("*", "* a");
            ports.Put(port);
            ports.Put(U.Btn("刷新", refresh, "std", "refresh").Space(8), 0, 1);
            var baud = U.Input(baudText).Id("Baud");
            serialGrid.Put(U.Field("串口", ports), 0, 0, 3);
            serialGrid.Put(U.Field("波特率", baud), 0, 4);
            var bits = U.Choice(bitChoice, double.NaN, "8", "7", "6", "5");
            var parity = U.Choice(parityChoice, double.NaN, "None", "Even", "Odd", "Mark", "Space");
            var stop = U.Choice(stopChoice, double.NaN, "1", "2");
            serialGrid.Put(U.Field("数据位", bits).Space(0, 14), 1);
            serialGrid.Put(U.Field("校验位", parity).Space(0, 14), 1, 2);
            serialGrid.Put(U.Field("停止位", stop).Space(0, 14), 1, 4);
            var dtr = new CheckBox { Content = "DTR", IsChecked = projectDtr }.Id("Dtr");
            var rts = new CheckBox { Content = "RTS", IsChecked = projectRts }.Id("Rts");
            serialGrid.Put(U.Line(dtr, rts.Space(24), U.Text("无流控", 12, "Muted").Space(28)).Space(0, 18), 2, 0, 5);
            serialGrid.Put(status.Space(0, 14), 3, 0, 5);
            var ip = U.Input(hostText).Id("Host");
            var tcpPort = U.Input(portText).Id("Port");
            var tcpGrid = U.Grid("a a", "2* 12 *");
            tcpGrid.Put(U.Field("IP 地址", ip));
            tcpGrid.Put(U.Field("端口", tcpPort), 0, 2);
            tcpGrid.Put(U.Note("ZeroNode 使用 127.0.0.1 与 37121 端口（RTU 透传）。标准 Modbus TCP 请填服务端地址，连接后在点表页选择 MBAP。").Space(0, 14), 1, 0, 3);
            var info = U.Note("内置三路模拟信号。试试发送 PING、STOP 和 START，或在 Modbus RTU 页读取站号 1 的寄存器。不会打开串口或网络。");
            var body = U.Stack(U.Field("连接来源", mode), serialGrid.Space(0, 16), tcpGrid.Space(0,16), info.Space(0,16));
            Action show = delegate {
                serialGrid.Visibility = mode.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
                tcpGrid.Visibility = mode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
                info.Visibility = mode.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
                if (mode.SelectedIndex == 0) refresh();
            };
            mode.SelectionChanged += (s,e) => show();
            show();
            Dialog("连接设置", "开始连接", body, delegate {
                lastMode = mode.SelectedIndex;
                if (lastMode == 2) {
                    if (!CanReplace()) return false;
                    StartDemo();
                } else if (lastMode == 1) {
                    string address = ip.Text.Trim();
                    int number = Calc.Int(tcpPort.Text, 1, 65535);
                    ConnectDevice(address + ":" + number, () => Link.Tcp(address, number));
                    hostText = address;
                    portText = number.ToString();
                } else {
                    if (port.SelectedItem == null) throw new FormatException("请接入设备并选择串口。");
                    string name = (string)port.SelectedItem;
                    int speed = Calc.Int(baud.Text, 50, 12000000);
                    bitChoice = bits.SelectedIndex;
                    parityChoice = parity.SelectedIndex;
                    stopChoice = stop.SelectedIndex;
                    var profile = new SerialSettings(name, speed, 8 - bitChoice, (string)parity.SelectedItem,
                        1 + stopChoice, dtr.IsChecked == true, rts.IsChecked == true);
                    projectDtr=dtr.IsChecked==true;projectRts=rts.IsChecked==true;
                    usbIdentity=found.ContainsKey(name)?found[name]:"";
                    lastCom = name;
                    baudText = speed.ToString();
                    ConnectDevice(name + " · " + speed, () => Link.Com(profile));
                }
                return true;
            });
        }
        void CycleDialog() {
            if (repeat != null) { StopCycle(); Notify("已停止定时发送。"); return; }
            RunSafe(delegate {
                if (IsReading()) throw new FormatException("请等待本次 Modbus 读取结束。");
                byte[] data = Compose();
                var count = U.Input("5").Id("Times");
                var interval = U.Input("1000").Id("Period");
                var row = U.Grid("a", "* 14 *");
                row.Put(U.Field("发送次数  2 – 1000", count));
                row.Put(U.Field("间隔  100 – 60000 ms", interval), 0, 2);
                var preview = U.Area(Bytes.Hex(data.Take(64).ToArray()) + (data.Length > 64 ? " …" : ""), true);
                preview.Height = 78;
                var content = U.Stack(U.Text("发送到 " + source.Text, 16, "Ink", true), U.Note("每次 " + data.Length +
                    " 字节，以下显示前 64 字节。首条立即发出。").Space(0, 7), preview.Space(0, 9, 0, 16), row,
                    U.Note("可随时点击「停止」结束。定时间隔为尽力调度，不保证实时性。").Space(0, 14));
                Dialog("定时发送", "开始发送", content, delegate {
                    if (!online) throw new FormatException("连接已断开。");
                    int n = Calc.Int(count.Text, 2, 1000);
                    spacing = Calc.Int(interval.Text, 100, 60000);
                    left = n;
                    repeat = data;
                    cycle.Style = (Style)Application.Current.Resources["main"];
                    U.Content(cycle, "停止");
                    send.IsEnabled = false;
                    noticeUntil = DateTime.MinValue;
                    RepeatOnce();
                    return true;
                });
            });
        }
    }
}

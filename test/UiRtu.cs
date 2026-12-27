using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiRtuPolling() {
            OnBench(delegate {
                Click("Nav2");
                var start = Get<Button>("PollAuto");
                var interval = Get<TextBox>("PollInterval");
                interval.Text = "99";
                Check(!start.IsEnabled);
                interval.Text = "100";
                Click("PollAuto");
                Check(!Get<Button>("Poll").IsEnabled && !interval.IsEnabled);
                var bus = Get<ListBox>("Bus");
                var chart = Get<Scope>("Trend");
                Await(() => bus.Items.Count >= 10 && chart.Window.Count >= 5);
                var list = Get<ListBox>("Registers");
                Eq("40", ((RegisterRow)list.Items[3]).Previous);
                var stableItem = list.Items[3];
                int size = chart.Window.Count;
                list.SelectedIndex = 3;
                Await(() => chart.Window.Stats[0].Min == 40 && chart.Window.Count > size);
                Eq(3, list.SelectedIndex);
                Check(object.ReferenceEquals(stableItem, list.Items[3]), "Rebuilding the list discards scroll/cursor state");
                list.SelectedIndex = 0;
                Shot("polling");
                Click("PollAuto");
                int n = bus.Items.Count;
                Check(n >= 12 && (n & 1) == 0);
                Check(interval.IsEnabled && Get<Button>("Poll").IsEnabled);
                Thread.Sleep(180);
                Flush();
                Eq(n, bus.Items.Count);
                Get<ComboBox>("RegType").SelectedIndex = 4;
                Eq(3, list.Items.Count);
                Eq("未配对", ((RegisterRow)list.Items[2]).Value);
                Get<ComboBox>("RegOrder").SelectedIndex = 2;
                Eq(n, bus.Items.Count);
                Click("PollAuto");
                Click("Nav0");
                Click("Nav2");
                Check(interval.IsEnabled);
                Click("PollAuto");
                Click("Disconnect");
                Check(interval.IsEnabled && !start.IsEnabled);
            });
        }
        static void TestUiRtuWaitsForReplyAndStopsOnError() {
            OnBench(delegate {
                var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                try {
                    Dialog("Connect", d => {
                        Find<ComboBox>(d, "Mode").SelectedIndex = 1;
                        d.UpdateLayout();
                        Find<TextBox>(d, "Port").Text = ((IPEndPoint)server.LocalEndpoint).Port.ToString();
                        ClickDialog(d);
                    });
                    Await(() => Get<TextBlock>("Source").Text.Contains("127.0.0.1"));
                    using (var peer = server.AcceptTcpClient()) {
                        peer.ReceiveTimeout = 2000;
                        var stream = peer.GetStream();
                        var reader = new BinaryReader(stream);
                        Click("Nav2");
                        var interval = Get<TextBox>("PollInterval");
                        interval.Text = "100";
                        Check(!stream.DataAvailable, "a read started without confirmation");
                        Click("PollAuto");
                        Await(() => stream.DataAvailable);
                        Eq("01 03 00 00 00 05 85 C9", Bytes.Hex(reader.ReadBytes(8)));
                        Thread.Sleep(250);
                        Flush();
                        Thread.Sleep(70);
                        Check(!stream.DataAvailable, "overlapping polls");
                        byte[] reply = Bytes.ParseHex("01 03 0A 00 45 00 23 00 10 00 28 00 01 B8 EC");
                        stream.Write(reply, 0, reply.Length);
                        Await(() => stream.DataAvailable);
                        Eq(8, reader.ReadBytes(8).Length);
                        var error = Bytes.ParseHex("01 83 02 C0 F1");
                        stream.Write(error, 0, error.Length);
                        Await(() => interval.IsEnabled);
                        Check(Get<TextBlock>("RtuStatus").Text.Contains("02"));
                        Eq(0, Get<ListBox>("Registers").Items.Count);
                        Check(Get<Button>("SaveRegisters").IsEnabled, "Prior valid samples should be exportable after a fault");
                        Click("PollAuto");
                        Await(() => stream.DataAvailable);
                        Eq(8, reader.ReadBytes(8).Length);
                        reply[reply.Length - 1] ^= 1;
                        stream.Write(reply, 0, reply.Length);
                        Await(() => interval.IsEnabled);
                        Check(Get<TextBlock>("RtuStatus").Text.Contains("CRC"));
                        Check(!stream.DataAvailable, "automatic retry on timeout");
                        var bus = Get<ListBox>("Bus");
                        Check(bus.Items.Cast<object>().Any(i => i.ToString().Contains("B8 ED")));
                    }
                } finally { server.Stop(); }
            });
        }
        static void TestUiBackloggedRtu() {
            OnBench(delegate {
                var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                try {
                    Dialog("Connect", d => {
                        Find<ComboBox>(d, "Mode").SelectedIndex = 1;
                        d.UpdateLayout();
                        Find<TextBox>(d, "Port").Text = ((IPEndPoint)server.LocalEndpoint).Port.ToString();
                        ClickDialog(d);
                    });
                    Await(() => Get<TextBlock>("Source").Text.Contains("127.0.0.1"));
                    using (var peer = server.AcceptTcpClient()) {
                        Click("Nav2");
                        var stream = peer.GetStream();
                        var stale = Bytes.ParseHex("01 83 02 C0 F1");
                        stream.Write(stale, 0, stale.Length);
                        // Let the I/O worker enqueue the stale frame while the UI cannot drain it.
                        Thread.Sleep(150);
                        Click("Poll");
                        Await(() => stream.DataAvailable);
                        peer.ReceiveTimeout = 2000;
                        Eq("01 03 00 00 00 05 85 C9", Bytes.Hex(new System.IO.BinaryReader(stream).ReadBytes(8)));
                        byte[] reply = Bytes.ParseHex("01 03 0A 00 45 00 23 00 10 00 28 00 01 B8 EC");
                        stream.Write(reply, 0, 4);
                        stream.Write(reply, 4, reply.Length - 4);
                        Await(() => Get<Button>("Poll").IsEnabled);
                        Eq(Bytes.Hex(reply), Get<TextBox>("Response").Text);
                        Eq(5, Get<ListBox>("Registers").Items.Count);
                    }
                } finally { server.Stop(); }
            });
        }
        static void TestUiRtu() {
            OnBench(delegate {
                Click("Nav2");
                Eq("01 03 00 00 00 05 85 C9", Get<TextBox>("Request").Text);
                Click("Poll");
                var list = Get<ListBox>("Registers");
                Eq(5, list.Items.Count);
                Check(list.Items[3].ToString().Contains("40"));
                Check(Get<TextBlock>("RtuStatus").Text.Contains("CRC"));
                Shot("rtu");
                var cell = Find<TextBlock>(list.ItemContainerGenerator.ContainerFromIndex(0), "value");
                Check(cell != null && cell.TranslatePoint(new Point(), list).X >= list.ActualWidth * .38,
                    "Current value is not aligned with its column heading");
                Check(Get<TextBox>("Request").GetRectFromCharacterIndex(0).X >= 8, "Request frame has no padding");
                var input = Get<TextBox>("Response");
                input.Text = "01 03 04 3F 80 00 00 F7 CE";
                var count = Get<TextBox>("Quantity");
                count.Text = "2";
                Click("Decode");
                Check(Get<TextBlock>("RtuStatus").Text.Contains("CRC"));
                Eq(0, list.Items.Count);
                input.Text = "01 03 04 3F 80 00 00 F7 CF";
                Click("Decode");
                Eq(2, list.Items.Count);
                Check(list.Items[0].ToString().Contains("16256"));
                Get<ComboBox>("RegType").SelectedIndex = 4;
                Eq("1", ((RegisterRow)list.Items[0]).Value);
                Eq(1, list.Items.Count);
                Get<ComboBox>("RegType").SelectedIndex = 0;
                input.Text = "01 83 02 C0 F1";
                Click("Decode");
                Eq(0, list.Items.Count);
                Check(Get<TextBlock>("RtuStatus").Text.Contains("02"));
                count.Text = "126";
                Check(!Get<Button>("Poll").IsEnabled);
                Eq("", Get<TextBox>("Request").Text);
                count.Text = "5";
                Get<ComboBox>("Function").SelectedIndex = 0;
                Click("Poll");
                Eq(5, list.Items.Count);
                window.Width = 960; window.Height = 640;
                Shot("rtu-small");
            });
        }
    }
}

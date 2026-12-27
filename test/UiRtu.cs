using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Controls;
namespace ZeroEmbed.Tests {
    static partial class Tests {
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

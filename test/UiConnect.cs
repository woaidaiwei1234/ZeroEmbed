using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void Dialog(string button, Action<Window> test) {
            Exception problem = null;
            bool seen = false;
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate {
                var dialog = window.OwnedWindows.Cast<Window>().FirstOrDefault(w => w.IsVisible);
                if (dialog == null) return;
                try { test(dialog); seen = true; }
                catch (Exception ex) { problem = ex; }
                finally { if (dialog.IsVisible) dialog.Close(); }
            }));
            Click(button);
            if (problem != null) throw problem;
            Check(seen, "dialog not displayed");
        }
        static void ClickDialog(Window d) {
            Find<Button>(d, "Accept").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Await(Func<bool> condition) {
            var clock = Stopwatch.StartNew();
            while (!condition() && clock.ElapsedMilliseconds < 3500) { Flush(); Thread.Sleep(8); }
            Check(condition(), "UI transition timed out");
        }
        static void TestUiConnectionDialog() {
            OnBench(delegate {
                var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                try {
                    Dialog("Connect", d => {
                        var mode = Find<ComboBox>(d, "Mode");
                        mode.SelectedIndex = 0;
                        d.UpdateLayout();
                        Check(Find<TextBox>(d, "Baud").Text == "115200");
                        Check(Find<CheckBox>(d, "Dtr").IsChecked == false);
                        mode.SelectedIndex = 1;
                        d.UpdateLayout();
                        var port = Find<TextBox>(d, "Port");
                        port.Text = "65536";
                        ClickDialog(d);
                        Check(d.IsVisible);
                        port.Text = ((IPEndPoint)server.LocalEndpoint).Port.ToString();
                        ClickDialog(d);
                    });
                    Await(() => Get<TextBlock>("Source").Text.Contains("127.0.0.1"));
                    using (var peer = server.AcceptTcpClient()) {
                        Check(!peer.GetStream().DataAvailable);
                        Eq(0, Get<ListBox>("Log").Items.Count);
                        var bytes = Bytes.Text("1,2,3\n");
                        peer.GetStream().Write(bytes, 0, bytes.Length);
                        Await(() => Get<ListBox>("Log").Items.Count == 1);
                        Get<TextBox>("Outgoing").Text = "PING";
                        Click("Send");
                        Await(() => peer.GetStream().DataAvailable);
                        peer.ReceiveTimeout = 2000;
                        Eq("PING\n", Bytes.Utf8(new System.IO.BinaryReader(peer.GetStream()).ReadBytes(5)));
                        Click("Disconnect");
                        Await(() => Get<TextBlock>("Source").Text.Contains("未连接"));
                    }
                } finally { server.Stop(); }
            });
        }
        static void TestUiFiniteCycle() {
            OnBench(delegate {
                Dialog("Cycle", d => {
                    var count = Find<TextBox>(d, "Times");
                    count.Text = "1";
                    ClickDialog(d);
                    Check(d.IsVisible);
                    count.Text = "3";
                    Find<TextBox>(d, "Period").Text = "110";
                    ClickDialog(d);
                });
                Await(() => Get<Button>("Send").IsEnabled);
                Eq(3, Get<ListBox>("Log").Items.Cast<LogRow>().Count(r => !r.Rx));
            });
        }
        static void TestUiCommandsNeverAutoSend() {
            OnBench(delegate {
                Get<TextBox>("Outgoing").Text = "RATE 200";
                Dialog("Presets", d => {
                    Find<TextBox>(d, "CommandName").Text = "慢速采样";
                    Find<Button>(d, "KeepCommand").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    d.UpdateLayout();
                    var custom = Find<ListBox>(d, "Custom");
                    Eq(1, custom.Items.Count);
                    custom.SelectedIndex = 0;
                    ClickDialog(d);
                });
                Get<TextBox>("Outgoing").Text = "PING";
                Dialog("Presets", d => {
                    Find<ListBox>(d, "Custom").SelectedIndex = 0;
                    ClickDialog(d);
                });
                Eq("RATE 200", Get<TextBox>("Outgoing").Text);
                Eq(0, Get<ListBox>("Log").Items.Cast<LogRow>().Count(row => !row.Rx));
            });
        }
    }
}

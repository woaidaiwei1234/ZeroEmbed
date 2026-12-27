using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiNodeRoundTrip() {
            string node = Environment.GetEnvironmentVariable("ZE_NODE");
            if (string.IsNullOrEmpty(node)) {
                Console.WriteLine("Set ZE_NODE to exercise WPF with the native C server.");
                return;
            }
            string first = Path.Combine(Path.GetTempPath(), "ZE-node-" + Guid.NewGuid().ToString("N") + ".zcap");
            using (var proc = Process.Start(new ProcessStartInfo(node, "0") {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })) {
                try {
                    var line = proc.StandardOutput.ReadLineAsync();
                    Check(line.Wait(5000));
                    string port = line.Result.Split(':')[1];
                    OnBench(delegate {
                        Dialog("Connect", d => {
                            Find<ComboBox>(d, "Mode").SelectedIndex = 1;
                            d.UpdateLayout();
                            Find<TextBox>(d, "Port").Text = port;
                            ClickDialog(d);
                        });
                        Await(() => Get<TextBlock>("Source").Text.Contains("127.0.0.1"));
                        var chart = Get<Scope>("LiveScope");
                        Await(() => chart.Window.Count >= 3);
                        window.BeginRecording(first);
                        Get<TextBox>("Outgoing").Text = "RATE 25";
                        Click("Send");
                        Await(() => Get<ListBox>("Log").Items.Cast<LogRow>().Any(r => r.Body.Contains("OK RATE")));
                        Click("Nav2");
                        Get<TextBox>("PollInterval").Text = "100";
                        Click("PollAuto");
                        var trend = Get<Scope>("Trend");
                        Await(() => trend.Window.Count >= 6);
                        Click("PollAuto");
                        Await(() => Get<Button>("Poll").IsEnabled);
                        Eq("25", ((RegisterRow)Get<ListBox>("Registers").Items[3]).Value);
                        int replies = trend.Window.Count;
                        Click("Record");
                        Await(() => !window.Recording);
                        var file = CaptureFile.Open(first);
                        Eq("tcp", file.Source);
                        var all = file.Bytes(false);
                        var command = Bytes.Text("RATE 25\n");
                        Check(all.Take(command.Length).SequenceEqual(command));
                        Eq(command.Length + 8 * replies, all.Length);
                        for (int i = 0; i < replies; ++i)
                            Check(all.Skip(command.Length + 8 * i).Take(8).SequenceEqual(Rtu.Request(1,3,0,5)));
                        Click("Disconnect");
                        Await(() => Get<TextBlock>("Source").Text.Contains("未连接"));
                        Click("Nav1");
                        Click("LastRecording");
                        Await(() => Get<Button>("OpenReplay").IsEnabled);
                        Eq(file.Records.Length, Get<ListBox>("Frames").Items.Count);
                        Check(Get<Scope>("ReplayScope").Window.Count > 3);
                        Console.WriteLine("WPF + ZeroNode: RATE, concurrent telemetry and {0} polls, disk replay passed", replies);
                    });
                } finally {
                    if (!proc.HasExited) proc.Kill();
                    proc.WaitForExit(3000);
                    if (File.Exists(first)) File.Delete(first);
                }
            }
        }
    }
}

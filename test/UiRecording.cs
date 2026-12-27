using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiRecording() {
            string first = Path.Combine(Path.GetTempPath(), "ZE测试-" + Guid.NewGuid().ToString("N") + ".zcap");
            try {
                OnBench(delegate {
                    var button = Get<Button>("Record");
                    Check(button.IsEnabled);
                    window.BeginRecording(first);
                    Click("PauseLog");
                    Click("Send");
                    Click("ClearLog");
                    Await(() => Get<ListBox>("Log").Items.Count > 0);
                    Click("Nav2");
                    Click("Poll");
                    Click("Nav0");
                    Click("Record");
                    Await(() => button.IsEnabled);
                    var data = CaptureFile.Open(first);
                    Eq("demo", data.Source);
                    Check(data.Records.Length < 201, "History before recording must be excluded");
                    Check(data.Records.Any(p => !p.Rx && Bytes.Utf8(p.Data) == "PING\n"));
                    Check(data.Records.Any(p => p.Rx && p.Show(false).Contains("PONG")));
                    Check(data.Records.Any(p => !p.Rx && p.Data[0] == 1 && p.Data.Length == 8));
                    Click("Nav1");
                    Click("LastRecording");
                    Await(() => Get<Button>("OpenReplay").IsEnabled);
                    Eq(data.Records.Length, Get<ListBox>("Frames").Items.Count);
                    var merge = Get<Button>("ExportSeries");
                    Check(merge.IsEnabled);
                    string output = Path.ChangeExtension(first, ".csv");
                    try {
                        window.ExportRecording(first, output);
                        Await(() => merge.IsEnabled);
                        Check(File.ReadLines(output).First().StartsWith("ms,"));
                    } finally { if (File.Exists(output)) File.Delete(output); }
                    Click("Disconnect");
                    Check(!button.IsEnabled);
                });
            } finally { if (File.Exists(first)) File.Delete(first); }
        }
        static void TestUiRecordingParts() {
            string first = Path.Combine(Path.GetTempPath(), "ZE-" + Guid.NewGuid().ToString("N") + ".zcap");
            string second = RecordingSeries.PartPath(first, 2);
            try {
                SafeFile.Text(first, new CaptureFile(new[] {new Packet(99, true, Bytes.Text("42\n"))}, "demo").Write);
                SafeFile.Text(second, new CaptureFile(new[] {new Packet(105, true, Bytes.Text("63\n"))}, "demo").Write);
                OnBench(delegate {
                    Click("Nav1");
                    window.LoadReplay(second);
                    Await(() => Get<Button>("OpenReplay").IsEnabled);
                    Check(!Get<Button>("NextPart").IsEnabled);
                    Click("PrevPart");
                    Await(() => Get<Button>("OpenReplay").IsEnabled);
                    Check(!Get<Button>("PrevPart").IsEnabled);
                    Eq(99L, ((LogRow)Get<ListBox>("Frames").Items[0]).Packet.Ms);
                    Click("NextPart");
                    Await(() => Get<Button>("OpenReplay").IsEnabled);
                    Eq(105L, ((LogRow)Get<ListBox>("Frames").Items[0]).Packet.Ms);
                    Click("Recapture");
                    Check(Find<Button>(window, "PrevPart") == null);
                });
            } finally {
                if (File.Exists(first)) File.Delete(first);
                if (File.Exists(second)) File.Delete(second);
            }
        }

        static void TestUiRecordingClose() {
            string first = Path.Combine(Path.GetTempPath(), "ZE-" + Guid.NewGuid().ToString("N") + ".zcap");
            try {
                OnBench(delegate {
                    window.BeginRecording(first);
                    Click("Send");
                    Await(() => window.Recording && Get<System.Windows.Controls.TextBlock>("Status").Opacity == 0
                        && Get<MaterialDesignThemes.Wpf.Snackbar>("Feedback").ActualWidth > 10);
                    System.Threading.Thread.Sleep(320);
                    Shot("recording");
                });
                var capture = CaptureFile.Open(first);
                Check(capture.Records.Any(p => p.Rx && p.Show(false).Contains("PONG")));
            } finally { if (File.Exists(first)) File.Delete(first); }
        }

        static void TestUiRecordingDisconnect() {
            string first = Path.Combine(Path.GetTempPath(), "ZE-" + Guid.NewGuid().ToString("N") + ".zcap");
            try {
                OnBench(delegate {
                    window.BeginRecording(first);
                    Click("Send");
                    Click("Disconnect");
                    Await(() => !window.Recording);
                    Check(CaptureFile.Open(first).Records.Any(p => !p.Rx));
                });
            } finally { if (File.Exists(first)) File.Delete(first); }
        }
    }
}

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

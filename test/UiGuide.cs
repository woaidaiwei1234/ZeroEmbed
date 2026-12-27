using System;
using System.IO;
using System.Windows.Controls;
namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiGuide() {
            OnBench(delegate {
                Click("Nav7");
                string sample = Get<TextBox>("SampleCode").Text;
                Check(sample.Length > 64);
                Check(sample.Contains("ze_named_csv") && sample.Contains("report_named"));
                if (Environment.GetEnvironmentVariable("ZE_SHOTS") != null) {
                    Directory.CreateDirectory("build/checks");
                    File.WriteAllText("build/checks/guide.c", sample);
                }
                Check(sample.Contains("ze_timed_csv"));
                Shot("guide");
                Click("TryRtu");
                Check(Get<Button>("Poll").IsVisible);
                Click("Nav7");
                Click("TryPing");
                Eq("PING", Get<TextBox>("Outgoing").Text);
                Eq(0, Get<ComboBox>("Ending").SelectedIndex);
            });
        }
    }
}

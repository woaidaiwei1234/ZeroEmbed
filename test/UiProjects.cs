using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows;
using System.IO;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiDeviceProtocol() {
            OnBench(delegate {
                Click("Nav8");
                var name = Get<TextBox>("ProjectName");
                name.Text = "泵站样机";
                Get<ComboBox>("DecoderMode").SelectedIndex=1;
                Click("ProtocolPanel");
                Click("PreviewFrame");
                Check(Get<TextBlock>("FrameSummary").Text.Contains("2 帧"));
                Get<ListBox>("DecodedFields").SelectedIndex = 1;
                Flush();
                Check(Get<TextBlock>("RawSelection").Text.Contains("01 90"));
                Shot("frames");
                Click("ApplyProject");
                Check(Get<TextBlock>("ProjectState").Text.Contains("泵站样机"));
                Click("Nav1");
                Shot("replay-frames");
                Click("Nav8");
                Click("DevicePanel");
                Shot("project");
                Get<ComboBox>("DecoderMode").SelectedIndex=0;
                Click("ApplyProject");
                Click("Nav0");
                Check(Get<TextBlock>("Source").Text.Contains("模拟"));
                Check(Get<ListBox>("Log").Items.Count>1);
                Click("Send");
            });
        }
        static void TestUiPreviewDoesNotApplyOrSend() {
            OnBench(delegate {
                Click("Nav8");
                Click("ProtocolPanel");
                Get<ComboBox>("DecoderMode").SelectedIndex=1;
                Get<TextBox>("SyncBytes").Text="??";
                Click("ApplyProject");
                Check(!Get<TextBlock>("ProjectState").Text.Contains("已启用"));
                Click("Nav0");
                Check(!Get<ListBox>("Log").Items.Cast<LogRow>().Any(r=>!r.Packet.Rx));
            });
        }
    }
}

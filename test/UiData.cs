using System;
using System.Linq;
using System.Windows.Controls;
namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiDataBytes() {
            OnBench(delegate {
                Click("Nav3");
                var input = Get<TextBox>("ByteInput");
                input.Text = "01 03 00 00 00 02";
                Eq("0BC4", Get<TextBlock>("CrcModbus").Text);
                Click("AppendCrc");
                Eq("01 03 00 00 00 02 C4 0B", input.Text);
                Eq("0000", Get<TextBlock>("CrcModbus").Text);
                Shot("bytes");
                Click("BytesToSend");
                Eq("01 03 00 00 00 02 C4 0B", Get<TextBox>("Outgoing").Text);
                Eq(1, Get<ComboBox>("SendType").SelectedIndex);
                Check(!Get<ListBox>("Log").Items.Cast<LogRow>().Any(r => !r.Rx));
                Click("Nav3");
                input.Text = "3F800000";
                Get<ComboBox>("Order").SelectedIndex = 0;
                Check(Get<TextBox>("Numbers").Text.Contains("float32"));
                Check(Get<TextBox>("Numbers").Text.Contains("1.0"));
                input.Text = "AB G1";
                Check(!Get<Button>("BytesToSend").IsEnabled);
                Check(!Get<Button>("AppendCrc").IsEnabled);
                Eq("", Get<TextBox>("ByteOutput").Text);
                Get<ComboBox>("InputKind").SelectedIndex = 1;
                input.Text = "123456789";
                Eq("4B37", Get<TextBlock>("CrcModbus").Text);
                Get<ComboBox>("InputKind").SelectedIndex = 2;
                input.Text = "MTIzNDU2Nzg5";
                Eq("4B37", Get<TextBlock>("CrcModbus").Text);
                Click("Theme");
                window.Width = 960; window.Height = 640;
                Shot("bytes-small");
            });
        }
        static void TestUiDataBits() {
            OnBench(delegate {
                Click("Nav4");
                var number = Get<TextBox>("Value");
                number.Text = "0xA5";
                Click("Bit7");
                Eq("0x00000025", number.Text);
                Get<TextBox>("BitHigh").Text = "6";
                Get<TextBox>("BitLow").Text = "4";
                Get<TextBox>("NewField").Text = "4";
                Click("SetField");
                Eq("0x00000045", number.Text);
                Check(Get<TextBox>("Snippet").Text.Contains("0x00000070"));
                Get<TextBox>("NewField").Text = "8";
                Check(!Get<Button>("SetField").IsEnabled);
                Eq("0x00000045", number.Text);
                number.Text = "0xA08045FF";
                Get<TextBox>("NewField").Text = "3";
                if (Environment.GetEnvironmentVariable("ZE_SHOTS") != null) {
                    System.IO.Directory.CreateDirectory("build/checks");
                    System.IO.File.WriteAllText("build/checks/snippet.c", Get<TextBox>("Snippet").Text +
                        "\nint main(void) {return ze_update_field(0xA08045FFu) != 0xA08045BFu;}\n");
                }
                Shot("bits");
                Click("Little");
                Eq("FF 45 80 A0", Get<TextBox>("ByteInput").Text);
                Click("Nav4");
                Get<ComboBox>("Width").SelectedIndex = 0;
                Check(!Get<Button>("Little").IsEnabled);
                number.Text = "0x7F";
                Click("Bit7");
                Eq("0xFF", number.Text);
                window.Width = 960; window.Height = 640;
                Shot("bits-small");
            });
        }
    }
}

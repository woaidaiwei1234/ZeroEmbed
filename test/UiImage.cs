using System;
using System.IO;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiRawImage() {
            OnBench(delegate {
                Click("Nav5");
                var path = Path.Combine(Path.GetTempPath(), "测试 Firmware " + Guid.NewGuid().ToString("N") + ".bin");
                try {
                    File.WriteAllBytes(path, Bytes.Text("123456789"));
                    typeof(Bench).GetMethod("LoadImageFile", System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic).Invoke(window, new object[] {path});
                    Await(() => Get<TextBlock>("ImageCrc").Text == "CBF43926");
                    var address = Get<TextBox>("BaseAddress");
                    address.Text = "0xFFFFFFFE";
                    Check(!Get<Button>("SaveBin").IsEnabled);
                    Click("ChangeBase");
                    Await(() => Get<Button>("ChangeBase").IsEnabled);
                    Check(!Get<Button>("SaveBin").IsEnabled);
                    Check(Get<TextBlock>("ImageNotice").Text.Contains("0xFFFFFFFF"), "missing address overflow diagnostic");
                    address.Text = "0x08000000";
                    Click("ChangeBase");
                    Await(() => Get<Button>("SaveBin").IsEnabled);
                    Check(Get<TextBox>("Dump").Text.StartsWith("08000000", StringComparison.Ordinal));
                    Eq("CBF43926", Get<TextBlock>("ImageCrc").Text);
                    Eq("123456789", File.ReadAllText(path));
                } finally { File.Delete(path); }
            });
        }
        static void TestUiImageInspect() {
            OnBench(delegate {
                Click("Nav5");
                Check(Get<TextBox>("Dump").Text.Contains("ZeroEmbed 1.0"));
                Check(Get<TextBox>("Dump").Text.Contains("-- --"));
                Eq("3A5BB5F0", Get<TextBlock>("ImageCrc").Text);
                Eq("03A4A7623BB5C2BFA79D699CE2C2DF333474DDDF50128C11AEC6F0224C217139", Get<TextBox>("Digest").Text);
                Shot("firmware");
                Get<ComboBox>("Fill").SelectedIndex = 1;
                Await(() => Get<TextBlock>("ImageCrc").Text == "F35E6BBD");
                var address = Get<TextBox>("Jump");
                address.Text = "0x08000120";
                Click("Go");
                Check(Get<TextBox>("Dump").Text.StartsWith("08000120", StringComparison.Ordinal));
                address.Text = "0";
                Click("Go");
                Check(Get<TextBlock>("ImageNotice").Text.Contains("地址"));
                Click("ImageSample");
                window.Width = 960;
                window.Height = 640;
                Shot("firmware-small");
            });
        }
    }
}

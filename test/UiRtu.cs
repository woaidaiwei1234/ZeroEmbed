using System.Windows.Controls;
namespace ZeroEmbed.Tests {
    static partial class Tests {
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

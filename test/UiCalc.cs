using System;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiCalc() {
            OnBench(delegate {
                Click("Nav6");
                var result = Get<TextBlock>("CalcValue");
                var details = Get<TextBlock>("CalcDetails");
                Check(details.Text.Contains("35999"));
                Check(details.Text.Contains("9000"));
                Get<TextBox>("Param1").Text = "0";
                Check(!Get<Button>("CopyCalc").IsEnabled);
                Check(!details.Text.Contains("35999"));
                Get<TextBox>("Param1").Text = "1000";
                Shot("calc");
                Click("Calc1");
                Check(details.Text.Contains("13"));
                Click("Calc2");
                Check(result.Text.Contains("2048"));
                Click("Calc3");
                Get<TextBox>("Param0").Text = "9";
                Get<TextBox>("Param1").Text = "2000";
                Get<TextBox>("Param2").Text = "1000";
                Eq("3 V", result.Text);
                Click("Calc4");
                Check(result.Text.Contains("150"));
                Click("Calc5");
                Check(result.Text.Contains("159.15"));
                Click("Calc6");
                Get<TextBox>("Param0").Text = "0x3C";
                Check(details.Text.Contains("0x78") && details.Text.Contains("0x79"));
                Get<TextBox>("Param0").Text = "0x80";
                Check(!Get<Button>("CopyCalc").IsEnabled);
                Click("Calc7");
                Near(25, double.Parse(result.Text.Split(' ')[0]));
                Click("Calc3");
                Shot("divider");
                window.Width = 960; window.Height = 640;
                Click("Calc0");
                Shot("calc-small");
            });
        }
    }
}

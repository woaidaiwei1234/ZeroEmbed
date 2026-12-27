using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        ComboBox wordWidth;
        TextBox word, fieldLow, fieldHigh, fieldValue, snippet;
        readonly Button[] bitButtons = new Button[32];
        readonly TextBlock[] bitLabels = new TextBlock[32];
        readonly StackPanel[] bitCells = new StackPanel[32];
        TextBlock wordStatus, fieldStatus, wordNetwork, wordNative;
        Button little, big, set, copySnippet, invertWord;
        uint currentValue;
        bool settingWord;
        int WidthBits { get { return new[] {8,16,32}[wordWidth.SelectedIndex]; } }
        string HexWord(uint value) { return "0x" + value.ToString("X" + (WidthBits / 4)); }

        FrameworkElement BitsView() {
            var top = U.Grid("a a a", "*");
            var input = U.Grid("*", "122 12 * 12 a");
            wordWidth = U.Choice(2, double.NaN, "8 位", "16 位", "32 位").Id("Width");
            word = U.Input("0x40021045").Id("Value");
            word.FontSize = 16;
            word.Height = 36;
            input.Put(wordWidth);
            input.Put(word, 0, 2);
            invertWord = U.Btn("按位取反", () => word.Text = HexWord(~currentValue & Bits.Mask(WidthBits - 1, 0)));
            input.Put(U.Line(invertWord, U.Btn("全部置零", () => word.Text = HexWord(0)).Space(8)), 0, 4);
            top.Put(input);
            wordStatus = U.Note("");
            top.Put(wordStatus.Space(0, 9), 1);
            var bits = new UniformGrid { Columns = 4 };
            UniformGrid group = null;
            for (int i = 31; i >= 0; --i) {
                if (i % 4 == 3) {
                    group = new UniformGrid { Columns = 4 };
                    bits.Children.Add(group.Space(4, 0, 4));
                }
                int position = i;
                bitLabels[i] = U.Text(i.ToString(), 13, "Muted", false, true);
                bitLabels[i].HorizontalAlignment = HorizontalAlignment.Center;
                bitButtons[i] = U.Btn("0", () => word.Text = HexWord(currentValue ^ (1u << position))).Id("Bit" + i);
                bitButtons[i].FontFamily = U.Mono;
                bitButtons[i].FontSize = 19;
                bitButtons[i].MinHeight = 41;
                bitButtons[i].Padding = new Thickness(0);
                bitButtons[i].Hint("切换 bit " + i + "    " + (1u << i).ToString("X8"));
                bitCells[i] = U.Stack(bitLabels[i].Space(0, 0, 0, 5), bitButtons[i]).Space(3, 14, 3);
                group.Children.Add(bitCells[i]);
            }
            top.Put(bits, 2);
            var lower = U.Grid("*", "1.1* 14 *");
            var field = U.Grid("a a a a", "*");
            field.Put(U.Text("修改位域", 16, "Ink", true));
            var selectors = U.Grid("*", "* 10 * 10 1.4* 10 a");
            fieldHigh = U.Input("7").Id("BitHigh");
            fieldLow = U.Input("4").Id("BitLow");
            fieldValue = U.Input("3").Id("NewField");
            selectors.Put(U.Field("高位", fieldHigh));
            selectors.Put(U.Field("低位", fieldLow), 0, 2);
            selectors.Put(U.Field("新字段值", fieldValue), 0, 4);
            set = U.Btn("应用", ApplyField, "main").Id("SetField");
            set.Height = 35;
            set.VerticalAlignment = VerticalAlignment.Bottom;
            selectors.Put(set, 0, 6);
            field.Put(selectors.Space(0, 14), 1);
            fieldStatus = U.Note("", "Accent");
            field.Put(fieldStatus.Space(0, 9), 2);
            snippet = U.Area("", true).Id("Snippet");
            snippet.MinHeight = 116;
            copySnippet = U.Btn("复制 C 代码", () => Copy(snippet.Text), "ghost", "copy");
            var preview = U.Grid("a a", "* a");
            preview.Put(U.Text("C99 位域更新函数", 12, "Muted"));
            preview.Put(copySnippet, 0, 1);
            preview.Put(snippet.Space(0, 5), 1, 0, 2);
            field.Put(preview.Space(0, 9), 3);
            lower.Put(U.Box(field, "Panel", 20));

            var bytes = U.Stack(U.Text("按线序查看", 16, "Ink", true),
                U.Note("显示当前值的实际字节顺序。点击下方按钮可继续换算和校验。").Space(0, 10));
            little = U.Btn("检查字节", () => InspectBytes(Bits.Wire(currentValue, WidthBits, true)), "ghost", "arrow").Id("Little");
            big = U.Btn("检查字节", () => InspectBytes(Bits.Wire(currentValue, WidthBits, false)), "ghost", "arrow").Id("Big");
            wordNetwork = U.Text("", 19, "Ink", true, true);
            wordNative = U.Text("", 19, "Ink", true, true);
            bytes.Children.Add(WireRow("大端序   MSB 先发", wordNetwork, big));
            bytes.Children.Add(WireRow("小端序   LSB 先发", wordNative, little));
            bytes.Children.Add(U.Note("位号下方高亮块表示 1。带颜色的位号属于所选位域。支持十进制、0x 和 0b 前缀。", "Muted", 12).Space(0, 17));
            lower.Put(U.Box(bytes, "Panel", 20), 0, 2);

            word.TextChanged += (s,e) => RefreshWord();
            wordWidth.SelectionChanged += (s,e) => RefreshWord();
            foreach (var b in new[] {fieldLow, fieldHigh, fieldValue})
                b.TextChanged += (s,e) => RefreshWord();
            RefreshWord();
            return U.Scroll(U.Stack(U.Box(top, "Panel", 20), lower.Space(0, 14)));
        }
        static Border WireRow(string label, TextBlock data, Button button) {
            var row = U.Grid("a a", "* a");
            row.Put(U.Text(label, 12, "Muted"));
            row.Put(data, 1);
            row.Put(button, 1, 1);
            return U.Box(row, "Field", 13, 6, false).Space(0, 14);
        }
        void SetRegister(int width, uint value) {
            Navigate(4);
            settingWord = true;
            wordWidth.SelectedIndex = width == 8 ? 0 : width == 16 ? 1 : 2;
            word.Text = HexWord(value);
            fieldLow.Text = "0";
            fieldHigh.Text = "3";
            fieldValue.Text = "0";
            settingWord = false;
            RefreshWord();
        }
        void ApplyField() {
            RunSafe(delegate {
                int hi = Calc.Int(fieldHigh.Text, 0, WidthBits - 1), lo = Calc.Int(fieldLow.Text, 0, WidthBits - 1);
                uint next = Bits.SetField(currentValue, hi, lo, Bits.Number(fieldValue.Text, 32));
                word.Text = HexWord(next);
            });
        }
        void RefreshWord() {
            if (settingWord) return;
            int width = WidthBits;
            bool valid = false;
            uint mask = 0;
            try {
                currentValue = Bits.Number(word.Text, width);
                wordStatus.Text = "十六进制   " + HexWord(currentValue) + "         无符号   " + currentValue +
                    "         有符号   " + Bits.Signed(currentValue, width);
                wordStatus.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                wordNetwork.Text = Bytes.Hex(Bits.Wire(currentValue, width, false));
                wordNative.Text = Bytes.Hex(Bits.Wire(currentValue, width, true));
                valid = true;
            } catch (FormatException ex) {
                wordStatus.Text = ex.Message;
                wordStatus.SetResourceReference(TextBlock.ForegroundProperty, "Error");
                wordNetwork.Text = wordNative.Text = "—";
            }
            little.IsEnabled = big.IsEnabled = invertWord.IsEnabled = valid;
            bool ok = false;
            try {
                if (!valid) throw new FormatException("请先修正当前值。");
                int hi = Calc.Int(fieldHigh.Text, 0, width - 1), lo = Calc.Int(fieldLow.Text, 0, width - 1);
                mask = Bits.Mask(hi, lo);
                uint v = Bits.Number(fieldValue.Text, 32);
                uint next = Bits.SetField(currentValue, hi, lo, v);
                fieldStatus.Text = "当前字段  " + ((currentValue & mask) >> lo) + "    掩码  " + HexWord(mask) + "    预览  " + HexWord(next);
                fieldStatus.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                snippet.Text = "#include <stdint.h>\r\nuint32_t ze_update_field(uint32_t reg) {\r\n" +
                    "    const uint32_t mask = " + HexWord(mask) + "u;\r\n    return (reg & ~mask) |\r\n           ((" +
                    v.ToString(CultureInfo.InvariantCulture) + "UL << " + lo + ") & mask);\r\n}";
                ok = true;
            } catch (FormatException ex) {
                fieldStatus.Text = ex.Message;
                fieldStatus.SetResourceReference(TextBlock.ForegroundProperty, "Error");
                snippet.Clear();
            }
            copySnippet.IsEnabled = ok;
            set.IsEnabled = ok;
            for (int i = 0; i < 32; ++i) {
                ((UIElement)bitCells[i].Parent).Visibility = i < width ? Visibility.Visible : Visibility.Collapsed;
                ((UniformGrid)((FrameworkElement)bitCells[i].Parent).Parent).Columns = width == 8 ? 2 : 4;
                bitLabels[i].SetResourceReference(TextBlock.ForegroundProperty, (mask & (1u << i)) != 0 ? "Accent" : "Muted");
                bool bit = (currentValue & (1u << i)) != 0;
                bitButtons[i].Content = !valid ? "–" : bit ? "1" : "0";
                bitButtons[i].SetResourceReference(BackgroundProperty, valid && bit ? "Action" : "Field");
                if (bit && valid) bitButtons[i].Foreground = System.Windows.Media.Brushes.White;
                else bitButtons[i].SetResourceReference(ForegroundProperty, "Ink");
                bitButtons[i].IsEnabled = valid;
            }
        }
    }
}

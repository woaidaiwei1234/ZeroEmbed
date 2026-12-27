using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        TextBox byteInput, byteOutput, numbers;
        TextBlock byteState;
        ComboBox inputKind, outputKind, order;
        Button appendCrc, bytesToSend, copyOutput, bytesToBits;
        TextBlock[] sums;
        byte[] activeBytes;
        string converted;
        bool settingInput;
        FrameworkElement BytesView() {
            var page = U.Grid("*", "1.12* 14 *");
            var form = U.Grid("a * a a 1 a * a", "*");
            var inputHead = U.Grid("*", "* a");
            inputKind = U.Choice(0, 115, "HEX", "UTF-8 文本", "Base64").Id("InputKind");
            inputHead.Put(U.Text("输入数据", 16, "Ink", true));
            inputHead.Put(inputKind, 0, 1);
            form.Put(inputHead);
            byteInput = U.Area("01 03 00 00 00 02", false, 196608).Id("ByteInput").Hint("HEX 接受连续字节、空格、逗号和 0x 前缀");
            byteInput.FontSize = 15;
            form.Put(byteInput.Space(0, 12), 1);
            byteState = U.Note("", "Muted", 12);
            form.Put(byteState.Space(0, 8), 2);
            appendCrc = U.Btn("追加 CRC16", AppendCrc, "std").Id("AppendCrc").Hint("追加 Modbus CRC，低字节在前");
            bytesToSend = U.Btn("填入发送框", () => Fill(Bytes.Hex(activeBytes), 1, 3), "main", "send").Id("BytesToSend");
            form.Put(U.Line(appendCrc, bytesToSend.Space(8),
                U.Btn("清空", () => byteInput.Clear(), "ghost").Space(6)).Space(0, 10, 0, 18), 3);
            form.Put(U.Rule(), 4);
            var outputHead = U.Grid("*", "* a");
            outputKind = U.Choice(3, 115, "HEX", "UTF-8 文本", "Base64", "C 数组").Id("OutputKind");
            outputHead.Put(U.Text("转换结果", 16, "Ink", true));
            outputHead.Put(outputKind, 0, 1);
            form.Put(outputHead.Space(0, 15, 0, 10), 5);
            byteOutput = U.Area("", true, 450000).Id("ByteOutput");
            form.Put(byteOutput, 6);
            copyOutput = U.Btn("复制结果", () => Copy(converted), "std", "copy");
            form.Put(U.Line(copyOutput, U.Btn("载入示例", () => InspectBytes(Bytes.ParseHex("01 03 00 00 00 02")), "ghost").Space(8)).Space(0, 12), 7);
            page.Put(U.Box(form, "Panel", 20));
            var right = U.Grid("a 14 *", "*");
            var results = U.Grid("a a a", "*");
            results.Put(U.Text("校验值", 16, "Ink", true));
            var table = new UniformGrid { Columns = 2 };
            string[] caption = { "CRC-16/MODBUS", "CRC-16/CCITT-FALSE", "CRC-16/XMODEM",
                "CRC-32/ISO-HDLC", "CRC-8/SMBUS", "CRC-8/MAXIM", "SUM8", "XOR8", "LRC8" };
            sums = new TextBlock[caption.Length];
            for (int i = 0; i < caption.Length; ++i) {
                int index = i;
                var pair = U.Grid("*", "* a");
                pair.Put(U.Text(caption[i], 12, "Muted").Hint(caption[i]));
                sums[i] = pair.Put(U.Text("—", 15, i == 0 ? "Accent" : "Ink", true, true).Space(4), 0, 1);
                if (i == 0) sums[i].Name = "CrcModbus";
                Button row = U.Btn("", () => { if (activeBytes != null) Copy(sums[index].Text); }, "ghost").Hint("复制 " + caption[i]);
                row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                row.Content = pair;
                row.Padding = new Thickness(4, 4, 4, 4);
                row.MinHeight = 30;
                table.Children.Add(row.Space(0, 1, i % 2 == 0 ? 9 : 0, 1));
            }
            results.Put(table.Space(0, 10), 1);
            results.Put(U.Note("点击数值可复制。计算包含输入区的全部字节。", "Muted", 12).Space(0, 8), 2);
            right.Put(U.Box(results, "Panel", 18));
            var decoderPanel = U.Grid("a * a", "*");
            order = U.Choice(0, 146, "大端  ABCD", "小端  DCBA", "交换字  CDAB", "交换字节  BADC").Id("Order");
            var numHead = U.Grid("*", "* a");
            numHead.Put(U.Text("数值解读", 16, "Ink", true));
            numHead.Put(order, 0, 1);
            decoderPanel.Put(numHead);
            numbers = U.Area("", true).Id("Numbers");
            decoderPanel.Put(numbers.Space(0, 11, 0, 12), 1);
            bytesToBits = U.Btn("在寄存器中查看", ToBits, "ghost", "chip").Id("ToBits");
            var numFoot = U.Grid("*", "* a");
            numFoot.Put(U.Text("取开头 1 / 2 / 4 字节", 12, "Muted"));
            numFoot.Put(bytesToBits, 0, 1);
            decoderPanel.Put(numFoot, 2);
            right.Put(U.Box(decoderPanel, "Panel", 18), 2);
            page.Put(right, 0, 2);
            byteInput.TextChanged += (s,e) => ReadInput();
            inputKind.SelectionChanged += (s,e) => ReadInput();
            outputKind.SelectionChanged += (s,e) => ConvertBytes();
            order.SelectionChanged += (s,e) => ShowNumbers();
            ReadInput();
            return page;
        }
        void InspectBytes(byte[] data) {
            if (data.Length == 0) { Notify("请先输入字节。", true); return; }
            Navigate(3);
            settingInput = true;
            inputKind.SelectedIndex = 0;
            byteInput.Text = Bytes.Hex(data);
            settingInput = false;
            ReadInput();
        }
        void AppendCrc() {
            if (activeBytes == null || activeBytes.Length > 65534) return;
            InspectBytes(Bytes.WithCrc(activeBytes));
        }
        void ReadInput() {
            if (settingInput) return;
            activeBytes = null;
            try {
                byte[] bytes = inputKind.SelectedIndex == 0 ? Bytes.ParseHex(byteInput.Text) :
                    inputKind.SelectedIndex == 1 ? Bytes.Text(byteInput.Text) : Convert.FromBase64String(byteInput.Text);
                if (bytes.Length < 1 || bytes.Length > 65536) throw new FormatException("输入 1 到 65,536 字节。");
                activeBytes = bytes;
                int mod = Bytes.Modbus(bytes);
                sums[0].Text = mod.ToString("X4");
                sums[1].Text = Bytes.Ccitt(bytes).ToString("X4");
                sums[2].Text = Bytes.Ccitt(bytes, 0).ToString("X4");
                sums[3].Text = Bytes.Crc32(bytes).ToString("X8");
                sums[4].Text = Bytes.Crc8(bytes).ToString("X2");
                sums[5].Text = Bytes.Maxim(bytes).ToString("X2");
                sums[6].Text = Bytes.Sum(bytes).ToString("X2");
                sums[7].Text = Bytes.Xor(bytes).ToString("X2");
                sums[8].Text = Bytes.Lrc(bytes).ToString("X2");
                byteState.Text = bytes.Length.ToString("N0") + " 字节    ·    " +
                    (mod == 0 && bytes.Length >= 4 ? "整段 Modbus CRC 余数为 0" :
                    "Modbus 尾码   " + (mod & 255).ToString("X2") + " " + (mod >> 8).ToString("X2"));
                byteState.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            } catch (Exception e) {
                byteState.Text = inputKind.SelectedIndex == 2 && byteInput.Text.Length != 0 ? "请检查 Base64 格式和长度。" : e.Message;
                byteState.SetResourceReference(TextBlock.ForegroundProperty, "Error");
                foreach (var t in sums) t.Text = "—";
            }
            appendCrc.IsEnabled = activeBytes != null && activeBytes.Length <= 65534;
            bytesToSend.IsEnabled = activeBytes != null;
            ConvertBytes();
            ShowNumbers();
        }
        void ConvertBytes() {
            converted = null;
            string preview = "";
            try {
                if (activeBytes != null) {
                    switch (outputKind.SelectedIndex) {
                        case 0: converted = Bytes.Hex(activeBytes); break;
                        case 1: converted = Bytes.Utf8(activeBytes); break;
                        case 2: converted = Convert.ToBase64String(activeBytes); break;
                        default:
                            var w = new StringWriter(CultureInfo.InvariantCulture);
                            Bytes.WriteArray(w, activeBytes, "payload");
                            converted = w.ToString();
                            break;
                    }
                    preview = converted.Length > 8192 ? converted.Substring(0, 8192) + "\n… 预览已截短，复制可获得完整结果。" : converted;
                    if (outputKind.SelectedIndex == 1 && converted.IndexOf('\0') >= 0) {
                        preview = preview.Replace("\0", "␀") + "\n含 NUL 字节，请使用 HEX 或 Base64 复制。";
                        converted = null;
                    }
                }
            } catch (DecoderFallbackException) { preview = "当前字节无法按 UTF-8 严格解码。"; }
            byteOutput.Text = preview;
            copyOutput.IsEnabled = converted != null;
        }
        uint ValueAt(int n) {
            string permutation = n == 4 ? new[] {"0123", "3210", "2301", "1032"}[order.SelectedIndex] :
                n == 2 && order.SelectedIndex % 2 != 0 ? "10" : "01";
            uint value = 0;
            for (int i = 0; i < n; ++i) value = (value << 8) | activeBytes[permutation[i] - '0'];
            return value;
        }
        void ShowNumbers() {
            bytesToBits.IsEnabled = activeBytes != null;
            if (activeBytes == null) { numbers.Clear(); return; }
            var display = new StringBuilder();
            foreach (int n in new[] { 1, 2, 4 }) {
                if (n > activeBytes.Length) break;
                uint value = ValueAt(n);
                display.AppendFormat(CultureInfo.InvariantCulture, "uint{0,-2}  {1,-12}  int{0,-2}  {2}\n", n * 8, value, Bits.Signed(value, n * 8));
                if (n == 4) {
                    float f = BitConverter.ToSingle(BitConverter.GetBytes(value), 0);
                    string text = f.ToString("R", CultureInfo.InvariantCulture);
                    if (!float.IsInfinity(f) && !float.IsNaN(f) && text.IndexOfAny(new[] {'.','e','E'}) < 0) text += ".0";
                    display.Append("float32 ").Append(text);
                }
            }
            numbers.Text = display.ToString().TrimEnd();
        }
        void ToBits() {
            int n = activeBytes.Length >= 4 ? 4 : activeBytes.Length >= 2 ? 2 : 1;
            SetRegister(n * 8, ValueAt(n));
        }
    }
}

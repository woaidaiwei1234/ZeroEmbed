using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        static readonly string[] CalcLabels = {"PWM 定时", "波特率", "ADC 换算", "电阻分压", "LED 限流", "RC 低通", "I²C 地址", "NTC 温度"};
        static readonly string[] CalcResultLabels = {"实际输出频率", "实际波特率", "最接近的转换码", "空载输出电压", "理论串联电阻", "截止频率", "7 位设备地址", "估计温度"};
        static readonly string[][] Fields = {
            new[] {"定时器时钟 (Hz)", "目标频率 (Hz)", "目标占空比 (%)"},
            new[] {"外设时钟 (Hz)", "目标波特率 (Bd)", "过采样倍数"},
            new[] {"输入电压 (V)", "参考电压 (V)", "ADC 位数", "反算用的 ADC 码"},
            new[] {"输入电压 (V)", "上臂 R1 (Ω)", "下臂 R2 (Ω)"},
            new[] {"供电电压 (V)", "LED 正向压降 (V)", "目标电流 (mA)"},
            new[] {"串联电阻 R (Ω)", "对地电容 C (μF)"},
            new[] {"7 位地址（如 0x3C）"},
            new[] {"当前阻值 (Ω)", "25 °C 标称阻值 (Ω)", "B 值 (K)"}
        };
        static readonly string[] Defaults = {
            "72000000 1000 25", "24000000 115200 16", "1.65 3.3 12 2048", "5 10000 20000",
            "5 2 20", "1000 1", "0x3C", "10000 10000 3950"
        };
        static readonly string[] Formulae = {
            "f = TIM_CLK / ((PSC + 1) × (ARR + 1))\n占空比 = CCR / (ARR + 1)",
            "baud = clock / (oversample × divider)",
            "码值 ≈ Vin / Vref × (2ⁿ − 1)",
            "Vout = Vin × R2 / (R1 + R2)",
            "R = (Vcc − Vf) / I",
            "fc = 1 / (2πRC)       τ = RC",
            "写字节 = 地址 << 1      读字节 = 写字节 | 1",
            "1/T = 1/298.15 + ln(R/R₂₅) / B"
        };
        static readonly string[] Assumptions = {
            "假设边沿对齐、向上计数，PSC 和 ARR 均为 16 位。相同误差时优先选择较大的 ARR。请核对总线倍频与输出极性。",
            "按整数分频模型试算。如果硬件使用分数分频器，请按对应手册计算。8N1 吞吐按每字节 10 位估计。",
            "按单极性、端点线性模型四舍五入，未计入失调、噪声与参考电压误差。反算使用独立的 ADC 码输入。",
            "假定输出不带负载。下游输入阻抗、采样电容和电阻容差都会影响实际电压。",
            "按固定正向压降估算。选型时请核对器件极限、电源偏差及电阻功耗余量。",
            "一阶无源低通，假设信号源内阻为零，输出不带负载。电容按微法输入。",
            "适用于 7 位寻址。首字节最低位为读写位。部分库会自行移位，请核对接口需要哪种地址。",
            "使用单一 B 参数近似，忽略自热。宽温区请使用该器件的阻温表及标定参数。"
        };
        readonly string[][] calcValues = Defaults.Select(s => s.Split(' ')).ToArray();
        readonly Button[] calcTabs = new Button[8];
        readonly TextBox[] parameters = new TextBox[4];
        StackPanel parametersPanel;
        TextBlock calcHeading, answerLabel, mainValue, calcDetails, expression, caution;
        Button copyCalc;
        InstrumentSketch sketch;
        int sheet;

        FrameworkElement CalcView() {
            var page = U.Grid("a 14 *", "*");
            var tabsRow = new UniformGrid { Rows = 1 };
            for (int i = 0; i < calcTabs.Length; ++i) {
                int index = i;
                var b = U.Btn(CalcLabels[i], () => ShowSheet(index), "ghost").Id("Calc" + i);
                b.Height = 38;
                b.Padding = new Thickness(3);
                calcTabs[i] = b;
                tabsRow.Children.Add(b.Space(2, 0, 2));
            }
            page.Put(U.Box(tabsRow, "Panel", 6));
            var split = page.Put(U.Grid("*", ".85* 14 1.3*"), 2);
            calcHeading = U.Text("", 18, "Ink", true);
            parametersPanel = U.Stack();
            var titleRow = U.Grid("*", "* a");
            titleRow.Put(calcHeading);
            titleRow.Put(U.Btn("恢复示例", () => { calcValues[sheet] = Defaults[sheet].Split(' '); ShowSheet(sheet); }, "ghost", "refresh"), 0, 1);
            caution = U.Note("");
            var left = U.Stack(titleRow, parametersPanel.Space(0, 15), U.Rule().Space(0, 22, 0, 15), caution);
            split.Put(U.Box(U.Scroll(left), "Panel", 22));
            answerLabel = U.Text("", 14, "#B8D3DC");
            mainValue = U.Text("", 34, "#66E6C5", true, true).Id("CalcValue");
            sketch = new InstrumentSketch { Height = 140 };
            var board = U.Box(U.Stack(answerLabel, mainValue.Space(0, 6), sketch.Space(0, 5)), "#0D2232", 21, 10, false);
            calcDetails = U.Note("", "Ink", 15).Id("CalcDetails");
            var row = U.Grid("*", "* a");
            row.Put(U.Text("换算明细", 16, "Ink", true));
            copyCalc = U.Btn("复制结果", CopyCalculation, "ghost", "copy").Id("CopyCalc");
            row.Put(copyCalc, 0, 1);
            expression = U.Note("", "Muted", 14);
            split.Put(U.Scroll(U.Stack(board, U.Box(U.Stack(row, calcDetails.Space(0, 9),
                U.Rule().Space(0, 17, 0, 14), expression), "Panel", 19).Space(0, 14))), 0, 2);
            ShowSheet(0);
            return page;
        }
        void ShowSheet(int index) {
            sheet = index;
            for (int i = 0; i < calcTabs.Length; ++i) {
                calcTabs[i].SetResourceReference(BackgroundProperty, i == index ? "Tint" : "Panel");
                calcTabs[i].SetResourceReference(ForegroundProperty, i == index ? "Accent" : "Muted");
                calcTabs[i].FontWeight = i == index ? FontWeights.SemiBold : FontWeights.Normal;
            }
            parametersPanel.Children.Clear();
            calcHeading.Text = CalcLabels[index];
            answerLabel.Text = CalcResultLabels[index];
            expression.Text = Formulae[index];
            caution.Text = Assumptions[index];
            for (int i = 0; i < Fields[index].Length; ++i) {
                int k = i;
                parameters[i] = U.Input(calcValues[index][i], true, 40).Id("Param" + i);
                parameters[i].FontSize = 16;
                parameters[i].Height = 39;
                parameters[i].TextChanged += (s,e) => { calcValues[index][k] = parameters[k].Text; Calculate(); };
                parametersPanel.Children.Add(U.Field(Fields[index][i], parameters[i]).Space(0, i == 0 ? 0 : 16));
            }
            Calculate();
        }
        static string N(double x) {
            return x.ToString(Math.Abs(x) >= 1e8 || (x != 0 && Math.Abs(x) < .00001) ?
                "0.#####E+0" : "0.######", CultureInfo.InvariantCulture);
        }
        void Calculate() {
            string[] s = calcValues[sheet];
            try {
                double a = sheet == 6 ? Calc.Int(s[0], 0, 127) : Calc.Number(s[0]);
                double b = s.Length > 1 ? Calc.Number(s[1]) : 0;
                double c = s.Length > 2 ? Calc.Number(s[2]) : 0;
                string value, detail;
                double ratio = .5;
                switch (sheet) {
                    case 0:
                        TimerChoice t = Calc.Timer(a, b, c);
                        value = N(t.Frequency) + " Hz";
                        ratio = t.Duty / 100;
                        detail = "PSC = " + t.Psc + "        ARR = " + t.Arr + "        CCR = " + t.Ccr +
                            "\n实际占空比    " + N(t.Duty) + " %\n频率偏差    " + N((t.Frequency / b - 1) * 100) + " %";
                        if (t.Ccr > 65535) detail += "\nCCR 超过 16 位，满占空比请改用强制有效电平。";
                        break;
                    case 1:
                        int divider = Calc.Baud(a, b, Calc.Int(s[2], 1, 256));
                        double rate = a / (c * divider);
                        value = N(rate) + " Bd";
                        detail = "整数分频系数    " + divider + "\n波特率偏差    " + N((rate / b - 1) * 100) +
                            " %\n单比特时长    " + N(1e6 / rate) + " μs\n8N1 理论吞吐    " + N(rate / 10) + " B/s";
                        break;
                    case 2:
                        int n = Calc.Int(s[2], 1, 24);
                        int code = Calc.Code(a, b, n);
                        double volts = Calc.Volts(Calc.Int(s[3], 0, (1 << n) - 1), b, n);
                        ratio = a / b;
                        value = code + "   /   0x" + code.ToString("X");
                        detail = "满量程码    " + ((1 << n) - 1) + "\n每码电压    " + N(1000 * b / ((1 << n) - 1)) +
                            " mV\n反算  " + s[3] + "    →    " + N(volts) + " V";
                        break;
                    case 3:
                        double v = Calc.Divider(a, b, c);
                        ratio = v / a;
                        value = N(v) + " V";
                        detail = "分压比    " + N(100 * ratio) + " %\n支路电流    " + N(a * 1000 / (b + c)) +
                            " mA\n等效输出电阻    " + N(b * c / (b + c)) + " Ω";
                        break;
                    case 4:
                        value = N(Calc.Led(a, b, c)) + " Ω";
                        detail = "电阻压降    " + N(a - b) + " V\n电阻耗散    " + N((a - b) * c) + " mW\nLED 输入功率    " + N(b * c) + " mW";
                        break;
                    case 5:
                        value = N(Calc.Cutoff(a, b)) + " Hz";
                        detail = "时间常数    " + N(a * b / 1000) + " ms\n达到约 99.3% 的时间（5τ）    " + N(5 * a * b / 1000) + " ms";
                        break;
                    case 6:
                        int addr = (int)a;
                        ratio = addr;
                        value = "0x" + addr.ToString("X2");
                        detail = "写地址字节    0x" + Calc.I2c(addr, false).ToString("X2") + "\n读地址字节    0x" +
                            Calc.I2c(addr, true).ToString("X2") + "\n7 位二进制    " + Convert.ToString(addr, 2).PadLeft(7, '0');
                        if (addr < 8 || addr > 119) detail += "\n此地址在保留范围内，请核对总线规范。";
                        break;
                    default:
                        double temp = Calc.Ntc(a, b, c);
                        value = N(temp) + " °C";
                        detail = "绝对温度    " + N(temp + 273.15) + " K\n阻值比 R / R25    " + N(a / b);
                        break;
                }
                sketch.Set(sheet, ratio);
                mainValue.Text = value;
                mainValue.ToolTip = value;
                calcDetails.Text = detail;
                calcDetails.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
                copyCalc.IsEnabled = true;
            } catch (FormatException e) {
                mainValue.Text = "—";
                mainValue.ToolTip = null;
                calcDetails.Text = e.Message;
                calcDetails.SetResourceReference(TextBlock.ForegroundProperty, "Error");
                sketch.Set(-1, 0);
                copyCalc.IsEnabled = false;
            }
        }
        void CopyCalculation() {
            string text = calcHeading.Text + "\r\n";
            for (int i = 0; i < Fields[sheet].Length; ++i)
                text += Fields[sheet][i] + "    " + calcValues[sheet][i] + "\r\n";
            Copy(text + answerLabel.Text + "    " + mainValue.Text + "\r\n" + calcDetails.Text + "\r\n" + expression.Text);
        }
    }
}

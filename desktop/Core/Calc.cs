using System;
using System.Globalization;

namespace ZeroEmbed {
    internal sealed class TimerChoice {
        public int Psc, Arr, Ccr;
        public double Frequency, Duty;
    }

    internal static class Calc {
        public static int Int(string text, int min, int max) {
            uint value = Bits.Number(text, 32);
            if (value < min || value > max) throw new FormatException("请输入 " + min + " 到 " + max + " 之间的整数。");
            return (int)value;
        }
        public static double Number(string text) {
            double x;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                double.IsNaN(x) || double.IsInfinity(x) || Math.Abs(x) > 1e15 || (x != 0 && Math.Abs(x) < 1e-15))
                throw new FormatException("请输入有效数值，使用小数点，支持科学计数法。");
            return x;
        }
        static void Positive(params double[] values) {
            foreach (double v in values)
                if (!(v >= 1e-15 && v <= 1e15)) throw new FormatException("参数应为正数，并在有效范围内。");
        }

        // Edge-aligned PWM. For each prescaler, the best period lies on either
        // side of the ideal fractional count. Prefer higher duty resolution on ties.
        public static TimerChoice Timer(double clock, double target, double duty) {
            Positive(clock, target);
            if (!(duty >= 0 && duty <= 100)) throw new FormatException("占空比应在 0 到 100% 之间。");
            double cycles = clock / target;
            if (cycles < 2 || cycles > 65536.0 * 65536.0)
                throw new FormatException("两个 16 位分频器无法产生该频率，周期至少需 2 个计数。");
            var best = new TimerChoice();
            double error = double.MaxValue;
            for (int p = 1; p <= 65536; p++) {
                int start = (int)Math.Max(2, Math.Min(65536, Math.Floor(cycles / p)));
                for (int q = start; q <= Math.Min(start + 1, 65536); q++) {
                    double actual = clock / ((double)p * q);
                    double diff = Math.Abs(target - actual);
                    if (diff >= error) continue;
                    best.Psc = p - 1;
                    best.Arr = q - 1;
                    best.Ccr = (int)Math.Round(q * duty / 100.0, MidpointRounding.AwayFromZero);
                    best.Duty = 100.0 * best.Ccr / q;
                    best.Frequency = actual;
                    error = diff;
                }
                if (error == 0 || cycles / p <= 2) break;
            }
            return best;
        }

        public static int Baud(double clock, double target, int oversample) {
            Positive(clock, target, oversample);
            double ideal = clock / (target * oversample);
            if (ideal < 1 || ideal > 65535) throw new FormatException("分频系数超出 1 到 65535。");
            int lo = (int)ideal, hi = (int)Math.Ceiling(ideal);
            return Math.Abs(ideal / hi - 1) < Math.Abs(ideal / lo - 1) ? hi : lo;
        }
        public static double Divider(double vin, double top, double bottom) {
            Positive(vin, top, bottom);
            return vin * bottom / (top + bottom);
        }
        public static double Led(double supply, double vf, double milliamp) {
            Positive(supply, vf, milliamp);
            if (vf >= supply) throw new FormatException("电源电压需高于正向压降。");
            return (supply - vf) * 1000.0 / milliamp;
        }
        public static double Cutoff(double ohms, double microfarad) {
            Positive(ohms, microfarad);
            return 1e6 / (2 * Math.PI * ohms * microfarad);
        }
        public static int I2c(int address, bool read) {
            if (address < 0 || address > 127) throw new FormatException("请输入 7 位地址，范围为 0x00 到 0x7F。");
            return (address << 1) | (read ? 1 : 0);
        }
        public static double Ntc(double resistance, double r25, double beta) {
            Positive(resistance, r25, beta);
            double reciprocal = 1.0 / 298.15 + Math.Log(resistance / r25) / beta;
            if (reciprocal <= 0) throw new FormatException("参数无法得到有效的绝对温度。");
            return 1.0 / reciprocal - 273.15;
        }
        static int FullScale(double vref, int n) {
            Positive(vref);
            if (n < 1 || n > 24) throw new FormatException("ADC 位数应在 1 到 24 之间。");
            return (1 << n) - 1;
        }
        public static int Code(double voltage, double vref, int n) {
            int max = FullScale(vref, n);
            if (!(voltage >= 0 && voltage <= vref)) throw new FormatException("输入电压需在 0 和参考电压之间。");
            return (int)Math.Round(voltage / vref * max, MidpointRounding.AwayFromZero);
        }
        public static double Volts(int code, double vref, int n) {
            int max = FullScale(vref, n);
            if (code < 0 || code > max) throw new FormatException("转换码应在 0 到 " + max + " 之间。");
            return code * vref / max;
        }
    }
}

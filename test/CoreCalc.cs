using System;
using System.IO;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestTimerBestFit() {
            var t = Calc.Timer(72000000, 1000, 25);
            Eq(1, t.Psc);
            Eq(35999, t.Arr);
            Eq(9000, t.Ccr);
            Near(1000, t.Frequency);
            Near(25, t.Duty);
            var tiny = Calc.Timer(8000000, 4000000, 0);
            Eq(0, tiny.Psc);
            Eq(1, tiny.Arr);
            Eq(0, tiny.Ccr);
            var last = Calc.Timer(65536, 1, 100);
            Eq(65535, last.Arr);
            Eq(65536, last.Ccr);
            var edge = Calc.Timer(1000, 410, 50);
            Near(1000.0 / 3, edge.Frequency);
            Eq(2, edge.Ccr);
            Reject(() => Calc.Timer(0, 10, 20));
            Reject(() => Calc.Timer(120000000, 0.000001, 80));
            Reject(() => Calc.Timer(8, 6, 50));
            Reject(() => Calc.Timer(8, 1, 101));
            Reject(() => Calc.Timer(double.NaN, 1, 0));
        }
        static void TestElectrical() {
            Near(3, Calc.Divider(9, 2000, 1000));
            Near(150, Calc.Led(5, 2, 20));
            Near(159.154943091895, Calc.Cutoff(1000, 1));
            Eq(2048, Calc.Code(1.65, 3.3, 12));
            Eq(4095, Calc.Code(3.3, 3.3, 12));
            Near(1.65, Calc.Volts(2047, 3.3, 12), 0.001);
            Near(3.3, Calc.Volts(4095, 3.3, 12));
            Near(0, Calc.Volts(0, 3.3, 12));
            Reject(() => Calc.Divider(5, 0, 1000));
            Reject(() => Calc.Led(2, 3, 10));
            Reject(() => Calc.Led(2, 1, 0));
            Reject(() => Calc.Cutoff(1000, -1));
            Reject(() => Calc.Code(5, 3.3, 12));
            Reject(() => Calc.Volts(4096, 3.3, 12));
            Reject(() => Calc.Code(0, 0, 12));
            Reject(() => Calc.Code(2, 3.3, 32));
        }
        static void TestBaud() {
            Eq(1, Calc.Baud(1843200, 115200, 16));
            Eq(13, Calc.Baud(24000000, 115200, 16));
            Reject(() => Calc.Baud(1000000, 115200, 16));
            Reject(() => Calc.Baud(8000000, 0, 16));
        }
        static void TestI2cAndThermistor() {
            Eq(0xD0, Calc.I2c(0x68, false));
            Eq(0xD1, Calc.I2c(0x68, true));
            Reject(() => Calc.I2c(0x88, false));
            Near(25, Calc.Ntc(10000, 10000, 3950));
            Near(10.176512387, Calc.Ntc(20000, 10000, 3950));
            Reject(() => Calc.Ntc(0, 10000, 3950));
            Reject(() => Calc.Ntc(5000, 10000, 0));
            Reject(() => Calc.Ntc(1, 1e9, 1));
        }
        static void TestCOutput() {
            var writer = new StringWriter();
            Bytes.WriteArray(writer, H("00 01 80 FE FF"), "payload");
            string header = writer.ToString();
            Check(header.Contains("static const unsigned char payload[]"));
            Check(header.Contains("0x00, 0x01, 0x80, 0xFE, 0xFF"));
            Check(header.Trim().EndsWith("};", StringComparison.Ordinal));
            Reject(() => Bytes.WriteArray(writer, H(""), "payload"));
            Reject(() => Bytes.WriteArray(writer, H("11"), "bad name"));
        }
    }
}

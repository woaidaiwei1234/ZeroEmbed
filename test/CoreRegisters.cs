using System;
using System.IO;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestRegisterWordOrders() {
            var data = H("01 23 45 67");
            Eq(0x01234567u, Bytes.Number(data, 4, 0));
            Eq(0x67452301u, Bytes.Number(data, 4, 1));
            Eq(0x45670123u, Bytes.Number(data, 4, 2));
            Eq(0x23016745u, Bytes.Number(data, 4, 3));
            Eq(0x0123u, Bytes.Number(data, 2, 2));
            Eq(0x2301u, Bytes.Number(data, 2, 3));
            Reject(() => Bytes.Number(data, 3, 0));
            Reject(() => Bytes.Number(data, 4, 4));
            var readings = new RegisterHistory(Rtu.Request(1, 3, 20, 5));
            readings.Append(100, new[] {0x3f80, 0, 0xffff, 0xffff, 0x8000});
            var raw = readings.Rows(RegisterFormat.Int16, 0);
            Eq(5, raw.Length);
            Eq("-32768", raw[4].Value);
            Eq("20", raw[0].Address);
            var pair = readings.Rows(RegisterFormat.Int32, 0);
            Eq(3, pair.Length);
            Eq("-1", pair[1].Value);
            Eq("24", pair[2].Address);
            Eq("未配对", pair[2].Value);
            Eq("4294967295", readings.Rows(RegisterFormat.UInt32, 0)[1].Value);
            var f = readings.Rows(RegisterFormat.Float32, 0);
            Eq("1", f[0].Value);
            Check(double.IsNaN(f[1].Numeric));
            readings.Append(200, new[] {0, 0x3f80, 0xffff, 0xffff, 0x8000});
            var swapped = readings.Rows(RegisterFormat.Float32, 2);
            Eq("1", swapped[0].Value);
            Check(swapped[0].Changed && !swapped[1].Changed);
            Eq(0, readings.Trend(1, RegisterFormat.Float32, 2).Length);
            Eq(1.0, readings.Trend(0, RegisterFormat.Float32, 2).Last().Values[0]);
            Eq(0, readings.Trend(2, RegisterFormat.UInt32, 0).Length);
            Reject(() => readings.Append(300, new[] {1, 2}));
        }
        static void TestRegisterHistory() {
            var history = new RegisterHistory(Rtu.Request(1, 1, 50, 2));
            for (int i = 0; i < 150; ++i) history.Append(i, new[] { i % 2, 0 });
            var rows = history.Rows(RegisterFormat.Float32, 0);
            Eq(2, rows.Length);
            Eq("1", rows[0].Value);
            Eq("0", rows[0].Previous);
            Eq("50", rows[0].Address);
            Check(rows[0].Changed && !rows[1].Changed);
            var trend = history.Trend(0, RegisterFormat.UInt16, 0);
            Eq(120, trend.Length);
            Eq(30L, trend.First().Ms);
            var writer = new StringWriter();
            history.WriteCsv(writer);
            var lines = writer.ToString().Trim().Replace("\r", "").Split('\n');
            Eq(121, lines.Length);
            Eq("ms,B50,B51", lines[0]);
            Eq("149,1,0", lines.Last());
        }
    }
}

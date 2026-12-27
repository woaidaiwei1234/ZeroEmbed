using System;
using System.IO;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestTelemetryFieldSpacing() {
            var data = new Telemetry();
            string[] rows = {
                "温度 : 21.5\tRPM= 1200", "温度:\t-3.1  RPM = 900",
                "温度 = 11; RPM: 0", "温度: -1.2e+1 , RPM : 100"
            };
            for (int i = 0; i < rows.Length; ++i)
                foreach (byte one in Bytes.Text(rows[i] + "\r\n")) data.Feed(40 * i, new[] { one });
            Eq(4, data.Count);
            Eq(0L, data.Skipped);
            Eq("温度", data.Names[0]);
            Eq("RPM", data.Names[1]);
            Near(-12, data.Snapshot()[3].Values[0]);
            data.Feed(200, Bytes.Text("温度 = 1 RPM: \n温度:2,3\n1;2,3\n1;;3\n温度= 4 温度=5\nOK 4\n"));
            Eq(6L, data.Skipped);
            Eq(4, data.Count);
            data.Feed(240, Bytes.Text("1.1;2;3\n"));
            Eq(1, data.Count);
            Eq(3, data.Names.Length);
            Near(1.1, data.Snapshot()[0].Values[0]);
        }
        static void TestTelemetrySplitUtf8() {
            var plot = new Telemetry();
            byte[] input = Bytes.Text("温度:24.5,电流=-1e-2\r\n温度:25,电流=+8\n");
            foreach (byte b in input) plot.Feed(30, new[] { b });
            Eq(2, plot.Count);
            Eq("温度", plot.Names[0]);
            Eq("电流", plot.Names[1]);
            Near(-0.01, plot.Snapshot()[0].Values[1]);
            Near(25, plot.Snapshot()[1].Values[0]);
            Eq(30L, plot.Snapshot()[1].Ms);
        }
        static void TestTelemetryNoise() {
            var plot = new Telemetry();
            plot.Feed(0, Bytes.Text("0,1,-2.5\r\n12.50  2  30\nPONG\nNaN,2,6\n+Infinity,0,0\n"));
            plot.Feed(1, Bytes.Text("1,,2\n123,4,\nA0:2,4\n1,2,3,4,5,6,7,8,9\n"));
            plot.Feed(2, Bytes.Text(new string('0', 1100) + "4,5,6\n"));
            plot.Feed(3, H("FF3030300A"));
            plot.Feed(4, Bytes.Text("1,"));
            Eq(2, plot.Count);
            plot.Feed(5, Bytes.Text("2,3\n"));
            Eq(3, plot.Count);
            Eq("CH3", plot.Names[2]);
            Near(3, plot.Snapshot()[2].Values[2]);
            plot.Feed(10, Bytes.Text("3.14\n"));
            Eq(1, plot.Count);
            Eq(1, plot.Names.Length);
            plot.Clear();
            Eq(0, plot.Count);
        }
        static void TestBoundedHistory() {
            var log = new Capture();
            var plot = new Telemetry();
            byte[] data = Bytes.Text("12,13\n");
            for (int i = 0; i < 31000; i++) {
                log.Add(new Packet(i, true, data));
                plot.Feed(i, data);
            }
            Eq(12000, log.Count);
            Eq(19000L, log.Dropped);
            Eq(19000L, log.Snapshot()[0].Ms);
            Eq(30000, plot.Count);
            Eq(1000L, plot.Snapshot()[0].Ms);
            log.Clear();
            Eq(0, log.Count);
            Eq(0L, log.Dropped);
            for (int i = 0; i < 100; ++i) log.Add(new Packet(i, true, new byte[65536]));
            Eq(64, log.Count);
        }
        static void TestCaptureLossless() {
            var packets = new[] {
                new Packet(100, true, H("FF00AA")),
                new Packet(138, false, Bytes.Text("PING\n")),
                new Packet(138, true, Bytes.Text("\n123,2\n")) };
            var w = new StringWriter();
            Capture.Write(w, packets);
            Packet[] back = Capture.Read(new StringReader(w.ToString()));
            Eq(3, back.Length);
            Eq("FF 00 AA", Bytes.Hex(back[0].Data));
            Eq("PING\n", Bytes.Utf8(back[1].Data));
            Eq(138L, back[2].Ms);
            Check(!back[1].Rx && back[2].Rx);
            var player = new Playback(back);
            Eq(38L, player.Duration);
            Eq(1, player.Through(0));
            Eq(1, player.Through(37));
            Eq(3, player.Through(38));
            Eq(1, player.Through(20));
            Eq(1, player.PlotThrough(3).Count);
            var noisy = new Telemetry();
            noisy.Feed(0, H("FF00AA"));
            noisy.Feed(1, Bytes.Text("123,2\n"));
            Eq(0, noisy.Count);
        }
        static void TestInvalidCapture() {
            string head = "ZeroEmbed/1\n";
            Reject(() => Capture.Read(new StringReader("unknown\n")));
            Reject(() => Capture.Read(new StringReader(head)));
            Reject(() => Capture.Read(new StringReader(head + "0\tTX\tAA==\n-1\tRX\tAA==\n")));
            Reject(() => Capture.Read(new StringReader(head + "2\tTX\tAA==\n1\tRX\tAA==\n")));
            Reject(() => Capture.Read(new StringReader(head + "1\tXX\tAA==\n")));
            Reject(() => Capture.Read(new StringReader(head + "1\tRX\t!!!\n")));
            Reject(() => Capture.Read(new StringReader(head + "1\tRX\t\n")));
            Reject(() => Capture.Read(new StringReader(head + "0\tRX\t" + new string('A', 100000))));
        }
        static void TestCsvExport() {
            var plot = new Telemetry();
            plot.Feed(500, Bytes.Text("1.25,0.5\n"));
            plot.Feed(580, Bytes.Text("1.50,0.1\n"));
            var writer = new StringWriter();
            Telemetry.WriteCsv(writer, plot.Snapshot());
            Eq("ms,CH1,CH2\n500,1.25,0.5\n580,1.5,0.1\n", writer.ToString().Replace("\r", ""));
        }
        static void TestDemo() {
            var demo = new Demo();
            Eq("PONG\n", Bytes.Utf8(demo.Receive(Bytes.Text("PING\r\n"))));
            Eq(0, demo.Receive(Bytes.Text("IN")).Length);
            Eq("ZeroEmbed 1.0\n", Bytes.Utf8(demo.Receive(Bytes.Text("FO\n"))));
            Eq("ERR RATE\n", Bytes.Utf8(demo.Receive(Bytes.Text("RATE 1\n"))));
            Eq("OK RATE\n", Bytes.Utf8(demo.Receive(Bytes.Text("RATE 20\n"))));
            Eq(20, demo.Period);
            var plot = new Telemetry();
            plot.Feed(40, demo.Tick(40));
            Eq(3, plot.Names.Length);
            Eq("OK STOP\n", Bytes.Utf8(demo.Receive(Bytes.Text("STOP\n"))));
            Check(demo.Tick(80) == null);
            var request = Rtu.Request(1, 3, 3, 2);
            Check(Rtu.Decode(request, demo.Receive(request)).Values.SequenceEqual(new[] {20, 0}));
            var bad = H("010300000002FEFE");
            Eq(0, demo.Receive(bad).Length);
            Eq("OK START\n", Bytes.Utf8(demo.Receive(Bytes.Text("START\n"))));
            Check(demo.Tick(120) != null);
            Eq(2, Rtu.Decode(Rtu.Request(1, 3, 4, 2), demo.Receive(Rtu.Request(1, 3, 4, 2))).Error);
        }
    }
}

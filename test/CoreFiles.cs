using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestBundledFixtures() {
            var session = CaptureFile.Open("samples/bench.zcap");
            Eq("demo", session.Source);
            var replay = new Playback(session.Records);
            var plot = replay.PlotThrough(session.Records.Length);
            Eq(201, plot.Count);
            Eq(3, plot.Names.Length);
            using (var f = System.IO.File.OpenText("samples/node.zecmd")) {
                var commands = CommandBook.Read(f);
                Eq(6, commands.Items.Count);
                Eq(1, commands.Items[5].Kind);
                Rtu.Validate(Bytes.ParseHex(commands.Items[5].Text));
                var response = session.Records[session.Records.Length - 1];
                Check(response.Rx);
                Eq(5, Rtu.Decode(Bytes.ParseHex(commands.Items[5].Text), response.Data).Values.Length);
            }
        }
        static void TestCaptureOriginAndBinary() {
            var packets = new[] { new Packet(5, true, H("00FF")), new Packet(7, false, H("82")),
                new Packet(10, true, H("0D0A80")) };
            var log = new CaptureFile(packets, "demo");
            var writer = new StringWriter();
            log.Write(writer);
            var parsed = CaptureFile.Parse(new StringReader(writer.ToString()));
            Eq("demo", parsed.Source);
            Eq(3, parsed.Records.Length);
            Eq("00 FF 0D 0A 80", Bytes.Hex(parsed.Bytes(true)));
            Eq("82", Bytes.Hex(parsed.Bytes(false)));
            Eq("unknown", CaptureFile.Parse(new StringReader("ZeroEmbed/1\n1\tRX\tAA==\n")).Source);
            Reject(() => CaptureFile.Parse(new StringReader("ZeroEmbed/1\tbad\n1\tRX\tAA==\n")));
            Reject(() => new CaptureFile(new[] { packets[0] }, "demo").Bytes(false));
            var human = new StringWriter();
            parsed.WriteLog(human);
            Check(human.ToString().Contains("00:00:00.005  RX  00 FF"));
            Check(human.ToString().Contains("00:00:00.007  TX  82"));
        }
        static void TestNamedPlotExport() {
            var data = new Telemetry();
            data.Feed(250, Bytes.Text("温度:12.5,CH_B:60\n"));
            var writer = new StringWriter();
            Telemetry.WriteCsv(writer, data.Snapshot(), data.Names);
            Check(writer.ToString().StartsWith("ms,温度,CH_B", StringComparison.Ordinal));
            writer.GetStringBuilder().Clear();
            Telemetry.WriteCsv(writer, data.Snapshot(), new[] {"-1", "=1+2"});
            Check(writer.ToString().StartsWith("ms,CH1,CH2", StringComparison.Ordinal));
        }
        static void TestCommandLibrary() {
            var book = new CommandBook();
            book.Add("速率", "RATE 40", 0, 1);
            book.Add("读状态", "01 03 00 00 00 02 C4 0B", 1, 3);
            Reject(() => book.Add("速率", "STOP", 0, 0));
            Reject(() => book.Add("坏指令", "00 QQ", 1, 0));
            Reject(() => book.Add("名\n称", "123", 0, 0));
            Reject(() => book.Add("空", "", 0, 1));
            var writer = new StringWriter();
            book.Write(writer);
            var loaded = CommandBook.Read(new StringReader(writer.ToString()));
            Eq(2, loaded.Items.Count);
            Eq("速率", loaded.Items[0].Name);
            Eq("RATE 40", loaded.Items[0].Text);
            Eq(1, loaded.Items[0].Ending);
            Eq(1, loaded.Items[1].Kind);
            Reject(() => CommandBook.Read(new StringReader("ZeroEmbed/commands/1\n坏指令\t1\t3\tDEADB\n")));
            Reject(() => CommandBook.Read(new StringReader("ZeroEmbed/commands/1\nx\t0\t4\tOK\n")));
            Reject(() => CommandBook.Read(new StringReader("ZeroEmbed/commands/1\nx\t1\t3\tFFFF\nx\t1\t3\tFF00\n")));
        }
    }
}

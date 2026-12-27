using System;
using System.IO;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestCsvReplay() {
            var t = new Telemetry();
            t.Feed(120, Bytes.Text("距离:1.2,电流:-3.5\n距离:0,电流:50\n"));
            t.Feed(350, Bytes.Text("距离:3,电流:65\n"));
            var csv = new StringWriter();
            Telemetry.WriteCsv(csv, t.Snapshot(), t.Names);
            var packets = WaveCsv.Read(new StringReader(csv.ToString()));
            Eq(3, packets.Length);
            Check(packets.All(p => p.Rx));
            Eq(120L, packets[0].Ms);
            Eq(120L, packets[1].Ms);
            var replay = new Playback(packets);
            Eq(230L, replay.Duration);
            var restored = replay.PlotThrough(3);
            Eq(3, restored.Count);
            Eq("电流", restored.Names[1]);
            Near(-3.5, restored.Snapshot()[0].Values[1]);
            Eq(350L, restored.Snapshot()[2].Ms);
            var output = new StringWriter();
            Telemetry.WriteCsv(output, restored.Snapshot(), restored.Names);
            Eq(csv.ToString(), output.ToString());
        }
        static void TestCsvReplayBounds() {
            foreach (string input in new[] {"", "foo,a\n0,1\n", "ms,a\n", "ms,a,a\n0,1,2\n", "ms,X\n0,1,2\n",
                    "ms,a\n-1,1\n", "ms,x\n100,3\n50,1\n", "ms,=X\n1,1\n", "ms,X\n0,Infinity\n",
                    "ms,x\n1,0:1\n", "ms,x\n1,9e16\n", "ms,x\n1,1;2\n", "ms,a,b,c,d,e,f,g,h,i\n0,1,2,3,4,5,6,7,8,9\n" })
                Reject(() => WaveCsv.Read(new StringReader(input)));
            string many = "ms,CH1\n" + string.Concat(Enumerable.Repeat("10,1\n", 30000));
            Eq(30000, WaveCsv.Read(new StringReader(many)).Length);
            Reject(() => WaveCsv.Read(new StringReader(many + "11,1\n")));
            var csv = new StringWriter();
            Telemetry.WriteCsv(csv, new[] {new Sample(0, new double[] {12,13,14})},
                new[] {"CH2","-alias","CH3"});
            var rt = WaveCsv.Read(new StringReader(csv.ToString()));
            Eq(3, new Playback(rt).PlotThrough(1).Names.Length);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Globalization;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void RecordingFolder(Action<string> action) {
            var folder = Path.Combine(Path.GetTempPath(), "ZeroEmbed 记录 " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { action(Path.Combine(folder, "bench.zcap")); }
            finally {
                foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }
        static void TestRecordingRotation() {
            RecordingFolder(first => {
                string second = Path.Combine(Path.GetDirectoryName(first), "bench.0002.zcap");
                string third = Path.Combine(Path.GetDirectoryName(first), "bench.0003.zcap");
                using (var trace = new DiskRecording(first, "tcp")) {
                    for (int i = 0; i < 24001; ++i)
                        Check(trace.TryWrite(new Packet(99 + i, (i & 1) == 0, H("41"))));
                    trace.Finish();
                    Check(trace.Finished);
                    Eq(null, trace.Error);
                    Eq(3, trace.Part);
                    Eq(24001L, trace.Count);
                    Check(!trace.TryWrite(new Packet(40000, true, H("0A"))));
                }
                Eq(12000, Capture.Open(first).Length);
                Eq("tcp", CaptureFile.Open(second).Source);
                Eq(12099L, Capture.Open(second).First().Ms);
                Eq(1, Capture.Open(third).Length);
                Eq(24001, RecordingSeries.Read(first).Count());
                var part = RecordingPart.Resolve(second);
                Eq(first, part.First);
                Eq(2, part.Index);
                Eq(3, part.Total);
                Eq(first, part.Relative(-1));
                Eq(third, part.Relative(1));
                Reject(() => RecordingSeries.Read(second).ToList());
                Reject(() => RecordingSeries.Read(third).ToList());
                Eq(12000, Capture.Open(second).Length);
            });
        }
        static void TestRecordingBytesAndCollisions() {
            RecordingFolder(first => {
                string second = RecordingSeries.PartPath(first, 2);
                using (var trace = new DiskRecording(first, "serial")) {
                    File.WriteAllText(second, "must be preserved");
                    var block = new byte[65536];
                    for (int i = 0; i < 65; ++i) Check(trace.TryWrite(new Packet(i, true, block)));
                    trace.Finish();
                    Check(trace.Error != null);
                    Eq(64L, trace.Count);
                }
                Eq(64, Capture.Open(first).Length);
                Eq("must be preserved", File.ReadAllText(second));
                bool rejected = false;
                try { using (new DiskRecording(first, "tcp")) { } } catch (IOException) { rejected = true; }
                Check(rejected, "Existing file could be overwritten");
                Eq(64, Capture.Open(first).Length);
            });
        }
        static void TestRecordingMissingPart() {
            RecordingFolder(first => {
                var data = new CaptureFile(new[] {new Packet(10, true, Bytes.Text("1,2\n"))}, "demo");
                var other = Path.ChangeExtension(first, "2025.0002.zcap");
                SafeFile.Text(other, data.Write);
                using (var empty = new DiskRecording(first, "demo")) empty.Finish();
                Check(!File.Exists(first));
                SafeFile.Text(RecordingSeries.PartPath(first, 3), data.Write);
                bool rejected = false;
                try { using (new DiskRecording(first, "demo")) { } } catch (IOException) { rejected = true; }
                Check(rejected, "Old parts left from a previous session could be merged");
                SafeFile.Text(first, data.Write);
                Reject(() => RecordingSeries.Read(first).ToList());
                SafeFile.Text(RecordingSeries.PartPath(first, 2), data.Write);
                Eq(3, RecordingSeries.Read(first).Count());
            });
        }
        static void TestRecordingBudget() {
            RecordingFolder(first => {
                using (var trace = new DiskRecording(first, "demo", 2)) {
                    trace.TryWrite(new Packet(0, true, H("FF 00")));
                    trace.TryWrite(new Packet(2, false, H("45")));
                    trace.Finish();
                    Check(!string.IsNullOrEmpty(trace.Error));
                    Eq(2L, trace.BytesWritten);
                    Eq(1, Capture.Open(first).Length);
                }
            });
        }
        static void TestSeriesExportKeepsRowsAcrossFiles() {
            RecordingFolder(first => {
                var second = RecordingSeries.PartPath(first, 2);
                var left = new[] {new Packet(10, true, Bytes.Text("T:1,P:2\nT:3,P:"))};
                var right = new[] {new Packet(11, false, Bytes.Text("123\n")), new Packet(12, true, Bytes.Text("4\n"))};
                SafeFile.Text(first, new CaptureFile(left, "serial").Write);
                SafeFile.Text(second, new CaptureFile(right, "serial").Write);
                var csv = new StringWriter();
                var stats = RecordingSeries.Csv(RecordingSeries.Read(first), csv);
                Eq(2L, stats.Rows);
                Eq(0L, stats.Skipped);
                Eq("ms,T,P\n10,1,2\n12,3,4\n", csv.ToString().Replace("\r",""));
                File.Delete(second);
                SafeFile.Text(second, new CaptureFile(right, "tcp").Write);
                Reject(() => RecordingSeries.Read(first).ToList());
                File.Delete(second);
                SafeFile.Text(second, new CaptureFile(new[] {new Packet(8, true, H("00"))}, "serial").Write);
                Reject(() => RecordingSeries.Read(first).ToList());
                Reject(() => RecordingSeries.Csv(new[] {new Packet(0, true, Bytes.Text("1,2\n3\n"))}, new StringWriter()));
                Reject(() => RecordingSeries.Csv(new[] {new Packet(0, true, Bytes.Text("PING\n"))}, new StringWriter()));
            });
        }
        static void TestSeriesBeyondMemoryWindow() {
            var bytes = Bytes.Text("1,2.5\n");
            var samples = Enumerable.Range(0, 70000).Select(i => new Packet(i, true, bytes));
            var stats = RecordingSeries.Csv(samples, TextWriter.Null);
            Eq(70000L, stats.Rows);
            Eq(0L, stats.Skipped);
        }
        static void TestRecordingSimulatedDay() {
            RecordingFolder(first => {
                const int seconds = 24 * 60 * 60;
                using (var trace = new DiskRecording(first, "serial")) {
                    for (int i = 0; i <= seconds; ++i) {
                        // Accelerated timestamps. Bound the producer's lead so the test
                        // exercises long sessions independently of the CI runner's disk.
                        if (i % 12000 == 0)
                            Check(SpinWait.SpinUntil(() => trace.Count == i || trace.Finished, 10000));
                        string line = "sec:" + i.ToString(CultureInfo.InvariantCulture) + ",bat_V:3.300\n";
                        Check(trace.TryWrite(new Packet(i * 1000L, true, Bytes.Text(line))));
                    }
                    trace.Finish();
                    Eq(null, trace.Error);
                    Eq(8, trace.Part);
                    Eq(seconds + 1L, trace.Count);
                }
                string csv = Path.ChangeExtension(first, ".csv");
                var result = RecordingSeries.Export(first, csv);
                Eq(0L, result.Skipped);
                Eq(seconds + 1L, result.Rows);
                using (var input = File.OpenText(csv)) {
                    Eq("ms,sec,bat_V", input.ReadLine());
                    for (int i = 0; i <= seconds; ++i)
                        Eq(string.Format(CultureInfo.InvariantCulture, "{0},{1},3.3", i * 1000L, i), input.ReadLine());
                    Eq(null, input.ReadLine());
                }
                Console.WriteLine("Simulated timeline: 24 hours, 8 capture volumes, 86401 rows compared");
            });
        }
    }
}

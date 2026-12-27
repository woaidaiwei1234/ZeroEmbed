using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ZeroEmbed {
    // Capture packets are immutable after publication. The UI only queues their
    // references. The disk worker owns the stream through the final flush.
    internal sealed class DiskRecording : IDisposable {
        const int QueueBytes = 8 * 1024 * 1024;
        readonly BlockingCollection<Packet> pending = new BlockingCollection<Packet>();
        readonly object sync = new object();
        readonly Thread worker;
        readonly string header;
        readonly long budget;
        public readonly string FirstFile;
        int reserved;
        long count, written;
        volatile int part;
        volatile bool finished;
        bool closing, disposed;
        volatile string error;
        public int Part { get { return part; } }
        public long Count { get { return Interlocked.Read(ref count); } }
        public long BytesWritten { get { return Interlocked.Read(ref written); } }
        public bool Finished { get { return finished; } }
        public string Error { get { return error; } }

        public DiskRecording(string firstFile, string source, long limit = 1024L * 1024 * 1024) {
            header = CaptureFile.Header(source);
            FirstFile = Path.GetFullPath(firstFile);
            if (!FirstFile.EndsWith(".zcap", StringComparison.OrdinalIgnoreCase) || limit < 1)
                throw new FormatException("录制文件请使用 .zcap 扩展名。");
            if (!Directory.Exists(Path.GetDirectoryName(FirstFile))) throw new DirectoryNotFoundException("录制目录不存在。");
            var slot = RecordingPart.Resolve(FirstFile);
            if (File.Exists(FirstFile) || Directory.Exists(FirstFile) || slot.Index != 1 || slot.Total > 1)
                throw new IOException("文件或同名分卷已存在，请另选名称。");
            budget = limit;
            worker = new Thread(WriteLoop) { IsBackground = true, Name = "ZeroEmbed capture" };
            worker.Start();
        }
        public bool TryWrite(Packet p) {
            lock (sync) {
                if (closing) return false;
                if (p.Data.Length < 1 || p.Data.Length > 65536 || p.Ms < 0 || p.Ms > 86400000000L)
                    return StopWithError("数据长度或时刻超出记录格式范围。");
                int size = p.Data.Length + 128;
                if (reserved + size > QueueBytes)
                    return StopWithError("磁盘写入跟不上，录制已停止，后续字节未写入。");
                reserved += size;
                pending.Add(p);
                return true;
            }
        }
        bool StopWithError(string reason) {
            if (error == null) error = reason;
            Complete();
            return false;
        }
        public void Complete() {
            lock (sync) {
                if (closing) return;
                closing = true;
                pending.CompleteAdding();
            }
        }
        public void Finish() { Complete(); worker.Join(); }
        public void Dispose() {
            Finish();
            if (!disposed) { pending.Dispose(); disposed = true; }
        }
        void WriteLoop() {
            try { Drain(); }
            catch (Exception e) { StopWithError(e.GetBaseException().Message); }
            finally {
                Complete();
                finished = true;
            }
        }
        void Drain() {
            int items = 0, size = 0;
            long last = 0;
            var flush = Stopwatch.StartNew();
            StreamWriter writer = null;
            try {
                while (!pending.IsCompleted) {
                    Packet p;
                    if (pending.TryTake(out p, 250)) {
                        int n = p.Data.Length;
                        lock (sync) reserved -= n + 128;
                        if (p.Ms < last) { StopWithError("时钟已改变，录制已停止。"); break; }
                        if (written + n > budget) { StopWithError("已达到本次原始字节上限，录制已停止。"); break; }
                        if (writer == null || items == Capture.MaxRecords || size + n > Capture.MaxBytes) {
                            if (writer != null) { writer.Dispose(); writer = null; }
                            string path = RecordingSeries.PartPath(FirstFile, part + 1);
                            // Keep the exclusive writer handle until rotation or completion.
                            var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                            try { writer = new StreamWriter(file, new UTF8Encoding(false), 32768); }
                            catch { file.Dispose(); throw; }
                            writer.WriteLine(header);
                            ++part;
                            items = size = 0;
                        }
                        CaptureFile.WritePacket(writer, p);
                        last = p.Ms;
                        ++items;
                        size += n;
                        Interlocked.Increment(ref count);
                        Interlocked.Add(ref written, n);
                    }
                    if (writer != null && flush.ElapsedMilliseconds >= 500) {
                        writer.Flush();
                        flush.Restart();
                    }
                }
            } finally { if (writer != null) writer.Dispose(); }
        }
    }

    internal sealed class RecordingPart {
        public readonly string First;
        public readonly int Index, Total;
        RecordingPart(string first, int index) {
            First = first;
            Index = index;
            Total = RecordingSeries.LastPart(first);
        }
        public static RecordingPart Resolve(string path) {
            string name = Path.ChangeExtension(path, null);
            string suffix = Path.GetExtension(name);
            int i;
            if (suffix.Length >= 5 && int.TryParse(suffix.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out i)
                && i >= 2) {
                string first = Path.ChangeExtension(name, ".zcap");
                if (File.Exists(first) && string.Equals(RecordingSeries.PartPath(first, i), path, StringComparison.OrdinalIgnoreCase))
                    return new RecordingPart(first, i);
            }
            return new RecordingPart(path, 1);
        }
        public string Relative(int step) {
            if (Index + step < 1 || Index + step > Total) throw new ArgumentOutOfRangeException("step");
            return RecordingSeries.PartPath(First, Index + step);
        }
    }

    internal sealed class RecordingSeries {
        public long Rows, Skipped;
        public static string PartPath(string first, int index) {
            if (index == 1) return first;
            return Path.ChangeExtension(first, index.ToString("D4", CultureInfo.InvariantCulture) + ".zcap");
        }
        public static int LastPart(string first) {
            string prefix = Path.GetFileNameWithoutExtension(first) + ".";
            string folder = Path.GetDirectoryName(Path.GetFullPath(first));
            int last = 1;
            foreach (var path in Directory.EnumerateFiles(folder, "*.zcap")) {
                string name = Path.GetFileName(path);
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || name.Length < prefix.Length + 9) continue;
                int i;
                if (int.TryParse(name.Substring(prefix.Length, name.Length - prefix.Length - 5),
                    NumberStyles.None, CultureInfo.InvariantCulture, out i) && i > last &&
                    string.Equals(name, Path.GetFileName(PartPath(first, i)), StringComparison.OrdinalIgnoreCase))
                    last = i;
            }
            return last;
        }
        public static IEnumerable<Packet> Read(string first) {
            if (!first.EndsWith(".zcap", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("请选择第一卷 .zcap 文件。");
            var selected = RecordingPart.Resolve(first);
            if (selected.Index != 1) throw new FormatException("请从首卷合并 " + Path.GetFileName(selected.First));
            int parts = selected.Total;
            long last = 0;
            string source = null;
            for (int index = 1; index <= parts; ++index) {
                var path = PartPath(first, index);
                if (index > 1 && !File.Exists(path))
                    throw new FormatException("缺少分卷 " + Path.GetFileName(path));
                var file = CaptureFile.Open(path);
                if (source != null && source != file.Source)
                    throw new FormatException("记录来源改变，请检查 " + Path.GetFileName(path));
                source = file.Source;
                foreach (var p in file.Records) {
                    if (p.Ms < last) throw new FormatException("记录时间倒退，请检查 " + Path.GetFileName(path));
                    last = p.Ms;
                    yield return p;
                }
                if (index == parts) yield break;
            }
        }
        public static RecordingSeries Export(string first, string destination, FrameSpec protocol = null) {
            RecordingSeries stats = null;
            SafeFile.Text(destination, w => stats = Csv(Read(first), w, protocol), true);
            return stats;
        }
        public static RecordingSeries Csv(IEnumerable<Packet> records, TextWriter output, FrameSpec protocol = null) {
            var result = new RecordingSeries();
            var parser = new Telemetry(protocol);
            string[] layout = null;
            bool timed=false;
            parser.Parsed += (sample, names) => {
                if (layout == null) {
                    layout = names;
                    timed=sample.Seq.HasValue;
                    Telemetry.WriteHeader(output,sample,names);
                } else if (timed!=sample.Seq.HasValue || !layout.SequenceEqual(names))
                    throw new FormatException("通道发生改变，请分开导出不同布局的记录。");
                Telemetry.WriteRow(output, sample);
                ++result.Rows;
            };
            foreach (var packet in records) if (packet.Rx) parser.Feed(packet.Ms, packet.Data);
            if (result.Rows == 0) throw new FormatException("记录没有可导出的数值行。");
            result.Skipped = parser.Frames == null ? parser.Skipped : parser.Frames.Bad;
            return result;
        }
    }
}

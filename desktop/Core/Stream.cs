using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ZeroEmbed {
    internal sealed class Packet {
        public readonly long Ms;
        public readonly bool Rx;
        public readonly byte[] Data;
        public Packet(long ms, bool rx, byte[] data) { Ms = ms; Rx = rx; Data = data; }
        public IEnumerable<Packet> Chunks() {
            if (Data.Length <= 65536) { yield return this; yield break; }
            for (int offset = 0; offset < Data.Length; offset += 65536) {
                byte[] chunk = new byte[Math.Min(65536, Data.Length - offset)];
                Buffer.BlockCopy(Data, offset, chunk, 0, chunk.Length);
                yield return new Packet(Ms, Rx, chunk);
            }
        }
        public string Direction { get { return Rx ? "RX" : "TX"; } }
        public string Stamp {
            get {
                return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}.{3:000}",
                    Ms / 3600000, Ms / 60000 % 60, Ms / 1000 % 60, Ms % 1000);
            }
        }
        public string Show(bool hex) {
            return hex ? Bytes.Hex(Data) : Display(Encoding.UTF8.GetString(Data));
        }
        public static string Display(string text) {
            var s = new StringBuilder(text.Length);
            foreach (char c in text) {
                if (c == '\n') s.Append('↵');
                else if (c == '\r') s.Append('␍');
                else if (c == '\t') s.Append("  ");
                else if (char.IsControl(c) || (c >= '\u202a' && c <= '\u202e')) s.Append('·');
                else s.Append(c);
            }
            return s.ToString();
        }
    }

    internal sealed class Capture {
        const int Limit = 12000, Budget = 4 * 1024 * 1024;
        readonly Queue<Packet> records = new Queue<Packet>();
        int total;
        public int Count { get { return records.Count; } }
        public long Dropped { get; private set; }
        public void Add(Packet p) {
            if (p.Data.Length > 65536) {
                foreach (var chunk in p.Chunks()) Add(chunk);
                return;
            }
            records.Enqueue(p);
            total += p.Data.Length;
            while (records.Count > Limit || total > Budget) {
                total -= records.Dequeue().Data.Length;
                ++Dropped;
            }
        }
        public void Clear() { records.Clear(); total = 0; Dropped = 0; }
        public Packet[] Snapshot() { return records.ToArray(); }

        public static void Write(TextWriter writer, Packet[] records) { new CaptureFile(records, "unknown").Write(writer); }
        public static Packet[] Read(TextReader reader) { return CaptureFile.Parse(reader).Records; }
        public static Packet[] Open(string path) { return CaptureFile.Open(path).Records; }
        internal static int MaxRecords { get { return Limit; } }
        internal static int MaxBytes { get { return Budget; } }
    }

    internal sealed class CaptureFile {
        public readonly string Source;
        public readonly Packet[] Records;
        public CaptureFile(Packet[] records, string source) {
            Header(source);
            if (records.Length == 0) throw new FormatException("记录中没有数据。");
            Records = records;
            Source = source;
        }
        public static string Header(string source) {
            if (source != "unknown" && source != "demo" && source != "tcp" && source != "serial")
                throw new FormatException("未知的记录来源。");
            return "ZeroEmbed/1" + (source == "unknown" ? "" : "\t" + source);
        }
        public static void WritePacket(TextWriter writer, Packet p) {
            writer.WriteLine(p.Ms.ToString(CultureInfo.InvariantCulture) + "\t" + p.Direction + "\t" +
                Convert.ToBase64String(p.Data));
        }
        public void Write(TextWriter writer) {
            writer.WriteLine(Header(Source));
            foreach (var p in Records) WritePacket(writer, p);
        }
        public void WriteLog(TextWriter writer) {
            writer.WriteLine("ZeroEmbed  " + Source + "  /  elapsed  RX/TX  HEX");
            foreach (var p in Records) writer.WriteLine(p.Stamp + "  " + p.Direction + "  " + ZeroEmbed.Bytes.Hex(p.Data));
        }
        public byte[] Bytes(bool rx) {
            using (var output = new MemoryStream()) {
                foreach (var p in Records) if (p.Rx == rx) output.Write(p.Data, 0, p.Data.Length);
                if (output.Length == 0) throw new FormatException(rx ? "没有收到字节。" : "没有发送字节。");
                return output.ToArray();
            }
        }
        public static CaptureFile Open(string path) {
            using (var input = File.OpenRead(path)) {
                if (input.Length > 8 * 1024 * 1024) throw new FormatException("文件超过 8 MiB。");
                using (var reader = new StreamReader(input, new UTF8Encoding(false, true))) return Parse(reader);
            }
        }
        public static CaptureFile Parse(TextReader reader) {
            string[] head = (reader.ReadLine() ?? "").Split('\t');
            if (head.Length > 2 || head[0] != "ZeroEmbed/1") throw new FormatException("请选择 ZeroEmbed 的 .zcap 记录。");
            var list = new List<Packet>();
            int total = 0;
            long last = 0;
            string row;
            while ((row = reader.ReadLine()) != null) {
                if (list.Count == Capture.MaxRecords || row.Length > 87410) throw new FormatException("超出记录容量。");
                string[] parts = row.Split('\t');
                long time;
                if (parts.Length != 3 ||
                    !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out time) ||
                    time < last || time > 86400000000L || (parts[1] != "TX" && parts[1] != "RX"))
                    throw new FormatException("第 " + (list.Count + 2) + " 行时刻或方向无效。");
                byte[] bytes = Convert.FromBase64String(parts[2]);
                total += bytes.Length;
                if (bytes.Length == 0 || bytes.Length > 65536 || total > Capture.MaxBytes)
                    throw new FormatException("单条需 1 到 65,536 字节，总计最多 4 MiB。");
                list.Add(new Packet(time, parts[1] == "RX", bytes));
                last = time;
            }
            return new CaptureFile(list.ToArray(), head.Length == 2 ? head[1] : "unknown");
        }
    }

    internal sealed class Playback {
        public readonly Packet[] Records;
        public readonly long Duration;
        public Playback(Packet[] records) {
            if (records.Length == 0) throw new FormatException("没有可以回放的记录。");
            Records = records;
            Duration = records[records.Length - 1].Ms - records[0].Ms;
        }
        public int Through(long elapsed) {
            int lo = 0, hi = Records.Length;
            while (lo < hi) {
                int mid = (lo + hi) / 2;
                if (Records[mid].Ms - Records[0].Ms <= elapsed) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
        public Telemetry PlotThrough(int count, FrameSpec spec = null) {
            var result = new Telemetry(spec);
            for (int i = 0; i < count; i++)
                if (Records[i].Rx) result.Feed(Records[i].Ms, Records[i].Data);
            return result;
        }
    }

    internal sealed class Sample {
        public readonly long Ms;
        public readonly double[] Values;
        public readonly uint? Seq, DeviceMs;
        public Sample(long ms, double[] values, uint? seq=null, uint? deviceMs=null) {
            Ms=ms; Values=values; Seq=seq; DeviceMs=deviceMs;
        }
    }

    internal sealed class Telemetry {
        public event Action<Sample, string[]> Parsed;
        readonly Queue<Sample> history = new Queue<Sample>();
        readonly byte[] line = new byte[1024];
        static readonly UTF8Encoding Strict = new UTF8Encoding(false, true);
        int pos;
        bool invalid;
        public string[] Names { get; private set; }
        public int Count { get { return history.Count; } }
        public long Skipped { get; private set; }
        public long Replaced { get; private set; }
        public FrameDecoder Frames { get; private set; }
        public FrameSpec Protocol { get; private set; }
        public Telemetry(FrameSpec spec = null) { Configure(spec); }
        public void Configure(FrameSpec spec) { Protocol = spec; Clear(); }
        public void Clear() {
            history.Clear();
            Names = new string[0];
            Skipped = Replaced = pos = 0;
            Frames = Protocol == null ? null : new FrameDecoder(Protocol);
            invalid = false;
        }
        public Sample[] Snapshot() { return history.ToArray(); }
        public void Feed(long ms, byte[] data) {
            if (Frames != null) { Frames.Feed(ms,data,Append); return; }
            foreach (byte b in data) {
                if (b == 10 || b == 13) {
                    if (invalid) ++Skipped;
                    else if (pos > 0) {
                        try { if (!Parse(ms, Strict.GetString(line, 0, pos))) ++Skipped; }
                        catch (DecoderFallbackException) { ++Skipped; }
                    }
                    pos = 0;
                    invalid = false;
                } else if (pos == line.Length || (b < 32 && b != 9)) invalid = true;
                else if (!invalid) line[pos++] = b;
            }
        }
        static string[] Fields(string text) {
            if (text.IndexOf(',') >= 0) return text.Split(',');
            if (text.IndexOf(';') >= 0) return text.Split(';');
            // Spaces separate channels, except next to a name/value delimiter.
            if (text.IndexOf(':') >= 0 || text.IndexOf('=') >= 0) {
                var compact = new StringBuilder(text.Length);
                bool space = false, delimiter = false;
                foreach (char c in text) {
                    if (c == ' ' || c == '\t') { space = true; continue; }
                    bool separator = c == ':' || c == '=';
                    if (space && compact.Length > 0 && !delimiter && !separator) compact.Append(' ');
                    compact.Append(c);
                    space = false;
                    delimiter = separator;
                }
                text = compact.ToString();
            }
            return text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }
        bool Parse(long ms, string text) {
            uint? seq=null,device=null;
            if(text.StartsWith("@",StringComparison.Ordinal)) {
                int bar=text.IndexOf('|');
                if(bar<4 || bar>22)return false;
                string[] stamp=text.Substring(1,bar-1).Split(',');
                uint a,b;
                if(stamp.Length!=2 || !WaveCsv.Counter(stamp[0],out a) || !WaveCsv.Counter(stamp[1],out b))
                    return false;
                seq=a;device=b;text=text.Substring(bar+1);
            }
            var fields = Fields(text);
            if (fields.Length == 0 || fields.Length > 8) return false;
            var values = new double[fields.Length];
            var names = new string[fields.Length];
            bool named = fields[0].Contains(":") || fields[0].Contains("=");
            for (int i = 0; i < fields.Length; i++) {
                string field = fields[i].Trim();
                int k = Math.Max(field.IndexOf('='), field.IndexOf(':'));
                if (named != (k >= 0)) return false;
                if (named) {
                    string name = field.Substring(0, k).Trim();
                    if (name.Length == 0 || name.Length > 24 || names.Contains(name)) return false;
                    foreach (char c in name)
                        if (!char.IsLetterOrDigit(c) && "_-./%°".IndexOf(c) < 0) return false;
                    names[i] = name;
                    field = field.Substring(k + 1);
                } else names[i] = "CH" + (i + 1);
                if (!double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])
                    || double.IsNaN(values[i]) || Math.Abs(values[i]) > 1e15) return false;
            }
            Store(new Sample(ms,values,seq,device),names);
            return true;
        }
        void Append(long ms, double[] values, string[] names) { Store(new Sample(ms,values),names); }
        void Store(Sample sample,string[] names) {
            if (names != Names && !names.SequenceEqual(Names)) {
                Replaced += history.Count;
                history.Clear();
                Names = names;
            }
            history.Enqueue(sample);
            if (history.Count > 30000) { history.Dequeue(); ++Replaced; }
            if (Parsed != null) Parsed(sample, Names);
        }
        public static void WriteCsv(TextWriter writer, Sample[] samples, string[] names = null) {
            if (samples.Length == 0) throw new FormatException("暂无可导出的数值行。");
            if(samples.Any(s=>s.Seq.HasValue!=samples[0].Seq.HasValue))throw new FormatException("请将带时间戳的采样与普通采样分开导出。");
            WriteHeader(writer,samples[0],names);
            foreach (var sample in samples) WriteRow(writer, sample);
        }
        public static void WriteHeader(TextWriter writer,Sample sample,string[] names) {
            writer.WriteLine((sample.Seq.HasValue?"ms,@seq,@device_ms,":"ms,") +
                string.Join(",",WaveCsv.Headers(names,sample.Values.Length)));
        }
        public static void WriteRow(TextWriter writer, Sample sample) {
            writer.Write(sample.Ms.ToString(CultureInfo.InvariantCulture));
            if(sample.Seq.HasValue) writer.Write(","+sample.Seq.Value.ToString(CultureInfo.InvariantCulture)+
                ","+sample.DeviceMs.Value.ToString(CultureInfo.InvariantCulture));
            foreach (double v in sample.Values) writer.Write("," + v.ToString("R", CultureInfo.InvariantCulture));
            writer.WriteLine();
        }
    }
}

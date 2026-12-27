using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ZeroEmbed {
    // A wave CSV represents decoded samples, not the original bytes on the wire.
    // Normalize each row to a synthetic named line for the existing time cursor.
    internal static class WaveCsv {
        public static Packet[] Open(string path) {
            using (var input = File.OpenRead(path)) {
                if (input.Length > 16 * 1024 * 1024) throw new FormatException("CSV 最多 16 MiB。");
                using (var reader = new StreamReader(input, new UTF8Encoding(false, true))) return Read(reader);
            }
        }
        public static bool Valid(string label) {
            return !string.IsNullOrEmpty(label) && label.Length <= 24 && char.IsLetterOrDigit(label[0]) &&
                label.All(c => char.IsLetterOrDigit(c) || "_-./%°".IndexOf(c) >= 0);
        }
        public static string[] Headers(string[] names, int count) {
            var headers = new string[count];
            for (int i = 0; i < count; ++i) {
                string label = names != null && i < names.Length ? names[i] : null;
                if (!Valid(label) || headers.Contains(label)) {
                    label = "CH" + (i + 1);
                    while (headers.Contains(label)) label += "_";
                }
                headers[i] = label;
            }
            return headers;
        }
        internal static bool Counter(string s,out uint value) {
            value=0;
            return s.Length>=1 && s.Length<=10 && s.All(c=>c>='0' && c<='9') &&
                uint.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out value);
        }
        public static Packet[] Read(TextReader reader) {
            string first = reader.ReadLine();
            if (first == null || first.Length > 1024) throw new FormatException("缺少有效的 CSV 列名。");
            string[] header = first.Split(',').Select(x => x.Trim()).ToArray();
            int skip=header.Length>=4 && header[1]=="@seq" && header[2]=="@device_ms"?3:1;
            if (header.Length < skip+1 || header.Length > skip+8 || !string.Equals(header[0], "ms", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("第一列应为 ms，后接 1 到 8 个数值列。");
            string[] names = header.Skip(skip).ToArray();
            if (!names.All(Valid) || names.Distinct().Count() != names.Length)
                throw new FormatException("通道名需以字母、汉字或数字开头，最多 24 字符且不能重复。");
            var packets = new List<Packet>();
            string row;
            int line = 1;
            long previous = 0;
            while ((row = reader.ReadLine()) != null) {
                ++line;
                if (row.Length == 0) continue;
                if (packets.Count >= 30000) throw new FormatException("CSV 超过 30,000 行，请按时间段拆分。");
                if (row.Length > 1024) throw Error(line);
                string[] fields = row.Split(',');
                long time;
                if (fields.Length != header.Length || !long.TryParse(fields[0].Trim(), NumberStyles.None,
                    CultureInfo.InvariantCulture, out time) || time < previous || time > 86400000000L) throw Error(line);
                var values = new StringBuilder();
                if(skip==3) {
                    uint seq,device;
                    if(!Counter(fields[1],out seq) || !Counter(fields[2],out device))throw Error(line);
                    values.Append('@').Append(seq.ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(device.ToString(CultureInfo.InvariantCulture)).Append('|');
                }
                for (int i = skip; i < fields.Length; ++i) {
                    double number;
                    if (!double.TryParse(fields[i], NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                        || double.IsNaN(number) || Math.Abs(number) > 1e15 || fields[i].Contains('\0')) throw Error(line);
                    if (i > skip) values.Append(',');
                    values.Append(header[i]).Append(':').Append(number.ToString("R", CultureInfo.InvariantCulture));
                }
                packets.Add(new Packet(time, true, Bytes.Text(values.Append('\n').ToString())));
                previous = time;
            }
            if (packets.Count == 0) throw new FormatException("CSV 中没有可回放的数据行。");
            return packets.ToArray();
        }
        static FormatException Error(int line) {
            return new FormatException("CSV 第 " + line + " 行无效，请检查列数、数值和非递减的毫秒时间。");
        }
    }
}

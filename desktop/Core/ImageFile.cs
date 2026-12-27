using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroEmbed {
    internal static class SafeFile {
        // Commit a complete file on the same volume, without replacing an existing path.
        public static void New(string name, Action<Stream> write) {
            string path = Path.GetFullPath(name);
            if (File.Exists(path)) throw new IOException("文件已存在，请另取文件名。");
            string tmp = Path.Combine(Path.GetDirectoryName(path), ".ze-" + Guid.NewGuid().ToString("N") + ".tmp");
            bool owned = false;
            try {
                using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    owned = true;
                    write(stream);
                    stream.Flush(true);
                }
                File.Move(tmp, path);
                owned = false;
            } finally { if (owned) File.Delete(tmp); }
        }
        public static void Text(string name, Action<TextWriter> write, bool bom = false) {
            New(name, stream => {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(bom), 8192, true)) write(writer);
            });
        }
    }

    // Page occupancy is independent of the value: an explicit 0xFF is not a hole.
    internal sealed class ImageFile {
        const int MaxSpan = 16 * 1024 * 1024;
        sealed class Page {
            public readonly byte[] Data = new byte[4096];
            public readonly BitArray Used = new BitArray(4096);
        }
        readonly Dictionary<uint, Page> pages = new Dictionary<uint, Page>();
        byte[] raw;
        string entry;
        public uint Start { get; private set; }
        public uint End { get; private set; }
        public int Stored { get; private set; }
        public int Span { get { return (int)(End - Start) + 1; } }
        public int Regions { get; private set; }
        public string Entry { get { return entry; } }

        ImageFile() { Start = uint.MaxValue; }

        public static ImageFile Open(string path, uint address) {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                if (ext == ".hex" || ext == ".ihex" || ext == ".ihx") {
                    if (file.Length > 64L * 1024 * 1024) throw new FormatException("HEX 文本上限为 64 MiB。");
                    using (var reader = new StreamReader(file, new UTF8Encoding(false, true), false)) return Parse(reader);
                }
                if (ext != ".bin") throw new FormatException("支持 .bin、.hex、.ihx 和 .ihex 文件。");
                if (file.Length > MaxSpan) throw new FormatException("BIN 上限为 16 MiB。");
                using (var binary = new BinaryReader(file)) return FromBinary(binary.ReadBytes((int)file.Length), address);
            }
        }

        public static ImageFile FromBinary(byte[] data, uint address) {
            if (data.Length == 0 || data.Length > MaxSpan || (ulong)address + (uint)data.Length > 0x100000000UL)
                throw new FormatException("BIN 不能为空，最大 16 MiB，末地址不能超过 0xFFFFFFFF。");
            return new ImageFile { raw = data, Stored = data.Length, Start = address,
                End = address + (uint)(data.Length - 1), Regions = 1 };
        }

        public bool Has(uint address) {
            if (address < Start || address > End) return false;
            if (raw != null) return true;
            Page page;
            return pages.TryGetValue(address >> 12, out page) && page.Used[(int)(address & 4095)];
        }

        byte At(uint address) {
            return raw != null ? raw[address - Start] : pages[address >> 12].Data[address & 4095];
        }

        void Put(uint address, byte value) {
            if (address < Start) Start = address;
            if (address > End) End = address;
            if (End - Start >= MaxSpan) throw new FormatException("地址跨度超过 16 MiB。");
            Page page;
            if (!pages.TryGetValue(address >> 12, out page)) pages.Add(address >> 12, page = new Page());
            int index = (int)(address & 4095);
            if (page.Used[index]) throw new FormatException("地址 0x" + address.ToString("X8") + " 存在重叠数据。");
            ++Regions;
            if (address != 0 && Has(address - 1)) --Regions;
            if (address != uint.MaxValue && Has(address + 1)) --Regions;
            page.Used[index] = true;
            page.Data[index] = value;
            ++Stored;
        }

        public static ImageFile Parse(TextReader reader) {
            var image = new ImageFile();
            string s;
            uint offset = 0;
            int line = 0;
            bool eof = false, segmented = false;
            try {
                while ((s = reader.ReadLine()) != null) {
                    ++line;
                    if (s.Length == 0) continue;
                    if (eof) throw new FormatException("结束记录之后还有内容。");
                    if (s.Length < 11 || s.Length > 521 || s[0] != ':') throw new FormatException("HEX 记录头或长度无效。");
                    byte[] record = Bytes.ParseHex(s.Substring(1));
                    if (record.Length < 5 || record.Length != record[0] + 5 || s.Length != record.Length * 2 + 1)
                        throw new FormatException("记录字节数不符。");
                    if (Bytes.Sum(record) != 0) throw new FormatException("HEX 行校验错误。");
                    int size = record[0], address = Rtu.Read16(record, 1), kind = record[3];
                    if (kind != 0 && address != 0) throw new FormatException("非数据记录的地址字段应为 0000。");
                    if (kind == 0) {
                        if ((ulong)offset + (uint)address + (uint)size > 0x100000000UL ||
                            (segmented && address + size > 65536))
                            throw new FormatException("记录跨越地址上限。");
                        for (int i = 0; i < size; ++i) image.Put(offset + (uint)(address + i), record[4 + i]);
                    } else if (kind == 1 && size == 0) eof = true;
                    else if ((kind == 2 || kind == 4) && size == 2) {
                        segmented = kind == 2;
                        offset = (uint)Rtu.Read16(record, 4) << (segmented ? 4 : 16);
                    } else if ((kind == 3 || kind == 5) && size == 4) {
                        if (image.entry != null) throw new FormatException("存在多个启动地址记录。");
                        image.entry = s.ToUpperInvariant();
                    } else throw new FormatException("未知记录类型或长度不符。");
                }
            } catch (FormatException ex) {
                throw new FormatException("第 " + line + " 行，" + ex.Message, ex);
            }
            if (!eof || image.Stored == 0) throw new FormatException("缺少数据或结束记录。");
            return image;
        }

        public byte[] Binary(byte fill) {
            if (raw != null) return (byte[])raw.Clone();
            var bytes = new byte[Span];
            if (fill != 0) for (int i = 0; i < bytes.Length; ++i) bytes[i] = fill;
            foreach (var pair in pages) {
                uint address = pair.Key << 12;
                for (int i = 0; i < 4096; ++i)
                    if (pair.Value.Used[i]) bytes[address + (uint)i - Start] = pair.Value.Data[i];
            }
            return bytes;
        }

        static void Record(TextWriter writer, uint address, byte kind, byte[] buffer, int size) {
            int sum = size + (int)(address >> 8 & 255) + (int)(address & 255) + kind;
            var row = new StringBuilder(44);
            row.Append(':').Append(size.ToString("X2")).Append((address & 65535).ToString("X4")).Append(kind.ToString("X2"));
            for (int i = 0; i < size; ++i) {
                sum += buffer[i];
                row.Append(buffer[i].ToString("X2"));
            }
            writer.WriteLine(row.Append((-sum & 255).ToString("X2")).ToString());
        }

        public void WriteHex(TextWriter writer) {
            uint high = uint.MaxValue;
            var block = new byte[16];
            for (int i = 0; i < Span;) {
                uint address = Start + (uint)i;
                if (!Has(address)) { ++i; continue; }
                if (high != address >> 16) {
                    high = address >> 16;
                    Record(writer, 0, 4, new[] { (byte)(high >> 8), (byte)high }, 2);
                }
                int n = 0;
                while (n < 16 && i < Span && ((Start + (uint)i) >> 16) == high && Has(Start + (uint)i)) {
                    block[n++] = At(Start + (uint)i);
                    ++i;
                }
                Record(writer, address, 0, block, n);
            }
            if (entry != null) writer.WriteLine(entry);
            writer.WriteLine(":00000001FF");
        }
    }
}

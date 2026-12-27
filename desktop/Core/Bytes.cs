using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ZeroEmbed {
    internal static class Bytes {
        static readonly UTF8Encoding Strict = new UTF8Encoding(false, true);
        static readonly uint[] Table = CrcTable();
        public static byte[] Text(string text) { return Strict.GetBytes(text); }
        public static string Utf8(byte[] bytes) { return Strict.GetString(bytes); }
        public static string Hex(byte[] data) { return BitConverter.ToString(data).Replace('-', ' '); }

        // UI order: ABCD, DCBA, CDAB, BADC. Byte Tools and Modbus use the
        // same ordering, independent of the host processor's endianness.
        public static uint Number(byte[] bytes, int width, int order, int offset = 0) {
            if (offset < 0 || bytes.Length - offset < width || (width != 1 && width != 2 && width != 4) || order < 0 || order > 3)
                throw new ArgumentException("请选择有效的字节数和顺序。");
            if (width == 1) return bytes[offset];
            int mask = width == 2 ? order & 1 : (order == 1 ? 3 : order == 3 ? 1 : order);
            uint value = 0;
            for (int i = 0; i < width; ++i) value = (value << 8) | bytes[offset + (i ^ mask)];
            return value;
        }

        static int Digit(char c) {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        // A prefix belongs to the beginning of a token. Reject dangling half bytes.
        public static byte[] ParseHex(string text) {
            var result = new List<byte>(text.Length / 2);
            int i = 0;
            while (i < text.Length) {
                if (char.IsWhiteSpace(text[i]) || text[i] == ',') { i++; continue; }
                if (text[i] == '0' && i + 1 < text.Length &&
                    (text[i + 1] == 'x' || text[i + 1] == 'X')) i += 2;
                do {
                    int hi = i < text.Length ? Digit(text[i]) : -1;
                    int lo = i + 1 < text.Length ? Digit(text[i + 1]) : -1;
                    if (hi < 0 || lo < 0) throw new FormatException(
                        "第 " + (i + 1) + " 个字符附近需要完整的两位十六进制字节。");
                    result.Add((byte)(hi * 16 + lo));
                    i += 2;
                } while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != ',');
            }
            return result.ToArray();
        }

        public static byte[] Outgoing(string text, bool hex, string suffix) {
            byte[] data = hex ? ParseHex(text) : Text(text + suffix);
            if (data.Length == 0 || data.Length > 65536)
                throw new FormatException("单次发送长度应为 1 到 65,536 字节。");
            return data;
        }

        public static int Modbus(byte[] bytes) {
            int crc = 65535;
            foreach (byte b in bytes) {
                crc ^= b;
                for (int i = 0; i < 8; ++i) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xa001);
            }
            return crc;
        }
        public static byte[] WithCrc(byte[] data) {
            int crc = Modbus(data);
            var output = new byte[data.Length + 2];
            data.CopyTo(output, 0);
            output[data.Length] = (byte)crc;
            output[data.Length + 1] = (byte)(crc >> 8);
            return output;
        }
        public static int Ccitt(byte[] bytes, int seed = 65535) {
            int crc = seed;
            foreach (byte b in bytes) {
                crc ^= b << 8;
                for (int i = 0; i < 8; ++i)
                    crc = ((crc << 1) ^ ((crc & 0x8000) == 0 ? 0 : 0x1021)) & 65535;
            }
            return crc;
        }
        public static int Crc8(byte[] bytes) {
            int crc = 0;
            foreach (byte b in bytes) {
                crc ^= b;
                for (int i = 0; i < 8; ++i)
                    crc = ((crc << 1) ^ ((crc & 128) == 0 ? 0 : 7)) & 255;
            }
            return crc;
        }
        public static int Maxim(byte[] bytes) {
            int crc = 0;
            foreach (byte b in bytes) {
                crc ^= b;
                for (int i = 0; i < 8; ++i) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0x8c);
            }
            return crc;
        }
        static uint[] CrcTable() {
            var table = new uint[256];
            for (uint j = 0; j < 256; ++j) {
                uint v = j;
                for (int i = 0; i < 8; ++i)
                    v = (v >> 1) ^ ((v & 1) == 0 ? 0u : 0xedb88320u);
                table[j] = v;
            }
            return table;
        }
        public static uint Crc32(byte[] data) {
            uint crc = uint.MaxValue;
            foreach (byte b in data) crc = (crc >> 8) ^ Table[(crc ^ b) & 255];
            return ~crc;
        }
        public static int Xor(byte[] data) {
            int n = 0;
            foreach (byte b in data) n ^= b;
            return n;
        }
        public static int Sum(byte[] data) {
            int n = 0;
            foreach (byte b in data) n = (n + b) & 255;
            return n;
        }
        public static int Lrc(byte[] data) { return -Sum(data) & 255; }
        public static void WriteArray(TextWriter writer, byte[] bytes, string name) {
            if (bytes.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[A-Za-z_][A-Za-z0-9_]*\z"))
                throw new FormatException("需要非空数据和有效的 C 标识符。");
            writer.WriteLine("static const unsigned char " + name + "[] = {");
            string[] tokens = new string[256];
            for (int i = 0; i < 256; ++i) tokens[i] = "0x" + i.ToString("X2");
            for (int i = 0; i < bytes.Length; ++i) {
                if (i % 16 == 0) writer.Write("    ");
                writer.Write(tokens[bytes[i]]);
                if (i + 1 < bytes.Length) writer.Write(',');
                if (i % 16 == 15 || i + 1 == bytes.Length) writer.WriteLine();
                else writer.Write(' ');
            }
            writer.WriteLine("};");
        }
    }

    internal static class Bits {
        public static uint Number(string value, int width) {
            string s = value.Trim();
            uint limit = Mask(width - 1, 0);
            int radix = s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? 16 :
                        s.StartsWith("0b", StringComparison.OrdinalIgnoreCase) ? 2 : 10;
            int offset = radix == 10 ? 0 : 2;
            if (s.Length == offset) throw new FormatException("请输入数字。");
            ulong result = 0;
            for (int i = offset; i < s.Length; ++i) {
                int n = "0123456789ABCDEF".IndexOf(char.ToUpperInvariant(s[i]));
                if (n < 0 || n >= radix) throw new FormatException("支持十进制、0x 十六进制和 0b 二进制。");
                result = result * (uint)radix + (uint)n;
                if (result > limit) throw new FormatException("数值超过 " + width + " 位无符号范围。");
            }
            return (uint)result;
        }
        public static long Signed(uint v, int width) {
            long sign = 1L << (width - 1);
            return ((v & Mask(width - 1, 0)) ^ sign) - sign;
        }
        public static uint Mask(int high, int low) {
            if (low < 0 || high > 31 || high < low) throw new FormatException("位号应满足 0 ≤ 低位 ≤ 高位 ≤ 31。");
            return (uint)(((1UL << (high - low + 1)) - 1) << low);
        }
        public static uint SetField(uint original, int high, int low, uint value) {
            uint m = Mask(high, low);
            if (value > (m >> low)) throw new FormatException("字段值超出所选位宽。");
            return (original & ~m) | (value << low);
        }
        public static byte[] Wire(uint value, int width, bool little) {
            if (width != 8 && width != 16 && width != 32) throw new FormatException("需要 8、16 或 32 位。");
            byte[] data = new byte[width / 8];
            for (int i = 0; i < data.Length; i++)
                data[little ? i : data.Length - i - 1] = (byte)(value >> (8 * i));
            return data;
        }
        public static uint Unpack(byte[] data, bool little) {
            if (data.Length != 1 && data.Length != 2 && data.Length != 4)
                throw new FormatException("请选择 1、2 或 4 个字节。");
            uint v = 0;
            for (int i = 0; i < data.Length; i++)
                v = (v << 8) | data[little ? data.Length - i - 1 : i];
            return v;
        }
    }
}

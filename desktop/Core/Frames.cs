using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ZeroEmbed {
    internal sealed class FrameField {
        public readonly string Name, Unit, Kind, Label;
        public readonly int Offset, Width, Order;
        public readonly double Gain, Bias;
        public static double Number(string value) {
            double x;
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                double.IsNaN(x) || Math.Abs(x) > 1e15) throw new FormatException("比例和偏移应为有限数值。");
            return x;
        }
        public FrameField(string row) {
            string[] a = row.Split(',').Select(x => x.Trim()).ToArray();
            if (a.Length != 7) throw new FormatException("每行需要名称、字节位置、类型、字序、比例、偏移和单位。");
            Name = a[0]; Unit = a[6];
            Label = Unit.Length == 0 ? Name : Name + "_" + Unit;
            if (Name.Length == 0 || !WaveCsv.Valid(Label))
                throw new FormatException("名称与单位共限 24 字符，支持文字、数字和 _-./%°。");
            Offset = Calc.Int(a[1], 0, 1023);
            Kind = a[2].ToLowerInvariant();
            if (!new[]{"u8","i8","u16","i16","u32","i32","f32"}.Contains(Kind))
                throw new FormatException("数据类型请选择 u8、i8、u16、i16、u32、i32 或 f32。");
            Width = Kind.EndsWith("8") ? 1 : Kind.EndsWith("16") ? 2 : 4;
            Order = Array.IndexOf(new[]{"BE","LE","CDAB","BADC"},a[3].ToUpperInvariant());
            if (Order < 0 || (Width < 4 && Order > 1))
                throw new FormatException("字序支持 BE、LE，32 位也支持 CDAB 和 BADC。");
            Gain = Number(a[4]); Bias = Number(a[5]);
        }
        public string Raw(byte[] data) { return BitConverter.ToString(data,Offset,Width).Replace('-', ' '); }
        public double Value(byte[] data) {
            uint v = Bytes.Number(data, Width, Order, Offset);
            double n = Kind == "f32" ? (double)BitConverter.ToSingle(BitConverter.GetBytes(v),0) :
                Kind[0] == 'i' ? (double)Bits.Signed(v,Width*8) : v;
            return n*Gain + Bias;
        }
    }

    // Offsets count from the start of the sync word. The size is either a
    // constant or the unsigned field value plus the number of overhead bytes.
    internal sealed class FrameSpec {
        public const int Limit = 1024;
        public readonly byte[] Sync;
        public readonly string Size, Check, Rows;
        public readonly int Start, Minimum, Fixed, Position, Width, Extra, Tail;
        public readonly bool Little;
        public readonly FrameField[] Fields;
        public readonly string[] Labels;
        public static readonly string[] Checks = {"NONE","MODBUS","CCITT","CRC8","XOR","SUM8"};
        public FrameSpec(string sync, string length, string check, int start, string rows) {
            Sync = Bytes.ParseHex(sync);
            if (Sync.Length < 1 || Sync.Length > 16) throw new FormatException("帧头需为 1 至 16 个字节。");
            Size = length.Trim(); Check = check.ToUpperInvariant(); Start = start;
            if (!Checks.Contains(Check)) throw new FormatException("不支持的校验算法。");
            Tail = Check == "NONE" ? 0 : Check == "MODBUS" || Check == "CCITT" ? 2 : 1;
            if (Start < 0 || Start >= Limit - Tail) throw new FormatException("校验起点越界。");
            Rows = rows.Replace("\r","").Trim();
            var fields = new List<FrameField>();
            foreach (string s in Rows.Split('\n')) {
                if (string.IsNullOrWhiteSpace(s)) continue;
                try { fields.Add(new FrameField(s)); }
                catch (Exception e) { throw new FormatException("字段 " + (fields.Count+1) + "  " + e.Message); }
                if (fields.Count > 8) throw new FormatException("协议最多支持 8 个字段。");
            }
            Fields = fields.ToArray();
            Labels = fields.Select(f => f.Label).ToArray();
            if (fields.Count == 0 || Labels.Distinct().Count() != fields.Count ||
                Fields.Select(f => f.Name).Distinct().Count() != fields.Count)
                throw new FormatException("请添加字段并确保通道名不重复。");
            int end = Math.Max(Math.Max(Sync.Length,Start+1), fields.Max(f => f.Offset+f.Width));
            string[] parts = Size.Split(',').Select(p => p.Trim().ToLowerInvariant()).ToArray();
            if (parts.Length == 1) Fixed = Calc.Int(Size,1,Limit);
            else if (parts.Length == 3 && new[]{"u8","u16le","u16be"}.Contains(parts[1])) {
                Position = Calc.Int(parts[0],Sync.Length,Limit-1);
                Width = parts[1] == "u8" ? 1 : 2;
                Little = parts[1] == "u16le";
                Extra = Calc.Int(parts[2],0,Limit);
                end = Math.Max(end,Position+Width);
            } else throw new FormatException("帧长填固定总长，或填写长度字段位置、类型和额外字节数，如 2,u8,5。");
            Minimum = end+Tail;
            if (Minimum > Limit || (Fixed > 0 && Fixed < Minimum))
                throw new FormatException("字段、帧头或校验范围超出了帧长。");
        }
        internal bool Valid(byte[] frame) {
            if (Tail == 0) return true;
            int i = frame.Length - Tail;
            var data = new byte[i-Start];
            Buffer.BlockCopy(frame,Start,data,0,data.Length);
            if (Check == "MODBUS") return Bytes.Modbus(data) == (frame[i] | (frame[i+1] << 8));
            if (Check == "CCITT") return Bytes.Ccitt(data) == ((frame[i] << 8) | frame[i+1]);
            int n = Check == "CRC8" ? Bytes.Crc8(data) : Check == "XOR" ? Bytes.Xor(data) : Bytes.Sum(data);
            return frame[i] == (byte)n;
        }
    }

    internal sealed class FrameDecoder {
        readonly FrameSpec spec;
        readonly byte[] buffer = new byte[FrameSpec.Limit];
        int head, used;
        public long Bad { get; private set; }
        public long Good { get; private set; }
        public long Noise { get; private set; }
        public byte[] Last { get; private set; }
        public int Pending { get { return used; } }
        public FrameDecoder(FrameSpec settings) { spec = settings; }
        byte At(int i) { return buffer[(head+i)%buffer.Length]; }
        void Pop(int n) { head = (head+n)%buffer.Length; used -= n; }
        bool Matches() {
            for (int j=0;j<spec.Sync.Length && j<used;j++)
                if (At(j) != spec.Sync[j]) return false;
            return true;
        }
        int Length() {
            if (spec.Fixed > 0) return spec.Fixed;
            int n = At(spec.Position);
            if (spec.Width == 2) n = spec.Little ? n | (At(spec.Position+1)<<8) : (n<<8) | At(spec.Position+1);
            return n + spec.Extra;
        }
        public void Feed(long ms, byte[] bytes, Action<long,double[],string[]> emit) {
            foreach (byte b in bytes) {
                buffer[(head+used)%buffer.Length]=b;
                used++;
                while (used > 0) {
                    if (!Matches()) { ++Noise; Pop(1); continue; }
                    if (used < spec.Sync.Length || used < spec.Position+spec.Width) break;
                    int size=Length();
                    if (size < spec.Minimum || size > FrameSpec.Limit) { ++Bad; Pop(1); continue; }
                    if (used < size) break;
                    byte[] candidate = new byte[size];
                    for (int i=0;i<size;i++) candidate[i]=At(i);
                    // Slide one byte, not an entire frame. A lost byte may have
                    // pulled the start of the following frame into this one.
                    if (!spec.Valid(candidate)) { ++Bad; Pop(1); continue; }
                    var data = new double[spec.Fields.Length];
                    bool ok = true;
                    for (int i=0;i<data.Length;i++) {
                        data[i]=spec.Fields[i].Value(candidate);
                        if (double.IsNaN(data[i]) || Math.Abs(data[i]) > 1e15) ok=false;
                    }
                    Pop(size);
                    if (!ok) { ++Bad; continue; }
                    ++Good; Last=candidate;
                    emit(ms,data,spec.Labels);
                }
            }
        }
    }
}

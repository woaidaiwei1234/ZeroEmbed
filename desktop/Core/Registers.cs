using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ZeroEmbed {
    internal enum RegisterFormat { UInt16, Int16, UInt32, Int32, Float32 }

    internal sealed class RegisterRow : INotifyPropertyChanged {
        public event PropertyChangedEventHandler PropertyChanged;
        public string Address { get; private set; }
        public string Hex { get; private set; }
        public string Value { get; private set; }
        public string Previous { get; private set; }
        public bool Changed { get; private set; }
        public double Numeric { get; private set; }
        internal static double Interpret(int[] values, int index, RegisterFormat format, int order) {
            int a = values[index];
            if (format == RegisterFormat.UInt16) return a;
            if (format == RegisterFormat.Int16) return unchecked((short)a);
            if (index + 1 >= values.Length) return double.NaN;
            int b = values[index + 1];
            uint raw = Bytes.Number(new[] { (byte)(a >> 8), (byte)a, (byte)(b >> 8), (byte)b }, 4, order);
            if (format == RegisterFormat.Float32) return BitConverter.ToSingle(BitConverter.GetBytes(raw), 0);
            if (format == RegisterFormat.Int32) return unchecked((int)raw);
            return raw;
        }
        static string Display(double x, RegisterFormat format) {
            return format == RegisterFormat.Float32 ? ((float)x).ToString("R", CultureInfo.InvariantCulture)
                : x.ToString("0", CultureInfo.InvariantCulture);
        }
        public RegisterRow(int address, int[] values, int[] previous, int index, RegisterFormat format, int order) {
            Address = address.ToString(CultureInfo.InvariantCulture);
            Hex = values[index].ToString("X4");
            Previous = "—";
            if (format >= RegisterFormat.UInt32) {
                if (index + 1 == values.Length) {
                    Value = "未配对";
                    Numeric = double.NaN;
                    return;
                }
                Hex += " " + values[index + 1].ToString("X4");
            }
            Numeric = Interpret(values, index, format, order);
            Value = Display(Numeric, format);
            if (previous == null) return;
            Previous = Display(Interpret(previous, index, format, order), format);
            Changed = values[index] != previous[index] ||
                (format >= RegisterFormat.UInt32 && values[index + 1] != previous[index + 1]);
        }
        public override string ToString() { return string.Join("\t", Address, Hex, Value, Previous); }
        public void Update(RegisterRow next) {
            if (next.Hex == Hex && next.Previous == Previous && next.Changed == Changed && next.Value == Value) return;
            Hex = next.Hex;
            Previous = next.Previous;
            Value = next.Value;
            Changed = next.Changed;
            Numeric = next.Numeric;
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(""));
        }
    }

    // Raw successful replies only. Changing the decoder reinterprets the
    // retained samples without making another request to the device.
    internal sealed class RegisterHistory {
        const int Capacity = 120;
        readonly Queue<Tuple<long, int[]>> snapshots = new Queue<Tuple<long, int[]>>();
        readonly int address, quantity;
        readonly bool bits;
        int[] previous, current;
        public int Count { get { return snapshots.Count; } }
        public RegisterHistory(byte[] request) {
            Rtu.Validate(request);
            address = Rtu.Read16(request, 2);
            quantity = Rtu.Read16(request, 4);
            bits = request[1] < 3;
        }
        public void Append(long ms, int[] values) {
            if (values.Length != quantity) throw new ArgumentException("响应长度与历史记录不一致。");
            previous = current;
            current = values;
            snapshots.Enqueue(Tuple.Create(ms, values));
            if (Count > Capacity) snapshots.Dequeue();
        }
        public RegisterRow[] Rows(RegisterFormat format, int order) {
            if (current == null) return new RegisterRow[0];
            if (bits) format = RegisterFormat.UInt16;
            int step = format >= RegisterFormat.UInt32 ? 2 : 1;
            var rows = new RegisterRow[(quantity + step - 1) / step];
            for (int i = 0; i < quantity; i += step)
                rows[i / step] = new RegisterRow(address + i, current, previous, i, format, order);
            return rows;
        }
        public Sample[] Trend(int row, RegisterFormat format, int order) {
            if (bits) format = RegisterFormat.UInt16;
            int index = format >= RegisterFormat.UInt32 ? row * 2 : row;
            if (index < 0 || index >= quantity) return new Sample[0];
            var points = new List<Sample>(Count);
            foreach (var entry in snapshots) {
                double value = RegisterRow.Interpret(entry.Item2, index, format, order);
                if (!double.IsNaN(value) && !double.IsInfinity(value))
                    points.Add(new Sample(entry.Item1, new[] {value}));
            }
            return points.ToArray();
        }
        public void WriteCsv(TextWriter writer) {
            writer.WriteLine("ms," + string.Join(",", Enumerable.Range(0, quantity).Select(i => (bits ? "B" : "R") + (address + i))));
            foreach (var sample in snapshots)
                writer.WriteLine(sample.Item1.ToString(CultureInfo.InvariantCulture) + "," + string.Join(",", sample.Item2));
        }
    }
}

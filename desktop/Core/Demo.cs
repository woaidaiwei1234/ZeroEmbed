using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ZeroEmbed {
    // Built-in source for an unplugged workbench. No port or socket is opened.
    internal sealed class Demo {
        readonly ushort[] registers = { 0, 0, 0, 40, 1 };
        readonly StringBuilder text = new StringBuilder();
        readonly List<byte> binary = new List<byte>();
        bool bad;
        long lastByte, lastTick;
        void Expire(long now) {
            if (binary.Count != 0 && now - lastByte > 500) binary.Clear();
        }
        public int Period { get { return registers[3]; } }
        public byte[] Tick(long ms) {
            lastTick = ms;
            Expire(ms);
            double t = ms / 1000.0;
            registers[0] = (ushort)Math.Round(62 + 23 * Math.Sin(t * 4.1) + 5 * Math.Sin(t * 8.2));
            registers[1] = (ushort)Math.Round(45 + 19 * Math.Sin(t * 4.1 - 0.9));
            registers[2] = (ushort)Math.Round(12 + 10 * Math.Abs(Math.Sin(t * 2.05)));
            return registers[4] == 0 ? null : Bytes.Text(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2}\n", registers[0], registers[1], registers[2]));
        }
        public byte[] Receive(byte[] packet, long? time = null) {
            long now = time ?? lastTick;
            Expire(now);
            lastByte = now;
            var output = new List<byte>();
            foreach (byte b in packet) {
                if (binary.Count > 0 || (b == 1 && text.Length == 0 && !bad)) {
                    binary.Add(b);
                    if (binary.Count == 8) {
                        output.AddRange(RtuAnswer(binary.ToArray()));
                        binary.Clear();
                    }
                } else if (b == 13 || b == 10) {
                    if (bad) output.AddRange(Bytes.Text("ERR LINE\n"));
                    else if (text.Length != 0) output.AddRange(Bytes.Text(Answer(text.ToString()) + "\n"));
                    text.Clear();
                    bad = false;
                } else if (b < 32 || b > 126 || text.Length == 63) bad = true;
                else if (!bad) text.Append((char)b);
            }
            return output.ToArray();
        }
        string Answer(string cmd) {
            switch (cmd) {
                case "PING": return "PONG";
                case "INFO": return "ZeroEmbed 1.0";
                case "START": registers[4] = 1; return "OK START";
                case "STOP": registers[4] = 0; return "OK STOP";
            }
            if (cmd.StartsWith("RATE ", StringComparison.Ordinal)) {
                ushort period;
                if (!ushort.TryParse(cmd.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out period)
                    || period < 10 || period > 5000) return "ERR RATE";
                registers[3] = period;
                return "OK RATE";
            }
            return "ERR CMD";
        }
        byte[] RtuAnswer(byte[] raw) {
            int function = raw[1], first = Rtu.Read16(raw, 2), count = Rtu.Read16(raw, 4);
            if (Bytes.Modbus(raw) != 0) return new byte[0];
            byte error = 0;
            if (function < 1 || function > 4) error = 1;
            else if (count < 1 || count > (function < 3 ? 2000 : 125)) error = 3;
            else if (first + count > registers.Length) error = 2;
            if (error != 0) return Bytes.WithCrc(new byte[] { 1, (byte)(function | 128), error });
            int n = Rtu.ByteCount(raw);
            var data = new byte[n + 3];
            data[0] = 1;
            data[1] = (byte)function;
            data[2] = (byte)n;
            for (int i = 0; i < count; i++) {
                ushort value = registers[first + i];
                if (function < 3) {
                    if (value != 0) data[3 + i / 8] |= (byte)(1 << (i % 8));
                } else {
                    data[3 + i * 2] = (byte)(value >> 8);
                    data[4 + i * 2] = (byte)value;
                }
            }
            return Bytes.WithCrc(data);
        }
    }
}

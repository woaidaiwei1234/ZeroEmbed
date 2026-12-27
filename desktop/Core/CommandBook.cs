using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZeroEmbed {
    internal sealed class Preset {
        public readonly string Name, Text;
        public readonly int Kind, Ending;
        public Preset(string name, string text, int kind, int ending) {
            Name = name; Text = text; Kind = kind; Ending = ending;
        }
        public override string ToString() { return Name + (Kind == 1 ? "  ·  HEX" : "  ·  UTF-8"); }
    }

    // A portable data-only list. Loading it cannot connect, transmit or execute anything.
    internal sealed class CommandBook {
        const string Signature = "ZeroEmbed/commands/1";
        public readonly List<Preset> Items = new List<Preset>();
        public void Add(string name, string data, int kind, int ending) {
            name = name.Trim();
            if (name.Length == 0 || name.Length > 32 || name.Any(char.IsControl))
                throw new FormatException("请输入 1 到 32 个字符的单行名称。");
            if (Items.Count >= 64) throw new FormatException("每个指令集最多 64 项。");
            if (Items.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new FormatException("已有同名指令，请更换名称。");
            if (data.Length == 0 || data.Length > 4096 || data.Any(char.IsControl) ||
                (kind != 0 && kind != 1) || ending < 0 || ending > 3)
                throw new FormatException("指令应为单行文本或 HEX，最多 4096 个字符。");
            if (kind == 1 && Bytes.ParseHex(data).Length == 0) throw new FormatException("HEX 指令不能为空。");
            Items.Add(new Preset(name, data, kind, ending));
        }
        public void Write(TextWriter writer) {
            if (Items.Count == 0) throw new FormatException("请先添加指令。");
            writer.WriteLine(Signature);
            foreach (var p in Items) writer.WriteLine(p.Name + "\t" + p.Kind + "\t" + p.Ending + "\t" + p.Text);
        }
        public static CommandBook Read(TextReader reader) {
            var result = new CommandBook();
            if (reader.ReadLine() != Signature) throw new FormatException("请选择 .zecmd 指令集。");
            string line;
            while ((line = reader.ReadLine()) != null) {
                var parts = line.Split('\t');
                if (parts.Length != 4) throw new FormatException("指令格式无效。");
                result.Add(parts[0], parts[3], Calc.Int(parts[1], 0, 1), Calc.Int(parts[2], 0, 3));
            }
            if (result.Items.Count == 0) throw new FormatException("指令集为空。");
            return result;
        }
    }
}

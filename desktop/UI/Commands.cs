using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        CommandBook commands = new CommandBook();
        static string TypeName(int type, int suffix) {
            return type == 1 ? "HEX" : "UTF-8  /  " + new[] {"LF","CRLF","CR","无行尾"}[suffix];
        }

        void OpenPresets() {
            var custom = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(), Height = 100 }.Id("Custom");
            custom.SetResourceReference(ForegroundProperty, "Ink");
            var name = U.Input("", false, 32).Id("CommandName");
            var status = U.Note("指令仅保留在本次运行中。导出为 .zecmd 文件可供下次使用。", "Muted", 12);
            var line = U.Note("", "Accent");
            var current = new TextBlock { Text = outgoing.Text, FontFamily = U.Mono, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            current.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
            var keep = U.Grid("*", "* a");
            keep.Put(name);
            Action reload = () => {
                custom.ItemsSource = commands.Items.ToArray();
                if (commands.Items.Count == 0) line.Text = "还没有自定义指令。";
                else custom.SelectedIndex = commands.Items.Count - 1;
            };
            Action<Action> attempt = work => {
                try {
                    status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                    work();
                } catch (Exception ex) {
                    status.SetResourceReference(TextBlock.ForegroundProperty, "Error");
                    status.Text = ex.Message;
                }
            };
            keep.Put(U.Btn("加入当前指令", () => attempt(delegate {
                commands.Add(name.Text, outgoing.Text, sendType.SelectedIndex, ending.SelectedIndex);
                name.Clear();
                reload();
                status.Text = "已加入本次指令集。可导出文件供下次使用。";
            })).Id("KeepCommand").Space(8), 0, 1);
            custom.SelectionChanged += (s,e) => {
                var p = custom.SelectedItem as Preset;
                if (p == null) { line.Text = ""; return; }
                line.Text = TypeName(p.Kind, p.Ending) + "    " + p.Text.Substring(0, Math.Min(70, p.Text.Length)) +
                    (p.Text.Length > 70 ? "…" : "");
                line.ToolTip = p.Text;
            };
            var header = U.Grid("*", "* a");
            header.Put(U.Text("我的指令", 15, "Ink", true));
            var import = U.Btn("导入", () => attempt(delegate {
                var open = new OpenFileDialog { Filter = "ZeroEmbed 指令集|*.zecmd" };
                if (open.ShowDialog(Window.GetWindow(custom)) != true) return;
                var temp = new CommandBook();
                temp.Items.AddRange(commands.Items);
                using (var file = File.OpenRead(open.FileName)) {
                    if (file.Length > 1048576) throw new FormatException("文件过大，最多 1 MiB。");
                    using (var reader = new StreamReader(file, new UTF8Encoding(false, true))) {
                        foreach (var item in CommandBook.Read(reader).Items)
                            temp.Add(item.Name, item.Text, item.Kind, item.Ending);
                    }
                }
                commands = temp;
                reload();
                status.Text = "导入成功。选择一条指令填入发送框。";
            }), "ghost", "import");
            var export = U.Btn("导出", () => attempt(delegate {
                if (commands.Items.Count == 0) throw new FormatException("请先加入指令。");
                var save = new SaveFileDialog { Filter = "ZeroEmbed 指令集|*.zecmd", AddExtension = true,
                    FileName = "commands-" + Timestamp(), OverwritePrompt = false };
                if (save.ShowDialog(Window.GetWindow(custom)) != true) return;
                if (!save.FileName.EndsWith(".zecmd", StringComparison.OrdinalIgnoreCase)) throw new FormatException("扩展名应为 .zecmd。");
                SafeFile.Text(save.FileName, commands.Write);
                status.Text = "已导出 " + commands.Items.Count + " 条指令。";
            }), "ghost", "save");
            var remove = U.Btn("移除", () => {
                if (custom.SelectedIndex < 0) return;
                commands.Items.RemoveAt(custom.SelectedIndex);
                reload();
                status.Text = "已从本次指令集移除。磁盘文件保持不变。";
            }, "ghost", "trash");
            header.Put(U.Line(import, export.Space(4), remove.Space(4)), 0, 1);

            var quick = new WrapPanel();
            Action<string, int, int> fill = (data, kind, end) => {
                Fill(data, kind, end);
                Window.GetWindow(quick).DialogResult = true;
            };
            foreach (var command in new[] {"PING", "INFO", "STOP", "START", "RATE 40", "RATE 200"}) {
                var b = U.Btn(command, () => fill(command, 0, 0));
                b.Padding = new Thickness(8, 4, 8, 4);
                quick.Children.Add(b.Space(0, 0, 6, 5));
            }
            var recentChoice = new ComboBox { MaxDropDownHeight = 180 };
            recentChoice.Items.Add("最近发送过的指令");
            foreach (var previous in history)
                recentChoice.Items.Add(TypeName(previous.Item2, previous.Item3) + "  " +
                    previous.Item1.Substring(0, Math.Min(35, previous.Item1.Length)));
            recentChoice.SelectedIndex = 0;
            recentChoice.Visibility = history.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            recentChoice.SelectionChanged += (s,e) => {
                if (recentChoice.SelectedIndex < 1) return;
                var selected = history[recentChoice.SelectedIndex - 1];
                fill(selected.Item1, selected.Item2, selected.Item3);
            };
            reload();
            var contents = U.Stack(U.Text("配套节点示例", 15, "Ink", true), quick.Space(0, 9),
                recentChoice.Space(0, 4), U.Rule().Space(0, 14, 0, 12),
                U.Text("当前发送框  ·  " + TypeName(sendType.SelectedIndex, ending.SelectedIndex), 12, "Muted"),
                U.Box(current, "Field", 8, 5, false).Space(0, 6, 0, 9),
                U.Field("给当前指令起名", keep), header.Space(0, 12), U.Box(custom, "Field", 5, 6),
                line.Space(0, 8), status.Space(0, 6));
            Dialog("常用指令 · 只填入，不发送", "填入所选指令", contents, delegate {
                var p = custom.SelectedItem as Preset;
                if (p == null) throw new FormatException("请先选择一条指令。");
                Fill(p.Text, p.Kind, p.Ending);
                return true;
            });
        }
    }
}

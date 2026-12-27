using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        FrameworkElement GuideView() {
            string code;
            using (var data = Assembly.GetExecutingAssembly().GetManifestResourceStream("Report"))
            using (var reader = new StreamReader(data)) code = reader.ReadToEnd();
            var startHere = U.Stack(
                U.Text("先用模拟设备试一次", 18, "Ink", true),
                U.Note("启动后会显示三路模拟信号。试着冻结波形，左键标记一个采样点，再把鼠标移到另一点读出时间差。右键清除标记。").Space(0, 9),
                U.Note("发送 PING 会收到 PONG。打开 Modbus RTU，站号选 1，起始地址填 0，数量填 5，点击「读取一次」。").Space(0, 8),
                U.Line(U.Btn("填入 PING", () => Fill("PING", 0, 0), "main", "send").Id("TryPing"),
                    U.Btn("打开 Modbus", () => Navigate(2), "std", "branch").Id("TryRtu").Space(10)).Space(0, 16),
                U.Rule().Space(0, 22, 0, 17),
                U.Text("用独立 C 节点联调", 16, "Ink", true),
                U.Note("解压便携包，运行 ZeroNode.exe。按 F2 选择 TCP 客户端，连接 127.0.0.1 的 37121 端口。退出节点可按 Ctrl+C。").Space(0, 8),
                U.Note("常用指令采用大写文本，行尾选 LF 或 CRLF。下表适用于配套节点与内置模拟设备。").Space(0, 8),
                Example("PING  /  INFO", "检测往返和版本"),
                Example("STOP  /  START", "暂停或恢复采样上报"),
                Example("RATE 100", "改成每 100 ms 上报一次"),
                U.Note("RATE 接受 10 到 5000 ms。真实 Modbus 总线上请单独使用 RTU 协议，并按手册设置串口参数。", "Muted", 12).Space(0, 14)
            );
            var codeBox = U.Area(code, true).Id("SampleCode");
            codeBox.Height = 230;
            codeBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            codeBox.TextWrapping = TextWrapping.NoWrap;
            codeBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            codeBox.Background = U.Paint("#0D2232");
            codeBox.Foreground = U.Paint("#CAEFE2");
            codeBox.FontSize = 13;
            var head = U.Grid("*", "* a");
            head.Put(U.Text("让自己的板子发出曲线", 17, "Ink", true));
            head.Put(U.Btn("复制代码", () => Copy(code), "ghost", "copy"), 0, 1);
            var port = U.Stack(head, U.Note("把 firmware/src 加入工程，实现 uart_write，按固定间隔调用 report。Arduino 可直接参考 SerialNode.ino。").Space(0, 7),
                codeBox.Space(0, 13),
                U.Note("按 F2 选择串口。配套 Arduino 示例使用 115200、8N1。每行 1 到 8 路数值，逗号分隔，末尾换行。通道数或名称改变时会重新绘图。").Space(0, 12),
                Example("24.5,6,110", "无名通道"),
                Example("温度:24.5,转速:110", "UTF-8 命名通道"),
                U.Rule().Space(0, 20, 0, 14), U.Text("记录和快捷键", 15, "Ink", true),
                U.Note("Ctrl+1 到 8 切页，Ctrl+F 筛选最近 800 条，Ctrl+S 保存会话。最多保留 12,000 条或 4 MiB 原始记录、30,000 个采样点。关闭前请手动保存。").Space(0, 7));
            var split = U.Grid("*", "1* 14 1.14*");
            split.Put(U.Box(U.Scroll(startHere), "Panel", 22));
            split.Put(U.Box(U.Scroll(port), "Panel", 22), 0, 2);
            return split;
        }

        static Border Example(string input, string meaning) {
            var row = U.Grid("*", "* a");
            row.Put(U.Text(input, 14, "Accent", true, true).Hint(input));
            row.Put(U.Text(meaning, 12, "Muted").Space(7), 0, 1);
            return U.Box(row, "Field", 10, 5, false).Space(0, 8);
        }
    }
}

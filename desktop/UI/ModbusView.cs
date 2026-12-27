using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        TextBox unit, start, quantity, requestText, responseText, pollInterval;
        Button poll, decode, autoPoll, example, saveHistory;
        ComboBox function, regType, regOrder;
        ListBox registerList, bus;
        TextBlock rtuStatus, rtuCount, rtuWarning, pollInfo, trendText;
        Scope trend;
        bool updatingRows;
        RegisterHistory values, exportable;
        RegisterFormat Format { get { return function.SelectedIndex < 2 ? RegisterFormat.UInt16 : (RegisterFormat)regType.SelectedIndex; } }

        FrameworkElement RtuView() {
            var page = U.Grid("a 14 *", "*");
            var config = U.Grid("a a", ".62* 10 1.6* 10 1* 10 .7* 10 .95* 14 a 8 a");
            unit = U.Input("1").Id("Unit");
            function = U.Choice(2, double.NaN, "01  读线圈", "02  读离散输入", "03  读保持寄存器", "04  读输入寄存器").Id("Function");
            start = U.Input("0").Id("Address");
            quantity = U.Input("5").Id("Quantity");
            pollInterval = U.Input("1000").Id("PollInterval").Hint("上一次成功应答到下一次请求的间隔，100 – 60000 ms");
            poll = U.Btn("读取一次", Poll, "tonal", "send").Id("Poll");
            autoPoll = U.Btn("连续读取", TogglePoll, "main", "play").Id("PollAuto");
            autoPoll.MinWidth = 114;
            poll.VerticalAlignment = autoPoll.VerticalAlignment = VerticalAlignment.Bottom;
            config.Put(U.Field("站号", unit));
            config.Put(U.Field("读取功能", function), 0, 2);
            config.Put(U.Field("起始地址", start), 0, 4);
            config.Put(U.Field("数量", quantity), 0, 6);
            config.Put(U.Field("间隔 (ms)", pollInterval), 0, 8);
            config.Put(poll, 0, 10);
            config.Put(autoPoll, 0, 12);
            var details = U.Grid("a", "* a");
            rtuWarning = U.Text("", 12, "Muted").Id("RtuWarning");
            pollInfo = U.Text("", 13, "Accent", true).Id("PollInfo");
            details.Put(rtuWarning.Space(0, 0, 8));
            details.Put(pollInfo, 0, 1);
            config.Put(details.Space(0, 11), 1, 0, 13);
            page.Put(U.Card(config, "Panel", 17));

            var split = page.Put(U.Grid("*", ".92* 14 1.18*"), 2);
            split.Put(FramesPanel());
            split.Put(ValuesPanel(), 0, 2);
            foreach (var box in new[] {unit, start, quantity}) box.TextChanged += (s, e) => PreviewRequest();
            function.SelectionChanged += (s, e) => PreviewRequest();
            pollInterval.TextChanged += (s, e) => ReadingControls();
            responseText.TextChanged += (s, e) => {
                if (!updatingResponse) ResetResult("响应已修改，请点击解析响应进行校验。", false);
            };
            regOrder.SelectionChanged += (s,e) => ShowRegisters();
            regType.SelectionChanged += (s,e) => ShowRegisters();
            if(pointRun)PreviewRequest();else RtuExample();
            return page;
        }

        FrameworkElement FramesPanel() {
            var area = U.Grid("a 12 *", "*");
            var framesPanel = U.Grid("a a a a a", "*");
            var outHead = U.Grid("*", "* a");
            outHead.Put(U.Line(U.Icon("arrow", "Accent"), U.Text("请求帧", 15, "Ink", true).Space(8)));
            outHead.Put(U.Btn("复制", () => Copy(requestText.Text), "ghost", "copy"), 0, 1);
            framesPanel.Put(outHead);
            requestText = U.Input("").Id("Request");
            requestText.IsReadOnly = true;
            requestText.FontSize = 16;
            requestText.Padding = new Thickness(12, 8, 12, 8);
            requestText.Background = U.Paint("#151C30");
            requestText.Foreground = requestText.CaretBrush = U.Paint("#71E7CE");
            requestText.Hint("站号、功能、地址、数量、CRC（低字节在前）");
            framesPanel.Put(requestText.Space(0, 4), 1);
            var inHead = U.Grid("*", "* a");
            inHead.Put(U.Line(U.Icon("left", "Success"), U.Text("响应帧", 15, "Ink", true).Space(8)));
            example = U.Btn("填入示例", RtuExample, "ghost").Id("RtuExample");
            inHead.Put(example, 0, 1);
            framesPanel.Put(inHead.Space(0, 6), 2);
            responseText = U.Area("", false, 2048).Id("Response").Hint("在线读取或粘贴一帧 HEX 响应离线解析");
            responseText.Height = 62;
            framesPanel.Put(responseText.Space(0, 3), 3);
            decode = U.Btn("解析响应", DecodeResponse, "std", "code").Id("Decode");
            var inspect = U.Btn("检查字节", () => RunSafe(() => InspectBytes(Bytes.ParseHex(responseText.Text))), "ghost");
            framesPanel.Put(U.Line(decode, inspect.Space(7)).Space(0, 10), 4);
            area.Put(U.Card(framesPanel, "Panel", 14));

            var monitor = U.Grid("42 1 *", "*");
            var heading = U.Grid("*", "* a").Space(15, 0, 9);
            heading.Put(U.Line(U.Icon("console", "Accent"), U.Text("总线监视", 15, "Ink", true).Space(8)));
            bus = new ListBox {
                BorderThickness = new Thickness(), Background = Brushes.Transparent, Padding = new Thickness(0),
                ItemContainerStyle = (Style)Application.Current.Resources[typeof(ListBoxItem)],
                Template = (ControlTemplate)Application.Current.Resources["logTemplate"],
                ItemTemplate = (DataTemplate)Application.Current.Resources["busFrame"]
            }.Id("Bus").Hint("最近 100 条读取请求和匹配响应，时间为连接内经过的时间。双击检查原始字节。");
            bus.MouseDoubleClick += (s,e) => InspectSelected(bus);
            bus.KeyDown += (s,e) => {
                if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; CopySelected(bus); }
            };
            var clear = U.Btn("", () => bus.Items.Clear(), "ghost", "trash").Hint("清空总线监视列表");
            heading.Put(U.Line(U.Btn("复制", () => CopySelected(bus), "ghost", "copy"), clear.Space(4)), 0, 1);
            monitor.Put(heading);
            monitor.Put(U.Rule(), 1);
            monitor.Put(bus.Space(6, 4, 6, 6), 2);
            var empty = U.Text("手动读取后，这里会显示请求和应答。", 12, "Muted");
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.IsHitTestVisible = false;
            monitor.Put(empty, 2);
            ((System.Collections.Specialized.INotifyCollectionChanged)bus.Items).CollectionChanged += (s,e) =>
                empty.Visibility = bus.Items.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            area.Put(U.Card(monitor), 2);
            return area;
        }

        FrameworkElement ValuesPanel() {
            var right = U.Grid("a a a * 9 .8*", "*");
            var heading = U.Grid("*", "* a");
            heading.Put(U.Text("寄存器与位", 16, "Ink", true));
            regType = U.Choice(0, 96, "UInt16", "Int16", "UInt32", "Int32", "Float32").Id("RegType").Hint("32 位模式每两只寄存器组成一个数值");
            regOrder = U.Choice(0, 85, "ABCD", "DCBA", "CDAB", "BADC").Id("RegOrder").Hint("32 位数值的四字节顺序，HEX 列始终保留原始字序");
            saveHistory = U.Btn("", ExportRegisters, "ghost", "csv").Id("SaveRegisters").Hint("导出最近 120 次成功读数的原始值 CSV");
            heading.Put(U.Line(regType, regOrder.Space(6), saveHistory.Space(4)), 0, 1);
            right.Put(heading);
            rtuStatus = U.Text("", 13, "Muted").Id("RtuStatus");
            rtuCount = U.Text("", 12, "Accent", true);
            var status = U.Grid("a", "* a").Space(0, 10, 0, 12);
            status.Put(rtuStatus.Space(0,0,7));
            status.Put(rtuCount, 0, 1);
            right.Put(status, 1);
            var columns = U.Grid("a", ".72* 1.2* 1.36* 1.36*");
            string[] names = { "地址", "原始 HEX", "当前值", "前一次" };
            for (int i = 0; i < names.Length; ++i)
                columns.Put(U.Text(names[i], 12, "Muted", true).Space(7), 0, i);
            right.Put(U.Box(columns, "Field", 8, 7, false), 2);
            registerList = new ListBox {
                Background = Brushes.Transparent, BorderThickness = new Thickness(), Padding = new Thickness(),
                ItemContainerStyle = (Style)Application.Current.Resources[typeof(ListBoxItem)],
                FontFamily = U.Mono, FontSize = 14,
                Template = (ControlTemplate)Application.Current.Resources["logTemplate"],
                ItemTemplate = (DataTemplate)Application.Current.Resources["registerRow"]
            }.Id("Registers").Hint("选择一行查看趋势，带色标的读数与上次不同。Ctrl+C 复制这一行。");
            VirtualizingPanel.SetVirtualizationMode(registerList, VirtualizationMode.Recycling);
            registerList.SelectionChanged += (s,e) => { if (!updatingRows) UpdateTrend(); };
            registerList.KeyDown += (s,e) => {
                if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && registerList.SelectedItem != null) {
                    Copy(registerList.SelectedItem.ToString()); e.Handled = true;
                }
            };
            right.Put(registerList.Space(0, 4, 0, 3), 3);
            var plotArea = U.Grid("32 *", "*");
            trend = new Scope { IsHitTestVisible = false, Focusable = false, Name = "Trend", Miniature = true };
            trendText = U.Text("", 13, "#E2EBFF", true).Id("TrendTitle");
            plotArea.Put(U.Line(U.Icon("plot", "#5AE7CC", 17), trendText.Space(8)).Space(14, 4));
            plotArea.Put(trend, 1);
            right.Put(U.Box(plotArea, "#141C30", 0, 11, false), 5);
            return U.Card(right, "Panel", 16);
        }

        void ShowRegisters() {
            bool words = function.SelectedIndex >= 2;
            regType.IsEnabled = words;
            regOrder.IsEnabled = words && Format >= RegisterFormat.UInt32;
            if (values == null) return;
            int selected = Math.Max(0, registerList.SelectedIndex);
            var rows = values.Rows(Format, regOrder.SelectedIndex);
            var current = registerList.ItemsSource as RegisterRow[];
            if (current != null && current.Length == rows.Length) {
                // Keep the virtualized containers and the user's scroll position.
                for (int i = 0; i < rows.Length; ++i) current[i].Update(rows[i]);
            } else {
                updatingRows = true;
                registerList.ItemsSource = rows;
                registerList.SelectedIndex = Math.Min(selected, rows.Length - 1);
                updatingRows = false;
            }
            rtuCount.Text = rows.Length + (words ? " 行" : " 位") + "  ·  " + rows.Count(r => r.Changed) + " 处变化";
            exportable = values;
            saveHistory.IsEnabled = true;
            UpdateTrend();
        }
        void UpdateTrend() {
            if (values == null || registerList.SelectedIndex < 0) {
                trend.Reset();
                trendText.Text = "选中一行查看趋势";
                return;
            }
            var row = (RegisterRow)registerList.SelectedItem;
            var points = values.Trend(registerList.SelectedIndex, Format, regOrder.SelectedIndex);
            trendText.Text = "地址 " + row.Address + "   ·   " + row.Value + "    /    " + points.Length + " 个有效点";
            trend.Set(points, new[] {"R" + row.Address});
            trend.Fit();
        }
        void ExportRegisters() {
            if (exportable == null || exportable.Count == 0) return;
            RunSafe(delegate {
                // Save the exact snapshot at the click, even if polling continues while the picker is open.
                var data = new StringWriter(CultureInfo.InvariantCulture);
                exportable.WriteCsv(data);
                string path = ChooseSave("CSV 原始寄存器|*.csv", "rtu-" + Timestamp() + ".csv");
                if (path == null) return;
                SafeFile.Text(path, w => w.Write(data.ToString()), true);
                Notify("已导出寄存器读数，列名为原始地址。");
            });
        }
    }
}

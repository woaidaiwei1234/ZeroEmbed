using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void AssertControlsFit(DependencyObject item) {
            var b = item as Button;
            if (b != null && b.IsVisible && b.ActualWidth > 0 && b.ActualHeight > 0) {
                var origin = b.TranslatePoint(new Point(), window);
                Check(origin.X >= -1 && b.TranslatePoint(new Point(b.ActualWidth, 0), window).X <= window.ActualWidth + 1,
                    "Outside window: " + b.Name + " " + b.Content + " x=" + origin.X + " w=" + b.ActualWidth);
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); ++i)
                AssertControlsFit(VisualTreeHelper.GetChild(item, i));
        }
        static void TestUiLayout() {
            OnBench(delegate {
                foreach (var size in new[] { new Size(900, 560), new Size(1140, 665), new Size(1280, 720) }) {
                    window.Width = size.Width;
                    window.Height = size.Height;
                    Flush();
                    Check(window.ActualHeight <= size.Height + 1 && window.ActualWidth <= size.Width + 1,
                        "Window exceeds the available work area");
                    for (int i = 0; i < 13; ++i) {
                        Click("Nav" + i);
                        AssertControlsFit(window);
                        if (size.Width == 900) {
                            var nav=Get<Button>("Nav"+i);
                            var glyph=nav.Content as MaterialDesignThemes.Wpf.PackIcon;
                            Check(glyph!=null && nav.ActualWidth-nav.Padding.Left-nav.Padding.Right>=glyph.Width,
                                "Compact nav has clipped icon "+i+" width="+nav.ActualWidth+" padding="+nav.Padding);
                            Shot("min-" + i);
                        }
                        if (i == 0) {
                            var send = Get<Button>("Send");
                            Check(send.TranslatePoint(new Point(0, send.ActualHeight), window).Y < window.ActualHeight);
                            var list = Get<ListBox>("Log");
                            int visible = 0;
                            for (int j = 0; j < list.Items.Count; ++j) {
                                var row = list.ItemContainerGenerator.ContainerFromIndex(j) as ListBoxItem;
                                if (row == null) continue;
                                double y = row.TranslatePoint(new Point(0,0), list).Y;
                                if (y + row.ActualHeight < 2 || y > list.ActualHeight - 2) continue;
                                ++visible;
                                Check(y >= -1 && y + row.ActualHeight <= list.ActualHeight + 1,
                                    "Log row clipped at " + y + " of " + list.ActualHeight);
                            }
                            Check(visible >= 3, "Log height " + list.ActualHeight + " has only " + visible + " rows");
                        }
                    }
                }
                Click("Theme");
                window.Width = 960;
                window.Height = 640;
                for (int i = 0; i < 13; ++i) {
                    Click("Nav" + i);
                    AssertControlsFit(window);
                    Check(Visual<MaterialDesignThemes.Wpf.Card>(window), "Page missing Material surface " + i);
                    Shot("dark-" + i);
                }
            });
        }
    }
}

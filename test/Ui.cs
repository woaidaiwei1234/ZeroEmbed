using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static Bench window;
        static T Get<T>(string name) where T : FrameworkElement {
            window.UpdateLayout();
            var element = Find<T>(window, name);
            if (element == null) throw new Exception("Visible control missing: " + name);
            return element;
        }
        static T Find<T>(DependencyObject item, string name) where T : FrameworkElement {
            T e = item as T;
            if (e != null && e.Name == name && e.IsVisible) return e;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); ++i) {
                T found = Find<T>(VisualTreeHelper.GetChild(item, i), name);
                if (found != null) return found;
            }
            return null;
        }
        static void Click(string name) {
            Button b = Get<Button>(name);
            Check(b.IsEnabled, name + " is disabled");
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Flush();
        }
        static void Flush() {
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            window.UpdateLayout();
        }
        static void Shot(string name) {
            Flush();
            if (Environment.GetEnvironmentVariable("ZE_SHOTS") == null) return;
            Directory.CreateDirectory("build/checks");
            var target = (FrameworkElement)window.Content;
            var bmp = new RenderTargetBitmap((int)target.ActualWidth, (int)target.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(target);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using (var file = File.Create("build/checks/" + name + ".png")) encoder.Save(file);
        }
        static void OnBench(Action run) {
            if (Application.Current == null) Program.Initialize();
            U.Theme(false);
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            // The executable enters Application.Run. Drive the same dispatcher
            // context here so awaited file operations resume on the window thread.
            var oldContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            window = new Bench { ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -12000, Top = -12000,
                Width = 1360, Height = 856 };
            window.Show();
            try { Flush(); run(); }
            finally { window.Close(); Flush(); SynchronizationContext.SetSynchronizationContext(oldContext); }
        }
        static void TestUiLaunch() {
            OnBench(delegate {
                Check(Get<TextBlock>("Source").Text.Contains("模拟"));
                Check(Get<ListBox>("Log").Items.Count > 5);
                var rows = Get<ListBox>("Log").Items.Cast<LogRow>().ToArray();
                for (int i = 1; i < rows.Length; ++i)
                    Eq(40L, rows[i].Packet.Ms - rows[i - 1].Packet.Ms);
                Click("Send");
                Shot("workbench");
                Click("Theme");
                Shot("workbench-night");
                Click("Theme");
                Click("Disconnect");
                Check(Get<TextBlock>("Source").Text.Contains("未连接"));
                Check(!Get<Button>("Send").IsEnabled);
                window.Width = 1024;
                window.Height = 680;
                Shot("compact");
            });
        }
        static void TestUiCommandDoesNotShiftClock() {
            OnBench(delegate {
                Click("Send");
                var list = Get<ListBox>("Log");
                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 1500) {
                    Flush();
                    LogRow last = (LogRow)list.Items[list.Items.Count - 1];
                    if (last.Packet.Ms > 8000 && last.Body.Contains(",")) {
                        Eq(0L, last.Packet.Ms % 40);
                        return;
                    }
                    Thread.Sleep(10);
                }
                Check(false, "Demo did not resume");
            });
        }
        static void TestUiSendDemo() {
            OnBench(delegate {
                Get<TextBox>("Outgoing").Text = "PING";
                Click("Send");
                Click("PauseLog");
                var list = Get<ListBox>("Log");
                Check(list.Items.Cast<object>().Any(item => item.ToString().Contains("PONG")));
                Click("PauseLog");
                Click("Freeze");
                Click("ExpandScope");
                Shot("scope");
                Click("ExpandScope");
                Click("Freeze");
                Check(Get<TextBox>("Outgoing").IsVisible);
            });
        }
    }
}

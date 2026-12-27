using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Md = MaterialDesignThemes.Wpf;

[assembly: AssemblyTitle("ZeroEmbed")]
[assembly: AssemblyProduct("ZeroEmbed")]
[assembly: AssemblyCompany("woaidaiwei1234")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace ZeroEmbed {
    internal static class Program {
        internal static void Initialize() {
            var app = new Application();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme"))
                app.Resources = (ResourceDictionary)XamlReader.Load(stream);
            U.Theme(false);
        }
        [STAThread]
        public static void Main() {
            try {
                Initialize();
                Application.Current.Run(new Bench());
            } catch (Exception ex) {
                MessageBox.Show("ZeroEmbed 无法继续运行。\n" + ex.GetBaseException().Message,
                    "ZeroEmbed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    internal sealed partial class Bench : Window {
        static readonly string[] Names = { "串口与波形", "捕获回放", "Modbus RTU", "字节与校验", "寄存器位", "固件转换", "电子计算", "板端接入", "设备与协议", "自动测试", "事件日志", "阶跃与时序", "Modbus 点表" };
        static readonly string[] Icons = { "wave", "history", "branch", "code", "chip", "file", "calc", "book", "project", "tests", "events", "plot", "stats" };
        readonly Button[] tabs = new Button[Names.Length];
        readonly FrameworkElement[] pages = new FrameworkElement[Names.Length];
        readonly Grid layout = U.Grid("*", "196 *");
        readonly Border host = new Border();
        readonly TextBlock title = U.Text("", 21, "Ink", true);
        readonly TextBlock source = U.Text("未连接", 13, "Accent", true).Id("Source");
        readonly TextBlock message = U.Text("", 12, "Muted");
        readonly TextBlock totals = U.Text("", 13, "Muted", false, true);
        readonly DispatcherTimer pulse = new DispatcherTimer(DispatcherPriority.Background);
        readonly Border sourceBadge;
        readonly Button configure, disconnect, themeButton, recordButton;
        readonly Md.Snackbar feedback;
        long hideFeedback;
        readonly Border root;
        readonly StackPanel menu, brand;
        readonly TextBlock brandName, version;
        readonly TextBlock[] groups = new TextBlock[2];
        int active = -1;
        bool compact, dark;
        DateTime noticeUntil;

        public Bench() {
            Title = "ZeroEmbed · 嵌入式调试台";
            FontFamily = U.Font;
            FontSize = 14;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = Math.Min(1376, SystemParameters.WorkArea.Width);
            Height = Math.Min(864, SystemParameters.WorkArea.Height);
            MinWidth = 780;
            MinHeight = 500;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            SetResourceReference(BackgroundProperty, "Paper");
            WindowChrome.SetWindowChrome(this, new WindowChrome {
                CaptionHeight = 59, ResizeBorderThickness = new Thickness(6),
                CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false
            });
            root = U.Box(layout, "Paper", 0, 0);
            Content = root;
            StateChanged += (s, e) => root.Padding = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
            var sidebar = U.Grid("68 * a", "*");
            layout.Put(U.Box(sidebar, "Rail", 0, 0, false));
            var logo = U.Box(U.Icon("wave", "#FFFFFF", 25), "Action", 6, 12, false);
            brandName = U.Text("ZeroEmbed", 20, "Ink", true);
            brand = sidebar.Put(U.Line(logo, brandName.Space(10)).Space(19));
            menu = new StackPanel().Space(12, 5, 12);
            sidebar.Put(U.Scroll(menu), 1);
            WindowChrome.SetIsHitTestVisibleInChrome(menu, true);
            foreach (int i in new[] { 0, 1, 8, 9, 10, 11, 2, 12, 3, 4, 5, 6 }) {
                int index = i;
                if (i == 0 || i == 3) {
                    var group = U.Text(i == 0 ? "连接与采集" : "离线工具", 12, "Muted", true).Space(15, i == 0 ? 10 : 24, 0, 7);
                    groups[i == 0 ? 0 : 1] = group;
                    menu.Children.Add(group);
                }
                tabs[i] = NavButton(index);
                menu.Children.Add(tabs[i]);
            }
            version = U.Text("v1.3.0    ·    Windows x64", 12, "Muted").Space(14, 12, 0, 19);
            tabs[7] = NavButton(7);
            sidebar.Put(U.Stack(new Border { Height = 1 }.WithBg("Outline").Space(8, 0, 8, 12),
                tabs[7], version).Space(12, 0, 12), 2);
            var main = layout.Put(U.Grid("68 * 48", "*"), 0, 1);
            var top = U.Grid("*", "* a a");
            main.Put(U.Box(top, "Panel", 0, 0, false));
            top.Put(title.Space(22));
            source.MaxWidth = 162;
            sourceBadge = U.Box(U.Line(new System.Windows.Shapes.Ellipse {
                Width = 7, Height = 7, Fill = U.Paint("#119580") }.Space(0, 0, 7), source), "Online", 0, 16, false);
            sourceBadge.VerticalAlignment = VerticalAlignment.Center;
            sourceBadge.Padding = new Thickness(12, 7, 12, 7);
            configure = U.Btn("连接设置", ConnectionDialog, "tonal", "settings").Id("Connect").Hint("连接设置  F2");
            disconnect = U.Btn("", Disconnect, "ghost", "disconnect").Id("Disconnect").Hint("断开当前连接");
            recordButton = U.Btn("录制", ToggleRecording, "std", "record").Id("Record").Hint("连续写入 .zcap 分卷  Ctrl+R");
            themeButton = U.Btn("", ChangeTheme, "ghost", "moon").Id("Theme").Hint("切换深浅色");
            var controls = top.Put(U.Line(sourceBadge, disconnect.Space(3), configure.Space(3),
                new Border { Width = 1, Height = 22 }.WithBg("Line").Space(14, 0, 14),
                recordButton, themeButton.Space(7)), 0, 1);
            WindowChrome.SetIsHitTestVisibleInChrome(controls, true);
            var frame = top.Put(U.Line(WindowButton("minus", "最小化", () => WindowState = WindowState.Minimized),
                WindowButton("square", "最大化或还原", () => WindowState = WindowState == WindowState.Maximized ?
                    WindowState.Normal : WindowState.Maximized), WindowButton("close", "关闭", Close)).Space(8, 0, 10), 0, 2);
            WindowChrome.SetIsHitTestVisibleInChrome(frame, true);
            main.Put(host.Space(20, 17, 20), 1);
            var status = main.Put(U.Grid("*", "* a").Space(23, 0, 23), 2);
            status.Put(message.Id("Status"));
            feedback = status.Put(new Md.Snackbar {
                Name = "Feedback", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 0, MaxWidth = 620, Foreground = Brushes.White, FontSize = 12, CornerRadius = new CornerRadius(9),
                IsHitTestVisible = false, Focusable = false, ClipToBounds = true, Margin = new Thickness(0, -1, 0, -1)
            });
            status.Put(totals.Space(10), 0, 1);

            SizeChanged += (s, e) => ResizeLayout();
            PreviewKeyDown += Keys;
            Navigate(0);
            StartDemo();
            pulse.Interval = TimeSpan.FromMilliseconds(33);
            pulse.Tick += (s, e) => Tick();
            Closed += (s, e) => {
                pulse.Stop();
                if (connection != null) connection.Dispose();
                if (recorder != null) recorder.Dispose();
            };
            Loaded += (s, e) => { ResizeLayout(); if (demo != null) simulated.Start(); pulse.Start(); };
        }

        Button WindowButton(string glyph, string description, Action action) {
            var b = U.Btn("", action, "ghost", glyph).Hint(description);
            b.Width = 37;
            return b;
        }
        Button NavButton(int i) {
            return U.Btn(Names[i], () => Navigate(i), "nav", Icons[i]).Id("Nav" + i)
                .Hint(Names[i] + (i < 9 ? "  Ctrl+" + (i + 1) : ""));
        }
        void ResizeLayout() {
            if (ActualWidth < 1 || ActualHeight < 1) return;
            double scale = Math.Min(1, Math.Min((ActualWidth - 2) / 924, (ActualHeight - 2) / 620));
            layout.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);
            WindowChrome.GetWindowChrome(this).CaptionHeight = 59 * scale;
            compact = ActualWidth / scale < 1140;
            layout.ColumnDefinitions[0].Width = new GridLength(compact ? 72 : 196);
            menu.Margin=compact?new Thickness(7,5,7,0):new Thickness(12,5,12,0);
            source.MaxWidth = compact ? 108 : 162;
            U.Content(configure, compact ? "连接" : "连接设置", "settings");
            version.Visibility = brandName.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            brand.Margin = new Thickness(compact ? 18 : 19, 0, 0, 0);
            foreach (var g in groups) g.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            host.Margin = compact ? new Thickness(12, 12, 12, 0) : new Thickness(20, 17, 20, 0);
            for (int i = 0; i < tabs.Length; ++i) {
                tabs[i].Height = compact ? 36 : 39;
                tabs[i].Padding=compact?new Thickness(0):new Thickness(12,0,12,0);
                U.Content(tabs[i], compact ? "" : Names[i], Icons[i]);
                tabs[i].HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            }
            tabs[7].Margin = new Thickness(0, 2, 0, compact ? 18 : 2);
        }
        void ChangeTheme() {
            dark = !dark;
            U.Theme(dark);
            U.Content(themeButton, "", dark ? "sun" : "moon");
        }
        void Keys(object sender, KeyEventArgs e) {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D1 && e.Key <= Key.D9)
                Navigate(e.Key - Key.D1);
            else if (e.Key == Key.F1) Navigate(7);
            else if (e.Key == Key.F2) ConnectionDialog();
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S) SaveCapture();
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R) {
                if (!e.IsRepeat && recordButton.IsEnabled) ToggleRecording();
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && active == 0) logFilter.Focus();
            else return;
            e.Handled = true;
        }
        void Navigate(int page) {
            if (active == page) return;
            if (active == 1) StopPlayback();
            if (active == 2) StopPolling();
            if (active == 9) CancelChecks();
            if (active == 12) CancelPoints();
            if (active == 0 && repeat != null) { StopCycle(); Notify("已停止定时发送。"); }
            active = page;
            title.Text = Names[page];
            for (int i = 0; i < tabs.Length; ++i) {
                if (i == page) tabs[i].SetResourceReference(BackgroundProperty, "Selected");
                else tabs[i].Background = Brushes.Transparent;
                tabs[i].SetResourceReference(ForegroundProperty, i == page ? "Active" : "NavText");
                tabs[i].FontWeight = i == page ? FontWeights.SemiBold : FontWeights.Normal;
            }
            if (pages[page] == null) {
                Func<FrameworkElement>[] views = { LiveView, ReplayView, RtuView, BytesView, BitsView, ImageView, CalcView, GuideView, ProjectView, ChecksView, EventsView, AnalysisView, PointsView };
                pages[page] = views[page]();
            }
            host.Child = pages[page];
            if (page != 7) tabs[page].BringIntoView();
            if (page == 8) SyncProject();
            if (page == 10 && events == null) TakeEvents();
            if (page == 1) PreparePlayback();
            if (page == 0) RefreshLive(true);
            UpdateStatus();
        }
        void Notify(string text, bool error = false) {
            message.Text = text;
            message.ToolTip = text;
            message.SetResourceReference(TextBlock.ForegroundProperty, error ? "Error" : "Accent");
            noticeUntil = DateTime.UtcNow.AddSeconds(error ? 10 : 5);
            if (!IsLoaded) return;
            feedback.Background = U.Paint(error ? "#952A40" : "#2D304D");
            var row = U.Grid("*", "a *");
            row.Put(U.Icon(error ? "error" : "success", error ? "#FFDFE1" : "#86F1D3", 17));
            row.Put(U.Text(text, 12, "#FFFFFF").Space(9), 0, 1);
            feedback.Message = new Md.SnackbarMessage { Content = row, Margin = new Thickness(12, 6, 12, 6) };
            feedback.IsActive = true;
            message.Opacity = 0;
            hideFeedback = uptime.ElapsedMilliseconds + (error ? 3800 : 2200);
        }
        void RunSafe(Action action) {
            try { action(); }
            catch (Exception ex) { Notify(ex.GetBaseException().Message, true); }
        }
        void Copy(string text) {
            RunSafe(delegate {
                if (string.IsNullOrEmpty(text)) throw new FormatException("暂无可复制内容。");
                Clipboard.SetText(text);
                Notify("已复制到剪贴板。");
            });
        }
        string ChooseSave(string filter, string name) {
            var dialog = new SaveFileDialog { Filter = filter, FileName = name, OverwritePrompt = false,
                AddExtension = true, CheckPathExists = true, Title = "另存为新文件" };
            if (dialog.ShowDialog(this) != true) return null;
            if (File.Exists(dialog.FileName)) { Notify("文件已存在。请换一个文件名，原件已保留。", true); return null; }
            return dialog.FileName;
        }
        static string Timestamp() { return DateTime.Now.ToString("yyyyMMdd-HHmmss"); }
    }
}

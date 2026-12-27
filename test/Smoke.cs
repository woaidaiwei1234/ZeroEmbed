using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Load the actual release assembly and enter a WPF dispatcher in a fresh process.
// This test never opens real ports, uses the clipboard, or displays user files.
internal static class Smoke {
    static int failed;
    static Window app;
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint PrivateExtractIcons(string path, int index, int w, int h, IntPtr[] icons, uint[] ids, uint n, uint flags);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    static T Find<T>(DependencyObject root, string id) where T : FrameworkElement {
        var element = root as T;
        if (element != null && element.Name == id) return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); ++i) {
            var item = Find<T>(VisualTreeHelper.GetChild(root, i), id);
            if (item != null) return item;
        }
        return null;
    }
    static T Get<T>(string id) where T : FrameworkElement {
        app.UpdateLayout();
        var item = Find<T>(app, id);
        if (item == null || !item.IsVisible) throw new Exception("Missing control " + id);
        return item;
    }
    static void Click(string id) {
        var b = Get<Button>(id);
        Check(b.IsEnabled, "disabled " + id);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Check(bool condition, string message) {
        if (!condition) throw new Exception(message);
    }
    static async Task Await(Func<bool> ready) {
        var clock = Stopwatch.StartNew();
        while (!ready()) {
            if (clock.ElapsedMilliseconds > 8000) throw new TimeoutException("No update");
            await Task.Delay(30);
        }
    }
    static async void Run(string path) {
        try {
            Check(Get<TextBlock>("Source").Text.Contains("模拟"), "Unexpected automatic connection");
            foreach (var name in new[] {"MaterialDesignThemes.Wpf", "MaterialDesignColors"}) {
                var component = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == name);
                Check(string.Equals(Path.GetDirectoryName(component.Location), Path.GetDirectoryName(path),
                    StringComparison.OrdinalIgnoreCase), "UI component is outside of the portable folder: " + name);
            }
            Check(Get<Button>("Record").IsEnabled, "Recording is unavailable");
            int initial = Get<ListBox>("Log").Items.Count;
            await Await(() => Get<ListBox>("Log").Items.Count > initial);
            Click("LiveZoomIn"); Click("LiveFit"); Click("Freeze"); Click("Send"); Click("Theme");
            Click("Nav1"); Click("Rewind"); Click("Play");
            await Await(() => Get<ListBox>("Frames").SelectedIndex > 0);
            Click("Nav2"); Click("Poll");
            Check(Get<ListBox>("Registers").Items.Count == 5, "Bad RTU reply");
            Get<TextBox>("PollInterval").Text = "100";
            Click("PollAuto");
            await Await(() => Get<ListBox>("Bus").Items.Count >= 8);
            Click("PollAuto");
            Check(Get<Button>("Poll").IsEnabled, "Continuous reads did not stop");
            Click("Nav3");
            Get<TextBox>("ByteInput").Text = "31 32 33 34 35 36 37 38 39";
            Check(Get<TextBlock>("CrcModbus").Text == "4B37", "Bad CRC");
            Click("Nav4"); Click("Bit31");
            Click("Nav5");
            Get<ComboBox>("Fill").SelectedIndex = 1;
            await Await(() => Get<TextBlock>("ImageCrc").Text == "F35E6BBD");
            Click("Nav6"); Click("Calc6");
            Check(Get<TextBlock>("CalcDetails").Text.Contains("0x79"), "Bad I2C address");
            Click("Nav8"); Click("ProtocolPanel"); Click("PreviewFrame");
            Check(Get<ListBox>("DecodedFields").Items.Count==2, "Frame decoding failed");
            Click("Nav9"); Click("ExampleRun");
            Check(Get<TextBlock>("RunStatus").Text.Contains("全部通过"), "Test replay failed");
            Click("Nav10"); Click("EventSample");
            Check(Get<TextBox>("EventDetails").Text.Contains("temp_C=85"), "Missing event sample");
            Click("Nav11"); Click("StepDemo");
            Check(Get<TextBlock>("StepAExcess").Text.Contains("27.44"),"Step response");
            Click("TimingPage");
            Check(Get<ListBox>("TimingRows").Items.Count==161,"Device timing");
            Click("Nav12");
            Check(Get<ListBox>("Points").Items.Count==6,"Point map");
            Click("PointOnce");
            Click("Nav7"); Click("TryPing"); Click("Disconnect");
            Check(!Get<Button>("Send").IsEnabled, "Send available when disconnected");
            var icons = new IntPtr[1];
            Check(PrivateExtractIcons(path, 0, 48, 48, icons, new uint[1], 1, 0) == 1 && icons[0] != IntPtr.Zero,
                "Executable has no embedded application icon");
            DestroyIcon(icons[0]);
            Console.WriteLine("Release smoke passed: local Material DLLs, live zoom, replay, polling, CRC, bits, async HEX, I2C, guide, projects, checks, logs, step analysis, timing, point map, disconnect and icon");
        } catch (Exception ex) {
            Console.Error.WriteLine(ex);
            failed = 1;
        } finally { app.Close(); }
    }
    [STAThread]
    static int Main(string[] args) {
        string path = Path.GetFullPath(args[0]);
        var binary = Assembly.LoadFrom(path);
        var entry = binary.GetType("ZeroEmbed.Program", true);
        entry.GetMethod("Initialize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        app = (Window)Activator.CreateInstance(binary.GetType("ZeroEmbed.Bench", true));
        app.ShowActivated = false;
        app.ShowInTaskbar = false;
        app.WindowStartupLocation = WindowStartupLocation.Manual;
        app.Left = -16000;
        app.Top = -16000;
        app.Width = 1160; app.Height = 730;
        app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Run(path)));
        Application.Current.Run(app);
        return failed;
    }
}

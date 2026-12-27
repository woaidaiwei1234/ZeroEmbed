using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Md = MaterialDesignThemes.Wpf;
using K = MaterialDesignThemes.Wpf.PackIconKind;

namespace ZeroEmbed {
    internal static class U {
        public static readonly FontFamily Font = new FontFamily("Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily Mono = new FontFamily("Consolas, Microsoft YaHei UI");
        static readonly Dictionary<string, SolidColorBrush> BrushesByName = new Dictionary<string, SolidColorBrush>();
        public static SolidColorBrush Paint(string color) {
            SolidColorBrush brush;
            if (!BrushesByName.TryGetValue(color, out brush)) {
                brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
                brush.Freeze();
                BrushesByName[color] = brush;
            }
            return brush;
        }
        public static void Colorize(FrameworkElement target, DependencyProperty prop, string key) {
            if (key.StartsWith("#", StringComparison.Ordinal)) target.SetValue(prop, Paint(key));
            else target.SetResourceReference(prop, key);
        }
        public static void Theme(bool dark) {
            var theme = (Md.CustomColorTheme)Application.Current.Resources.MergedDictionaries[0];
            theme.BaseTheme = dark ? Md.BaseTheme.Dark : Md.BaseTheme.Light;
            theme.PrimaryColor = Paint(dark ? "#C1C2FF" : "#5552C0").Color;
            string[,] colors = {
                { "Paper", "#F3F4FA", "#10121C" }, { "Panel", "#FFFFFF", "#1C2030" },
                { "Rail", "#ECEEF8", "#161926" }, { "Selected", "#DADDFE", "#373960" },
                { "Active", "#2E328A", "#E0E1FF" }, { "NavText", "#42475F", "#C1C5D9" },
                { "Field", "#F7F8FD", "#171B29" }, { "Line", "#DFE1EE", "#33394F" },
                { "Outline", "#BFC3D9", "#505875" }, { "Ink", "#202338", "#EEF0FF" },
                { "Muted", "#5C637E", "#B2B8D1" }, { "Accent", "#514EB7", "#C1C2FF" },
                { "Action", "#5552C0", "#5E5BCB" }, { "Tint", "#ECECFF", "#323559" },
                { "Success", "#006E62", "#75E9D3" }, { "Online", "#D6F5EC", "#0F413D" },
                { "Orange", "#9D4A12", "#FFBB7F" }, { "Error", "#BA2839", "#FFA9AB" },
                { "Alert", "#FDE6E8", "#502A3B" }
            };
            for (int i = 0; i < colors.GetLength(0); ++i)
                Application.Current.Resources[colors[i, 0]] = Paint(colors[i, dark ? 2 : 1]);
        }
        public static Grid Grid(string rows, string columns) {
            var g = new Grid();
            foreach (string part in rows.Split(' ')) g.RowDefinitions.Add(new RowDefinition { Height = Length(part) });
            foreach (string part in columns.Split(' ')) g.ColumnDefinitions.Add(new ColumnDefinition { Width = Length(part) });
            return g;
        }
        static GridLength Length(string s) {
            if (s == "a") return GridLength.Auto;
            if (s.EndsWith("*", StringComparison.Ordinal))
                return new GridLength(s.Length == 1 ? 1 : double.Parse(s.TrimEnd('*'), CultureInfo.InvariantCulture), GridUnitType.Star);
            return new GridLength(double.Parse(s, CultureInfo.InvariantCulture));
        }
        public static T Put<T>(this Grid g, T item, int row = 0, int col = 0, int span = 1) where T : UIElement {
            System.Windows.Controls.Grid.SetRow(item, row);
            System.Windows.Controls.Grid.SetColumn(item, col);
            System.Windows.Controls.Grid.SetColumnSpan(item, span);
            g.Children.Add(item);
            return item;
        }
        public static T Space<T>(this T element, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement {
            element.Margin = new Thickness(l, t, r, b);
            return element;
        }
        public static T Id<T>(this T element, string name) where T : FrameworkElement {
            element.Name = name;
            return element;
        }
        public static T Hint<T>(this T element, string hint) where T : FrameworkElement {
            element.ToolTip = hint;
            AutomationProperties.SetName(element, hint);
            return element;
        }
        public static StackPanel Line(params UIElement[] children) {
            var line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var child in children) line.Children.Add(child);
            return line;
        }
        public static StackPanel Stack(params UIElement[] children) {
            var panel = new StackPanel();
            foreach (var child in children) panel.Children.Add(child);
            return panel;
        }
        public static TextBlock Text(string caption, double size = 14, string color = "Ink", bool bold = false, bool mono = false) {
            var t = new TextBlock { Text = caption, FontSize = size, FontFamily = mono ? Mono : Font,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis };
            if (color != null) Colorize(t, TextBlock.ForegroundProperty, color);
            return t;
        }
        public static TextBlock Note(string text, string color = "Muted", double size = 13) {
            var note = Text(text, size, color);
            note.TextWrapping = TextWrapping.Wrap;
            note.TextTrimming = TextTrimming.None;
            note.LineHeight = Math.Ceiling(size * 1.7);
            return note;
        }
        public static StackPanel Heading(string icon, string title, double size = 16) {
            return Line(Icon(icon, "Accent", 20), Text(title, size, "Ink", true).Space(8));
        }
        public static Border Box(UIElement child, string background = "Panel", double inset = 16, double radius = 10, bool stroke = true) {
            var box = new Border { Child = child, CornerRadius = new CornerRadius(radius), Padding = new Thickness(inset),
                BorderThickness = new Thickness(stroke ? 1 : 0) };
            if (background != null) Colorize(box, Border.BackgroundProperty, background);
            if (stroke) box.SetResourceReference(Border.BorderBrushProperty, "Line");
            return box;
        }
        public static Md.Card Card(UIElement child, string background = "Panel", double inset = 0, double radius = 15) {
            var card = new Md.Card { Content = child, Padding = new Thickness(inset), UniformCornerRadius = radius,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            Colorize(card, Control.BackgroundProperty, background);
            card.SetResourceReference(Control.ForegroundProperty, "Ink");
            Md.ElevationAssist.SetElevation(card, Md.Elevation.Dp1);
            return card;
        }
        public static Border Rule() { return new Border { Height = 1 }.WithBg("Line"); }
        public static Border WithBg(this Border box, string color) { Colorize(box, Border.BackgroundProperty, color); return box; }
        public static Button Btn(string text, Action action, string style = "std", string icon = null) {
            var button = new Button { Style = (Style)Application.Current.Resources[style] };
            Content(button, text, icon);
            if (action != null) button.Click += (s, e) => action();
            return button;
        }
        public static void Content(Button button, string caption, string icon = null) {
            if (icon == null) button.Content = caption;
            else {
                var symbol = Icon(icon, null, button.Name.StartsWith("Nav", StringComparison.Ordinal) ? 21 : 18);
                symbol.SetBinding(Control.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
                button.Content = caption.Length == 0 ? (object)symbol :
                    Line(symbol.Space(0, 0, button.Name.StartsWith("Nav", StringComparison.Ordinal) ? 12 : 6), new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center });
            }
            if (caption.Length > 0) AutomationProperties.SetName(button, caption);
        }
        public static TextBox Input(string value = "", bool mono = true, int length = 256) {
            return new TextBox { Text = value, FontFamily = mono ? Mono : Font, MaxLength = length,
                VerticalAlignment = VerticalAlignment.Center };
        }
        public static TextBox Area(string value, bool readOnly = false, int length = 262144) {
            var box = Input(value, true, length);
            box.TextWrapping = TextWrapping.Wrap;
            box.VerticalAlignment = VerticalAlignment.Stretch;
            box.VerticalContentAlignment = VerticalAlignment.Top;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.AcceptsReturn = true;
            box.IsReadOnly = readOnly;
            box.Padding = new Thickness(12, 10, 10, 10);
            box.IsUndoEnabled = !readOnly;
            box.UndoLimit = readOnly ? 0 : 30;
            return box;
        }
        public static ComboBox Choice(int selected, double width, params string[] choices) {
            var combo = new ComboBox { Width = width };
            foreach (var item in choices) combo.Items.Add(item);
            combo.SelectedIndex = selected;
            return combo;
        }
        public static ScrollViewer Scroll(UIElement child) {
            return new ScrollViewer { Content = child, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }
        public static StackPanel Field(string label, FrameworkElement control) {
            AutomationProperties.SetName(control, label);
            return Stack(Text(label, 12, "Muted").Space(0, 0, 0, 6), control);
        }
        public static Border Pill(string label, string color = "Accent", string bg = "Tint") {
            var pill = Box(Text(label, 12, color, true), bg, 0, 4, false);
            pill.Padding = new Thickness(7, 3, 7, 3);
            pill.VerticalAlignment = VerticalAlignment.Center;
            return pill;
        }
        static readonly Dictionary<string, K> Icons = new Dictionary<string, K> {
            { "wave", K.Pulse },
            { "project", K.FolderCogOutline },
            { "tests", K.PlaylistCheck },
            { "events", K.TextBoxSearchOutline },
            { "history", K.History },
            { "branch", K.Lan },
            { "code", K.CodeTags },
            { "chip", K.Memory },
            { "file", K.FileSwapOutline },
            { "calc", K.CalculatorVariantOutline },
            { "book", K.BookOpenPageVariantOutline },
            { "plug", K.PowerPlugOutline },
            { "settings", K.TuneVariant },
            { "sun", K.WhiteBalanceSunny },
            { "moon", K.WeatherNight },
            { "pause", K.Pause },
            { "play", K.Play },
            { "send", K.Send },
            { "save", K.Download },
            { "import", K.Upload },
            { "expand", K.Fullscreen },
            { "shrink", K.FullscreenExit },
            { "trash", K.DeleteOutline },
            { "copy", K.ContentCopy },
            { "refresh", K.Refresh },
            { "search", K.Magnify },
            { "arrow", K.ArrowRight },
            { "close", K.Close },
            { "square", K.WindowMaximize },
            { "minus", K.WindowMinimize },
            { "folder", K.FolderOpenOutline },
            { "clock", K.TimerOutline },
            { "photo", K.CameraOutline },
            { "record", K.RecordCircleOutline },
            { "stop", K.StopCircleOutline },
            { "plot", K.ChartTimelineVariant },
            { "stats", K.ChartBoxOutline },
            { "zoomin", K.MagnifyPlusOutline },
            { "zoomout", K.MagnifyMinusOutline },
            { "fit", K.FitToScreenOutline },
            { "disconnect", K.LinkVariantOff },
            { "success", K.CheckCircleOutline },
            { "error", K.AlertCircleOutline },
            { "info", K.InformationOutline },
            { "csv", K.FileDelimitedOutline },
            { "left", K.ChevronLeft },
            { "right", K.ChevronRight },
            { "trigger", K.FlashOutline },
            { "console", K.ConsoleLine },
            { "links", K.Connection }
        };
        public static Md.PackIcon Icon(string key, string color = "Muted", double size = 18) {
            var icon = new Md.PackIcon { Kind = Icons[key], Height = size, Width = size,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (color != null) Colorize(icon, Control.ForegroundProperty, color);
            return icon;
        }
    }
}

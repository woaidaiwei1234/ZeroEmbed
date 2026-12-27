using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Shape = System.Windows.Shapes.Path;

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
            string[,] colors = {
                { "Paper", "#EEF3F6", "#0C1722" }, { "Panel", "#FFFFFF", "#132536" },
                { "Field", "#F6F9FB", "#10202E" }, { "Line", "#D9E2EA", "#2B4254" },
                { "Ink", "#162B3C", "#E9F2F7" }, { "Muted", "#566D80", "#A2B7C7" },
                { "Accent", "#007869", "#57DABA" }, { "Action", "#00796D", "#007A6C" },
                { "Tint", "#DEF5EF", "#16433F" }, { "Orange", "#A55012", "#FFBA75" },
                { "Error", "#B63732", "#FFA7A0" }, { "Alert", "#FFF1EB", "#4B302B" }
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
        public static Border Box(UIElement child, string background = "Panel", double inset = 16, double radius = 10, bool stroke = true) {
            var box = new Border { Child = child, CornerRadius = new CornerRadius(radius), Padding = new Thickness(inset),
                BorderThickness = new Thickness(stroke ? 1 : 0) };
            if (background != null) Colorize(box, Border.BackgroundProperty, background);
            if (stroke) box.SetResourceReference(Border.BorderBrushProperty, "Line");
            return box;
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
                var symbol = Icon(icon, null, 16);
                symbol.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
                button.Content = caption.Length == 0 ? (object)symbol :
                    Line(symbol.Space(0, 0, 7), new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center });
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
        public static readonly Dictionary<string, string> Vectors = new Dictionary<string, string> {
            {"wave", "M1 12 H5 L8 3 L12 21 L16 7 L19 12 H23"},
            {"history", "M3 10 A9 9 0 1 1 5 18 M3 4 V10 H9 M12 7 V12 L16 15"},
            {"branch", "M9 3 H15 V9 H9 Z M12 9 V13 M5 16 V13 H19 V16 M2 16 H8 V22 H2 Z M16 16 H22 V22 H16 Z"},
            {"code", "M7 5 L1 12 L7 19 M17 5 L23 12 L17 19 M14 3 L10 21"},
            {"chip", "M5 5 H19 V19 H5 Z M9 9 H15 V15 H9 Z M8 2 V5 M12 2 V5 M16 2 V5 M8 19 V22 M12 19 V22 M16 19 V22 M2 8 H5 M2 12 H5 M2 16 H5 M19 8 H22 M19 12 H22 M19 16 H22"},
            {"file", "M5 2 H14 L20 8 V22 H5 Z M14 2 V8 H20 M9 13 H16 M9 17 H14"},
            {"calc", "M5 2 H19 Q20 2 20 4 V20 Q20 22 19 22 H5 Q4 22 4 20 V4 Q4 2 5 2 M8 6 H16 V9 H8 Z M8 13 H9 M12 13 H13 M16 13 H17 M8 17 H9 M12 17 H13 M16 17 H17"},
            {"book", "M2 4 Q7 2 12 5 Q17 2 22 4 V20 Q17 18 12 21 Q7 18 2 20 Z M12 5 V21"},
            {"plug", "M5 8 H19 V11 A7 7 0 0 1 5 11 Z M8 3 V8 M16 3 V8 M12 18 V22"},
            {"settings", "M3 6 H9 M13 6 H21 M3 17 H13 M17 17 H21 M9 3 V9 H13 V3 Z M13 14 V20 H17 V14 Z"},
            {"sun","M7 12 A5 5 0 1 0 17 12 A5 5 0 1 0 7 12 M12 1 V3 M12 21 V23 M1 12 H3 M21 12 H23 M4 4 L5.5 5.5 M18.5 18.5 L20 20 M4 20 L5.5 18.5 M18.5 5.5 L20 4"},
            {"moon","M20 16 A10 10 0 0 1 8 3 A10 10 0 1 0 20 16 Z"},
            {"pause","M7 4 H9 V20 H7 Z M15 4 H17 V20 H15 Z"},
            {"play","M6 3 L20 12 L6 21 Z"},
            {"send","M2 11 L22 2 L14 22 L10 14 Z M10 14 L22 2"},
            {"save","M12 2 V15 M7 10 L12 15 L17 10 M4 15 V21 H20 V15"},
            {"import","M12 16 V3 M7 8 L12 3 L17 8 M4 16 V21 H20 V16"},
            {"expand","M3 9 V3 H9 M15 3 H21 V9 M3 15 V21 H9 M15 21 H21 V15"},
            {"shrink","M3 9 H9 V3 M15 3 V9 H21 M3 15 H9 V21 M15 21 V15 H21"},
            {"trash","M3 6 H21 M6 6 L7 21 H17 L18 6 M9 6 V3 H15 V6 M10 10 V17 M14 10 V17"},
            {"copy","M9 8 H20 V21 H9 Z M15 8 V3 H4 V16 H9"},
            {"refresh","M4 10 A8 8 0 0 1 19 7 L20 9 M20 4 V9 H15 M20 14 A8 8 0 0 1 5 17 L4 15 M4 20 V15 H9"},
            {"search","M17 10 A7 7 0 1 1 3 10 A7 7 0 1 1 17 10 M15 15 L21 21"},
            {"arrow","M4 12 H20 M13 5 L20 12 L13 19"},
            {"close","M5 5 L19 19 M5 19 L19 5"},
            {"square","M5 5 H19 V19 H5 Z"},
            {"minus","M4 12 H20"},
            {"folder","M2 5 H9 L11 8 H22 V20 H2 Z M3 11 H21"},
            {"clock","M21 12 A9 9 0 1 1 3 12 A9 9 0 1 1 21 12 M12 7 V12 L16 14"},
            {"photo","M2 7 H7 L9 4 H15 L17 7 H22 V20 H2 Z M16 13 A4 4 0 1 1 8 13 A4 4 0 1 1 16 13"}
        };
        public static Shape Icon(string key, string color = "Muted", double size = 18) {
            var path = new Shape { Data = Geometry.Parse(Vectors[key]), Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Width = size, Height = size, StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeThickness = 1.65 };
            if (color != null) Colorize(path, Shape.StrokeProperty, color);
            return path;
        }
    }
}

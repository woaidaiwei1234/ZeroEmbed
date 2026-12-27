using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Md = MaterialDesignThemes.Wpf;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static bool Visual<T>(DependencyObject item) {
            if (item is T) return true;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); ++i)
                if (Visual<T>(VisualTreeHelper.GetChild(item, i))) return true;
            return false;
        }
        static void TestUiMaterial() {
            OnBench(delegate {
                Check(Visual<Md.PackIcon>(Get<Button>("Send")), "Material icons missing");
                Check(Visual<Md.Ripple>(Get<Button>("Send")), "Button does not use Material template");
                Check(Visual<Md.Card>(window), "Missing Material cards");
                var filter = Get<TextBox>("Filter");
                filter.Text = "42";
                Flush();
                Check(filter.GetRectFromCharacterIndex(0).X >= 28, "Search icon overlaps the filter text");
                filter.Clear();
                Check(Application.Current.Resources.MergedDictionaries.OfType<Md.CustomColorTheme>().Any());
                var before = Get<Button>("Nav0").Background;
                Click("Theme");
                Check(before != Get<Button>("Nav0").Background, "Selected tab does not track the active palette");
                Click("Disconnect");
                Check(Get<Md.Snackbar>("Feedback").IsActive, "No feedback after disconnect");
            });
        }
    }
}

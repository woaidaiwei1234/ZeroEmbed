using System;
using System.Linq;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiReplay() {
            OnBench(delegate {
                Click("Send");
                Click("Nav1");
                var list = Get<ListBox>("Frames");
                int size = list.Items.Count;
                Check(size >= 201);
                Eq(size - 1, list.SelectedIndex);
                Click("Prev");
                Eq(size - 2, list.SelectedIndex);
                Click("Next");
                Eq(size - 1, list.SelectedIndex);
                Shot("replay");
                Click("Rewind");
                Eq(0, list.SelectedIndex);
                Click("Play");
                Await(() => list.SelectedIndex >= 2);
                Click("Play");
                Click("FrameToBytes");
                Check(Get<TextBox>("ByteInput").Text.Length > 0);
                Click("Nav0");
                Eq(1, Get<ListBox>("Log").Items.Cast<LogRow>().Count(r => !r.Rx));
                Click("Nav1");
                Eq(size, list.Items.Count);
                Click("Recapture");
                Check(list.Items.Count > size);
                window.Width = 960;
                window.Height = 640;
                Shot("replay-small");
            });
        }
    }
}

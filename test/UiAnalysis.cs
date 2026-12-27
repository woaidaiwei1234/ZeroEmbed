using System;
using System.Windows.Controls;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiAnalysis() {
            OnBench(delegate {
                Click("Nav11");Click("StepDemo");
                Check(Get<TextBlock>("StepAExcess").Text.Contains("27.44"));
                Check(Get<TextBlock>("StepASettle").Text.Contains("2150"));
                Check(Get<TextBlock>("StepBExcess").Text.Contains("4.28"));
                Eq(2,Get<ComboBox>("StepEdge").Items.Count);
                Shot("steps");
                Get<ComboBox>("StepBand").SelectedIndex=1;Flush();
                Check(Get<TextBlock>("StepASettle").Text.Contains("1500"));
                Get<ComboBox>("StepEdge").SelectedIndex=1;Flush();
                Check(Get<TextBlock>("StepAExcess").Text.Contains("26.18"));
                Get<ComboBox>("AnalysisSlot").SelectedIndex=1;Flush();
                Eq(1,Get<ComboBox>("StepClock").SelectedIndex);
                Get<ComboBox>("StepEdge").SelectedIndex=1;Flush();
                Click("StepRemove");
                Eq("—",Get<TextBlock>("StepBExcess").Text);
                Click("AnalysisCurrent");
                Check(Get<Button>("StepSave").IsEnabled==false || Get<ComboBox>("StepEdge").Items.Count>0);
            });
        }
        static void TestUiTiming() {
            OnBench(delegate {
                Click("Nav11");Click("StepDemo");Click("TimingPage");
                Eq(1,Get<ComboBox>("AnalysisSlot").SelectedIndex);
                Eq(161,Get<ListBox>("TimingRows").Items.Count);
                Check(Get<TextBlock>("TimingLost").Text.Contains("1"));
                Check(Get<TextBlock>("TimingInterval").Text.Contains("50"));
                Click("TimingFilter");
                Eq(6,Get<ListBox>("TimingRows").Items.Count);
                Get<ListBox>("TimingRows").SelectedIndex=2;Flush();
                Check(Get<Scope>("TimingPlot").Marker.HasValue);
                Check(Get<Button>("StepSave").IsEnabled);
                Shot("timing");
                Get<ComboBox>("AnalysisSlot").SelectedIndex=0;Flush();
                Eq(0,Get<ListBox>("TimingRows").Items.Count);
                Check(!Get<Button>("StepSave").IsEnabled);
            });
        }
    }
}

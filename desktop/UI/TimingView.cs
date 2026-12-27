using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        FrameworkElement MakeTiming() {
            var root=U.Grid("a 14 *","*");
            timingInterval=U.Text("—",20,"Accent",true,true).Id("TimingInterval");
            timingLost=U.Text("—",20,"Orange",true,true).Id("TimingLost");
            timingStatus=U.Text("",13,"Ink",true).Id("TimingStatus");
            timingSummary=U.Text("",13,"Muted").Id("TimingSummary");
            var stats=U.Grid("a","144 144 *");
            stats.Put(U.Stack(U.Text("采样周期中位数",12,"Muted"),timingInterval.Space(0,4)));
            stats.Put(U.Stack(U.Text("疑似缺失样本",12,"Muted"),timingLost.Space(0,4)),0,1);
            stats.Put(U.Stack(timingStatus,timingSummary.Space(0,6)),0,2);
            root.Put(U.Card(stats,"Panel",15));

            var body=U.Grid("1.12* a a * a","*");
            timingPlot=new Scope().Id("TimingPlot");
            body.Put(U.Box(timingPlot,"#151D32",6,12,false));
            timingFilter=U.Btn("只看异常与回绕",()=>{timingAlerts=!timingAlerts;TimingList();},"tonal").Id("TimingFilter");
            timingDetail=U.Text("",13,"Ink",true).Id("TimingDetail");
            body.Put(Workbench.Bar(timingDetail,timingFilter).Space(2,8,3,4),1);
            body.Put(U.Text(" 段        序号      采样 ms      接收 ms   状态",13,"Muted",false,true).Space(9,0,0,5),2);
            timingRows=body.Put(Workbench.List("TimingRows"),3);
            timingRows.FontFamily=U.Mono;timingRows.FontSize=13;
            body.Put(U.Text("横轴为电脑接收时间。仅统计同一段内序号连续的间隔。缺号、回绕、重复及疑似重启均保留原始两组时刻。",12,"Muted").Space(0,8),4);
            timingRows.SelectionChanged+=(s,e)=>SelectTimingRow();
            root.Put(U.Card(body,"Panel",15),2);
            return root;
        }
        void RefreshTiming() {
            var source=SelectedCase.Input;
            var t=source==null?new Timing():source.Clock;
            bool valid=t.Rows.Count>0;
            timingPlot.Reset();
            timingInterval.Text=t.IntervalCount==0?"—":NumMetric(t.Nominal)+" ms";
            timingLost.Text=valid?t.Lost.ToString():"—";
            string title=source==null?"未选择记录":source.Label;
            timingStatus.Text=valid?title+"   ·   "+t.Rows.Count+" 条    "+t.Segments+" 段    重复 "+t.Repeated+"    逆序 "+t.Old+
                "    回绕 "+t.Wraps+"    间隔异常 "+t.Irregular:title+"    没有板端时间戳";
            timingSummary.Text=valid?(t.IntervalCount==0?"暂无连续间隔":"间隔标准差    板端 "+NumMetric(t.DeviceDeviation)+" ms    电脑 "+
                NumMetric(t.PcDeviation)+" ms")+"    未计时 "+t.Untimed+" 条":
                "使用 ze_timed_csv 上报采样时刻。可点「示例」查看批量收包的影响。";
            timingStatus.ToolTip=timingStatus.Text;timingSummary.ToolTip=timingSummary.Text;
            timingPlot.Set(t.Rows.Where(r=>r.Advance==1).Select(r=>new Sample(r.Source.Ms,
                new[]{(double)r.DeviceDelta,(double)r.PcDelta})).ToArray(),new[]{"采样间隔","接收间隔"});
            timingPlot.Fit();
            stepSave.IsEnabled=timingFilter.IsEnabled=valid;
            TimingList();
        }
        void TimingList() {
            var source=SelectedCase.Input;
            var t=source==null?new Timing():source.Clock;
            U.Content(timingFilter,timingAlerts?"查看全部":"只看异常与回绕");
            timingRows.ItemsSource=t.Rows.Where(r=>!timingAlerts || (r.Flag!="正常" && r.Flag!="起点")).ToArray();
            timingPlot.Mark(null);
            timingDetail.Text=timingRows.Items.Count>0?"选择样本查看两端间隔":"当前筛选没有记录";
        }
        void SelectTimingRow() {
            var row=timingRows.SelectedItem as TimingRow;
            if(row==null)return;
            timingDetail.Text="序号 "+row.Source.Seq+"    "+row.Flag+(row.Advance==0?"":
                "    采样 Δ "+row.DeviceDelta+" ms     接收 Δ "+row.PcDelta+" ms");
            timingPlot.MarkNearest(row.Source.Ms);
        }
    }
}

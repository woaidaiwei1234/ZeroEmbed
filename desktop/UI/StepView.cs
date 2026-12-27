using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        sealed class StepCase {
            public AnalysisInput Input;
            public int Cmd,Feedback=1,Clock,Index;
            public StepResponse[] Edges=new StepResponse[0];
            public StepResponse Current {get{return Index>=0 && Index<Edges.Length?Edges[Index]:null;}}
            public void Load(AnalysisInput input) {
                Input=input;Cmd=Index=0;Feedback=input.Names.Length>1?1:-1;
                Clock=input.Clock.Segments==1 && input.Clock.Untimed==0?1:0;
            }
            public void Refresh(int band) {
                Edges=Input==null || Cmd<0 || Feedback<0 || Cmd==Feedback ? new StepResponse[0]:
                    StepResponse.Find(Clock==0?Input.Data:Input.Clock.DevicePlot(Clock),Cmd,Feedback,band);
                if(Index>=Edges.Length || Index<0)Index=0;
            }
        }
        readonly StepCase[] comparisons={new StepCase(),new StepCase()};
        ComboBox analysisSlot,stepCommand,stepFeedback,stepEdge,stepBand,stepClock;
        Button stepSave,stepRemove;
        Button[] analysisTabs;
        TextBlock stepFile,stepStatus,stepCaption,timingLost,timingInterval,timingStatus,timingSummary,timingDetail;
        readonly TextBlock[] stepLabels=new TextBlock[2];
        readonly TextBlock[,] metrics=new TextBlock[2,6];
        StepChart stepChart;
        FrameworkElement stepsPanel,timePanel;
        Scope timingPlot;
        ListBox timingRows;
        Button timingFilter;
        bool choosing,viewTiming,timingAlerts;
        StepCase SelectedCase {get{return comparisons[Math.Max(0,analysisSlot.SelectedIndex)];}}
        int Band {get{return stepBand.SelectedIndex==0?2:5;}}
        FrameworkElement AnalysisView() {
            var root=U.Grid("a 14 *","*");
            analysisTabs=new[]{
                U.Btn("阶跃对比",()=>AnalysisMode(false),"tonal","plot").Id("StepPage"),
                U.Btn("采样时序",()=>AnalysisMode(true),"ghost","stats").Id("TimingPage").Space(3)};
            analysisSlot=U.Choice(0,100,"记录 A","记录 B").Id("AnalysisSlot");
            stepSave=U.Btn("导出",SaveMetrics,"std","save").Id("StepSave");
            root.Put(U.Card(Workbench.Bar(U.Line(analysisTabs),
                U.Btn("示例",AnalysisExample,"ghost","play").Id("StepDemo"),
                analysisSlot.Space(4),U.Btn("取当前",()=>UseAnalysis(()=>new AnalysisInput("实时快照",plot)),"ghost").Id("AnalysisCurrent").Space(4),
                U.Btn("取回放",()=>UseAnalysis(delegate{
                    if(playback==null)throw new FormatException("请先打开回放文件。");
                    return AnalysisInput.From("回放快照",playback.Records,replayPlot.Protocol);
                }),"ghost").Id("AnalysisReplay"),U.Btn("打开",OpenAnalysis,"tonal","folder").Id("AnalysisOpen"),
                stepSave.Space(7)),"Panel",11));
            stepsPanel=root.Put(MakeSteps(),2);
            timePanel=root.Put(MakeTiming(),2);
            analysisSlot.SelectionChanged+=(s,e)=>{if(!choosing)RefreshAnalysis();};
            AnalysisExample();
            return root;
        }
        static AnalysisInput Fan(int n) {
            using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream(n==0?"FanA":"FanB"))
            using(var reader=new StreamReader(data))return AnalysisInput.From(
                n==0?"fan-step.csv":"fan-timed.csv",WaveCsv.Read(reader));
        }
        void AnalysisExample() {
            comparisons[0].Load(Fan(0));comparisons[1].Load(Fan(1));
            choosing=true;analysisSlot.SelectedIndex=viewTiming?1:0;stepBand.SelectedIndex=0;choosing=false;
            RefreshAnalysis();
        }
        void AnalysisMode(bool timing) {
            viewTiming=timing;
            if(timing && (SelectedCase.Input==null || SelectedCase.Input.Clock.Rows.Count==0)) {
                for(int i=0;i<2;i++)if(comparisons[i].Input!=null && comparisons[i].Input.Clock.Rows.Count>0){
                    choosing=true;analysisSlot.SelectedIndex=i;choosing=false;break;
                }
            }
            RefreshAnalysis();
        }
        void UseAnalysis(Func<AnalysisInput> create) {
            RunSafe(delegate { SelectedCase.Load(create());RefreshAnalysis(); });
        }
        void OpenAnalysis() {
            string file=OpenLocal("波形数据或收发记录|*.csv;*.zcap");
            if(file!=null)UseAnalysis(()=>AnalysisInput.Open(file,plot.Protocol));
        }
        void RefreshAnalysis() {
            Workbench.Select(analysisTabs,viewTiming?1:0);
            stepsPanel.Visibility=viewTiming?Visibility.Collapsed:Visibility.Visible;
            timePanel.Visibility=viewTiming?Visibility.Visible:Visibility.Collapsed;
            if(viewTiming)RefreshTiming();
            else RefreshSteps();
        }
        void SaveMetrics() {
            RunSafe(delegate {
                if(viewTiming){
                    var file=ChooseSave("采样明细|*.csv","timing-"+Timestamp()+".csv");
                    if(file==null)return;
                    SafeFile.Text(file,SelectedCase.Input.Clock.WriteCsv,true);
                    Notify("已导出完整时序表");return;
                }
                var text=new StringBuilder("record,device_segment,band_pct,"+StepResponse.Header+"\r\n");
                for(int i=0;i<2;i++) {
                    var slot=comparisons[i];
                    if(slot.Current!=null)text.Append(i==0?"A,":"B,").Append(slot.Clock).Append(',').Append(Band)
                        .Append(',').AppendLine(slot.Current.Row());
                }
                SaveText("阶跃指标|*.csv","step-"+Timestamp()+".csv",text.ToString(),true);
            });
        }
        FrameworkElement MakeSteps() {
            var root=U.Grid("*","242 14 *");
            stepFile=U.Text("",14,"Ink",true).Id("StepFile");
            stepStatus=U.Note("","Muted",12).Id("StepStatus");
            stepCommand=U.Choice(-1,double.NaN).Id("StepCommand");
            stepFeedback=U.Choice(-1,double.NaN).Id("StepFeedback");
            stepClock=U.Choice(-1,double.NaN).Id("StepClock");
            stepEdge=U.Choice(-1,double.NaN).Id("StepEdge");
            stepBand=U.Choice(0,double.NaN,"± 2%","± 5%").Id("StepBand");
            stepRemove=U.Btn("移除",delegate {
                comparisons[analysisSlot.SelectedIndex]=new StepCase();RefreshAnalysis();
            },"ghost","close").Id("StepRemove");
            var settings=U.Stack(Workbench.Bar(stepFile,stepRemove),U.Rule().Space(0,9,0,10),
                U.Field("指令通道",stepCommand),U.Field("反馈通道",stepFeedback).Space(0,10),
                U.Field("时间基准",stepClock).Space(0,10),U.Field("指令变化与时刻",stepEdge).Space(0,10),
                U.Field("误差带 · 按阶跃幅度",stepBand).Space(0,10),stepStatus.Space(0,13));
            root.Put(U.Card(U.Scroll(settings),"Panel",15));
            foreach(var box in new[]{stepCommand,stepFeedback,stepClock})box.SelectionChanged+=(s,e)=>{
                if(choosing)return;
                var slot=SelectedCase;slot.Cmd=stepCommand.SelectedIndex;slot.Feedback=stepFeedback.SelectedIndex;
                slot.Clock=Math.Max(0,stepClock.SelectedIndex);slot.Index=0;Recompute();
            };
            stepEdge.SelectionChanged+=(s,e)=>{
                if(choosing)return;
                SelectedCase.Index=stepEdge.SelectedIndex;ShowMetrics();
            };
            stepBand.SelectionChanged+=(s,e)=>{if(!choosing)Recompute();};
            var right=U.Grid("a * a a","*");
            stepCaption=U.Text("",13,"Muted").Id("StepCaption");
            right.Put(Workbench.Bar(U.Heading("plot","阶跃响应",16),stepCaption));
            stepChart=new StepChart().Id("StepChart");
            right.Put(U.Box(stepChart,"#151D32",5,12,false).Space(0,11,0,10),1);
            var table=U.Grid("24 24 24 24 24 24 24","1.15* * *");
            string[] keys={"Rise","Excess","Peak","PeakTime","Settle","Error"};
            string[] captions={"10% → 90%","超调 / 下冲","反馈极值","峰值时间","调节时间","末段稳态误差"};
            table.Put(U.Text("测量项",12,"Muted",true));
            for(int i=0;i<2;i++){
                string id=i==0?"A":"B";
                stepLabels[i]=table.Put(U.Text(id+"   记录",12,i==0?"Success":"Orange",true).Id("StepLabel"+id),0,i+1);
                for(int row=0;row<keys.Length;row++){
                    if(i==0)table.Put(U.Text(captions[row],13,"Muted"),row+1,0);
                    metrics[i,row]=table.Put(U.Text("—",14,"Ink",row==1 || row==4,true).Id("Step"+id+keys[row]),row+1,i+1);
                }
            }
            right.Put(table,2);
            right.Put(U.Text("横轴从各自的指令变化开始。纵轴为归一化响应，100% 表示新设定值。",12,"Muted").Space(0,7),3);
            root.Put(U.Card(right,"Panel",15),0,2);
            return root;
        }
        void RefreshSteps() {
            choosing=true;
            var slot=SelectedCase;var source=slot.Input;
            var names=source==null?new string[0]:source.Names;
            stepFile.Text=source==null?"请选择文件":source.Label;stepFile.ToolTip=stepFile.Text;
            stepCommand.ItemsSource=names;stepFeedback.ItemsSource=names;
            stepCommand.SelectedIndex=slot.Cmd;stepFeedback.SelectedIndex=slot.Feedback;
            stepClock.ItemsSource=new[]{"电脑接收 / CSV"}.Concat(Enumerable.Range(1,source==null?0:source.Clock.Segments)
                .Select(n=>"设备时间 · 第 "+n+" 段")).ToArray();
            stepClock.SelectedIndex=slot.Clock;
            stepRemove.IsEnabled=source!=null;
            choosing=false;Recompute();
        }
        void Recompute() {
            choosing=true;
            foreach(var slot in comparisons)slot.Refresh(Band);
            stepEdge.ItemsSource=SelectedCase.Edges;
            stepEdge.SelectedIndex=SelectedCase.Current==null?-1:SelectedCase.Index;
            choosing=false;ShowMetrics();
        }
        static string MetricMs(long? m){return m.HasValue?m+" ms":"—";}
        static string NumMetric(double d){return d.ToString("0.####",CultureInfo.InvariantCulture);}
        void ShowMetrics() {
            int count=0;
            for(int i=0;i<2;i++) {
                var slot=comparisons[i];var e=slot.Current;
                var label=stepLabels[i];
                label.Text=(i==0?"A   ":"B   ")+(slot.Input==null?"待载入":(slot.Clock==0?"PC   ":"设备   ")+slot.Input.Label);
                label.ToolTip=label.Text+(slot.Clock==0?" · 电脑接收 / CSV":" · 设备时间 "+slot.Clock);
                var values=e==null?null:new[]{MetricMs(e.Rise),e.Short?"观察不足":NumMetric(e.Excess)+" %",
                    Workbench.Value(e.Peak),MetricMs(e.PeakTime),e.Short?"观察不足":e.Settled.HasValue?MetricMs(e.Settled):"未确认",
                    e.Error.HasValue?NumMetric(e.Error.Value):"—"};
                for(int row=0;row<6;row++)metrics[i,row].Text=values==null?"—":values[row];
                if(e!=null)count++;
            }
            var current=SelectedCase.Current;
            stepStatus.Text=SelectedCase.Input==null?"切换记录 A / B，再打开文件或取快照。":
                current==null?"请选择同量纲的不同通道，并确认指令有跳变。":
                current.Short?"观察不足。请至少提供五个跨时刻的采样点。":
                "观察 "+current.Duration+" ms，共 "+(current.End-current.First)+" 点。误差取目标值减去末段 10% 均值。";
            stepCaption.Text=count==2?"A / B    ·    已对齐":count==1?"单次阶跃":"等待数据";
            stepSave.IsEnabled=count>0;
            stepChart.Show(comparisons[0].Current,comparisons[1].Current,Band);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;

namespace ZeroEmbed {
    internal sealed class AnalysisInput {
        public readonly string Label;
        public readonly Sample[] Data;
        public readonly string[] Names;
        public readonly Timing Clock;
        public AnalysisInput(string label,Telemetry trace) {
            if(trace.Count==0)throw new FormatException("没有采样数据，请检查协议或选择波形 CSV。");
            Label=label;Names=trace.Names;Data=trace.Snapshot();Clock=Timing.Measure(Data);
        }
        public static AnalysisInput Open(string path,FrameSpec spec=null) {
            bool csv=path.EndsWith(".csv",StringComparison.OrdinalIgnoreCase);
            return From(Path.GetFileName(path),csv?WaveCsv.Open(path):Capture.Open(path),csv?null:spec);
        }
        public static AnalysisInput From(string name,Packet[] rows,FrameSpec spec=null) {
            return new AnalysisInput(name,new Playback(rows).PlotThrough(rows.Length,spec));
        }
    }

    // Each distinct command transition owns the samples until the next one.
    // Thresholds are first observed crossings, without fabricated sub-sample
    // precision. Reference and feedback must have the same physical units.
    internal sealed class StepResponse {
        public long Edge,Duration,PeakTime;
        public long? Rise,Settled;
        public double Start,Target,Peak,Excess;
        public double? Error;
        public bool Short;
        public int First,End,Feedback;
        public Sample[] Source;
        public static StepResponse[] Find(Sample[] rows,int command,int feedback,int band) {
            if(command==feedback || command<0 || feedback<0 || band<1 || band>50 ||
                rows.Any(x=>x.Values.Length<=Math.Max(command,feedback)))throw new FormatException("请选用不同的指令和反馈通道。");
            var result=new List<StepResponse>();
            for(int i=1;i<rows.Length;) {
                double start=rows[i-1].Values[command],target=rows[i].Values[command];
                if(start==target) { i++;continue; }
                int end=i+1;
                while(end<rows.Length && rows[end].Values[command]==target)++end;
                var edge=new StepResponse { First=i,End=end,Feedback=feedback,Source=rows,Start=start,Target=target,
                    Edge=rows[i].Ms,Duration=rows[end-1].Ms-rows[i].Ms };
                edge.Measure(band);result.Add(edge);i=end;
            }
            return result.ToArray();
        }
        void Measure(int band) {
            double change=Target-Start;
            int lastOutside=First-1,extreme=First;
            long? t10=null;
            Peak=Source[First].Values[Feedback];
            for(int i=First;i<End;++i) {
                double value=Source[i].Values[Feedback];
                if((value-Peak)*Math.Sign(change)>0) {Peak=value;extreme=i;}
                double progress=(value-Start)/change;
                if(!t10.HasValue && progress>=0.1)t10=Source[i].Ms;
                if(!Rise.HasValue && progress>=0.9)Rise=Source[i].Ms-t10.Value;
                if(Math.Abs(value-Target)>Math.Abs(change)*band/100)lastOutside=i;
            }
            PeakTime=Source[extreme].Ms-Edge;
            Excess=Math.Max(0,100*(Peak-Target)/change);
            Short=End-First<5 || Duration<=0;
            if(Short){Rise=null;return;}
            int inside=lastOutside+1;
            // A single point in band at the end is not enough evidence.
            if(inside+2<End && Source[inside].Ms<Source[End-1].Ms)
                Settled=Source[inside].Ms-Edge;
            int count=Math.Max(2,(int)Math.Ceiling((End-First)*0.1));
            double sum=0;
            for(int i=End-count;i<End;i++)sum+=Source[i].Values[Feedback];
            Error=Target-sum/count;
        }
        public override string ToString() {
            return string.Format(CultureInfo.InvariantCulture,"{0:G6} → {1:G6}    {2} ms",Start,Target,Edge);
        }
        public const string Header="edge_ms,start,target,duration_ms,rise_fall_ms,extreme,peak_ms,excess_pct,settled_ms,tail_error,status";
        public string Row() {
            return string.Format(CultureInfo.InvariantCulture,
                "{0},{1:G12},{2:G12},{3},{4},{5:G12},{6},{7:G9},{8},{9:G9},{10}",
                Edge,Start,Target,Duration,Rise,Peak,PeakTime,Excess,Settled,Error,
                Short?"SHORT":Settled.HasValue?"IN_BAND":"UNCONFIRMED");
        }
    }
}

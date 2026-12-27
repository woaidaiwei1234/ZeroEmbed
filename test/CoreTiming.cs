using System;
using System.IO;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestTimingTextAndCsv() {
            string wire="@4294967295,4294967280|rpm:1200,temp_C:-0.05\r\n@0,4|rpm:1250,temp_C:24.60\n";
            var bytes=Bytes.Text(wire);
            for(int split=0;split<=bytes.Length;split++) {
                var tel=new Telemetry();
                tel.Feed(8,bytes.Take(split).ToArray());
                tel.Feed(10,bytes.Skip(split).ToArray());
                Eq(2,tel.Count);Eq("temp_C",tel.Names[1]);
                var rows=tel.Snapshot();
                Eq(split==bytes.Length?8L:10L,rows[1].Ms);Near(-0.05,rows[0].Values[1]);
                Eq(uint.MaxValue,rows[0].Seq.Value);Eq(4u,rows[1].DeviceMs.Value);
                var s=Timing.Measure(rows);
                Eq(0L,s.Lost);Eq(1,s.Segments);Eq(1,s.Wraps);
                Near(20,s.Nominal);Eq(20L,s.DevicePlot(1)[1].Ms);
            }
            var report=new StringWriter();
            RecordingSeries.Csv(new[]{new Packet(300,true,bytes)},report);
            var roundTrip=new Playback(WaveCsv.Read(new StringReader(report.ToString()))).PlotThrough(2);
            Eq(2,roundTrip.Count);
            var row=roundTrip.Snapshot()[0];
            Eq(300L,row.Ms);Eq((uint)4294967280,row.DeviceMs.Value);Eq(uint.MaxValue,row.Seq.Value);
            var csv=new StringWriter();
            Telemetry.WriteCsv(csv,roundTrip.Snapshot(),roundTrip.Names);
            Eq(report.ToString(),csv.ToString());
            Reject(()=>WaveCsv.Read(new StringReader("ms,@seq,@device_ms,A\n0,1,-1,2\n")));
            var bad=new Telemetry();
            bad.Feed(0,Bytes.Text("@-1,0|1\n@1,4294967296|1\n@7|4\n@1,2|3\n4\n"));
            Eq(3L,bad.Skipped);Eq(2,bad.Count);
            Reject(()=>Telemetry.WriteCsv(new StringWriter(),bad.Snapshot()));
            Reject(()=>RecordingSeries.Csv(new[]{new Packet(0,true,Bytes.Text("2\n@0,0|1\n"))},new StringWriter()));
        }

        static void TestTimingJitterGapRestart() {
            var plot=new Telemetry();
            plot.Feed(52,Bytes.Text("@100,500|0\n@101,510|1\n"));
            plot.Feed(94,Bytes.Text("@103,530|3\n@103,530|3\n@102,520|2\n@104,540|4\n"));
            plot.Feed(140,Bytes.Text("@105,566|5\n@0,2|6\n@1,12|7\n@2,22|8\n"));
            var s=Timing.Measure(plot.Snapshot());
            Eq(1L,s.Lost);Eq(1,s.Repeated);Eq(1,s.Old);Eq(2,s.Segments);
            Eq(1,s.Irregular);Near(10,s.Nominal);Check(s.PcDeviation>s.DeviceDeviation);
            Eq(5,s.DevicePlot(1).Length);Eq(20L,s.DevicePlot(2).Last().Ms);
            Eq(2,s.Rows[7].Segment);
            Eq(10,s.Rows.Count);
            var single=Timing.Measure(new[]{new Sample(42,new[]{1.0})});
            Eq(0,single.Rows.Count);
        }

        static void TestStepReferenceAndBounds() {
            var data=AnalysisInput.Open("samples/fan-step.csv");
            var curves=StepResponse.Find(data.Data,0,1,2);
            Eq(2,curves.Length);
            var up=curves[0];var down=curves[1];
            Eq(2000L,up.Edge);Eq(250L,up.Rise.Value);Near(27.44,up.Excess);
            Eq(2150L,up.Settled.Value);Near(88.72,up.Peak);
            Eq(650L,up.PeakTime);Eq(6000L,down.Edge);Eq(250L,down.Rise.Value);
            Check(Math.Abs(down.Excess-26.181818)<0.0001);Near(33.36,down.Peak);
            Eq(1650L,down.Settled.Value);Check(!up.Short && !down.Short);
            curves=StepResponse.Find(data.Data,0,1,5);
            Eq(1500L,curves[0].Settled.Value);Eq(1450L,curves[1].Settled.Value);
            Reject(()=>StepResponse.Find(data.Data,0,0,2));
            var shortData=data.Data.Take(43).ToArray();
            var brief=StepResponse.Find(shortData,0,1,2)[0];
            Check(brief.Short && !brief.Settled.HasValue && !brief.Rise.HasValue && !brief.Error.HasValue);
            Eq(0,StepResponse.Find(data.Data.Take(35).ToArray(),0,1,2).Length);
        }

        static void TestStepFinishingAndSteadyState() {
            var rows=Enumerable.Range(0,21).Select(i=>new Sample(i*20,new[]{i==0?0.0:100.0,
                i==0?0:i==1?10:i==2?90:i<8?120:i==15?97:99})).ToArray();
            var a=StepResponse.Find(rows,0,1,2)[0];
            Eq(20L,a.Rise.Value);Near(20,a.Excess);Eq(300L,a.Settled.Value);Near(1,a.Error.Value);
            rows[20].Values[1]=97;
            var b=StepResponse.Find(rows,0,1,2)[0];Check(!b.Settled.HasValue);
            rows[20].Values[1]=100;
            var c=StepResponse.Find(rows,0,1,5)[0];Eq(140L,c.Settled.Value);
        }
    }
}

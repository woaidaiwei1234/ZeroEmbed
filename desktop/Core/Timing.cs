using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;

namespace ZeroEmbed {
    // The wire clock never replaces the receive clock in a capture. This
    // projection is optional and derived from a snapshot of the channel set.
    internal sealed class TimingRow {
        public Sample Source;
        public int Segment;
        public long Elapsed, DeviceDelta, PcDelta;
        public uint Advance;
        public string Flag;
        public bool Accepted=true;
        public override string ToString() {
            return string.Format(CultureInfo.InvariantCulture,"{0,3} {1,11}  {2,11}  {3,11}   {4}",
                Segment, Source.Seq, Source.DeviceMs, Source.Ms, Flag);
        }
    }
    internal sealed class Timing {
        public int Repeated,Old,Wraps,Irregular,Segments,Untimed;
        public long Lost;
        public double Nominal,DeviceDeviation,PcDeviation;
        public readonly List<TimingRow> Rows=new List<TimingRow>();
        public int IntervalCount;
        public static Timing Measure(IEnumerable<Sample> data) {
            var t=new Timing();
            TimingRow last=null;
            foreach(var s in data) {
                if(!s.Seq.HasValue) { t.Untimed++;continue; }
                var item=new TimingRow {Source=s,Segment=t.Segments,Flag="正常"};
                t.Rows.Add(item);
                if(last==null) {item.Segment=++t.Segments;item.Flag="起点";last=item;continue;}
                uint seq=s.Seq.Value,ms=s.DeviceMs.Value;
                uint a=last.Source.Seq.Value,b=last.Source.DeviceMs.Value;
                uint advance=unchecked(seq-a),elapsed=unchecked(ms-b);
                item.PcDelta=s.Ms-last.Source.Ms;
                if(advance==0 && elapsed==0) {
                    ++t.Repeated;item.Flag="重复";item.Accepted=false;continue;
                }
                // Modular differences are only unambiguous within half a
                // counter period. A return near boot is a new clock segment.
                if(advance>=0x80000000u || elapsed>=0x80000000u || advance==0) {
                    if((seq==0 && ms<b && (a>1 || b-ms>1000)) ||
                       (ms<b && seq<a && seq<32 && b-ms>1000)) {
                        item.Segment=++t.Segments;item.Flag="疑似重启";last=item;continue;
                    }
                    ++t.Old;item.Flag="逆序或计数冲突";item.Accepted=false;continue;
                }
                item.Advance=advance;item.DeviceDelta=elapsed;
                item.Elapsed=last.Elapsed+elapsed;
                if(advance>1) {
                    t.Lost+=advance-1;item.Flag="缺号 "+(advance-1);
                }
                if(seq<a || ms<b) {
                    ++t.Wraps;item.Flag=advance>1?"回绕 · "+item.Flag:"回绕";
                }
                last=item;
            }
            var good=t.Rows.Where(x=>x.Advance==1).ToArray();
            int n=t.IntervalCount=good.Length;
            if(n!=0) {
                var ds=good.Select(x=>x.DeviceDelta).OrderBy(x=>x).ToArray();
                t.Nominal=(ds[(n-1)/2]+ds[n/2])*0.5;
                t.DeviceDeviation=Spread(good.Select(x=>x.DeviceDelta));
                t.PcDeviation=Spread(good.Select(x=>x.PcDelta));
                foreach(var row in good) {
                    if(n<3 || Math.Abs(row.DeviceDelta-t.Nominal)<=Math.Max(1,t.Nominal*0.25))continue;
                    ++t.Irregular;
                    row.Flag=(row.Flag=="正常"?"":row.Flag+" · ")+"间隔 "+row.DeviceDelta+" ms";
                }
            }
            return t;
        }
        static double Spread(IEnumerable<long> times) {
            double mean=times.Average();
            return Math.Sqrt(times.Average(x=>(x-mean)*(x-mean)));
        }
        public Sample[] DevicePlot(int segment) {
            return Rows.Where(r=>r.Segment==segment && r.Accepted)
                .Select(r=>new Sample(r.Elapsed,r.Source.Values)).ToArray();
        }
        public void WriteCsv(TextWriter output) {
            output.WriteLine("segment,seq,device_ms,pc_ms,elapsed_ms,device_dt_ms,pc_dt_ms,missing,status");
            foreach(var r in Rows)output.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4},{5},{6},{7},{8}",r.Segment,r.Source.Seq,r.Source.DeviceMs,
                r.Source.Ms,r.Accepted?r.Elapsed.ToString(CultureInfo.InvariantCulture):"",
                r.Advance>0?r.DeviceDelta.ToString(CultureInfo.InvariantCulture):"",
                r.Advance>0?r.PcDelta.ToString(CultureInfo.InvariantCulture):"",r.Advance>0?r.Advance-1:0,r.Flag));
        }
    }
}

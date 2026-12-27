using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static readonly string basicChecks="链路 | PING | PONG | 500\n周期 | HEX 01 03 00 00 00 05 85 C9 | REG 3 40 40 | 1000";
        static Packet Q(long ms,bool rx,string data){return new Packet(ms,rx,Bytes.Text(data));}
        static void TestCheckCapturedBench() {
            var steps=CheckPlan.Parse(basicChecks);
            var data=Capture.Open("samples/bench.zcap");
            var report=steps.Replay(data);
            Check(report.Passed);
            Eq(2,report.Items.Count);
            Eq(1L,report.Items[1].Elapsed);
            Check(report.Text().Contains("5C DD") && report.Text().Contains("40"));
            data.Last().Data[10]=100;
            var bad=steps.Replay(data);
            Eq("CRC",bad.Items.Last().Code);Check(!bad.Passed);
            data[data.Length-1]=new Packet(8011,true,Bytes.WithCrc(data.Last().Data.Take(13).ToArray()));
            Eq("RANGE",steps.Replay(data).Items.Last().Code);
            Check(steps.Replay(data).Text().Contains("100"));
            Eq("MISSING",steps.Replay(data.Take(141)).Items.Last().Code);
            Reject(()=>CheckPlan.Parse("a | PING | REG 5 0 1 | 10"));
            Reject(()=>CheckPlan.Parse(basicChecks.Replace("REG 3","REG 8")));
        }
        static void TestCheckTimeoutSplitAndNoise() {
            var plan=CheckPlan.Parse("ping | PING | PONG | 300");
            var tx=Q(99,false,"PING\n");
            Eq("MISSING",plan.Replay(new[]{Q(1,true,"PONG\n")}).Items.First().Code);
            Eq("INCOMPLETE",plan.Replay(new[]{tx}).Items.First().Code);
            Eq("TIMEOUT",plan.Replay(new[]{tx,Q(400,true,"PONG\n")}).Items.First().Code);
            Eq("MISMATCH",plan.Replay(new[]{tx,Q(100,true,"xxPONG\n")}).Items.First().Code);
            Check(plan.Replay(new[]{tx,Q(109,true,"x\nPO"),Q(399,true,"NG\r\n")}).Passed);
            Check(!plan.Replay(new[]{tx,Q(100,false,"INFO\n"),Q(101,true,"PONG\n")}).Passed);
            var h=CheckPlan.Parse("ok | HEX 0001 | HEX AA AA 55 | 300");
            Check(h.Replay(new[]{new Packet(0,false,new byte[]{0,1}),new Packet(2,true,new byte[]{170,170}),new Packet(2,true,new byte[]{170,85})}).Passed);
            var v=CheckPlan.Parse("a | TEMP | VALUE temp -14.1 0 | 300");
            Check(v.Replay(new[]{Q(2,false,"TEMP\n"),Q(4,true,"temp:-12.8,sp:1\n")}).Passed);
            Check(v.Replay(new[]{Q(2,false,"TEMP\n"),new Packet(20,true,SensorPacket())},SensorSpec()).Passed);
            Reject(()=>CheckPlan.Parse("a | foo | VALUE temp 10 0 | 500"));
            Reject(()=>CheckPlan.Parse("a | HEX 0 | yes | 500"));
            Reject(()=>CheckPlan.Parse("a | foo | bar | 0"));
            Reject(()=>CheckPlan.Parse("a | @foo | bar | 500"));
            var book=new CommandBook();
            book.Add("basic","PING",0,1);
            Eq("PING\r\n",Bytes.Utf8(CheckPlan.Parse("a | @basic | PONG | 500",book).Steps[0].Tx));
        }
        static void TestProjectIncludesChecks() {
            var project=DeviceProject.Parse(ProjectFile.Load("samples/sensor.zeprofile"));
            project.Checks=basicChecks;
            var roundtrip=DeviceProject.Parse(project.Save());
            Eq(basicChecks,roundtrip.Checks);
            Reject(()=>DeviceProject.Parse(project.Save().Replace("REG 3 40 40","REG 3 40 4")));
            var saved=CheckPlan.Parse("timing | PING | PONG | 1000").Replay(new[]{
                Q(86400010,false,"PING\n"),Q(86400012,true,"PONG\n")});
            Check(saved.Passed);Eq(2L,saved.Items[0].Elapsed);
        }
        static void TestEventLogFiltering() {
            var list=Capture.Open("samples/events.zcap");
            var ev=LogTrace.Parse(list);
            Check(ev.Entries.Count>=4);
            var f=ev.Filter("ERROR","motor","温度").Single();
            Eq("00:00:04.010",f.Stamp); Check(f.Text.Contains("过高")); Check(f.StartIndex<f.EndIndex);
            Check(ev.Slice(f,0).Length>=2);
            Check(ev.Slice(f,100).Any(p=>!p.Rx));
            Check(ev.Filter("WARN","","").Any());
            var input=new[]{Q(1,false,"E/tx: error\n"),Q(2,true,"I/tag: running\nE (33) pwm: limit\n2.3,4\n"),Q(3,true,"[WARN][ctrl] αβ\r\n")};
            var parsed=LogTrace.Parse(input);
            Eq(3,parsed.Entries.Count);
            Eq("ERROR",parsed.Entries[1].Level);
            Eq("pwm",parsed.Entries[1].Module);
            Eq(1,parsed.Filter("INFO","tag","RUN").Count());
            Eq(1,parsed.Filter("WARN","ctrl","β").Count());
            Eq(0,LogTrace.Parse(new[]{Q(0,true,"[ERROR][abc] incomplete")}).Entries.Count);
            Eq(0,LogTrace.Parse(new[]{Q(0,true,new string('a',2100)+"\n")}).Entries.Count);
        }
    }
}

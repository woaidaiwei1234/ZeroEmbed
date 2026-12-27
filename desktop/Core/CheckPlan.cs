using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;

namespace ZeroEmbed {
    internal sealed class CheckStep {
        public readonly string Name, Expect;
        public readonly byte[] Tx, Needle;
        public readonly int Timeout, Register = -1;
        public readonly string Channel;
        public readonly double Low, High;

        static byte[] Payload(string cmd,CommandBook book) {
            string[] endings={"\n","\r\n","\r",""};
            if (cmd.StartsWith("@",StringComparison.Ordinal)) {
                var p=book==null?null:book.Items.FirstOrDefault(x=>x.Name==cmd.Substring(1));
                if (p==null) throw new FormatException("未找到命名指令 "+cmd);
                return Bytes.Outgoing(p.Text,p.Kind==1,endings[p.Ending]);
            }
            if (cmd.StartsWith("HEX ",StringComparison.Ordinal))return Bytes.Outgoing(cmd.Substring(4),true,"");
            string[] prefixes={"LF ","CRLF ","CR ","RAW "};
            for(int i=0;i<prefixes.Length;i++) if(cmd.StartsWith(prefixes[i],StringComparison.Ordinal))
                return Bytes.Outgoing(cmd.Substring(prefixes[i].Length),false,endings[i]);
            return Bytes.Outgoing(cmd,false,"\n");
        }
        public CheckStep(string line,CommandBook book) {
            string[] values=line.Split('|').Select(x=>x.Trim()).ToArray();
            if(line.Length>4096 || values.Length!=4 || values.Any(x=>x.Length==0 || x.Any(char.IsControl)) || values[0].Length>48)
                throw new FormatException("每行填写 名称 | 指令 | 预期 | 超时毫秒。");
            Name=values[0];Tx=Payload(values[1],book);Expect=values[2];Timeout=Calc.Int(values[3],50,60000);
            var a=Expect.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(a[0]=="REG" || a[0]=="VALUE") {
                if(a.Length!=4)throw new FormatException("范围检查格式为 REG 地址 下限 上限 或 VALUE 通道 下限 上限。");
                Low=FrameField.Number(a[2]);High=FrameField.Number(a[3]);
                if(Low>High)throw new FormatException("下限不能大于上限。");
                if(a[0]=="REG") {
                    Rtu.Validate(Tx);
                    int first=Rtu.Read16(Tx,2);
                    Register=Calc.Int(a[1],first,first+Rtu.Read16(Tx,4)-1)-first;
                } else Channel=a[1];
            } else if (a[0]=="HEX") {
                if(a.Length<2)throw new FormatException("请指定预期字节。");
                Needle=Bytes.Outgoing(Expect.Substring(4),true,"");
            } else if(Bytes.Text(Expect).Length>4096)throw new FormatException("预期文本超出 4096 字节。");
        }
    }

    internal sealed class CheckResult {
        public CheckStep Step;
        public string Code, Actual, Sample;
        public long At, Elapsed;
        public string Status {
            get {
                switch(Code) {
                    case "PASS":return "通过";
                    case "CRC":return "帧校验失败";
                    case "RANGE":return "超出范围";
                    case "TIMEOUT":return "等待超时";
                    case "MISSING":return "缺少请求";
                    case "INCOMPLETE":return "记录不完整";
                    case "MISMATCH":return "回复不符";
                    case "EXCEPTION":return "设备异常";
                    case "CANCELLED":return "已取消";
                    default:return "未完成";
                }
            }
        }
    }
    internal sealed class CheckReport {
        public readonly List<CheckResult> Items=new List<CheckResult>();
        public readonly int Total;
        public CheckReport(int count) { Total=count; }
        public bool Passed { get { return Items.Count==Total && Items.All(i=>i.Code=="PASS"); } }
        public string Text() {
            var output=new StringBuilder();
            output.AppendLine("ZeroEmbed    "+(Passed?"PASS":"NOT PASSED")+"    "+Items.Count(i=>i.Code=="PASS")+"/"+Total);
            foreach(var r in Items) {
                output.AppendLine(r.Step.Name+"    "+r.Code+"    "+r.Status+"    "+r.Elapsed+" ms");
                output.AppendLine("起点  "+r.At+" ms     限时  "+r.Step.Timeout+" ms");
                output.AppendLine("发送  "+Bytes.Hex(r.Step.Tx));
                output.AppendLine("预期  "+r.Step.Expect);
                output.AppendLine("实测  "+Packet.Display(r.Actual??""));
                output.AppendLine("接收  "+r.Sample).AppendLine();
            }
            return output.ToString();
        }
    }

    internal sealed class CheckPlan {
        public const string Default = "双向通信 | PING | PONG | 1000\r\n上报周期 | HEX 01 03 00 00 00 05 85 C9 | REG 3 40 40 | 1500";
        public readonly List<CheckStep> Steps = new List<CheckStep>();
        public static CheckPlan Parse(string text,CommandBook book=null) {
            if (text.Length>65536)throw new FormatException("用例文件超出 64 K 字符。");
            var plan=new CheckPlan();
            using(var reader=new StringReader(text)) {
                int n=0;
                string line;
                while((line=reader.ReadLine())!=null) {
                    n++;
                    if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                    if(plan.Steps.Count==64)throw new FormatException("每次最多 64 步。");
                    try {plan.Steps.Add(new CheckStep(line,book));}
                    catch(FormatException e){throw new FormatException("第 "+n+" 行  "+e.Message);}
                }
            }
            if(plan.Steps.Count==0)throw new FormatException("请添加用例。");
            return plan;
        }
        public CheckReport Replay(IEnumerable<Packet> packets,FrameSpec spec=null) {
            var report=new CheckReport(Steps.Count);
            CheckWait wait=null;
            long last=0;
            foreach(var p in packets) {
                last=p.Ms;
                if(wait==null) {
                    if(!p.Rx && p.Data.SequenceEqual(Steps[report.Items.Count].Tx))
                        wait=new CheckWait(Steps[report.Items.Count],p.Ms,spec);
                    continue;
                }
                if(p.Rx)wait.Receive(p);
                else wait.Finish(last,false);
                if(wait.Result==null)continue;
                report.Items.Add(wait.Result);
                if(wait.Result.Code!="PASS" || report.Items.Count==Steps.Count)return report;
                wait=null;
            }
            if(wait==null) report.Items.Add(new CheckResult { Step=Steps[report.Items.Count],Code="MISSING",At=last,Actual="记录中未找到后续匹配的发送字节。" });
            else {wait.Finish(last,false);report.Items.Add(wait.Result);}
            return report;
        }
    }

    // Created on the transport's TX acknowledgement. An older buffered RX
    // event cannot satisfy the new test. Matching spans arbitrary RX reads.
    internal sealed class CheckWait {
        readonly CheckStep step;
        readonly long start;
        readonly RtuCollector rtu;
        readonly Telemetry telemetry;
        readonly List<byte> prefix=new List<byte>();
        readonly byte[] line=new byte[4096];
        readonly int[] fallback;
        int matched,fill;
        bool overflow,received;
        string unexpected;
        long current;
        public CheckResult Result { get; private set; }
        public CheckWait(CheckStep item,long ms,FrameSpec spec=null) {
            step=item;start=current=ms;
            if(step.Register>=0)rtu=new RtuCollector(step.Tx);
            if(step.Channel!=null) {
                telemetry=new Telemetry(spec);
                telemetry.Parsed+=(s,names)=>{
                    int index=Array.IndexOf(names,step.Channel);
                    if(index<0 && spec!=null)index=Array.FindIndex(spec.Fields,f=>f.Name==step.Channel);
                    if(index>=0 && Result==null)Range(s.Values[index]);
                };
            }
            if(step.Needle!=null) {
                fallback=new int[step.Needle.Length];
                for(int i=1,j=0;i<step.Needle.Length;i++) {
                    while(j>0 && step.Needle[i]!=step.Needle[j])j=fallback[j-1];
                    if(step.Needle[i]==step.Needle[j])j++;
                    fallback[i]=j;
                }
            }
        }
        void Done(string code,string result,byte[] bytes=null) {
            if(Result!=null)return;
            Result=new CheckResult{Step=step,At=start,Elapsed=current-start,Code=code,Actual=result,
                Sample=Bytes.Hex(bytes??prefix.ToArray())};
        }
        void Range(double n,byte[] raw=null) {
            Done(n>=step.Low && n<=step.High?"PASS":"RANGE",n.ToString("G12",CultureInfo.InvariantCulture),raw);
        }
        public void Receive(Packet p) {
            if(Result!=null || !p.Rx || p.Ms<start)return;
            if(p.Ms-start>step.Timeout) {Finish(start+step.Timeout,true);return;}
            current=p.Ms;received=true;
            if(prefix.Count<64)prefix.AddRange(p.Data.Take(64-prefix.Count));
            if(rtu!=null) {
                byte[] data=rtu.Feed(p.Data);
                if(data!=null) {
                    var reply=Rtu.Decode(step.Tx,data);
                    if(reply.Error!=0)Done("EXCEPTION",reply.Reason,data);
                    else Range(reply.Values[step.Register],data);
                } else if(rtu.LastRejected!=null)Done(Bytes.Modbus(rtu.LastRejected)==0?"MISMATCH":"CRC",rtu.LastError,rtu.LastRejected);
                return;
            }
            if(telemetry!=null) { telemetry.Feed(current,p.Data); return; }
            foreach(byte b in p.Data) {
                if(step.Needle!=null) {
                    while(matched>0 && b!=step.Needle[matched])matched=fallback[matched-1];
                    if(b==step.Needle[matched])matched++;
                    if(matched==step.Needle.Length) {Done("PASS",Bytes.Hex(step.Needle),step.Needle);return;}
                } else if(b==13 || b==10) {
                    if(fill>0 && !overflow) {
                        var text=Encoding.UTF8.GetString(line,0,fill);
                        if(text==step.Expect){Done("PASS",text,line.Take(fill).ToArray());return;}
                        unexpected=text.Length>120?text.Substring(0,120)+"…":text;
                    }
                    fill=0;overflow=false;
                } else if(fill<line.Length)line[fill++]=b;
                else overflow=true;
            }
        }
        public void Finish(long time,bool expired) {
            current=Math.Max(time,start);
            if(unexpected!=null)Done("MISMATCH",unexpected);
            else if(expired || current-start>=step.Timeout)Done("TIMEOUT","未在时限内收到匹配响应。");
            else Done("INCOMPLETE",received?"未收到完整匹配的响应。":"未看到响应，记录不够长或遇到下一次发送。");
        }
    }
}

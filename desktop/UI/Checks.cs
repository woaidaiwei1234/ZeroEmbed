using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        TextBox testInput,checkDetails;
        TextBlock runStatus;
        Button checkStart,checkSave;
        FrameworkElement checksEditor,checkSources;
        ListBox checkList;
        CheckReport lastReport;
        CheckPlan running;
        CheckWait checkWait;
        object writeCheck;
        long checkExpiry,checkSince,stepDue;
        string reportSource,planData=CheckPlan.Default;
        const string TestFilter="自动测试用例|*.zetest";

        static CaptureFile EmbeddedTrace(string resource) {
            using(var stream=typeof(Bench).Assembly.GetManifestResourceStream(resource))
            using(var reader=new StreamReader(stream,Encoding.UTF8))return CaptureFile.Parse(reader);
        }
        FrameworkElement ChecksView() {
            var page=U.Grid("a 14 *","* 14 1.1*");
            checkStart=U.Btn("在线运行",StartOrCancel,"main","play").Id("RunLive");
            checkSave=U.Btn("导出报告",()=>RunSafe(SaveReport),"std","save").Id("SaveResults");
            checkSave.IsEnabled=false;
            checkSources=U.Line(U.Text("离线检查",14,"Ink",true),
                U.Btn("示例记录",()=>RunSafe(()=>OfflineRun(EmbeddedTrace("BenchSample").Records,"模拟记录")),"tonal").Id("ExampleRun").Space(12),
                U.Btn("取当前",()=>RunSafe(()=>OfflineRun(capture.Snapshot(),"当前快照")),"ghost").Id("RunCurrent").Space(6),
                U.Btn("打开记录",()=>RunSafe(delegate{
                    var path=OpenLocal("收发记录|*.zcap");
                    if(path!=null)OfflineRun(Capture.Open(path),Path.GetFileName(path));
                }),"ghost","folder").Id("RunFile").Space(5));
            page.Put(U.Card(Workbench.Bar(checkSources,checkSave,checkStart.Space(10)),"Panel",13),0,0,3);
            var left=U.Grid("a a * a","*");
            left.Put(Workbench.Bar(U.Heading("tests","测试步骤"),
                U.Btn("打开",()=>RunSafe(delegate {
                    var path=OpenLocal(TestFilter);
                    if(path!=null) {
                        var data=ProjectFile.Load(path,262144);
                        CheckPlan.Parse(data,commands);testInput.Text=data;
                        Notify("已载入用例，未自动执行。");
                    }
                }),"ghost","folder").Id("OpenPlan"),
                U.Btn("保存",()=>RunSafe(delegate {
                    CheckPlan.Parse(testInput.Text,commands);
                    SaveText(TestFilter,"checks-"+Timestamp()+".zetest",testInput.Text);
                }),"ghost","save").Id("SavePlan")));
            left.Put(U.Note("每行一项，使用 | 分隔名称、指令、预期和超时毫秒。").Space(0,12,0,10),1);
            testInput=left.Put(U.Area(planData,false,65536).Id("PlanText"),2);
            testInput.TextChanged+=(s,e)=>planData=testInput.Text;
            left.Put(U.Stack(U.Text("匹配方式",13,"Ink",true).Space(0,14),
                U.Note("文本按整行匹配。HEX 后写字节。REG 3 40 40 要求地址 3 读到 40。VALUE temp 10 30 检查通道范围。").Space(0,5),
                U.Note("在线运行逐项发送，首个错误即停。离开页面将取消后续步骤。","Orange",12).Space(0,6)),3);
            checksEditor=U.Card(left,"Panel",17);
            page.Put(checksEditor,2);
            var right=U.Grid("a a 1.15* a *","*");
            right.Put(U.Heading("success","检查结果"));
            runStatus=right.Put(U.Text("等待选择记录或启动在线测试",13,"Muted",true).Id("RunStatus").Space(0,12,0,9),1);
            checkList=right.Put(Workbench.List("RunList"),2);
            right.Put(U.Text("步骤详情",13,"Ink",true).Space(0,12,0,8),3);
            checkDetails=right.Put(U.Area("选择一行查看预期、实测和原始字节。",true).Id("CheckDetail"),4);
            checkList.SelectionChanged+=(s,e)=>{
                int i=checkList.SelectedIndex;
                if(lastReport==null || i<0 || i>=lastReport.Items.Count)return;
                var detail=new CheckReport(1);detail.Items.Add(lastReport.Items[i]);
                string body=detail.Text();
                checkDetails.Text=body.Substring(body.IndexOf('\n')+1).TrimEnd();
            };
            page.Put(U.Card(right,"Panel",17),2,2);
            return page;
        }
        void ResetChecks(string name,CheckReport report) {
            reportSource=name;lastReport=report;
            checkSave.IsEnabled=false;checkList.Items.Clear();checkDetails.Clear();
        }
        void ShowResult(CheckResult item) {
            var row=U.Grid("a","* 80 100");
            row.Put(U.Text(item.Step.Name,14,"Ink",true).Hint(item.Step.Name));
            row.Put(U.Text(item.Elapsed+" ms",13,"Muted",false,true),0,1);
            row.Put(U.Text(item.Status,13,item.Code=="PASS"?"Success":"Error",true),0,2);
            checkList.Items.Add(row);
            checkList.SelectedIndex=checkList.Items.Count-1;
            checkList.ScrollIntoView(row);
        }
        void FinishChecks() {
            running=null;writeCheck=null;checkWait=null;
            checkSave.IsEnabled=true;checkSources.IsEnabled=checksEditor.IsEnabled=true;
            U.Content(checkStart,"在线运行","play");
            var row=lastReport.Items.Last();
            SetTone(runStatus,lastReport.Passed?"Success":"Error",reportSource+"    "+
                lastReport.Items.Count(i=>i.Code=="PASS")+" / "+lastReport.Total+
                (lastReport.Passed?"  全部通过":"    "+row.Status+"  ·  "+row.Step.Name));
        }
        void OfflineRun(Packet[] packets,string sourceName) {
            if(running!=null)return;
            if(packets.Length==0)throw new FormatException("请先选择有收发内容的记录。");
            var report=CheckPlan.Parse(testInput.Text,commands).Replay(packets,plot.Protocol);
            ResetChecks(sourceName,report);
            foreach(var item in report.Items)ShowResult(item);
            FinishChecks();
        }
        void SaveReport() {
            if(lastReport!=null && running==null)
                SaveText("测试报告|*.txt","check-"+Timestamp()+".txt",reportSource+Environment.NewLine+lastReport.Text(),true);
        }
        void StartOrCancel() {
            if(running!=null){CancelChecks();return;}
            RunSafe(delegate {
                if(!online)throw new FormatException("请先连接设备或启用模拟设备。");
                if(IsReading() || repeat!=null)throw new FormatException("请等待当前发送和读取结束。");
                var plan=CheckPlan.Parse(testInput.Text,commands);
                var text=new StringBuilder();
                foreach(var step in plan.Steps) {
                    text.AppendLine(step.Name+"    "+step.Timeout+" ms");
                    text.AppendLine("TX  "+Bytes.Hex(step.Tx));
                    text.AppendLine("预期  "+step.Expect).AppendLine();
                }
                var device=source.Text;
                var review=U.Area(text.ToString(),true,2097152).Id("RunReview");
                review.Height=224;
                Dialog("确认在线测试","发送并检查",U.Stack(
                    U.Text(device+"    "+plan.Steps.Count+" 步",16,"Ink",true),
                    U.Note("以下字节将发给当前设备，可能改变设备状态。请先确认设备与每条指令。","Orange").Space(0,8,0,10),review),
                    delegate {
                        if(!online || source.Text!=device || active!=9 || running!=null || IsReading())
                            throw new FormatException("设备或任务状态已变化，请取消后重新确认。");
                        running=plan;ResetChecks("在线  "+device,new CheckReport(plan.Steps.Count));
                        checkSources.IsEnabled=checksEditor.IsEnabled=false;
                        U.Content(checkStart,"取消测试","stop");
                        stepDue=uptime.ElapsedMilliseconds;TickChecks(stepDue);
                        return true;
                    },605);
            });
        }
        void CancelChecks() {
            if(running==null)return;
            var item=new CheckResult {Step=running.Steps[lastReport.Items.Count],Code="CANCELLED",Actual="尚未提交的步骤已停止。"};
            lastReport.Items.Add(item);ShowResult(item);FinishChecks();
        }
        void CheckSent(object token,long ms) {
            if(token==null || token!=writeCheck || running==null)return;
            var step=running.Steps[lastReport.Items.Count];
            writeCheck=null;
            checkWait=new CheckWait(step,ms,plot.Protocol);
            checkSince=ms;checkExpiry=uptime.ElapsedMilliseconds+step.Timeout;
        }
        void TickChecks(long now) {
            if(running==null)return;
            if(writeCheck!=null) {
                if(now>=checkExpiry)CancelChecks();
                return;
            }
            if(checkWait!=null) {
                if(checkWait.Result==null && now>=checkExpiry)
                    checkWait.Finish(checkSince+running.Steps[lastReport.Items.Count].Timeout,true);
                if(checkWait.Result==null)return;
                var result=checkWait.Result;
                checkWait=null;lastReport.Items.Add(result);ShowResult(result);
                if(result.Code!="PASS" || lastReport.Items.Count==running.Steps.Count)FinishChecks();
                else stepDue=now+100;
                return;
            }
            if(now<stepDue)return;
            var stepToSend=running.Steps[lastReport.Items.Count];
            SetTone(runStatus,"Accent","正在检查  "+stepToSend.Name+"    "+(lastReport.Items.Count+1)+" / "+running.Steps.Count);
            writeCheck=new object(); checkExpiry=now+3000;
            if(!Transmit(stepToSend.Tx,writeCheck))CancelChecks();
        }
    }
}

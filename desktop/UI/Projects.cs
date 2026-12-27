using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        const string ProfileFilter="设备配置 |*.zeprofile";
        const string DefaultMap="温度,2,i16,LE,0.1,0,°C\r\n转速,4,u16,BE,2,-10,rpm";
        const string DefaultBytes="AA 55 F1 00 01 90 27 1D\r\nAA 55 85 FF 01 90 0C DD";
        string projectName="我的设备",usbIdentity="";
        bool projectDtr,projectRts,hasDraft;
        int projectEnding;
        TextBox profileName,profilePort,profileBaud,profileHost,profileService,frameHead,frameSize,frameStart,frameRows,frameInput;
        TextBlock projectState,projectUsb,projectDescription,frameSummary,rawSelection,bytePreview;
        ListBox commandList,fieldList;
        ComboBox profileMode,profileBits,profileParity,profileStop,profileSuffix,decoderMode,frameCheck;
        CheckBox profileDtr,profileRts;
        DeviceProject draft;
        Border projectBody;
        FrameworkElement connectionPane,decoderPane;
        Button[] projectTabs;
        FrameSpec previewSpec;
        byte[] previewData;
        DeviceProject CurrentProject() {
            return new DeviceProject { Name=projectName,Mode=lastMode,Com=lastCom??"",Identity=usbIdentity,
                Baud=Calc.Int(baudText,50,12000000), Bits=8-bitChoice,Parity=ParityNames[parityChoice],Stop=stopChoice+1,
                Dtr=projectDtr,Rts=projectRts,Host=hostText,Port=Calc.Int(portText,1,65535),
                Ending=ending.SelectedIndex,Book=commands,Protocol=plot.Protocol,Checks=planData,Points=pointData,UseMbap=useMbap };
        }
        static readonly string[] ParityNames={"None","Even","Odd","Mark","Space"};
        FrameworkElement ProjectView() {
            profileName=U.Input(projectName,false,48).Id("ProjectName");
            decoderMode=U.Choice(0,138,"文本数字","二进制帧").Id("DecoderMode");
            projectState=U.Text("当前会话使用默认文本格式",12,"Muted").Id("ProjectState");
            var toolbar=Workbench.Bar(profileName.Space(0,0,12),
                decoderMode,U.Btn("打开",OpenProject,"std","folder").Id("OpenProfile").Space(10),
                U.Btn("另存",()=>RunSafe(ExportProject),"std","save").Id("ExportProfile").Space(8),
                U.Btn("应用配置",()=>RunSafe(ApplyDraft),"main","success").Id("ApplyProject").Space(8));
            var g=U.Grid("a a *","*");
            g.Put(U.Card(toolbar,"Panel",13));
            projectTabs=new[] { U.Btn("设备参数",()=>ShowProject(0),"tonal","plug").Id("DevicePanel"),
                U.Btn("二进制协议",()=>ShowProject(1),"ghost","code").Id("ProtocolPanel") };
            projectBody=g.Put(new Border(),2);
            var tabs=U.Grid("*","a *");
            tabs.Put(U.Line(projectTabs[0],projectTabs[1].Space(5)));
            tabs.Put(projectState.Space(14,0,6),0,1);
            g.Put(tabs.Space(0,11,0,11),1);
            connectionPane=DeviceEditor();
            decoderPane=FrameEditor();
            ShowProject(0);
            return g;
        }
        void ShowProject(int index) {
            Workbench.Select(projectTabs,index);
            projectBody.Child=index==0?connectionPane:decoderPane;
        }
        FrameworkElement DeviceEditor() {
            profileMode=U.Choice(0,double.NaN,"串口","TCP 原始字节","模拟设备").Id("ProfileMode");
            profilePort=U.Input("",true,16).Id("ProfileCom");
            profileBaud=U.Input("115200").Id("ProfileBaud");
            profileBits=U.Choice(0,double.NaN,"8","7","6","5");
            profileParity=U.Choice(0,double.NaN,ParityNames);
            profileStop=U.Choice(0,double.NaN,"1","2");
            profileDtr=new CheckBox {Content="DTR"}.Id("ProfileDtr");
            profileRts=new CheckBox {Content="RTS"}.Id("ProfileRts");
            profileService=U.Input("37121").Id("ProfileTcpPort");
            profileHost=U.Input("127.0.0.1").Id("ProfileIp");
            profileSuffix=U.Choice(0,double.NaN,"LF","CRLF","CR","无行尾");
            projectUsb=U.Note("");
            projectDescription=U.Note("");
            commandList=Workbench.List("ProjectCommands");
            var panel=U.Grid("*","1.35* 14 *");
            var settings=U.Stack(Workbench.Bar(U.Heading("settings","连接预设"),
                    U.Btn("取当前设置",()=>EditProject(CurrentProject(),false),"ghost","refresh").Id("CurrentProject")),
                Workbench.Row(U.Field("连接来源",profileMode),U.Field("文本行尾",profileSuffix)).Space(0,15),
                Workbench.Row(U.Field("串口  ·  可留空",profilePort),U.Field("波特率",profileBaud)).Space(0,12),
                Workbench.Row(U.Field("数据位",profileBits),U.Field("校验位",profileParity),U.Field("停止位",profileStop)).Space(0,12),
                U.Line(profileDtr,profileRts.Space(18),U.Btn("识别此端口",()=>RunSafe(DetectPort),"tonal","search").Id("DetectPort").Space(18)).Space(0,14),
                projectUsb.Space(0,9),U.Rule().Space(0,14),
                Workbench.Row(U.Field("TCP 地址",profileHost),U.Field("端口",profileService)).Space(0,12));
            panel.Put(U.Card(U.Scroll(settings.Space(19,16,19,18))));
            var side=U.Grid("a a * a","*");
            side.Put(U.Heading("console","随设备保存的指令"));
            side.Put(projectDescription.Space(0,12,0,10),1);
            side.Put(commandList,2);
            side.Put(U.Stack(U.Rule(),U.Note("应用配置会替换当前指令集和解码方式，不打开端口。已连接设备的参数在下次连接时生效。").Space(0,12),
                U.Btn("连接设置  F2",ConnectionDialog,"tonal","plug").Space(0,12)),3);
            panel.Put(U.Card(side,"Panel",18),0,2);
            return panel;
        }
        void DetectPort() {
            string port=profilePort.Text.Trim().ToUpperInvariant();
            var ports=PortCatalog.List();
            if(!ports.ContainsKey(port)) throw new FormatException("请先填写已接入的 COM 端口。");
            draft.Com=port; draft.Identity=ports[port];
            DescribePort();
        }
        void DescribePort() {
            projectUsb.Text=draft.Identity.Length==0?"未绑定 USB 序列号。更换端口后请核对设备。":"USB 标识  "+draft.Identity;
        }
        void SyncProject() {
            if(draft==null)EditProject(CurrentProject(),false);
            else if(!hasDraft) {
                draft.Book=commands;draft.Checks=planData;draft.Points=pointData;draft.UseMbap=useMbap;
                DescribeCommands();
            }
        }
        void DescribeCommands() {
            commandList.ItemsSource=draft.Book.Items.ToArray();
            projectDescription.Text=draft.Book.Items.Count==0?"暂无自定义指令。在串口页用「常用」添加指令，再取当前设置。":
                "共 "+draft.Book.Items.Count+" 项。应用后可在「串口与波形 → 常用」中查看和编辑。";
        }
        void EditProject(DeviceProject p,bool preview) {
            draft=p;hasDraft=preview;
            profileName.Text=p.Name;profileMode.SelectedIndex=p.Mode;
            profilePort.Text=p.Com;profileBaud.Text=p.Baud.ToString();
            profileBits.SelectedIndex=8-p.Bits;profileParity.SelectedIndex=Array.IndexOf(ParityNames,p.Parity);
            profileStop.SelectedIndex=p.Stop-1;profileDtr.IsChecked=p.Dtr;profileRts.IsChecked=p.Rts;
            profileHost.Text=p.Host;profileService.Text=p.Port.ToString();profileSuffix.SelectedIndex=p.Ending;
            decoderMode.SelectedIndex=p.Protocol==null?0:1;
            if(p.Protocol!=null) SetFrameInputs(p.Protocol);
            DescribePort();DescribeCommands();
            if(preview && p.Points.Length>0)projectDescription.Text+=" 附 "+PointTable.Parse(p.Points).Items.Length+" 个点位，使用 "+(p.UseMbap?"MBAP":"RTU")+"。";
            if(preview && p.Checks.Length>0) projectDescription.Text+=" 配置中包含测试步骤，应用时会替换当前用例。";
            SetTone(projectState,preview?"Orange":"Muted",preview?"仅预览 • 确认配置和指令后再应用":"取自当前设置，修改后请应用或另存。");
        }
        DeviceProject DraftProject() {
            string port=profilePort.Text.Trim().ToUpperInvariant();
            var p=new DeviceProject { Name=profileName.Text.Trim(),Mode=profileMode.SelectedIndex,Com=port,
                Identity=string.Equals(port,draft.Com,StringComparison.OrdinalIgnoreCase)?draft.Identity:"",
                Baud=Calc.Int(profileBaud.Text,50,12000000),Bits=8-profileBits.SelectedIndex,Parity=(string)profileParity.SelectedItem,
                Stop=1+profileStop.SelectedIndex,Dtr=profileDtr.IsChecked==true,Rts=profileRts.IsChecked==true,
                Host=profileHost.Text.Trim(),Port=Calc.Int(profileService.Text,1,65535),Ending=profileSuffix.SelectedIndex,
                Protocol=decoderMode.SelectedIndex==1?FrameInputs():null,Book=draft.Book };
            p.Checks=draft.Checks;p.Points=draft.Points;p.UseMbap=draft.UseMbap;
            if(!string.IsNullOrWhiteSpace(p.Checks))CheckPlan.Parse(p.Checks,p.Book);
            p.Validate();return p;
        }
        void OpenProject() {
            RunSafe(delegate {
                var path=OpenLocal(ProfileFilter);
                if(path!=null) EditProject(DeviceProject.Parse(ProjectFile.Load(path)),true);
            });
        }
        void ExportProject() {
            var p=DraftProject();
            SaveText(ProfileFilter,"device-"+Timestamp()+".zeprofile",p.Save());
        }
        void ApplyDraft() {
            var p=DraftProject();
            if(IsReading())throw new FormatException("请等待读取结束。");
            if(hasDraft && commands.Items.Count>0 && !commands.Items.SequenceEqual(p.Book.Items) &&
                MessageBox.Show(this,"应用后会替换当前的自定义指令。继续吗？","设备与协议",
                MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            projectName=p.Name;lastMode=p.Mode;lastCom=p.Com;usbIdentity=p.Identity;
            baudText=p.Baud.ToString();bitChoice=8-p.Bits;parityChoice=Array.IndexOf(ParityNames,p.Parity);
            stopChoice=p.Stop-1;projectDtr=p.Dtr;projectRts=p.Rts;hostText=p.Host;portText=p.Port.ToString();
            projectEnding=ending.SelectedIndex=p.Ending;commands=p.Book;
            if(!string.IsNullOrWhiteSpace(p.Checks)){
                planData=p.Checks;
                if(testInput!=null)testInput.Text=planData;
            }
            if(p.Points.Length>0){
                pointData=p.Points;useMbap=p.UseMbap;
                if(pointWire!=null){pointWire.SelectedIndex=useMbap?1:0;LoadPointMap();}
            }
            draft=p;hasDraft=false;
            SetProtocol(p.Protocol);
            SetTone(projectState,"Success","已启用 "+p.Name+"  ·  "+(p.Protocol==null?"文本数字":"二进制帧")+"  ·  未发送数据");
        }
        void SetProtocol(FrameSpec config) {
            Disarm();frozen=null;scope.Reset();
            U.Content(freeze,"冻结","pause");U.Content(lockY,"锁定 Y 轴");
            plot.Configure(config);
            foreach(var p in capture.Snapshot()) if(p.Rx) plot.Feed(p.Ms,p.Data);
            lastSampleCount=-1;dataChanged=true;
            if(playback!=null && replayOrigin!="csv") {
                StopPlayback();
                int n=shown;
                shown=0;replayPlot.Configure(config);replayScope.Reset();
                frameKind.Text="原始记录";frameKind.ToolTip=null;
                DisplayAt(n);
            }
        }
    }
}

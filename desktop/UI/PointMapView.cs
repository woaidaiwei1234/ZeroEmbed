using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        PointTable pointMap;
        string pointData="";
        bool useMbap;
        ComboBox pointWire;
        TextBox pointGap,pointFrames;
        Button pointOnce,pointContinuous,pointExport;
        FrameworkElement pointActions;
        TextBlock pointStatus,pointName,pointStats,pointAddress;
        ListBox pointList;
        Scope pointCurve;

        static string PointSample(){
            using(var data=typeof(Bench).Assembly.GetManifestResourceStream("PointsSample"))
            using(var reader=new StreamReader(data,Encoding.UTF8))return reader.ReadToEnd();
        }
        FrameworkElement PointsView() {
            var page=U.Grid("a 14 *","1.32* 14 *");
            pointWire=U.Choice(useMbap?1:0,180,"RTU · 串口 / 透传","标准 TCP · MBAP").Id("PointWire");
            pointGap=U.Input("400").Id("PointGap");pointGap.Width=74;
            pointOnce=U.Btn("读一轮",()=>BeginPoints(false),"tonal","send").Id("PointOnce");
            pointContinuous=U.Btn("连续读",()=>{if(pointRun)CancelPoints();else BeginPoints(true);},"main","play").Id("PointContinuous");
            pointStatus=U.Text("",13,"Muted",true).Id("PointStatus");
            pointExport=U.Btn("导出读数",ExportPointLog,"std","save").Id("PointExport");
            var bar=Workbench.Bar(U.Line(pointWire,U.Text("间隔 ms",12,"Muted").Space(12),pointGap.Space(8)),
                pointExport,pointOnce.Space(9),pointContinuous.Space(8));
            page.Put(U.Card(U.Stack(bar,pointStatus.Space(2,10,0,1)),"Panel",14),0,0,3);
            var left=U.Grid("a a a * a","*");
            pointActions=U.Line(U.Btn("示例",()=>SetPointCsv(PointSample()),"ghost").Id("PointSample"),
                U.Btn("导入",ImportPoints,"ghost","folder").Id("ImportPoints"),
                U.Btn("编辑",EditPoints,"tonal").Id("EditPoints"),
                U.Btn("保存",()=>RunSafe(()=>SaveText("点表|*.csv","points.csv",pointData,true)),"ghost").Id("PointSave"));
            left.Put(Workbench.Bar(U.Heading("stats","只读点表",16),pointActions));
            left.Put(U.Rule().Space(0,9,0,9),1);
            var header=U.Grid("a","1.1* 1.1* 1.12* 1.1*");
            string[] captions={"点名","站 / 功能 / 址","最近有效值","有效时间"};
            for(int i=0;i<4;i++)header.Put(U.Text(captions[i],12,"Muted"),0,i);
            left.Put(header.Space(8,0,8,8),2);
            pointList=left.Put(Workbench.List("Points"),3);
            pointList.ItemTemplate=(DataTemplate)Application.Current.Resources["pointRow"];
            pointList.SelectionChanged+=(s,e)=>PlotPoint();
            left.Put(U.Note("按站号和功能码分组，只合并相邻或重叠的协议地址。有效时间从本次连接开始计算。","Muted",12).Space(0,8),4);
            page.Put(U.Card(left,"Panel",15),2);
            var right=U.Grid("a * a a .64*","*");
            pointName=U.Text("",15,"Ink",true).Id("PointName");
            pointStats=U.Text("",13,"Accent",true).Id("PointStats");
            right.Put(Workbench.Bar(pointName,pointStats));
            pointCurve=new Scope{Miniature=true}.Id("PointCurve");
            right.Put(U.Box(pointCurve,"#151D32",5,12,false).Space(0,11,0,8),1);
            pointAddress=right.Put(U.Text("",12,"Muted").Id("PointAddress"),2);
            right.Put(U.Text("读取明细",14,"Ink",true).Space(0,14,0,8),3);
            pointFrames=right.Put(U.Area("",true).Id("PointFrames"),4);
            page.Put(U.Card(right,"Panel",15),2,2);

            if(pointData.Length==0)pointData=PointSample();
            pointWire.SelectionChanged+=(s,e)=>{ useMbap=pointWire.SelectedIndex==1;LoadPointMap(); };
            LoadPointMap();
            return page;
        }
        void PlotPoint() {
            var p=pointList.SelectedItem as RegisterPoint;
            if(p==null)return;
            pointName.Text=p.Name+"    "+p.Reading;pointName.ToolTip=pointName.Text;
            pointStats.Text=p.History.Count+" / 120";
            pointAddress.Text="站号 / 功能码 / 地址    "+p.Code+"    ·    "+p.Type+"    ·    "+p.TimeText;
            pointAddress.ToolTip=pointAddress.Text;
            pointCurve.Reset();pointCurve.Set(p.History.ToArray(),new[]{p.Name});pointCurve.Fit();
        }
        void LoadPointMap() {
            pointMap=PointTable.Parse(pointData);
            pointList.ItemsSource=pointMap.Items;pointList.SelectedIndex=0;
            pointFrames.Text="";pointExport.IsEnabled=false;
            var text=new StringBuilder();
            int i=0;
            try {
                foreach(var g in pointMap.Groups) {
                    text.AppendLine(g.ToString()).AppendLine(Bytes.Hex(g.Request(useMbap,++i)));
                }
                pointFrames.Text=text.ToString();
                var summary=pointMap.Items.Length+" 个点位    ·    "+pointMap.Groups.Length+" 组读取    ";
                SetTone(pointStatus,"Muted",summary+(useMbap?(origin!="tcp" || !online?
                    "请按 F2 连接标准 Modbus TCP 设备。":"MBAP 事务号在发送时分配。"):
                    "当前为 RTU 模式。仅对透明串口桥使用 RTU 透传。"));
            } catch(FormatException e){SetTone(pointStatus,"Error",e.Message);}
            PointControls();
        }
        void PointControls() {
            if(pointOnce==null)return;
            pointWire.IsEnabled=pointActions.IsEnabled=pointGap.IsEnabled=!pointRun;
            bool valid=online && (useMbap?origin=="tcp":pointMap.Items.All(p=>p.Unit>0 && p.Unit<=247));
            pointOnce.IsEnabled=valid && !IsReading() && running==null && repeat==null;
            pointContinuous.IsEnabled=pointOnce.IsEnabled || (pointRun && !stoppingPoints);
            U.Content(pointContinuous,pointRun?"停止":"连续读",pointRun?"stop":"play");
        }
        void SetPointCsv(string text) {
            PointTable.Parse(text);
            pointData=text;LoadPointMap();
        }
        void EditPoints() {
            var text=U.Area(pointData,false,65536).Id("PointCsv");
            text.Height=Math.Min(330,ActualHeight*.42);
            Dialog("编辑点表","应用点表",U.Stack(
                U.Note("站号、功能码、从零开始的地址、点名、类型、字节序、比例、偏移、单位。保留英文表头。"),
                text.Space(0,12,0,10),U.Note("01 / 02 用 bit。03 / 04 用 u16、i16、u32、i32 或 f32。字序为 BE、LE，32 位还支持 CDAB 和 BADC。应用会清空旧读数。","Muted",12)),
                delegate{SetPointCsv(text.Text);return true;},680);
        }
        void ImportPoints() {
            RunSafe(delegate {
                string file=OpenLocal("点表|*.csv");
                if(file!=null)SetPointCsv(ProjectFile.Load(file,262144));
            });
        }
        void ExportPointLog() {
            RunSafe(()=>SaveText("有效读数|*.csv","points-"+Timestamp()+".csv",pointMap.Export(),true));
        }
    }
}

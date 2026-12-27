using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        FrameworkElement FrameEditor() {
            frameHead=U.Input("AA 55",true,64).Id("SyncBytes");
            frameSize=U.Input("8",true,40).Id("FrameSize");
            frameCheck=U.Choice(1,double.NaN,FrameSpec.Checks).Id("FrameCheck");
            frameStart=U.Input("0",true,6).Id("CheckStart");
            frameRows=U.Area(DefaultMap,false,4096).Id("FrameFields");frameRows.Height=112;
            frameInput=U.Area(DefaultBytes,false,16384).Id("FrameInput");frameInput.Height=86;
            frameSummary=U.Text("",13,"Success",true).Id("FrameSummary");
            rawSelection=U.Text("",13,"#B5C7E1",false,true).Id("RawSelection");
            bytePreview=U.Note("","#F0F6FF",15).Id("HighlightedBytes");bytePreview.FontFamily=U.Mono;
            fieldList=Workbench.List("DecodedFields");
            fieldList.SelectionChanged+=(s,e)=>HighlightField();
            var panel=U.Grid("*","1.04* 14 *");
            var left=U.Stack(Workbench.Bar(U.Heading("settings","帧定义"),U.Btn("载入示例",FrameExample,"ghost","refresh").Id("FrameExample")),
                Workbench.Row(U.Field("帧头 HEX",frameHead),U.Field("总长或长度规则",frameSize)).Space(0,13),
                Workbench.Row(U.Field("帧尾校验",frameCheck),U.Field("校验起点  ·  从 0 算",frameStart)).Space(0,12),
                U.Note("变长示例  2,u8,5  表示从第 2 号字节取长度，加 5 得帧总长。校验覆盖起点至帧尾校验值之前。").Space(0,10),
                U.Rule().Space(0,13),U.Heading("code","字段布局").Space(0,14),
                U.Field("名称,位置,类型,字序,比例,偏移,单位",frameRows).Space(0,11),
                U.Note("支持 u8 / i8 / u16 / i16 / u32 / i32 / f32。字序用 BE、LE，32 位另有 CDAB、BADC。换算值 = 原值 × 比例 + 偏移。").Space(0,9));
            panel.Put(U.Card(U.Scroll(left.Space(18,14,18,18))));
            var right=U.Grid("a a a a a * a","*");
            right.Put(Workbench.Bar(U.Heading("search","解帧预览"),
                U.Btn("取接收数据",FrameFromLive,"ghost").Id("FrameLive"),
                U.Btn("解析",()=>RunSafe(PreviewFrame),"tonal","play").Id("PreviewFrame")));
            right.Put(frameInput.Space(0,12),1);
            right.Put(frameSummary.Space(1,12,0,10),2);
            right.Put(U.Box(U.Stack(bytePreview,rawSelection.Space(0,7)),"#151D32",13,11,false),3);
            var cols=U.Grid("a","* 1.3* 1.3*");
            cols.Put(U.Text("字段",12,"Muted"));
            cols.Put(U.Text("原始字节",12,"Muted"),0,1);
            cols.Put(U.Text("物理值",12,"Muted"),0,2);
            right.Put(cols.Space(8,12,8,5),4);
            right.Put(fieldList,5);
            right.Put(U.Note("点击字段定位字节。顶部选择「二进制帧」再应用，实时和回放使用同一规则。").Space(0,8),6);
            panel.Put(U.Card(right,"Panel",17),0,2);
            foreach(var input in new[]{frameHead,frameSize,frameStart,frameRows,frameInput})
                input.TextChanged+=(s,e)=>ClearPreview();
            frameCheck.SelectionChanged+=(s,e)=>ClearPreview();
            PreviewFrame();
            return panel;
        }
        void ClearPreview() {
            fieldList.Items.Clear();previewData=null;
            bytePreview.Text="等待解析";rawSelection.Text="换算基于最后一帧有效数据";
            SetTone(frameSummary,"Muted","输入已更改，请重新解析。");
        }
        void FrameExample() {
            SetFrameInputs(new FrameSpec("AA 55","8","MODBUS",0,DefaultMap));
            frameInput.Text=DefaultBytes; PreviewFrame();
        }
        void SetFrameInputs(FrameSpec spec) {
            frameHead.Text=Bytes.Hex(spec.Sync);frameSize.Text=spec.Size;
            frameCheck.SelectedIndex=Array.IndexOf(FrameSpec.Checks,spec.Check);
            frameStart.Text=spec.Start.ToString();frameRows.Text=spec.Rows;
        }
        FrameSpec FrameInputs() {
            return new FrameSpec(frameHead.Text,frameSize.Text,(string)frameCheck.SelectedItem,
                Calc.Int(frameStart.Text,0,1023),frameRows.Text);
        }
        void FrameFromLive() {
            RunSafe(delegate {
                var rxBytes = capture.Snapshot().Where(p=>p.Rx).Reverse().SelectMany(p=>p.Data.Reverse())
                    .Take(4096).Reverse().ToArray();
                if(rxBytes.Length==0)throw new FormatException("当前没有接收数据。");
                frameInput.Text=Bytes.Hex(rxBytes);
                PreviewFrame();
            });
        }
        void PreviewFrame() {
            ClearPreview();
            previewSpec=FrameInputs();
            var parser = new Telemetry(previewSpec);
            parser.Feed(0,Bytes.ParseHex(frameInput.Text));
            var d=parser.Frames;
            SetTone(frameSummary,d.Good==0?"Error":d.Bad>0?"Orange":"Success",
                "有效 "+d.Good+" 帧    异常 "+d.Bad+"    跳过 "+d.Noise+" B    待补 "+d.Pending+" B");
            previewData=d.Last;
            if(previewData==null) {
                bytePreview.Text="没有完整有效帧";rawSelection.Text="请检查帧头、长度和校验范围。";return;
            }
            foreach(var f in previewSpec.Fields) {
                var row=U.Grid("a","* 1.3* 1.3*");
                row.Put(U.Text(f.Name,13,"Ink",true).Hint(f.Name));
                row.Put(U.Text(f.Raw(previewData),13,"Muted",false,true).Hint(f.Raw(previewData)),0,1);
                string value=Workbench.Value(f.Value(previewData))+" "+f.Unit;
                row.Put(U.Text(value,13,"Success",true).Hint(value),0,2);
                fieldList.Items.Add(row);
            }
            fieldList.SelectedIndex=0;
        }
        void HighlightField() {
            if(previewData==null || fieldList.SelectedIndex<0)return;
            var f=previewSpec.Fields[fieldList.SelectedIndex];
            bytePreview.Inlines.Clear();
            int first=Math.Max(0,f.Offset-8),last=Math.Min(first+18,previewData.Length);
            if(first>0) bytePreview.Inlines.Add("… ");
            for(int i=first;i<last;i++) {
                var b=new Run(previewData[i].ToString("X2"));
                if(i>=f.Offset && i<f.Offset+f.Width) {b.Foreground=U.Paint("#142033");b.Background=U.Paint("#55E5CC");}
                bytePreview.Inlines.Add(b);bytePreview.Inlines.Add(" ");
            }
            if(last<previewData.Length) bytePreview.Inlines.Add("…");
            rawSelection.Text="偏移 "+f.Offset+"   "+f.Raw(previewData)+"  →  "+Workbench.Value(f.Value(previewData))+" "+f.Unit;
        }
    }
}

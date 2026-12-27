using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        LogTrace events;
        string eventOrigin,eventLabel;
        Scope eventScope;
        ListBox eventList;
        TextBox eventModule,eventSearch,eventDetails;
        ComboBox eventLevel,eventWindow;
        TextBlock eventCount,eventTime;
        Button exportClip,eventReplay;
        Packet[] eventSlice;
        FrameworkElement EventsView() {
            var g=U.Grid("a 14 *","* 14 1.27*");
            eventCount=U.Text("",13,"Muted",true).Id("EventCount");
            g.Put(U.Card(Workbench.Bar(eventCount,
                U.Btn("示例",()=>SetEvents(EmbeddedTrace("EventSample"),"模拟测温"),"tonal","play").Id("EventSample"),
                U.Btn("取当前",TakeEvents,"ghost","refresh").Id("EventNow").Space(5),
                U.Btn("取回放",()=>RunSafe(delegate {
                    if(playback==null || replayOrigin=="csv")throw new FormatException("请先在回放页打开 .zcap 记录。");
                    SetEvents(new CaptureFile(playback.Records,replayOrigin),"回放快照");
                }),"ghost","history").Id("EventFromReplay").Space(5),
                U.Btn("打开记录",()=>RunSafe(delegate{
                    string file=OpenLocal("收发记录|*.zcap");
                    if(file!=null)SetEvents(CaptureFile.Open(file),Path.GetFileName(file));
                }),"std","folder").Id("EventOpen").Space(6)),"Panel",12),0,0,3);
            var left=U.Grid("a a *","*");
            eventLevel=U.Choice(0,94,new[]{"全部"}.Concat(LogTrace.Levels).ToArray()).Id("EventLevel");
            eventModule=U.Input("",false,64).Id("EventTag");
            eventSearch=U.Input("",false,120).Id("EventSearch");
            var filters=U.Grid("a","a 9 * 9 1.2*");
            filters.Put(U.Field("级别",eventLevel));
            filters.Put(U.Field("模块",eventModule),0,2);
            filters.Put(U.Field("关键词",eventSearch),0,4);
            left.Put(filters);
            left.Put(U.Rule().Space(0,13,0,9),1);
            eventList=left.Put(Workbench.List("EventList"),2);
            eventList.ItemTemplate=(DataTemplate)Application.Current.Resources["eventLine"];
            g.Put(U.Card(left,"Panel",15),2);
            var right=U.Grid("a 1.55* a * a","*");
            eventWindow=U.Choice(1,106,"± 1 秒","± 2 秒","± 5 秒","± 10 秒","± 30 秒").Id("EventRadius");
            eventReplay=U.Btn("回放片段",()=>OpenSnippet(),"tonal","history").Id("EventReplay");
            exportClip=U.Btn("导出",SaveSnippet,"std","save").Id("ExportClip");
            right.Put(Workbench.Bar(eventWindow,eventReplay,exportClip.Space(6)));
            eventScope=new Scope().Id("EventScope");
            right.Put(U.Box(eventScope,"#151D32",5,12,false).Space(0,12),1);
            eventTime=right.Put(U.Text("",13,"Accent",true).Id("EventTime").Space(0,11,0,8),2);
            eventDetails=right.Put(U.Area("",true).Id("EventDetails"),3);
            right.Put(U.Note("竖线标出最接近事件的采样点。导出保留时间范围内的双向收发原文。","Muted",12).Space(0,8),4);
            g.Put(U.Card(right,"Panel",15),2,2);
            eventList.SelectionChanged+=(s,e)=>SelectEvent();
            eventWindow.SelectionChanged+=(s,e)=>SelectEvent();
            eventModule.TextChanged+=(s,e)=>FilterEvents();
            eventSearch.TextChanged+=(s,e)=>FilterEvents();
            eventLevel.SelectionChanged+=(s,e)=>FilterEvents();
            return g;
        }
        void TakeEvents() {
            if(capture.Count==0) {
                events=LogTrace.Parse(new Packet[0]);eventLabel="当前没有接收数据";
                FilterEvents();return;
            }
            SetEvents(new CaptureFile(capture.Snapshot(),origin),"当前快照");
        }
        void SetEvents(CaptureFile input,string label) {
            events=LogTrace.Parse(input.Records);eventOrigin=input.Source;eventLabel=label;
            FilterEvents();
        }
        void FilterEvents() {
            if(events==null)return;
            var current=eventList.SelectedItem as TraceEntry;
            var rows=events.Filter(eventLevel.SelectedIndex<=0?"":(string)eventLevel.SelectedItem,
                eventModule.Text.Trim(),eventSearch.Text.Trim()).ToArray();
            eventCount.Text=eventLabel+"    "+rows.Length+" / "+events.Entries.Count+" 条"
                +(events.Skipped==0?"":"    略过 "+events.Skipped);
            eventCount.ToolTip=eventCount.Text;
            eventList.ItemsSource=rows;
            if(rows.Length>0) {
                eventList.SelectedItem=rows.Contains(current)?current:
                    rows.FirstOrDefault(r=>r.Level=="ERROR" || r.Level=="FATAL")??rows[0];
                eventList.ScrollIntoView(eventList.SelectedItem);
            } else SelectEvent();
        }
        void SelectEvent() {
            var entry=eventList.SelectedItem as TraceEntry;
            eventScope.Reset();eventSlice=null;
            eventReplay.IsEnabled=exportClip.IsEnabled=entry!=null;
            if(entry==null) {
                eventTime.Text="没有匹配的事件";
                eventDetails.Text="可打开示例，或载入含日志的 .zcap 文件。只显示接收方向的完整非数值文本行。";return;
            }
            int radius=new[]{1,2,5,10,30}[eventWindow.SelectedIndex]*1000;
            eventSlice=events.Slice(entry,radius);
            var chart=new Telemetry(plot.Protocol);
            foreach(var p in eventSlice)if(p.Rx)chart.Feed(p.Ms,p.Data);
            var points=chart.Snapshot();
            eventScope.Set(points,chart.Names);eventScope.Fit();
            string reading="";
            if(points.Length>0) {
                var nearest=points[eventScope.Nearest(entry.Ms)];
                eventScope.Mark(nearest);
                reading=Environment.NewLine+nearest.Ms+" ms    "+string.Join("   ",chart.Names.Select((n,i)=>n+"="+Workbench.Value(nearest.Values[i])));
            }
            SetTone(eventTime,entry.Level=="ERROR"||entry.Level=="FATAL"?"Error":entry.Level=="WARN"?"Orange":"Accent",
                entry.Level+"   "+entry.Module+"    "+entry.Ms+" ms     "+eventSlice.Length+" 条记录");
            eventDetails.Text=entry.Text+reading+Environment.NewLine+Environment.NewLine+string.Join(Environment.NewLine,
                events.Entries.Where(x=>x!=entry && Math.Abs(x.Ms-entry.Ms)<=radius).Take(60));
        }
        void SaveSnippet() {
            RunSafe(delegate {
                var path=ChooseSave("记录片段|*.zcap","event-"+Timestamp()+".zcap");
                if(path==null)return;
                SafeFile.Text(path,new CaptureFile(eventSlice,eventOrigin).Write);
                Notify("已保存事件周围的双向记录。");
            });
        }
        void OpenSnippet() {
            if(eventSlice==null)return;
            Navigate(1);
            if(!openReplay.IsEnabled){Notify("回放正在载入数据，稍后再试。",true);return;}
            UseCapture(eventSlice,eventOrigin,"事件片段");
            replayScope.Fit();
        }
    }
}

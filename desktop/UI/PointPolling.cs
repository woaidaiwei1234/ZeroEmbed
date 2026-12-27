using System;
using System.Linq;

namespace ZeroEmbed {
    internal sealed partial class Bench {
        bool pointRun,pointLoop,stoppingPoints,pointWritten;
        int pointIndex,pointDelay,pointTransaction,pointRounds;
        long pointDue,pointDeadline,pointSentAt;
        byte[] pointRequest;
        RtuCollector pointRtu;
        MbapReader pointTcp;

        void BeginPoints(bool loop) {
            RunSafe(delegate{
                if(!online || IsReading() || running!=null || repeat!=null || active!=12 || (useMbap && origin!="tcp"))return;
                pointDelay=Calc.Int(pointGap.Text,100,60000);
                // Validate every range before emitting even the first one.
                foreach(var range in pointMap.Groups)range.Request(useMbap,0);
                pointRun=true;pointLoop=loop;stoppingPoints=false;
                pointIndex=pointRounds=0;pointFrames.Clear();
                PointControls();ReadingControls();
                IssuePoint();
            });
        }
        void IssuePoint() {
            var p=pointMap.Groups[pointIndex];
            if(useMbap)pointTransaction=(pointTransaction+1)&65535;
            pointRequest=p.Request(useMbap,pointTransaction);
            pointTcp=useMbap?new MbapReader(pointTransaction,p.Unit,p.Function,p.Start,p.Count):null;
            pointRtu=useMbap?null:new RtuCollector(pointRequest);
            pointWritten=false;pointDeadline=uptime.ElapsedMilliseconds+2000;
            SetTone(pointStatus,"Accent","已读 "+pointRounds+" 轮    ·    等待 "+(pointIndex+1)+" / "+pointMap.Groups.Length+"    "+p);
            if(!Transmit(pointRequest,pointRequest))StopPoints("无法提交读取请求。",true);
        }
        void PointSent(object token,long ms) {
            if(!pointRun || token==null || token!=pointRequest)return;
            pointWritten=true;pointSentAt=ms;pointDeadline=uptime.ElapsedMilliseconds+2000;
            AddPointFrame("TX   "+ms+" ms   "+pointMap.Groups[pointIndex],pointRequest);
        }
        void AddPointFrame(string label,byte[] data) {
            var text=label+"\r\n"+Bytes.Hex(data)+"\r\n"+pointFrames.Text;
            if(text.Length>16000)text=text.Substring(0,16000);
            pointFrames.Text=text;
            pointFrames.ScrollToHome();
        }
        void PointReceive(Packet packet) {
            if(!pointRun || !pointWritten || packet.Ms<pointSentAt)return;
            if(packet.Ms-pointSentAt>2000){PointTimeout();return;}
            try {
                byte[] frame;
                Reply reply;
                if(pointTcp!=null) {
                    reply=pointTcp.Feed(packet.Data);
                    if(reply==null)return;
                    frame=pointTcp.Frame;
                } else {
                    frame=pointRtu.Feed(packet.Data);
                    if(frame==null)return;
                    reply=Rtu.Decode(pointRequest,frame);
                }
                AddPointFrame("RX   "+packet.Ms+" ms"+(pointTcp!=null && pointTcp.Ignored>0?
                    "    跳过其他事务 "+pointTcp.Ignored:""),frame);
                if(reply.Error!=0)throw new FormatException(reply.Reason+"  ("+reply.Error+")");
                pointMap.Groups[pointIndex].Accept(packet.Ms,reply.Values);
                pointWritten=false;pointRequest=null;
                int index=pointList.SelectedIndex;
                pointList.Items.Refresh();
                if(index>=0)pointList.SelectedIndex=index;
                pointExport.IsEnabled=true;PlotPoint();
                if(++pointIndex==pointMap.Groups.Length) {
                    pointIndex=0;++pointRounds;
                    if(!pointLoop){StopPoints("已读 "+pointRounds+" 轮，所有点位均已更新。",false);return;}
                }
                if(stoppingPoints || active!=12){StopPoints("已停止轮询，末次请求已返回。",false);return;}
                pointDue=uptime.ElapsedMilliseconds+pointDelay;
                SetTone(pointStatus,"Success","已读 "+pointRounds+" 轮    ·    "+(pointIndex==0?"本轮完成":
                    "本轮 "+pointIndex+" / "+pointMap.Groups.Length)+"    ·    下一条间隔 "+pointDelay+" ms");
            } catch(FormatException e){StopPoints(pointMap.Groups[pointIndex]+"    "+e.Message,true);}
        }
        void PointTimeout() {
            string reason="读取超时。";
            if(pointTcp!=null && pointTcp.Ignored>0)reason+="跳过 "+pointTcp.Ignored+" 条其他事务的响应。";
            if(pointRtu!=null && pointRtu.LastRejected!=null)reason+=pointRtu.LastError;
            StopPoints(reason,true);
        }
        void TickPoints(long now) {
            if(!pointRun)return;
            if(pointRequest!=null){if(now>=pointDeadline)PointTimeout();return;}
            if(stoppingPoints || active!=12 || !online){CancelPoints();return;}
            if(now>=pointDue)IssuePoint();
        }
        void CancelPoints() {
            if(!pointRun)return;
            if(pointRequest!=null) {
                stoppingPoints=true;PointControls();
                SetTone(pointStatus,"Muted","停止后续读取，等候已发出的最后一条响应。");
            } else StopPoints("已停止轮询。完成 "+pointRounds+" 轮。",false);
        }
        void StopPoints(string reason,bool failed) {
            pointRun=pointWritten=stoppingPoints=false;pointRequest=null;
            pointRtu=null;pointTcp=null;
            SetTone(pointStatus,failed?"Error":"Success",reason+(failed?"    已停止，保留上次有效读数。":""));
            PointControls();ReadingControls();
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiPointsDemo() {
            OnBench(delegate {
                Click("Nav12");
                var list=Get<ListBox>("Points");
                Eq(6,list.Items.Count);
                Check(Get<TextBlock>("PointStatus").Text.Contains("2 组"));
                Check(!Get<Button>("PointExport").IsEnabled);
                Get<TextBox>("PointGap").Text="100";
                Click("PointContinuous");
                Await(()=>Get<TextBlock>("PointStatus").Text.Contains("2 轮"));
                Click("PointContinuous");
                Await(()=>Get<Button>("PointOnce").IsEnabled);
                Eq(40.0,((RegisterPoint)list.Items[3]).Last.Value);
                Near(0.04,((RegisterPoint)list.Items[5]).Last.Value);
                Check(Get<Button>("PointExport").IsEnabled);list.SelectedIndex=1;Flush();
                Check(Get<Scope>("PointCurve").Window.Count>=2);
                Shot("points");
                Dialog("EditPoints",d=>{
                    Find<TextBox>(d,"PointCsv").Text=PointTable.Header+"\n1,3,3,间隔,u16,BE,1,0,ms";
                    ClickDialog(d);
                });
                Eq(1,list.Items.Count);
                Check(!Get<Button>("PointExport").IsEnabled);
                Get<ComboBox>("PointWire").SelectedIndex=1;Flush();
                Check(!Get<Button>("PointOnce").IsEnabled);
                Get<ComboBox>("PointWire").SelectedIndex=0;Flush();
                Click("PointContinuous"); Click("Nav0");Click("Nav12");
                Check(Get<Button>("PointOnce").IsEnabled);
            });
        }
        static void TestUiPointMbapFlow() {
            var server=new TcpListener(IPAddress.Loopback,0);server.Start();
            try {
                OnBench(delegate{
                    Dialog("Connect",d=>{
                        Find<ComboBox>(d,"Mode").SelectedIndex=1;d.UpdateLayout();
                        Find<TextBox>(d,"Port").Text=((IPEndPoint)server.LocalEndpoint).Port.ToString();
                        ClickDialog(d);
                    });
                    Await(()=>Get<TextBlock>("Source").Text.Contains("127.0.0.1"));
                    using(var peer=server.AcceptTcpClient()){
                        Click("Nav12");
                        Get<ComboBox>("PointWire").SelectedIndex=1;
                        Get<TextBox>("PointGap").Text="100";Flush();
                        var net=peer.GetStream();net.ReadTimeout=4000;
                        Check(!net.DataAvailable);
                        var reader=new BinaryReader(net);
                        var worker=Task.Run(delegate {
                            for(int i=0;i<3;i++){
                                var frame=reader.ReadBytes(12);
                                int tx=Rtu.Read16(frame,0);
                                Check(frame.SequenceEqual(MbapReader.Request(tx,1,i==1?4:3,i==1?3:0,i==1?1:5)));
                                byte[] reply=Bytes.ParseHex(i==0?"00 00 00 00 00 0D 01 03 0A 00 01 00 02 00 03 00 28 00 01":
                                    i==1?"00 00 00 00 00 05 01 04 02 00 28":"00 00 00 00 00 03 01 83 02");
                                reply[0]=frame[0];reply[1]=frame[1];
                                if(i==0){
                                    var old=(byte[])reply.Clone();old[1]^=0xff;old[10]=0xff;
                                    net.Write(old,0,old.Length);Thread.Sleep(160);
                                    Check(!net.DataAvailable,"overlapping MBAP requests");
                                }
                                net.Write(reply,0,3);Thread.Sleep(10);net.Write(reply,3,reply.Length-3);
                            }
                        });
                        Click("PointContinuous");
                        Await(()=>Get<TextBlock>("PointStatus").Text.Contains("地址范围无效"));
                        Check(worker.Wait(5000));Check(!net.DataAvailable);
                        var list=Get<ListBox>("Points");
                        Near(1,((RegisterPoint)list.Items[0]).Last.Value);
                        Near(0.04,((RegisterPoint)list.Items[5]).Last.Value);
                        Check(Get<Button>("PointOnce").IsEnabled);
                        Shot("points-tcp");
                        Click("PointContinuous");Await(()=>net.DataAvailable);
                        Eq(12,reader.ReadBytes(12).Length);
                        Click("Nav2");Check(!Get<Button>("Poll").IsEnabled,"an in-flight point read owns the bus");
                        Await(()=>Get<Button>("Poll").IsEnabled);Check(!net.DataAvailable);
                        Click("Nav12");Check(Get<TextBlock>("PointStatus").Text.Contains("超时"));
                    }
                });
            } finally {server.Stop();}
        }
    }
}

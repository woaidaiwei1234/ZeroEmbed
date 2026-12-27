using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestUiChecksAndCancel() {
            OnBench(delegate {
                Click("Nav9");
                Click("ExampleRun");
                Check(Get<TextBlock>("RunStatus").Text.Contains("2 / 2"),"offline: "+Get<TextBlock>("RunStatus").Text);
                Click("Nav0");Check(!Get<ListBox>("Log").Items.Cast<LogRow>().Any(r=>!r.Rx));
                Click("Nav9");
                Dialog("RunLive",d=>{Check(Find<TextBox>(d,"RunReview").Text.Contains("50 49 4E 47 0A"));ClickDialog(d);});
                Await(()=>Get<TextBlock>("RunStatus").Text.Contains("全部通过") && Get<TextBlock>("RunStatus").Text.Contains("在线"));
                Eq(2,Get<ListBox>("RunList").Items.Count);
                Check(Get<Button>("SaveResults").IsEnabled,"cannot save");
                Shot("checks");
                Get<TextBox>("PlanText").Text="bad | PING | not-a-reply | 5000\nstop | STOP | OK STOP | 5000";
                Dialog("RunLive",d=>ClickDialog(d));
                Click("Nav0");Click("Nav9");
                Check(Get<TextBlock>("RunStatus").Text.Contains("取消"),Get<TextBlock>("RunStatus").Text);
                Check(Get<TextBox>("PlanText").IsEnabled);
                Click("Nav0");
                Check(!Get<ListBox>("Log").Items.Cast<LogRow>().Any(r=>!r.Rx && r.Body.Contains("STOP")));
            });
        }
        static void TestUiChecksWithTcp() {
            var server=new TcpListener(IPAddress.Loopback,0);
            server.Start();
            try {
                OnBench(delegate{
                    Dialog("Connect",d=>{
                        Find<ComboBox>(d,"Mode").SelectedIndex=1; d.UpdateLayout();
                        Find<TextBox>(d,"Port").Text=((IPEndPoint)server.LocalEndpoint).Port.ToString();
                        ClickDialog(d);
                    });
                    Await(()=>Get<TextBlock>("Source").Text.Contains("127.0.0.1"));
                    using(var peer=server.AcceptTcpClient()){
                        Click("Nav9");
                        Get<TextBox>("PlanText").Text="在线 | PING | PONG | 1000\n等待 | NEXT | NO | 180\n不应发出 | STOP | OK | 200";
                        var net=peer.GetStream();
                        net.ReadTimeout=3500;
                        var worker=Task.Run(delegate {
                            var reader=new System.IO.StreamReader(net);
                            Eq("PING",reader.ReadLine());
                            net.Write(Bytes.Text("PO"),0,2);
                            System.Threading.Thread.Sleep(15);
                            net.Write(Bytes.Text("NG\n"),0,3);
                            Eq("NEXT",reader.ReadLine());
                        });
                        Dialog("RunLive",d=>ClickDialog(d));
                        Await(()=>Get<TextBlock>("RunStatus").Text.Contains("超时"));
                        Check(worker.Wait(5000));
                        Eq(2,Get<ListBox>("RunList").Items.Count);Check(!net.DataAvailable);
                    }
                });
            } finally { server.Stop(); }
        }
        static void TestUiEventWindow() {
            OnBench(delegate {
                Click("Nav10");Click("EventSample");
                var list=Get<ListBox>("EventList");
                Check(list.Items.Count>=4);
                Get<TextBox>("EventTag").Text="motor";Get<TextBox>("EventSearch").Text="过高";Flush();
                Eq(1,list.Items.Count);
                Check(Get<Scope>("EventScope").Marker.HasValue);
                Check(Get<TextBox>("EventDetails").Text.Contains("temp_C=85"));
                Check(Get<Button>("ExportClip").IsEnabled);
                Get<TextBox>("EventTag").Clear();Get<TextBox>("EventSearch").Clear();Flush();
                Shot("events");
                Click("EventReplay");
                Check(Get<ListBox>("Frames").Items.Count>1);
                Click("Nav10");Get<TextBox>("EventSearch").Text="missing";Flush();
                Eq(0,list.Items.Count);Check(!Get<Button>("ExportClip").IsEnabled);
            });
        }
    }
}

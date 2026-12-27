using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestContinuousTcpAndCapture() {
            var expected = new StringBuilder();
            for (int i = 0; i < 60000; ++i)
                expected.Append(i).Append(",1,25.25,-10.1,40,200,49,68\n");
            byte[] bytes = Bytes.Text(expected.ToString());
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try {
                using (var link = Link.Tcp("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port)) {
                    WaitFor(link, LinkKind.Opened);
                    var capture = new Capture();
                    var plot = new Telemetry();
                    int received = 0;
                    using (var server = listener.AcceptTcpClient()) {
                        var send = Task.Run(() => {
                            var stream = server.GetStream();
                            for (int i = 0; i < bytes.Length; i += 2639)
                                stream.Write(bytes, i, Math.Min(2639, bytes.Length - i));
                        });
                        while (received < bytes.Length) {
                            var p = WaitFor(link, LinkKind.Data, true).Packet;
                            capture.Add(p);
                            plot.Feed(p.Ms, p.Data);
                            received += p.Data.Length;
                        }
                        Check(send.Wait(5000));
                    }
                    Eq(bytes.Length, received);
                    Eq(0L, capture.Dropped);
                    Eq(0L, plot.Skipped);
                    Eq(30000L, plot.Replaced);
                    Eq(30000, plot.Count);
                    Near(30000, plot.Snapshot().First().Values[0]);
                    Near(59999, plot.Snapshot().Last().Values[0]);
                    var text = new StringWriter();
                    Capture.Write(text, capture.Snapshot());
                    var roundTrip = Capture.Read(new StringReader(text.ToString()));
                    Check(bytes.SequenceEqual(roundTrip.SelectMany(p => p.Data)));
                    var replay = new Playback(roundTrip).PlotThrough(roundTrip.Length);
                    Near(59999, replay.Snapshot().Last().Values[0]);
                    Console.WriteLine("TCP stream preserved {0} bytes, 60000 rows and 8 channels", received);
                }
            } finally { listener.Stop(); }
        }
        static void TestLargeSyntheticResponseCanBeReplayed() {
            var demo = new Demo();
            byte[] data = demo.Receive(Bytes.Text(string.Concat(Enumerable.Repeat("?\n", 16384))));
            Check(data.Length > 65536);
            var log = new Capture();
            log.Add(new Packet(500, true, data));
            var text = new StringWriter();
            Capture.Write(text, log.Snapshot());
            var packets = Capture.Read(new StringReader(text.ToString()));
            Check(packets.All(p => p.Data.Length <= 65536));
            Check(data.SequenceEqual(packets.SelectMany(p => p.Data)));
        }
        static void TestStaleBytesCannotSpoilNextDemoRequest() {
            var demo = new Demo();
            demo.Receive(H("01 03 00"));
            demo.Tick(900);
            Eq("PONG\n", Bytes.Utf8(demo.Receive(Bytes.Text("PING\n"))));
        }
    }
}

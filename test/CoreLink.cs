using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static LinkEvent WaitFor(Link link, LinkKind kind, bool? rx = null) {
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 6000) {
                LinkEvent ev;
                if (!link.TryRead(out ev)) { Thread.Sleep(2); continue; }
                if (ev.Kind == kind && (!rx.HasValue || ev.Packet.Rx == rx.Value)) return ev;
                if (ev.Kind == LinkKind.Closed) throw new Exception("Unexpected close " + ev.Message);
            }
            throw new TimeoutException("No " + kind + " event");
        }
        static void TestSerialProfile() {
            var s = new SerialSettings("COM12", 115200, 8, "None", 1, false, false);
            using (var port = s.Create()) {
                Eq("COM12", port.PortName);
                Eq(115200, port.BaudRate);
                Eq(8, port.DataBits);
                Check(!port.DtrEnable && !port.RtsEnable && !port.IsOpen);
            }
            Reject(() => new SerialSettings("COM0", 9600, 8, "None", 1, false, false));
            Reject(() => new SerialSettings("not-a-port", 9600, 8, "None", 1, false, false));
            Reject(() => new SerialSettings("COM1", 0, 8, "None", 1, false, false));
            Reject(() => new SerialSettings("COM1", 1200, 9, "None", 1, false, false));
            Reject(() => new SerialSettings("COM1", 1200, 8, "No", 1, false, false));
            Reject(() => Link.Tcp("127.0.0.1", 0));
            Reject(() => Link.Tcp("", 37121));
        }
        static void TestLinkRealStream() {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try {
                using (var link = Link.Tcp("127.0.0.1", ((IPEndPoint)server.LocalEndpoint).Port)) {
                    WaitFor(link, LinkKind.Opened);
                    using (var client = server.AcceptTcpClient()) {
                        client.ReceiveTimeout = 2000;
                        byte[] sent = H("00 FF 12 80");
                        Check(link.TrySend(sent));
                        var tx = WaitFor(link, LinkKind.Data, false).Packet;
                        Check(tx.Data.SequenceEqual(sent));
                        var stream = client.GetStream();
                        var input = new BinaryReader(stream);
                        Check(input.ReadBytes(4).SequenceEqual(sent));
                        stream.WriteByte(0x7f);
                        var rx = WaitFor(link, LinkKind.Data, true).Packet;
                        Eq("7F", Bytes.Hex(rx.Data));
                        Check(tx.Ms <= rx.Ms);
                        stream.Write(sent, 0, 4);
                        int read = 0;
                        while (read < 4) {
                            var p = WaitFor(link, LinkKind.Data, true).Packet;
                            Check(p.Data.SequenceEqual(sent.Skip(read).Take(p.Data.Length)));
                            read += p.Data.Length;
                        }
                        Eq(4, read);
                    }
                    Check(WaitFor(link, LinkKind.Closed).Message.Length > 0);
                    Check(!link.TrySend(H("00")));
                }
            } finally { server.Stop(); }
        }
        static void TestLinkLocalStop() {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try {
                using (var link = Link.Tcp("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port)) {
                    WaitFor(link, LinkKind.Opened);
                    using (var client = listener.AcceptTcpClient()) {
                        client.ReceiveTimeout = 2000;
                        link.Dispose();
                        WaitFor(link, LinkKind.Closed);
                        Eq(-1, client.GetStream().ReadByte());
                    }
                }
            } finally { listener.Stop(); }
        }

        static void TestLinkRecordingWithoutUiDrain() {
            RecordingFolder(first => {
                var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                try {
                    using (var link = Link.Tcp("127.0.0.1", ((IPEndPoint)server.LocalEndpoint).Port))
                    using (var trace = new DiskRecording(first, "tcp"))
                    using (var peer = server.AcceptTcpClient()) {
                        WaitFor(link, LinkKind.Opened);
                        link.Recording = trace;
                        var stream = peer.GetStream();
                        byte[] block = new byte[1048576];
                        new Random(5).NextBytes(block);
                        stream.Write(block, 0, block.Length);
                        Check(SpinWait.SpinUntil(() => trace.BytesWritten == block.Length, 8000));
                        Check(link.TrySend(H("41 54")));
                        Check(SpinWait.SpinUntil(() => trace.BytesWritten == block.Length + 2, 3000));
                        link.Recording = null;
                        trace.Finish();
                        Eq(null, trace.Error);
                        var recorded = CaptureFile.Open(first);
                        Check(recorded.Bytes(true).SequenceEqual(block));
                        Eq("41 54", Bytes.Hex(recorded.Bytes(false)));
                        Check(WaitFor(link, LinkKind.Data).Packet.Rx);
                    }
                } finally { server.Stop(); }
            });
        }

        static void TestOptionalCBridge() {
            string node = Environment.GetEnvironmentVariable("ZE_NODE");
            if (string.IsNullOrEmpty(node)) {
                Console.WriteLine("External ZeroNode not selected. Set ZE_NODE for C interoperability.");
                return;
            }
            using (var proc = Process.Start(new ProcessStartInfo(node, "0") {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })) {
                try {
                    var line = proc.StandardOutput.ReadLineAsync();
                    Check(line.Wait(5000));
                    int port = int.Parse(line.Result.Split(':')[1]);
                    using (var link = Link.Tcp("127.0.0.1", port)) {
                        WaitFor(link, LinkKind.Opened);
                        var plot = new Telemetry();
                        while (plot.Count < 2) {
                            var p = WaitFor(link, LinkKind.Data, true).Packet;
                            plot.Feed(p.Ms, p.Data);
                        }
                        Eq(3, plot.Names.Length);
                        Check(link.TrySend(Bytes.Text("STOP\nPING\n")));
                        string text = "";
                        for (int i = 0; i < 12 && !text.Contains("PONG\n"); ++i)
                            text += Bytes.Utf8(WaitFor(link, LinkKind.Data, true).Packet.Data);
                        Check(text.Contains("OK STOP\nPONG\n"));
                        var request = Rtu.Request(1, 3, 3, 2);
                        var collector = new RtuCollector(request);
                        Check(link.TrySend(request));
                        byte[] frame = null;
                        while (frame == null) frame = collector.Feed(WaitFor(link, LinkKind.Data, true).Packet.Data);
                        Check(Rtu.Decode(request, frame).Values.SequenceEqual(new[] {40, 0}));
                        Console.WriteLine("Windows client <-> C node: CSV, STOP, PING and Modbus passed");
                    }
                } finally { if (!proc.HasExited) proc.Kill(); proc.WaitForExit(3000); }
            }
        }
    }
}

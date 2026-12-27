using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;

namespace ZeroEmbed {
    internal sealed class SerialSettings {
        readonly string name;
        readonly int baud, bits;
        readonly StopBits stop;
        readonly Parity parity;
        readonly bool dtr, rts;
        public SerialSettings(string port, int baudRate, int dataBits, string parityName, int stopBits,
            bool enableDtr, bool enableRts) {
            if (!Regex.IsMatch(port, @"\ACOM[1-9][0-9]{0,4}\z", RegexOptions.IgnoreCase))
                throw new FormatException("请选择串口，如 COM3。");
            if (baudRate < 50 || baudRate > 12000000) throw new FormatException("波特率范围为 50 到 12000000。");
            if (dataBits < 5 || dataBits > 8) throw new FormatException("数据位范围为 5 到 8。");
            if (stopBits != 1 && stopBits != 2) throw new FormatException("请选择 1 或 2 个停止位。");
            if (!Enum.IsDefined(typeof(Parity), parityName)) throw new FormatException("校验位无效。");
            name = port.ToUpperInvariant();
            bits = dataBits;
            baud = baudRate;
            parity = (Parity)Enum.Parse(typeof(Parity), parityName);
            stop = stopBits == 1 ? StopBits.One : StopBits.Two;
            dtr = enableDtr;
            rts = enableRts;
        }
        public SerialPort Create() {
            return new SerialPort(name, baud, parity, bits, stop) {
                ReadTimeout = 250, WriteTimeout = 2000, Handshake = Handshake.None,
                ReadBufferSize = 65536, DtrEnable = dtr, RtsEnable = rts
            };
        }
    }

    internal enum LinkKind { Opened, Data, Closed }

    internal sealed class LinkEvent {
        public readonly LinkKind Kind;
        public readonly string Message;
        public readonly Packet Packet;
        public readonly object WriteToken;
        public LinkEvent(LinkKind kind, string message, Packet data = null, object writeToken = null) {
            Kind = kind; Message = message; Packet = data; WriteToken = writeToken;
        }
    }

    // One background owner for both read and write. Never dispose a serial port
    // while another thread is inside its blocking driver call.
    internal sealed class Link : IDisposable {
        readonly ConcurrentQueue<LinkEvent> inbox = new ConcurrentQueue<LinkEvent>();
        readonly ConcurrentQueue<Tuple<byte[], object>> sends = new ConcurrentQueue<Tuple<byte[], object>>();
        readonly Stopwatch clock = new Stopwatch();
        readonly SerialSettings serial;
        readonly IPEndPoint endpoint;
        volatile bool stopping, ready;
        volatile DiskRecording recording;
        public DiskRecording Recording { get { return recording; } set { recording = value; } }
        int queuedBytes, queuedWrites;
        public long Elapsed { get { return clock.ElapsedMilliseconds; } }

        public static Link Tcp(string host, int port) {
            IPAddress address;
            if (!IPAddress.TryParse(host, out address) || port < 1 || port > 65535)
                throw new FormatException("请输入数字 IP 地址，端口范围为 1 到 65535。");
            return new Link(null, new IPEndPoint(address, port));
        }
        public static Link Com(SerialSettings settings) {
            if (settings == null) throw new ArgumentNullException("settings");
            return new Link(settings, null);
        }
        Link(SerialSettings settings, IPEndPoint target) {
            serial = settings;
            endpoint = target;
            new Thread(Worker) { IsBackground = true, Name = "ZeroEmbed I/O" }.Start();
        }
        public void Dispose() { stopping = true; }
        public bool TrySend(byte[] bytes, object writeToken = null) {
            if (stopping || !ready || bytes.Length == 0 || bytes.Length > 65536) return false;
            if (Interlocked.Increment(ref queuedWrites) > 16) {
                Interlocked.Decrement(ref queuedWrites);
                return false;
            }
            sends.Enqueue(Tuple.Create((byte[])bytes.Clone(), writeToken));
            return true;
        }
        public bool TryRead(out LinkEvent ev) {
            if (!inbox.TryDequeue(out ev)) return false;
            if (ev.Packet != null) Interlocked.Add(ref queuedBytes, -ev.Packet.Data.Length - 128);
            return true;
        }
        void Record(bool rx, byte[] data, object writeToken = null) {
            // A modal dialog or a slow redraw must not delay the disk producer.
            var packet = new Packet(Elapsed, rx, data);
            var sink = Recording;
            if (sink != null) sink.TryWrite(packet);
            if (Interlocked.Add(ref queuedBytes, data.Length + 128) > 4 * 1024 * 1024)
                throw new IOException("接收队列已满，连接已停止，后续数据可能缺失。");
            inbox.Enqueue(new LinkEvent(LinkKind.Data, null, packet, writeToken));
        }
        void OpenTcp(TcpClient client) {
            IAsyncResult request = client.BeginConnect(endpoint.Address, endpoint.Port, null, null);
            using (var wait = request.AsyncWaitHandle) {
                var timer = Stopwatch.StartNew();
                while (!wait.WaitOne(50)) {
                    if (stopping) return;
                    if (timer.ElapsedMilliseconds > 4000) throw new TimeoutException("TCP 连接超时。");
                }
                client.EndConnect(request);
            }
            client.NoDelay = true;
            client.ReceiveTimeout = 500;
            client.SendTimeout = 2000;
        }
        void Worker() {
            string result = "已断开";
            try {
                using (var port = serial == null ? null : serial.Create())
                using (var client = endpoint == null ? null : new TcpClient(endpoint.AddressFamily)) {
                    if (stopping) return;
                    if (port != null) port.Open();
                    else OpenTcp(client);
                    if (stopping) return;
                    NetworkStream stream = client == null ? null : client.GetStream();
                    clock.Restart();
                    ready = true;
                    inbox.Enqueue(new LinkEvent(LinkKind.Opened, "已连接"));
                    var buffer = new byte[8192];
                    while (!stopping) {
                        Tuple<byte[], object> write;
                        bool busy = false;
                        if (sends.TryDequeue(out write)) {
                            Interlocked.Decrement(ref queuedWrites);
                            if (stopping) break;
                            byte[] outgoing = write.Item1;
                            if (port != null) port.Write(outgoing, 0, outgoing.Length);
                            else stream.Write(outgoing, 0, outgoing.Length);
                            Record(false, outgoing, write.Item2);
                            busy = true;
                        }
                        int n = 0;
                        if (port != null) {
                            if (!port.IsOpen) throw new IOException("串口已断开。");
                            int available = port.BytesToRead;
                            if (available > 0) n = port.Read(buffer, 0, Math.Min(available, buffer.Length));
                        } else if (client.Client.Poll(0, SelectMode.SelectRead)) {
                            n = stream.Read(buffer, 0, buffer.Length);
                            if (n == 0) { result = "远端已关闭连接。"; break; }
                        }
                        if (n > 0) {
                            byte[] bytes = new byte[n];
                            Buffer.BlockCopy(buffer, 0, bytes, 0, n);
                            Record(true, bytes);
                        } else if (!busy) Thread.Sleep(4);
                    }
                }
            } catch (Exception e) {
                if (!stopping) result = "通信中止，" + e.Message;
            } finally {
                ready = false;
                clock.Stop();
                inbox.Enqueue(new LinkEvent(LinkKind.Closed, result));
            }
        }
    }
}

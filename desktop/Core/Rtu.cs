using System;
using System.Collections.Generic;

namespace ZeroEmbed {
    internal sealed class Reply {
        public readonly int Error;
        public readonly int[] Values;
        public Reply(int error, int count) { Error = error; Values = new int[count]; }
        public string Reason {
            get {
                switch (Error) {
                    case 1: return "不支持该功能码";
                    case 2: return "地址范围无效";
                    case 3: return "请求值无效";
                    case 4: return "设备处理失败";
                    case 5: return "已确认，处理未完成";
                    case 6: return "设备忙";
                    case 8: return "存储奇偶校验错误";
                    case 10: return "网关路径不可用";
                    case 11: return "网关目标没有响应";
                    default: return "设备返回异常";
                }
            }
        }
    }

    internal static class Rtu {
        public static int Read16(byte[] data, int pos) { return (data[pos] << 8) | data[pos + 1]; }

        public static byte[] Request(int unit, int fn, int start, int count) {
            if (unit < 1 || unit > 247) throw new FormatException("站号范围为 1 到 247。");
            if (fn < 1 || fn > 4) throw new FormatException("仅支持读取功能 01 到 04。");
            int max = fn < 3 ? 2000 : 125;
            if (count < 1 || count > max) throw new FormatException("本次读取数量应为 1 到 " + max + "。");
            if (start < 0 || start > 65536 - count) throw new FormatException("地址范围超出 0 到 65535。");
            return Bytes.WithCrc(new[] {(byte)unit, (byte)fn, (byte)(start >> 8), (byte)start,
                (byte)(count >> 8), (byte)count});
        }

        public static void Validate(byte[] request) {
            if (request.Length != 8 || Bytes.Modbus(request) != 0)
                throw new FormatException("请求帧需要 8 字节及有效 CRC。");
            Request(request[0], request[1], Read16(request, 2), Read16(request, 4));
        }

        public static int ByteCount(byte[] request) {
            int count = Read16(request, 4);
            return request[1] <= 2 ? (count + 7) / 8 : 2 * count;
        }

        public static Reply Decode(byte[] request, byte[] response) {
            Validate(request);
            if (response.Length < 5 || response.Length > 256)
                throw new FormatException("请输入一条完整的 RTU 响应帧。");
            if (Bytes.Modbus(response) != 0) throw new FormatException("响应 CRC 不一致，请检查内容及低字节优先顺序。");
            if (response[0] != request[0]) throw new FormatException("响应站号与请求不符。");
            return DecodeBody(request,response,response.Length-2);
        }
        // request and response start at the unit byte. The caller has already
        // validated its own transport header/footer and the read range.
        internal static Reply DecodeBody(byte[] request,byte[] response,int length) {
            if(length<3)throw new FormatException("Modbus 响应过短。");
            if (response[1] == (request[1] | 128)) {
                if (length != 3 || response[2] == 0) throw new FormatException("异常响应无效。");
                return new Reply(response[2], 0);
            }
            if (response[1] != request[1]) throw new FormatException("响应功能码与请求不符。");
            if (response[2] != ByteCount(request) || length != response[2] + 3)
                throw new FormatException("响应字节数与所请求的数量不符。");
            int count = Read16(request, 4);
            var reply = new Reply(0, count);
            bool bits = request[1] <= 2;
            if (bits && count % 8 != 0 && (response[2 + response[2]] >> (count % 8)) != 0)
                throw new FormatException("最后一个字节的未用位应为 0。");
            for (int i = 0; i < count; ++i)
                reply.Values[i] = bits ? (response[3 + i / 8] >> (i % 8)) & 1 : Read16(response, i * 2 + 3);
            return reply;
        }
    }

    // Match a single outstanding read. Scan only complete candidates ending at
    // this byte, so a truncated frame cannot hide a subsequent exception reply.
    internal sealed class RtuCollector {
        readonly byte[] request;
        readonly byte[] window = new byte[256];
        readonly int wanted;
        int received;
        public string LastError { get; private set; }
        public byte[] LastRejected { get; private set; }
        public RtuCollector(byte[] req) {
            Rtu.Validate(req);
            request = (byte[])req.Clone();
            wanted = Rtu.ByteCount(req) + 5;
        }
        byte[] Candidate(int length, int code) {
            int start = received - length;
            if (received < length || window[start & 255] != request[0] || window[(start + 1) & 255] != code)
                return null;
            byte[] frame = new byte[length];
            for (int i = 0; i < length; i++) frame[i] = window[(start + i) & 255];
            try { Rtu.Decode(request, frame); return frame; }
            catch (FormatException e) { LastError = e.Message; LastRejected = frame; return null; }
        }
        public byte[] Feed(byte[] data) {
            foreach (byte value in data) {
                window[received++ & 255] = value;
                byte[] frame = Candidate(5, request[1] | 128) ?? Candidate(wanted, request[1]);
                if (frame != null) return frame;
            }
            return null;
        }
    }
}

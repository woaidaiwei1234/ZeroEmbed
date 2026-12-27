using System;
using System.Linq;
using System.Text;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static byte[] H(string text) { return Bytes.ParseHex(text); }
        static void TestHexAndUtf8() {
            Eq("00 01 AB CD FF", Bytes.Hex(H("0x00, 0X01 \tabCD\nFF")));
            Eq("E9 9B B6", Bytes.Hex(Bytes.Text("零")));
            Eq(0, H(" ").Length);
            Reject(() => H("0x"));
            Reject(() => H("AB 0x1"));
            Reject(() => H("AA G0"));
            Reject(() => H("1 2"));
            Reject(() => H("12-34"));
            Reject(() => H("00xAB"));
            Reject(() => Bytes.Utf8(H("FF")));
        }
        static void TestEndings() {
            Eq("41 0D 0A", Bytes.Hex(Bytes.Outgoing("A", false, "\r\n")));
            Eq("FE 01", Bytes.Hex(Bytes.Outgoing("FE01", true, "\n")));
            Reject(() => Bytes.Outgoing("", true, ""));
            Reject(() => Bytes.Outgoing("", false, ""));
            Reject(() => Bytes.Outgoing(new string('x', 65537), false, ""));
        }
        static void TestCrcCatalogue() {
            var data = Bytes.Text("123456789");
            Eq(0x4b37, Bytes.Modbus(data));
            Eq(0x29b1, Bytes.Ccitt(data));
            Eq(0x31c3, Bytes.Ccitt(data, 0));
            Eq(0xf4, Bytes.Crc8(data));
            Eq(0xa1, Bytes.Maxim(data));
            Eq(0xcbf43926u, Bytes.Crc32(data));
            Eq(0u, Bytes.Crc32(H("")));
            Eq(0x31, Bytes.Xor(data));
            Eq(0xdd, Bytes.Sum(data));
            Eq(0x23, Bytes.Lrc(data));
            Eq("01 03 00 00 00 02 C4 0B", Bytes.Hex(Bytes.WithCrc(H("010300000002"))));
        }
        static void TestIntegers() {
            Eq(0xffffFFFFu, Bits.Number("0xffffffff", 32));
            Eq(127u, Bits.Number("0b01111111", 8));
            Eq(128u, Bits.Number("128", 8));
            Eq(-1L, Bits.Signed(0xffffFFFF, 32));
            Eq(-128L, Bits.Signed(0x80, 8));
            Eq(32767L, Bits.Signed(0x7fff, 16));
            Eq(0xffffFFFFu, Bits.Mask(31, 0));
            Eq(0x70u, Bits.Mask(6, 4));
            Eq(0xC5u, Bits.SetField(0xa5, 6, 4, 4));
            Eq(0xdeadbeefu, Bits.SetField(0, 31, 0, 0xdeadbeef));
            Reject(() => Bits.Number("0x100", 8));
            Reject(() => Bits.Number("0b201", 32));
            Reject(() => Bits.Number("0x", 32));
            Reject(() => Bits.Number("-1", 32));
            Reject(() => Bits.Number("4294967296", 32));
            Reject(() => Bits.Mask(1, 5));
            Reject(() => Bits.Mask(32, 5));
            Reject(() => Bits.SetField(0, 3, 2, 4));
        }
        static void TestWireOrder() {
            Eq("CD AB", Bytes.Hex(Bits.Wire(0xabcd, 16, true)));
            Eq("12 34 56 78", Bytes.Hex(Bits.Wire(0x12345678, 32, false)));
            Eq(0xffffu, Bits.Unpack(H("ff ff"), true));
            Eq(0xaabbccddu, Bits.Unpack(H("DDCCBBAA"), true));
            Eq(0xbbccu, Bits.Unpack(H("BBCC"), false));
            Reject(() => Bits.Unpack(H("11 22 33"), false));
        }
        static void TestReadLimits() {
            Eq("01 03 00 6B 00 03 74 17", Bytes.Hex(Rtu.Request(1, 3, 107, 3)));
            Eq(8, Rtu.Request(247, 1, 0, 2000).Length);
            Eq(8, Rtu.Request(1, 4, 65535, 1).Length);
            Reject(() => Rtu.Request(0, 3, 0, 1));
            Reject(() => Rtu.Request(248, 3, 0, 1));
            Reject(() => Rtu.Request(1, 6, 0, 1));
            Reject(() => Rtu.Request(1, 3, 0, 0));
            Reject(() => Rtu.Request(1, 3, 0, 126));
            Reject(() => Rtu.Request(1, 2, 0, 2001));
            Reject(() => Rtu.Request(1, 2, 65535, 2));
            Reject(() => Rtu.Request(1, 2, -1, 1));
        }
        static void TestRtuRegisterReply() {
            var request = Rtu.Request(1, 3, 107, 3);
            var reply = Rtu.Decode(request, H("010306022B00000064057A"));
            Eq(0, reply.Error);
            Check(reply.Values.SequenceEqual(new[] { 555, 0, 100 }));
            Eq(2, Rtu.Decode(request, H("018302C0F1")).Error);
            Reject(() => Rtu.Decode(request, H("010306022B00000064057B")));
            Reject(() => Rtu.Decode(request, H("0103041234ABCD0020")));
            Reject(() => Rtu.Decode(request, H("010306")));
            Reject(() => Rtu.Decode(Rtu.Request(2, 3, 0, 3), H("010306022B00000064057A")));
        }
        static void TestRtuBits() {
            var request = Rtu.Request(1, 1, 0, 9);
            Check(Rtu.Decode(request, H("01010235016F6C")).Values
                .SequenceEqual(new[] {1, 0, 1, 0, 1, 1, 0, 0, 1}));
            Reject(() => Rtu.Decode(request, H("01010235F16F28")));
        }
        static void TestRtuPartialDataAndNoise() {
            var receiver = new RtuCollector(Rtu.Request(1, 3, 0, 2));
            Check(receiver.Feed(H("00 AB 01 03 04 12 34 AB CD FF FF 01")) == null);
            Check(receiver.Feed(H("03 04 12")) == null);
            Eq("01 03 04 12 34 AB CD 00 20", Bytes.Hex(receiver.Feed(H("34 AB CD 00 20 0A"))));
            var err = new RtuCollector(Rtu.Request(1, 3, 0, 2));
            Eq("01 83 02 C0 F1", Bytes.Hex(err.Feed(H("01 03 04 01 83 02 C0 F1"))));
        }
    }
}

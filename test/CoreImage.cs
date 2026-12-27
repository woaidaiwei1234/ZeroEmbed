using System;
using System.IO;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        const string Simple = ":040000003132333432\n:00000001FF\n";
        const string Sparse = ":0400000508000123CB\n:020000040800F2\n:02FFFE000102FE\n" +
            ":020000040801F1\n:0100000003FC\n:01000400FFFC\n:00000001FF\n";
        static ImageFile ReadImage(string s) { return ImageFile.Parse(new StringReader(s)); }
        static string ToIhex(ImageFile f) {
            var writer = new StringWriter();
            f.WriteHex(writer);
            return writer.ToString();
        }
        static void TestSparseLinear() {
            var image = ReadImage(Sparse);
            Eq(0x0800fffeu, image.Start);
            Eq(0x08010004u, image.End);
            Eq(7, image.Span);
            Eq(4, image.Stored);
            Eq(2, image.Regions);
            Eq("01 02 03 00 00 00 FF", Bytes.Hex(image.Binary(0)));
            Eq("01 02 03 FF FF FF FF", Bytes.Hex(image.Binary(255)));
            Check(ToIhex(image).Contains(":0400000508000123CB"));
            var copy = ReadImage(ToIhex(image));
            Eq(4, copy.Stored);
            Eq(image.Start, copy.Start);
            Eq("01 02 03 AA AA AA FF", Bytes.Hex(copy.Binary(0xaa)));
        }
        static void TestSegmentAddress() {
            var image = ReadImage(":020000021234B6\n:0400000312340010A3\n" + Simple);
            Eq(0x12340u, image.Start);
            Eq("1234", Bytes.Utf8(image.Binary(0)));
            Check(ToIhex(image).Contains(":0400000312340010A3"));
        }
        static void TestBinaryRoundTrip() {
            var data = new byte[131080];
            new Random(711).NextBytes(data);
            var f = ImageFile.FromBinary(data, 0x2000ffff);
            var other = ReadImage(ToIhex(f));
            Eq(f.Start, other.Start);
            Eq(f.Stored, other.Stored);
            Eq(1, other.Regions);
            Check(data.SequenceEqual(other.Binary(0xff)));
            Eq(0xffffffffu, ReadImage(ToIhex(ImageFile.FromBinary(H("FE00"), 0xfffffffe))).End);
            Reject(() => ImageFile.FromBinary(H("DEAD"), 0xffffffff));
            Reject(() => ImageFile.FromBinary(H(""), 0));
            Reject(() => ImageFile.FromBinary(new byte[16 * 1024 * 1024 + 1], 0));
        }
        static void TestBadImage() {
            Reject(() => ReadImage(Simple.Replace("3432", "3431")));
            Reject(() => ReadImage(Simple.Replace("3432", "34")));
            Reject(() => ReadImage(Simple.Split('\n')[0]));
            Reject(() => ReadImage(":00000001FF\n" + Simple));
            Reject(() => ReadImage(":00000001FF"));
            Reject(() => ReadImage(":01000000619E\n" + Simple));
            Reject(() => ReadImage(":0400000312340010A3\n:0400000508000123CB\n" + Simple));
            Reject(() => ReadImage(":02000004FFFFFC\n:02FFFF000001FF\n:00000001FF\n"));
            Reject(() => ReadImage(":01000000619E\n:02000004FFFFFC\n" + Simple));
            Reject(() => ReadImage(":00000006FA\n" + Simple));
            Reject(() => ReadImage("  :040000003132333432\n:00000001FF"));
        }
        static void TestSafeOutput() {
            string dir = Path.Combine(Path.GetTempPath(), "ze-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "sample.bin");
            try {
                try {
                    SafeFile.New(path, stream => { stream.WriteByte(3); throw new IOException("stop"); });
                    Check(false);
                } catch (IOException) { }
                Eq(0, Directory.GetFiles(dir).Length);
                SafeFile.New(path, stream => stream.WriteByte(7));
                try { SafeFile.New(path, stream => stream.WriteByte(9)); Check(false); }
                catch (IOException) { }
                Eq("07", Bytes.Hex(File.ReadAllBytes(path)));
                Eq(1, Directory.GetFiles(dir).Length);
            } finally { File.Delete(path); Directory.Delete(dir); }
        }
    }
}

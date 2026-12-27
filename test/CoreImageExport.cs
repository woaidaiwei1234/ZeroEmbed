using System;
using System.IO;
using System.Linq;
namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestImageExport() {
            var data = ReadImage(Sparse);
            var info = new ImageInfo(data, 0);
            Eq(0, info.Map[3]);
            Eq(1, info.Map[6]);
            Eq(7, info.Map.Length);
            Check(info.Dump(data.Start, 1).Contains("01 02 03 -- -- -- FF"));
            Reject(() => info.Dump(0, 8));
            var large = new ImageInfo(ImageFile.FromBinary(new byte[12000], 0), 0);
            Check(large.Map.Length <= 512 && large.Map.Sum() == 12000);
            var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var bin = Path.Combine(folder, "file.bin");
            var hex = Path.Combine(folder, "file.hex");
            var header = Path.Combine(folder, "file.h");
            try {
                info.Export(bin);
                info.Export(hex);
                info.Export(header);
                Eq("01 02 03 00 00 00 FF", Bytes.Hex(File.ReadAllBytes(bin)));
                Eq(4, ImageFile.Open(hex, 0).Stored);
                Eq(7, ImageFile.Open(bin, data.Start).Stored);
                Check(File.ReadAllText(header).Contains("0x01, 0x02, 0x03, 0x00, 0x00, 0x00, 0xFF"));
                Reject(() => info.Export(bin + ".dll"));
            } finally {
                File.Delete(bin); File.Delete(hex); File.Delete(header);
                Directory.Delete(folder);
            }
        }
    }
}

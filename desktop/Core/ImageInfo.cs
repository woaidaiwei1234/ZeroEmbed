using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ZeroEmbed {
    internal sealed class ImageInfo {
        public readonly ImageFile Image;
        public readonly byte Fill;
        public readonly byte[] Binary;
        public readonly uint Crc;
        public readonly string Digest;
        public readonly int[] Map;
        public ImageInfo(ImageFile image, byte fill) {
            Image = image;
            Fill = fill;
            Binary = Image.Binary(fill);
            Crc = Bytes.Crc32(Binary);
            using (var sha = SHA256.Create())
                Digest = BitConverter.ToString(sha.ComputeHash(Binary)).Replace("-", "");
            Map = new int[Math.Min(image.Span, 512)];
            for (int i = 0; i < image.Span; i++) {
                if (image.Span == image.Stored || image.Has(image.Start + (uint)i))
                    ++Map[(int)((long)i * Map.Length / image.Span)];
            }
        }
        public string Dump(uint at, int rows) {
            if (at < Image.Start || at > Image.End) throw new FormatException("地址应在当前映像范围内。");
            var result = new StringBuilder();
            int offset = (int)(at - Image.Start);
            for (int i = 0; i < rows && offset < Binary.Length; ++i) {
                if (i > 0) result.AppendLine();
                result.Append((Image.Start + (uint)offset).ToString("X8")).Append("   ");
                var ascii = new StringBuilder();
                for (int j = 0; j < 16; ++j) {
                    if (offset >= Binary.Length) result.Append("   ");
                    else if (!Image.Has(Image.Start + (uint)offset)) {
                        result.Append("-- ");
                        ascii.Append('·');
                    } else {
                        byte b = Binary[offset];
                        result.Append(b.ToString("X2")).Append(' ');
                        ascii.Append(b >= 32 && b <= 126 ? (char)b : '.');
                    }
                    if (j == 7) result.Append(' ');
                    ++offset;
                }
                result.Append("  ").Append(ascii);
            }
            return result.ToString();
        }
        public void Export(string path) {
            switch (Path.GetExtension(path).ToLowerInvariant()) {
                case ".hex": case ".ihx": case ".ihex":
                    SafeFile.Text(path, Image.WriteHex);
                    break;
                case ".bin":
                    SafeFile.New(path, stream => stream.Write(Binary, 0, Binary.Length));
                    break;
                case ".h":
                    SafeFile.Text(path, writer => {
                        writer.WriteLine("/* Binary image at 0x" + Image.Start.ToString("X8") + ", gaps filled with 0x" + Fill.ToString("X2") + ". */");
                        Bytes.WriteArray(writer, Binary, "ze_firmware");
                    });
                    break;
                default: throw new FormatException("输出扩展名应为 .bin、.hex、.ihx、.ihex 或 .h。");
            }
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Multi-resolution Win32 icon using the same signal mark as the navigation rail.
internal static class Icon {
    static byte[] Draw(int size) {
        using (var image = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(image))
        using (var body = new GraphicsPath())
        using (var teal = new SolidBrush(Color.FromArgb(101,226,197)))
        using (var trace = new Pen(Color.FromArgb(10,53,65), size < 32 ? 6 : 5))
        using (var output = new MemoryStream()) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 64f, size / 64f);
            body.AddArc(2,2,28,28,180,90);
            body.AddArc(34,2,28,28,270,90);
            body.AddArc(34,34,28,28,0,90);
            body.AddArc(2,34,28,28,90,90);
            body.CloseFigure();
            g.FillPath(teal, body);
            trace.StartCap = trace.EndCap = LineCap.Round;
            trace.LineJoin = LineJoin.Round;
            g.DrawLines(trace, new[] { new Point(10,32), new Point(18,32), new Point(24,14),
                new Point(32,50), new Point(40,22), new Point(46,32), new Point(54,32) });
            image.Save(output, ImageFormat.Png);
            return output.ToArray();
        }
    }

    static void Main(string[] args) {
        int[] sizes = {16,20,24,32,40,48,64,96,128,256};
        byte[][] images = Array.ConvertAll(sizes, Draw);
        using (var file = new BinaryWriter(File.Create(args[0]))) {
            file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; ++i) {
                file.Write((byte)sizes[i]); file.Write((byte)sizes[i]);
                file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)32);
                file.Write(images[i].Length); file.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images) file.Write(image);
        }
    }
}

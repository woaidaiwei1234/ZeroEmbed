using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeroEmbed {
    internal sealed class AddressBand : FrameworkElement {
        public ImageInfo Info;
        public Action<uint> Jump;
        public uint Position;
        protected override void OnRender(DrawingContext dc) {
            if (Info == null || ActualWidth <= 1) return;
            int[] cells = Info.Map;
            dc.DrawRoundedRectangle(U.Paint("#D3DFE5"), null, new Rect(0, 0, ActualWidth, ActualHeight), 4, 4);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 4, 4));
            int span = Info.Image.Span;
            // One rectangle per run avoids hairline seams with fractional DPI.
            int start = 0, run = 0;
            for (int i = 0; i <= cells.Length; ++i) {
                int kind = 0;
                if (i < cells.Length && cells[i] > 0) {
                    double width = Math.Ceiling((i + 1.0) * span / cells.Length) - Math.Ceiling((double)i * span / cells.Length);
                    kind = cells[i] == width ? 2 : 1;
                }
                if (kind == run) continue;
                if (run != 0) {
                    double x = Math.Round(start * ActualWidth / cells.Length);
                    double to = Math.Round(i * ActualWidth / cells.Length);
                    dc.DrawRectangle(U.Paint(run == 2 ? "#038978" : "#67C8B6"), null, new Rect(x, 0, to - x, ActualHeight));
                }
                start = i;
                run = kind;
            }
            double cursor = (Position - Info.Image.Start) * ActualWidth / span;
            cursor = Math.Max(2, Math.Min(ActualWidth - 2, cursor));
            dc.DrawLine(new Pen(U.Paint("#F4AC41"), 4), new Point(cursor, 0), new Point(cursor, ActualHeight));
            dc.Pop();
        }
        uint Address(Point p) {
            return Info.Image.Start + (uint)Math.Max(0, Math.Min(Info.Image.Span - 1, Math.Floor(p.X * Info.Image.Span / ActualWidth)));
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            if (Info != null) ToolTip = "0x" + Address(e.GetPosition(this)).ToString("X8");
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) {
            if (Info != null && Jump != null) Jump(Address(e.GetPosition(this)));
        }
    }

    internal sealed partial class Bench {
        ImageInfo loadedImage;
        TextBox dump, digest, jump, baseAddress;
        TextBlock fileLabel, extent, statistics, imageCrc, imageNotice, layoutNote;
        AddressBand map;
        ComboBox fill;
        Button exportBin, exportHex, exportC, changeBase, selectImage, sampleImage;
        string imageTitle;
        bool changing, rawFile, imageBusy;
        FrameworkElement ImageView() {
            var page = U.Grid("a 14 *", "*");
            var overview = U.Grid("a a a a", "*");
            var top = U.Grid("*", "* a");
            fileLabel = U.Text("", 16, "Ink", true);
            top.Put(U.Line(U.Icon("file", "Accent", 19), fileLabel.Space(10)));
            fileLabel.MaxWidth = 360;
            selectImage = U.Btn("打开固件", ChooseImage, "main", "folder");
            sampleImage = U.Btn("载入示例", LoadExample, "ghost").Id("ImageSample");
            top.Put(U.Line(sampleImage, selectImage.Space(8)), 0, 1);
            overview.Put(top);
            var range = U.Grid("*", "* a");
            extent = range.Put(U.Text("", 15, "Ink", true, true));
            statistics = range.Put(U.Text("", 13, "Muted"), 0, 1);
            overview.Put(range.Space(0, 14), 1);
            map = new AddressBand { Height = 15, Cursor = Cursors.Hand, Jump = JumpAt };
            overview.Put(map.Space(0, 10), 2);
            layoutNote = U.Note("绿色为数据，灰色为空洞，橙线为预览起点。点地址条跳转，也可拖入一个 BIN 或 Intel HEX 文件。", "Muted", 12);
            overview.Put(layoutNote.Space(0, 8), 3);
            page.Put(U.Card(overview, "Panel", 18));
            var split = page.Put(U.Grid("*", "* 14 320"), 2);
            var preview = U.Grid("a * a", "*");
            var head = U.Grid("*", "* a");
            head.Put(U.Heading("code", "字节预览", 16));
            jump = U.Input("0x08000000").Id("Jump");
            jump.Width = 122;
            var go = U.Btn("定位", Locate).Id("Go");
            head.Put(U.Line(jump, go.Space(7), U.Btn("前页", () => MovePage(-1), "ghost").Space(6),
                U.Btn("后页", () => MovePage(1), "ghost")), 0, 1);
            jump.KeyDown += (s,e) => { if (e.Key == Key.Enter) { e.Handled = true; Locate(); } };
            preview.Put(head);
            dump = U.Area("", true).Id("Dump");
            dump.FontSize = 13;
            dump.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            dump.TextWrapping = TextWrapping.NoWrap;
            dump.Background = U.Paint("#0E2435");
            dump.Foreground = U.Paint("#CBF1E8");
            dump.CaretBrush = U.Paint("#F1FFFF");
            dump.Padding = new Thickness(13, 12, 10, 12);
            preview.Put(dump.Space(0, 12), 1);
            imageNotice = U.Note("", "Muted", 12).Id("ImageNotice");
            preview.Put(imageNotice.Space(0, 8), 2);
            split.Put(U.Card(preview, "Panel", 17));
            var address = U.Grid("*", "* 7 a");
            baseAddress = U.Input("0x00000000").Id("BaseAddress");
            changeBase = U.Btn("应用地址", ChangeAddress).Id("ChangeBase");
            address.Put(baseAddress);
            address.Put(changeBase, 0, 2);
            fill = U.Choice(0, 125, "0xFF", "0x00").Id("Fill");
            var fillRow = U.Grid("*", "* a");
            fillRow.Put(U.Text("空洞填充", 13, "Muted"));
            fillRow.Put(fill, 0, 1);
            var crc = U.Grid("*", "* a");
            crc.Put(U.Text("CRC-32 / ISO-HDLC", 12, "Muted"));
            imageCrc = crc.Put(U.Text("", 17, "Accent", true, true).Id("ImageCrc"), 0, 1);
            digest = U.Area("", true).Id("Digest");
            digest.Height = 62;
            digest.Padding = new Thickness(8);
            digest.FontSize = 12;
            var checksum = U.Grid("*", "* a");
            checksum.Put(U.Text("SHA-256", 12, "Muted"));
            checksum.Put(U.Btn("复制", () => Copy(digest.Text), "ghost", "copy"), 0, 1);
            exportBin = U.Btn("BIN", () => ExportImage("bin"), "main").Id("SaveBin");
            exportHex = U.Btn("HEX", () => ExportImage("hex"));
            exportC = U.Btn("C 数组", () => ExportImage("h"));
            var outputs = U.Grid("*", "* 8 * 8 1.24*");
            outputs.Put(exportBin);
            outputs.Put(exportHex, 0, 2);
            outputs.Put(exportC, 0, 4);
            var side = U.Stack(U.Field("BIN 基址", address), fillRow.Space(0, 14), U.Rule().Space(0, 15, 0, 13),
                U.Heading("success", "展平后的 BIN 校验", 15), crc.Space(0, 12), checksum.Space(0, 6), digest.Space(0, 3),
                U.Rule().Space(0, 15, 0, 14), U.Heading("save", "导出新文件", 15), outputs.Space(0, 12),
                U.Note("BIN 和 C 数组会填充空洞。HEX 保留稀疏地址与原启动地址记录。仅做文件转换。", "Muted", 12).Space(0, 12));
            split.Put(U.Card(U.Scroll(side), "Panel", 18), 0, 2);
            fill.SelectionChanged += (s,e) => { if (!changing && loadedImage != null && !imageBusy) RebuildImage(); };
            baseAddress.TextChanged += (s,e) => {
                if (changing || !rawFile) return;
                ImageControls();
                if (changeBase.IsEnabled) ImageStatus("新基址尚未应用，导出前请先应用地址。", true);
                else if (!imageBusy) JumpAt(map.Position);
            };
            page.AllowDrop = true;
            page.PreviewDragOver += (s,e) => {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && !imageBusy ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            page.PreviewDrop += (s,e) => {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (!imageBusy && files != null && files.Length == 1) LoadImageFile(files[0]);
                else ImageStatus("一次只能打开一个文件。", true);
                e.Handled = true;
            };
            LoadExample();
            return page;
        }
        void LoadExample() {
            using (var sourceStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SampleImage"))
            using (var reader = new StreamReader(sourceStream))
                ShowImage(new ImageInfo(ImageFile.Parse(reader), 255), "layout.hex  ·  示例数据", false);
        }
        void ImageControls() {
            bool edited = rawFile && loadedImage != null && baseAddress.Text != "0x" + loadedImage.Image.Start.ToString("X8");
            changeBase.IsEnabled = !imageBusy && edited;
            baseAddress.IsEnabled = !imageBusy && rawFile;
            sampleImage.IsEnabled = selectImage.IsEnabled = !imageBusy;
            fill.IsEnabled = !imageBusy && loadedImage != null && loadedImage.Image.Stored != loadedImage.Image.Span;
            exportBin.IsEnabled = exportHex.IsEnabled = exportC.IsEnabled = !imageBusy && !edited && loadedImage != null;
        }
        void ImageStatus(string text, bool error = false) {
            imageNotice.Text = text;
            imageNotice.SetResourceReference(TextBlock.ForegroundProperty, error ? "Error" : "Muted");
        }
        void ShowImage(ImageInfo info, string name, bool raw) {
            loadedImage = info; imageTitle = name; rawFile = raw;
            var picture = info.Image;
            fileLabel.Text = name;
            fileLabel.ToolTip = name;
            statistics.Text = picture.Regions.ToString("N0") + " 段     数据 " + picture.Stored.ToString("N0") +
                " B     空洞 " + (picture.Span - picture.Stored).ToString("N0") + " B     跨度 " + picture.Span.ToString("N0") + " B";
            extent.Text = "0x" + picture.Start.ToString("X8") + "  –  0x" + picture.End.ToString("X8");
            map.Info = info;
            changing = true;
            baseAddress.Text = "0x" + picture.Start.ToString("X8");
            fill.SelectedIndex = info.Fill == 0 ? 1 : 0;
            changing = false;
            imageCrc.Text = info.Crc.ToString("X8");
            digest.Text = info.Digest;
            JumpAt(picture.Start);
            ImageControls();
        }
        void JumpAt(uint address) {
            if (loadedImage == null) return;
            try {
                dump.Text = loadedImage.Dump(address, 64);
                dump.ScrollToHome();
                map.Position = address;
                map.InvalidateVisual();
                jump.Text = "0x" + address.ToString("X8");
                ImageStatus("每页最多 1 KiB。-- 表示原文件中没有该字节。" +
                    (loadedImage.Image.Entry == null ? "" : "  启动记录 " + loadedImage.Image.Entry));
            } catch (FormatException ex) { ImageStatus(ex.Message, true); }
        }
        void Locate() {
            try { JumpAt(Bits.Number(jump.Text, 32)); }
            catch (FormatException ex) { ImageStatus(ex.Message, true); }
        }
        void MovePage(int delta) {
            long at = map.Position + (long)delta * 1024;
            if (at > loadedImage.Image.End) { ImageStatus("已到最后一页。"); return; }
            JumpAt((uint)Math.Max(loadedImage.Image.Start, at));
        }
        void ChooseImage() {
            var dialog = new OpenFileDialog { Filter = "固件文件|*.bin;*.hex;*.ihx;*.ihex", CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) LoadImageFile(dialog.FileName);
        }
        void LoadImageFile(string path) {
            bool raw = Path.GetExtension(path).Equals(".bin", StringComparison.OrdinalIgnoreCase);
            Recompute(() => new ImageInfo(ImageFile.Open(path, 0), 255), Path.GetFileName(path), raw);
        }
        void ChangeAddress() {
            try {
                uint address = Bits.Number(baseAddress.Text, 32);
                var memory = loadedImage.Binary;
                Recompute(() => new ImageInfo(ImageFile.FromBinary(memory, address), 255), imageTitle, true);
            } catch (FormatException ex) { ImageStatus(ex.Message, true); }
        }
        void RebuildImage() {
            var src = loadedImage.Image;
            byte pad = (byte)(fill.SelectedIndex == 1 ? 0 : 255);
            Recompute(() => new ImageInfo(src, pad), imageTitle, rawFile);
        }
        async void Recompute(Func<ImageInfo> load, string name, bool raw) {
            if (imageBusy) return;
            imageBusy = true;
            ImageControls();
            ImageStatus("正在解析和校验…");
            try { ShowImage(await Task.Run(load), name, raw); }
            catch (Exception e) {
                changing = true;
                fill.SelectedIndex = loadedImage.Fill == 0 ? 1 : 0;
                changing = false;
                ImageStatus("仍显示原映像。" + e.Message, true);
            } finally { imageBusy = false; ImageControls(); }
        }
        async void ExportImage(string extension) {
            string name = ChooseSave(extension.ToUpperInvariant() + " 文件|*." + extension,
                "image-" + Timestamp() + "." + extension);
            if (name == null) return;
            if (!Path.GetExtension(name).Equals("." + extension, StringComparison.OrdinalIgnoreCase)) {
                ImageStatus("请使用 ." + extension + " 扩展名。", true); return;
            }
            imageBusy = true;
            ImageControls();
            ImageStatus("正在导出…");
            try {
                var snapshot = loadedImage;
                await Task.Run(() => snapshot.Export(name));
                ImageStatus("已保存 " + Path.GetFileName(name));
            } catch (Exception e) { ImageStatus(e.Message, true); }
            finally { imageBusy = false; ImageControls(); }
        }
    }
}

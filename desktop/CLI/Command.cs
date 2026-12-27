using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ZeroEmbed {
    internal static class Command {
        const string Usage = @"ZeroEmbed 1.3.0 | offline utilities
  ze crc <hex bytes>
  ze crc --text <UTF-8 string>
  ze rtu <unit> <function 1..4> <start> <count>
  ze inspect <file.bin|file.hex> [--base address] [--fill byte]
  ze convert <input> <output.bin|.hex|.h> [--base address] [--fill byte]
  ze csv <input.zcap> <output.csv>
  ze test <input.zcap> <steps.zetest> [device.zeprofile]
  ze points <points.csv> [rtu|tcp]
  ze step <input.csv|zcap> <command> <feedback> [band_pct [device_segment]]
  ze timing <input.csv|zcap> [report.csv]
  ze events <input.zcap> [LEVEL [module [text]]]
  ze series <first.zcap> <output.csv> [--profile device.zeprofile]

Numbers are decimal, 0x hex or 0b binary. --base applies to BIN input only.
Defaults: base address 0 and fill 0xFF. Hashes cover the flattened BIN.
Existing files are never overwritten. No serial or network connection is opened.";
        public static int Main(string[] args) {
            Console.OutputEncoding = new UTF8Encoding(false);
            try {
                if (args.Length == 0 || args[0] == "--help" || args[0] == "-h") {
                    Console.WriteLine(Usage); return 0;
                }
                switch (args[0]) {
                    case "crc": Checksums(args); break;
                    case "rtu":
                        if (args.Length != 5) throw new FormatException(Usage);
                        Console.WriteLine(Bytes.Hex(Rtu.Request(Calc.Int(args[1],1,247),
                            Calc.Int(args[2],1,4), Calc.Int(args[3],0,65535), Calc.Int(args[4],1,2000))));
                        break;
                    case "inspect": case "convert": ProcessImage(args); break;
                    case "points":
                        if(args.Length<2 || args.Length>3 || args.Length==3 && args[2]!="tcp" && args[2]!="rtu")
                            throw new FormatException(Usage);
                        var points=PointTable.Parse(ProjectFile.Load(args[1],262144));
                        int tx=0;
                        foreach(var group in points.Groups)
                            Console.WriteLine(group+"   "+Bytes.Hex(group.Request(args.Length==3 && args[2]=="tcp",++tx)));
                        break;
                    case "step":
                        if(args.Length<4 || args.Length>6)throw new FormatException(Usage);
                        var analysis=AnalysisInput.Open(args[1]);
                        var samples=args.Length==6?analysis.Clock.DevicePlot(Calc.Int(args[5],1,analysis.Clock.Segments)):analysis.Data;
                        var edges=StepResponse.Find(samples,Array.IndexOf(analysis.Names,args[2]),
                            Array.IndexOf(analysis.Names,args[3]),args.Length>=5?Calc.Int(args[4],1,50):2);
                        if(edges.Length==0)throw new FormatException("没有检测到指令变化。");
                        Console.WriteLine(StepResponse.Header);
                        foreach(var edge in edges)Console.WriteLine(edge.Row());
                        break;
                    case "timing":
                        if(args.Length<2 || args.Length>3 || args.Length==3 && !args[2].EndsWith(".csv",StringComparison.OrdinalIgnoreCase))
                            throw new FormatException(Usage);
                        var time=AnalysisInput.Open(args[1]).Clock;
                        if(time.Rows.Count==0)throw new FormatException("没有设备时间戳。");
                        Console.WriteLine("ROWS="+time.Rows.Count+" SEGMENTS="+time.Segments+" MISSING="+time.Lost+
                            " REPEATED="+time.Repeated+" REORDERED="+time.Old+" IRREGULAR="+time.Irregular+" WRAPS="+time.Wraps);
                        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                            "INTERVALS={0} MEDIAN_MS={1:G7} DEVICE_SD_MS={2:G7} PC_SD_MS={3:G7}",
                            time.IntervalCount,time.Nominal,time.DeviceDeviation,time.PcDeviation));
                        if(args.Length==3) SafeFile.Text(args[2],time.WriteCsv,true);
                        break;
                    case "events":
                        if(args.Length<2 || args.Length>5) throw new FormatException(Usage);
                        var log=LogTrace.Parse(Capture.Open(args[1]));
                        foreach(var item in log.Filter(args.Length>2?args[2].ToUpperInvariant():"",
                            args.Length>3?args[3]:"",args.Length>4?args[4]:"")) Console.WriteLine(item);
                        break;
                    case "test":
                        if(args.Length<3 || args.Length>4) throw new FormatException(Usage);
                        var device=args.Length==4?DeviceProject.Parse(ProjectFile.Load(args[3])):new DeviceProject();
                        var plan=CheckPlan.Parse(ProjectFile.Load(args[2],262144),device.Book);
                        var report=plan.Replay(Capture.Open(args[1]),device.Protocol);
                        Console.Write(report.Text());
                        return report.Passed?0:3;
                    case "series":
                        if ((args.Length != 3 && (args.Length != 5 || args[3] != "--profile")) || !args[2].EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                            throw new FormatException(Usage);
                        var protocol = args.Length == 5 ? DeviceProject.Parse(ProjectFile.Load(args[4])).Protocol : null;
                        var stats = RecordingSeries.Export(args[1], args[2], protocol);
                        Console.WriteLine("ROWS=" + stats.Rows);
                        Console.WriteLine("SKIPPED=" + stats.Skipped);
                        break;
                    case "csv":
                        if (args.Length != 3 || !args[2].EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                            throw new FormatException(Usage);
                        var trace = new Playback(Capture.Open(args[1]));
                        var plot = trace.PlotThrough(trace.Records.Length);
                        SafeFile.Text(args[2], w => Telemetry.WriteCsv(w, plot.Snapshot(), plot.Names), true);
                        Console.WriteLine("ROWS=" + plot.Count);
                        Console.WriteLine("SKIPPED=" + plot.Skipped);
                        Console.WriteLine("REPLACED=" + plot.Replaced);
                        break;
                    default: throw new FormatException(Usage);
                }
                return 0;
            } catch (Exception ex) {
                Console.Error.WriteLine("ze: " + ex.Message);
                return ex is FormatException || ex is ArgumentException ? 2 : 1;
            }
        }
        static void Checksums(string[] args) {
            if (args.Length < 2 || (args[1] == "--text" && args.Length != 3)) throw new FormatException(Usage);
            var data = args[1] == "--text" ? Bytes.Text(args[2]) : Bytes.ParseHex(string.Join(" ", args.Skip(1)));
            Console.WriteLine("SIZE=" + data.Length);
            Console.WriteLine("CRC16_MODBUS={0:X4}", Bytes.Modbus(data));
            Console.WriteLine("CRC16_CCITT_FALSE={0:X4}", Bytes.Ccitt(data));
            Console.WriteLine("CRC16_XMODEM={0:X4}", Bytes.Ccitt(data, 0));
            Console.WriteLine("CRC32={0:X8}", Bytes.Crc32(data));
            Console.WriteLine("CRC8_SMBUS={0:X2}", Bytes.Crc8(data));
            Console.WriteLine("CRC8_MAXIM={0:X2}", Bytes.Maxim(data));
            Console.WriteLine("SUM8={0:X2}", Bytes.Sum(data));
            Console.WriteLine("XOR8={0:X2}", Bytes.Xor(data));
            Console.WriteLine("LRC8={0:X2}", Bytes.Lrc(data));
        }
        static void ProcessImage(string[] args) {
            bool convert = args[0] == "convert";
            int start = convert ? 3 : 2;
            if (args.Length < start || (args.Length - start) % 2 != 0) throw new FormatException(Usage);
            uint address = 0;
            byte fill = 255;
            for (int i = start; i < args.Length; i += 2) {
                if (args[i] == "--base" && args[1].EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                    address = Bits.Number(args[i + 1], 32);
                else if (args[i] == "--fill") fill = (byte)Bits.Number(args[i + 1], 8);
                else throw new FormatException(Usage);
            }
            var image = ImageFile.Open(args[1], address);
            var info = new ImageInfo(image, fill);
            if (convert) info.Export(args[2]);
            Console.WriteLine("START=0x{0:X8}", image.Start);
            Console.WriteLine("END=0x{0:X8}", image.End);
            Console.WriteLine("STORED=" + image.Stored);
            Console.WriteLine("SPAN=" + image.Span);
            Console.WriteLine("GAPS=" + (image.Span - image.Stored));
            Console.WriteLine("REGIONS=" + image.Regions);
            Console.WriteLine("FILL=0x{0:X2}", info.Fill);
            Console.WriteLine("CRC32={0:X8}", info.Crc);
            Console.WriteLine("SHA256=" + info.Digest);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ZeroEmbed {
    internal sealed class TraceEntry {
        public long Ms;
        public int StartIndex,EndIndex;
        public string Level {get; set;}
        public string Module {get; set;}
        public string Text {get; set;}
        public string Stamp {get {return new Packet(Ms,true,null).Stamp;}}
        public override string ToString() {
            return Stamp+"   "+Level+"   "+Module+"   "+Text;
        }
    }
    internal sealed class LogTrace {
        static readonly Regex Color=new Regex(@"\x1B\[[0-9;]{0,24}m");
        static readonly Regex LevelLine=new Regex(
            @"^(?:\[?[\d:. /-]{3,32}\]?\s+)?\[?(?<level>VERBOSE|TRACE|DEBUG|INFO|WARNING|WARN|ERROR|FATAL|ASSERT|[VIDWEFA])(?=$|[\]/:\s])\]?\s*(?:\(\d{1,14}\)\s*)?(?:(?:/|\[)(?<tag>[\w.\-]{1,40})\]?|(?<tag>[\w.\-]{1,40}):)?[\s:]*",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        public static readonly string[] Levels={"INFO","WARN","ERROR","DEBUG","TRACE","FATAL","TEXT"};
        public readonly List<TraceEntry> Entries=new List<TraceEntry>();
        public readonly Packet[] Packets;
        public int Skipped;
        LogTrace(Packet[] packets) { Packets=packets; }
        static string Level(string name) {
            switch(name.ToUpperInvariant()) {
                case "V":case "TRACE":case "VERBOSE":return "TRACE";
                case "D":case "DEBUG":return "DEBUG";
                case "I":case "INFO":return "INFO";
                case "W":case "WARN":case "WARNING":return "WARN";
                case "E":case "ERROR":return "ERROR";
                case "F":case "A":case "ASSERT":case "FATAL":return "FATAL";
                default:return "TEXT";
            }
        }
        public static LogTrace Parse(Packet[] packets) {
            var result=new LogTrace(packets);
            var line=new byte[2049];
            int pos=0,first=0;
            bool invalid=false,numeric=false;
            var parser=new Telemetry();
            parser.Parsed+=(s,names)=>numeric=true;
            for(int index=0;index<packets.Length;index++) {
                var packet=packets[index];
                if(!packet.Rx)continue;
                foreach(byte b in packet.Data) {
                    if(b!=10 && b!=13) {
                        if(pos==0)first=index;
                        if(pos>=2048 || b==0)invalid=true;
                        else line[pos++]=b;
                        continue;
                    }
                    if(invalid || pos==0) {
                        if(invalid)result.Skipped++;
                        pos=0;invalid=false;continue;
                    }
                    string text;
                    try {
                        text=Color.Replace(new UTF8Encoding(false,true).GetString(line,0,pos),"").Trim();
                    }catch(DecoderFallbackException){result.Skipped++;pos=0;continue;}
                    if(text.Length==0 || text.Any(c=>char.IsControl(c) && c!='\t')){pos=0;continue;}
                    numeric=false;line[pos]=10;
                    if(pos<=1024)parser.Feed(packet.Ms,line.Take(pos+1).ToArray());
                    pos=0;
                    if(numeric)continue;
                    var match=LevelLine.Match(text);
                    var entry=new TraceEntry { StartIndex=first,EndIndex=index,Ms=packet.Ms,
                        Level=Level(match.Groups["level"].Value), Module=match.Groups["tag"].Value,
                        Text=Packet.Display(text.Substring(match.Length)) };
                    if(entry.Text.Length==0)entry.Text=Packet.Display(text);
                    if(result.Entries.Count==30000) {result.Skipped++; continue;}
                    result.Entries.Add(entry);
                }
            }
            if(pos!=0 || invalid)result.Skipped++;
            return result;
        }
        public IEnumerable<TraceEntry> Filter(string level,string module,string contains) {
            return Entries.Where(e=>(level.Length==0 || e.Level==level) &&
                e.Module.IndexOf(module,StringComparison.OrdinalIgnoreCase)>=0 &&
                e.Text.IndexOf(contains,StringComparison.OrdinalIgnoreCase)>=0);
        }
        public Packet[] Slice(TraceEntry entry,long radius) {
            if(radius<0 || radius>60000)throw new FormatException("时间范围应为 0 到 60000 ms。");
            long from=Math.Min(Packets[entry.StartIndex].Ms,entry.Ms-radius);
            return Packets.Where(p=>p.Ms>=from && p.Ms<=entry.Ms+radius).ToArray();
        }
    }
}

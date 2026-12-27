using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ZeroEmbed {
    internal sealed class RegisterPoint {
        readonly FrameField field;
        public readonly int Unit,Function,Address,Width;
        public readonly string Name,Type,Label;
        public readonly Queue<Sample> History=new Queue<Sample>();
        public double? Last {get;private set;}
        public long At {get;private set;}
        public string NameText {get{return Name;}}
        public string Code {get{return Unit+" / "+Function.ToString("00")+" / "+Address;}}
        public string TimeText {get{return Last.HasValue?new Packet(At,true,null).Stamp:"—";}}
        public string Reading {get{return Last.HasValue?Last.Value.ToString("G8",CultureInfo.InvariantCulture)+" "+Label:"—";}}
        public RegisterPoint(string row) {
            var parts=row.Split(',').Select(s=>s.Trim()).ToArray();
            if(parts.Length!=9)throw new FormatException("每行需要九列，以英文逗号分隔。");
            Unit=Calc.Int(parts[0],0,255);Function=Calc.Int(parts[1],1,4);Address=Calc.Int(parts[2],0,65535);
            if(Unit>247 && Unit!=255)throw new FormatException("支持站号 1 到 247，TCP 直连还可用 0 和 255。");
            Name=parts[3];Type=parts[4].ToLowerInvariant();Label=parts[8];
            if(Function<=2?Type!="bit":!new[]{"u16","i16","u32","i32","f32"}.Contains(Type))
                throw new FormatException("01、02 仅支持 bit，03、04 支持 u16、i16、u32、i32、f32。");
            var order=parts[5].ToUpperInvariant();
            if(order=="ABCD")order="BE";if(order=="DCBA")order="LE";
            if(!WaveCsv.Valid(Name) || Label.Length>0 && !WaveCsv.Valid("u"+Label))
                throw new FormatException("点名或单位含无效字符。");
            field=new FrameField(string.Join(",",Name,"0",Type=="bit"?"u16":Type,order,parts[6],parts[7],Label));
            Width=field.Width/2;
            if(Address+Width>65536)throw new FormatException("点位跨过最大地址。");
        }
        public double Read(int start,int[] values) {
            var data=new byte[Width*2];
            for(int i=0;i<Width;i++){
                int value=values[Address-start+i];
                data[i*2]=(byte)(value>>8);data[i*2+1]=(byte)value;
            }
            double x=field.Value(data);
            if(double.IsNaN(x) || Math.Abs(x)>1e15)throw new FormatException(Name+" 读数无效或超出范围。");
            return x;
        }
        public void Accept(long time,double number) {
            At=time;Last=number;
            if(History.Count==120)History.Dequeue();
            History.Enqueue(new Sample(time,new[]{number}));
        }
    }
    internal sealed class PointRange {
        readonly List<RegisterPoint> items=new List<RegisterPoint>();
        public readonly int Unit,Function,Start;
        public int Count {get;private set;}
        public PointRange(RegisterPoint first) {
            Unit=first.Unit;Function=first.Function;Start=first.Address;TryAdd(first);
        }
        public bool TryAdd(RegisterPoint p) {
            int end=p.Address+p.Width;
            if(p.Function!=Function || p.Unit!=Unit || p.Address<Start || p.Address>Start+Count ||
                end-Start>(Function<=2?2000:125))return false;
            items.Add(p);Count=Math.Max(Count,end-Start);return true;
        }
        public byte[] Request(bool tcp,int tx) {
            return tcp?MbapReader.Request(tx,Unit,Function,Start,Count):Rtu.Request(Unit,Function,Start,Count);
        }
        public void Accept(long time,int[] data) {
            if(data.Length!=Count)throw new FormatException("点表返回数据数量不符。");
            var converted=items.Select(p=>p.Read(Start,data)).ToArray();
            for(int i=0;i<items.Count;i++)items[i].Accept(time,converted[i]);
        }
        public override string ToString(){return Unit+" 站 · "+Function.ToString("00")+" · "+Start+" 起 "+Count+" 个";}
    }
    internal sealed class PointTable {
        public const string Header="unit,fc,address,name,type,order,scale,offset,label";
        public RegisterPoint[] Items;
        public PointRange[] Groups;
        public static PointTable Parse(string text) {
            if(text.Length>65536)throw new FormatException("点表超过 64 K 字符。");
            var entries=new List<RegisterPoint>();
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var reader=new StringReader(text)) {
                if(!string.Equals((reader.ReadLine()??"").Trim(),Header,StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("请使用点表示例的 CSV 表头。");
                string line;int n=1;
                while((line=reader.ReadLine())!=null){
                    ++n;if(string.IsNullOrWhiteSpace(line))continue;
                    if(entries.Count>=512)throw new FormatException("最多 512 个点位。");
                    try {
                        var p=new RegisterPoint(line);
                        if(!names.Add(p.Name))throw new FormatException("点名重复。");
                        entries.Add(p);
                    } catch(FormatException e){throw new FormatException("第 "+n+" 行  "+e.Message);}
                }
            }
            if(entries.Count==0)throw new FormatException("请添加点位。");
            var ranges=new List<PointRange>();
            PointRange current=null;
            foreach(var point in entries.OrderBy(p=>p.Unit).ThenBy(p=>p.Function).ThenBy(p=>p.Address)) {
                if(current==null || !current.TryAdd(point)) {
                    current=new PointRange(point);ranges.Add(current);
                }
            }
            return new PointTable { Items=entries.ToArray(),Groups=ranges.ToArray() };
        }
        public string Export() {
            var sb=new StringBuilder("ms,unit,fc,address,name,value,label\r\n");
            foreach(var p in Items) foreach(var s in p.History)
                sb.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5:R},{6}\r\n",
                    s.Ms,p.Unit,p.Function,p.Address,p.Name,s.Values[0],p.Label);
            return sb.ToString();
        }
    }
}

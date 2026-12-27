using System;
using System.IO;
using System.Linq;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        static void TestPointRangesAndScaling() {
            var points=PointTable.Parse(PointTable.Header+"\n"+
                "2,4,65534,Fan,i32,CDAB,0.1,1,rpm\n"+
                "1,3,1,Temp,i16,BE,0.1,0,C\n"+
                "1,3,2,Voltage,f32,CDAB,1,0,V\n"+
                "1,3,2,Low,u16,LE,1,0,\n"+
                "1,3,5,Skip,u16,BE,1,0,\n"+
                "1,2,3,Ready,bit,BE,1,0,\n");
            Eq(6,points.Items.Length);Eq(4,points.Groups.Length);
            var group=points.Groups.Single(g=>g.Unit==1 && g.Start==1);
            Eq(3,group.Count);
            Eq("00 2A 00 00 00 06 01 03 00 01 00 03",Bytes.Hex(group.Request(true,42)));
            Rtu.Validate(group.Request(false,0));
            group.Accept(123,new[]{0xff85,0,0x3FC0});
            Near(-12.3,points.Items[1].Last.Value);Near(1.5,points.Items[2].Last.Value);
            Eq(123L,points.Items[3].At);
            group.Accept(145,new[]{0x000A,0x0123,0x4000});
            Near(8961,points.Items[3].Last.Value);
            for(int i=0;i<125;i++)group.Accept(150+i,new[]{0,0,0});
            Eq(120,points.Items[2].History.Count);
            Reject(()=>group.Accept(320,new[]{0,0,0x7fc0}));
            Eq(274L,points.Items[1].At);
            string tooMany=string.Join("\n",Enumerable.Range(0,126).Select(i=>"1,3,"+i+",P"+i+",u16,BE,1,0,"));
            var large=PointTable.Parse(PointTable.Header+"\n"+tooMany);
            Eq(2,large.Groups.Length);Eq(125,large.Groups[0].Count);Eq(125,large.Groups[1].Start);
        }
        static void TestPointGuardAndProfile() {
            string good="1,3,3,Period,u16,BE,1,0,ms";
            foreach(var data in new[]{"1,6,1,a,u16,BE,1,0,","1,3,1,a,bit,BE,1,0,","1,3,65535,a,f32,LE,1,0,",
                "1,2,1,a,i32,BE,1,0,",good+"\n"+good,"1,3,3,=cmd,u16,BE,1,0,","1,3,3,a,u16,BE,NaN,0,"})
                Reject(()=>PointTable.Parse(PointTable.Header+"\n"+data));
            var dev=new DeviceProject {Points=PointTable.Header+"\n"+good,UseMbap=true};
            var xml=dev.Save();
            var again=DeviceProject.Parse(xml);Eq(dev.Points,again.Points);Check(again.UseMbap);
            Reject(()=>DeviceProject.Parse(xml.Replace(",3,3,",",5,3,")));
            var direct=PointTable.Parse(PointTable.Header+"\n255,3,0,Speed,i16,BE,1,0,").Groups[0];
            Reject(()=>direct.Request(false,1));
            Eq(255,(int)direct.Request(true,2)[6]);
        }
        static void TestMbapMultipleCutsAndStaleTransactions() {
            byte[] frame=Bytes.ParseHex("FF FF 00 00 00 07 01 03 04 FF FF 12 34");
            var old=(byte[])frame.Clone();old[1]=0xfe;
            var stream=old.Concat(frame).ToArray();
            for(int cut=0;cut<=stream.Length;cut++) {
                var reader=new MbapReader(65535,1,3,7,2);
                var reply=reader.Feed(stream.Take(cut).ToArray())??reader.Feed(stream.Skip(cut).ToArray());
                Eq(0,reply.Error);Eq(65535,reply.Values[0]);Eq(0x1234,reply.Values[1]);
                Eq(1,reader.Ignored);Check(frame.SequenceEqual(reader.Frame));
            }
            var error=new MbapReader(0,1,3,3,1).Feed(Bytes.ParseHex("00 00 00 00 00 03 01 83 02"));
            Eq(2,error.Error);
            var bits=new MbapReader(0,1,1,3,2).Feed(Bytes.ParseHex("00 00 00 00 00 04 01 01 01 02"));
            Eq(1,bits.Values[1]);Eq(0,bits.Values[0]);
            foreach(var data in new[]{"00 00 00 01 00 05","00 00 00 00 00 FF","00 00 00 00 00 01",
                    "00 00 00 00 00 05 02 03 02 00 01","00 00 00 00 00 05 01 04 02 00 01",
                    "00 00 00 00 00 04 01 03 01 00","00 00 00 00 00 03 01 83 00"})
                Reject(()=>new MbapReader(0,1,3,0,1).Feed(Bytes.ParseHex(data)));
        }
    }
}

using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;

namespace ZeroEmbed.Tests {
    static partial class Tests {
        const string SensorFields = "temp,2,i16,LE,0.1,0,°C\nrpm,4,u16,BE,2,-10,rpm";
        static FrameSpec SensorSpec() { return new FrameSpec("AA 55","8","MODBUS",0,SensorFields); }
        static byte[] SensorPacket() { return Bytes.WithCrc(Bytes.ParseHex("AA 55 85 FF 01 90")); }
        static void TestFrameEveryBoundary() {
            var bytes = SensorPacket();
            for (int cut = 0; cut <= bytes.Length; ++cut) {
                var spec = SensorSpec();
                var plot = new Telemetry(spec);
                plot.Feed(1, new byte[]{1,0xAA,0x55,0xAA});
                plot.Feed(2, bytes.Take(cut).ToArray());
                plot.Feed(3, bytes.Skip(cut).Concat(bytes).ToArray());
                Eq(2, plot.Count);
                Near(-12.3, plot.Snapshot()[0].Values[0]);
                Near(790, plot.Snapshot()[1].Values[1]);
                Eq("temp_°C", plot.Names[0]);
                Eq(1L,plot.Frames.Bad);
                Eq("85 FF", spec.Fields[0].Raw(plot.Frames.Last));
                plot.Clear();
                Eq(0L, plot.Frames.Bad);
                Eq(0, plot.Count);
                Check(plot.Frames.Last == null);
            }
        }
        static void TestFrameVariableAndChecks() {
            var spec = new FrameSpec("5A", "1,u8,3","XOR",1,"p,2,f32,BE,2,1,bar");
            var bytes = Bytes.ParseHex("5A 04 3F 80 00 00 BB");
            var stream = new Telemetry(spec);
            stream.Feed(1,Bytes.ParseHex("5A 00 5A 04 00 00 00 00 00"));
            foreach(byte b in bytes)stream.Feed(4,new[]{b});
            Eq(1,stream.Count);
            Near(3,stream.Snapshot()[0].Values[0]);
            Eq(2L,stream.Frames.Bad);
            var check = new FrameSpec("A5","1,u16le,4","SUM8",0,"a,3,u8,BE,1,0,");
            var sample = new Telemetry(check);
            sample.Feed(5,Bytes.ParseHex("A5 FF FF A5 01 00 02 A8"));
            Eq(1,sample.Count);
            var f = new Telemetry(new FrameSpec("FE","5","NONE",0,"a,1,f32,LE,1,0,"));
            f.Feed(6, Bytes.ParseHex("FE 00 00 80 7F FE 00 00 80 3F"));
            Eq(1,f.Count); Eq(1L,f.Frames.Bad);
            var replay = new Playback(new[]{new Packet(0,false,bytes),new Packet(2,true,bytes)});
            Eq(1,replay.PlotThrough(2,spec).Count);
            Eq(0,replay.PlotThrough(2).Count);
        }
        static void TestFrameInvalidConfiguration() {
            Reject(()=>new FrameSpec("", "10", "NONE", 0, SensorFields));
            Reject(()=>new FrameSpec("AA", "7", "MODBUS", 0, SensorFields));
            Reject(()=>new FrameSpec("AA", "10", "XOR", 9, SensorFields));
            Reject(()=>new FrameSpec("AA", "9", "NONE",0,SensorFields+"\ntemp,2,i8,LE,1,0,°C"));
            Reject(()=>new FrameSpec("AA", "10", "MODBUS",0,SensorFields.Replace("0.1","NaN")));
            Reject(()=>new FrameSpec("AA", "1,u16le,5", "MODBUS",0,SensorFields.Replace("LE","wrong")));
            Reject(()=>new FrameSpec("AA", "9999999", "NONE",0,SensorFields));
        }
        static void TestProfileRoundtripAndIdentity() {
            var p = new DeviceProject { Name="实验台 A & B", Mode=1, Com="COM5", Identity="VID_1234&PID_5678/ABCD", Host="127.0.0.1",
                Port=12345, Baud=57600, Bits=7, Parity="Odd", Stop=2, Dtr=true, Ending=1, Protocol=SensorSpec() };
            p.Book.Add("查询","GET<x>",0,1);
            var xml = p.Save();
            var p2 = DeviceProject.Parse(xml);
            Eq(xml,p2.Save());Eq("GET<x>",p2.Book.Items[0].Text);Eq("实验台 A & B",p2.Name);
            Eq("COM5",p2.Com);Eq(12345,p2.Port);Eq(57600,p2.Baud);Eq(1,p2.Ending);Check(p2.Dtr);
            Eq(2,p2.Protocol.Fields.Length);
            Reject(()=>DeviceProject.Parse(xml.Replace("57600","0")));
            Reject(()=>DeviceProject.Parse("<!DOCTYPE a [<!ENTITY b 'unsafe'>]><a>&b;</a>"));
            Reject(()=>DeviceProject.Parse("<device/>"));
            Reject(()=>DeviceProject.Parse(xml.Replace("127.0.0.1","bad-ip")));
            var ports = new Dictionary<string,string>{{"COM5","VID_1234&PID_5678/Z"},{"COM6",p.Identity}};
            Eq("COM6",p2.Match(ports));
            ports.Add("COM7",p.Identity);
            Check(p2.Match(ports)==null);
            p2.Identity="VID_1234&PID_5678";
            Check(p2.Match(ports)==null);
            p2.Identity="";
            Eq("COM5",p2.Match(ports));
            Eq("",PortCatalog.UsbIdentity("VID_1A86&PID_7523","6&12abc&0&2"));
            Eq("VID_1234&PID_5678/ABCD",PortCatalog.UsbIdentity("vid_1234&pid_5678","abcd"));
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            PortCatalog.Record(ports,seen,"COM5","");
            PortCatalog.Record(ports,seen,"COM5",p.Identity);
            Eq("",ports["COM5"]);
            PortCatalog.Record(ports,seen,"COM6",p.Identity);
            Eq(p.Identity,ports["COM6"]);
            PortCatalog.Record(ports,seen,"COM6","");
            PortCatalog.Record(ports,seen,"COM6",p.Identity);
            Eq("",ports["COM6"]);
        }
    }
}

using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace ZeroEmbed {
    internal static class ProjectFile {
        public static string Load(string path, int limit = 1048576) {
            using (var stream = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if (stream.Length > limit) throw new FormatException("文件超出限制，最多 " + limit/1024 + " KiB。");
                using (var reader = new StreamReader(stream,new UTF8Encoding(false,true),true))
                    return reader.ReadToEnd();
            }
        }
        public static XmlElement Root(string xml, int limit = 1048576) {
            if (xml.Length > limit) throw new FormatException("XML 超出长度限制。");
            var settings = new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null,
                MaxCharactersInDocument=limit, IgnoreComments=true };
            try {
                var doc = new XmlDocument { XmlResolver=null };
                using (var reader = XmlReader.Create(new StringReader(xml),settings)) {
                    while (reader.Read()) if (reader.Depth > 64) throw new FormatException("XML 嵌套过深。");
                }
                using (var reader = XmlReader.Create(new StringReader(xml),settings)) doc.Load(reader);
                return doc.DocumentElement;
            } catch (XmlException e) { throw new FormatException("XML 第 " + e.LineNumber + " 行无效。"); }
        }
    }

    // Profiles contain data only. Loading never opens devices or runs tests.
    internal sealed class DeviceProject {
        public string Name="我的设备", Com="", Identity="", Parity="None", Host="127.0.0.1";
        public int Mode, Baud=115200, Bits=8, Stop=1, Port=37121, Ending;
        public bool Dtr, Rts;
        public FrameSpec Protocol;
        public string Checks="",Points="";
        public bool UseMbap;
        public CommandBook Book=new CommandBook();
        public string Match(IDictionary<string,string> ports) {
            if (Identity.Length == 0) return ports.ContainsKey(Com) ? Com : null;
            if (Identity.IndexOf('/') < 0) return null;
            string[] matches=ports.Where(k=>string.Equals(k.Value,Identity,StringComparison.OrdinalIgnoreCase))
                .Select(k=>k.Key).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }
        public void Validate() {
            if (string.IsNullOrWhiteSpace(Name) || Name.Length > 48 || Name.Any(char.IsControl))
                throw new FormatException("设备名应为 1 到 48 个字符。");
            if (Identity.Length > 192 || Identity.Any(char.IsControl)) throw new FormatException("USB 标识格式错误。");
            new SerialSettings(Com.Length == 0 ? "COM1" : Com,Baud,Bits,Parity,Stop,Dtr,Rts);
            IPAddress ip;
            if (Host.Length > 64 || !IPAddress.TryParse(Host,out ip) || Port < 1 || Port > 65535)
                throw new FormatException("请输入数字 IP 和有效端口。");
            if(Points.Length>0)PointTable.Parse(Points);
            if (Mode < 0 || Mode > 2 || Ending < 0 || Ending > 3) throw new FormatException("连接或行尾设置无效。");
        }
        public string Save() {
            Validate();
            if(!string.IsNullOrWhiteSpace(Checks))CheckPlan.Parse(Checks,Book);
            var data=new StringBuilder();
            var settings=new XmlWriterSettings { Indent=true,OmitXmlDeclaration=true,NewLineChars="\n",NewLineHandling=NewLineHandling.Entitize };
            using (var w=XmlWriter.Create(data,settings)) {
                w.WriteStartElement("ZeroEmbed");
                w.WriteAttributeString("version","1"); w.WriteAttributeString("name",Name);
                w.WriteAttributeString("mode",Mode.ToString());w.WriteAttributeString("ending",Ending.ToString());
                w.WriteStartElement("Serial");
                w.WriteAttributeString("port",Com);w.WriteAttributeString("usb",Identity);
                w.WriteAttributeString("baud",Baud.ToString());w.WriteAttributeString("bits",Bits.ToString());
                w.WriteAttributeString("stop",Stop.ToString());w.WriteAttributeString("parity",Parity);
                w.WriteAttributeString("dtr",Dtr?"1":"0");w.WriteAttributeString("rts",Rts?"1":"0");
                w.WriteEndElement();
                w.WriteStartElement("Tcp");w.WriteAttributeString("ip",Host);w.WriteAttributeString("port",Port.ToString());
                w.WriteEndElement();
                foreach (var p in Book.Items) {
                    w.WriteStartElement("Command");w.WriteAttributeString("name",p.Name);
                    w.WriteAttributeString("kind",p.Kind.ToString());w.WriteAttributeString("ending",p.Ending.ToString());
                    w.WriteString(p.Text);w.WriteEndElement();
                }
                if (!string.IsNullOrWhiteSpace(Checks)) w.WriteElementString("Checks",Checks);
                if(Points.Length>0) {
                    w.WriteStartElement("Points");w.WriteAttributeString("tcp",UseMbap?"1":"0");
                    w.WriteString(Points);w.WriteEndElement();
                }
                if (Protocol!=null) {
                    w.WriteStartElement("Frame");w.WriteAttributeString("sync",Bytes.Hex(Protocol.Sync));
                    w.WriteAttributeString("length",Protocol.Size);w.WriteAttributeString("check",Protocol.Check);
                    w.WriteAttributeString("start",Protocol.Start.ToString());
                    w.WriteString(Protocol.Rows);w.WriteEndElement();
                }
                w.WriteEndElement();
            }
            if (Encoding.UTF8.GetByteCount(data.ToString())>1048576) throw new FormatException("配置超过 1 MiB，请精简指令。");
            return data.ToString();
        }
        static int N(XmlElement e,string key,int min,int max) { return Calc.Int(e.GetAttribute(key),min,max); }
        public static DeviceProject Parse(string xml) {
            var root = ProjectFile.Root(xml);
            if (root.Name!="ZeroEmbed" || root.GetAttribute("version")!="1" ||
                root.GetElementsByTagName("Serial").Count!=1 || root.GetElementsByTagName("Tcp").Count!=1 ||
                root.GetElementsByTagName("Points").Count>1 || root.GetElementsByTagName("Checks").Count>1 || root.GetElementsByTagName("Frame").Count>1 || root["Serial"]==null || root["Tcp"]==null)
                throw new FormatException("请选择支持的 ZeroEmbed 配置文件。");
            var s=root["Serial"];var t=root["Tcp"];
            var p=new DeviceProject {
                Name=root.GetAttribute("name"),Mode=N(root,"mode",0,2),Ending=N(root,"ending",0,3),
                Com=s.GetAttribute("port"),Identity=s.GetAttribute("usb"),Baud=N(s,"baud",50,12000000),
                Bits=N(s,"bits",5,8), Stop=N(s,"stop",1,2), Parity=s.GetAttribute("parity"),
                Dtr=N(s,"dtr",0,1)!=0, Rts=N(s,"rts",0,1)!=0,
                Host=t.GetAttribute("ip"),Port=N(t,"port",1,65535)
            };
            foreach (XmlNode node in root.ChildNodes) {
                var e=node as XmlElement;
                if (e==null) throw new FormatException("配置中包含未识别的内容。");
                if (e.Name=="Command") p.Book.Add(e.GetAttribute("name"),e.InnerText,N(e,"kind",0,1),N(e,"ending",0,3));
                else if (e.Name=="Checks")p.Checks=e.InnerText;
                else if (e.Name=="Points"){p.Points=e.InnerText;p.UseMbap=N(e,"tcp",0,1)==1;}
                else if (e.Name=="Frame") p.Protocol=new FrameSpec(e.GetAttribute("sync"),e.GetAttribute("length"),
                    e.GetAttribute("check"),N(e,"start",0,1023),e.InnerText);
                else if (e.Name!="Serial" && e.Name!="Tcp") throw new FormatException("未知配置项 " + e.Name);
            }
            p.Validate();
            if(!string.IsNullOrWhiteSpace(p.Checks)) CheckPlan.Parse(p.Checks,p.Book);
            return p;
        }
    }

    internal static class PortCatalog {
        public static string UsbIdentity(string model,string instance) {
            if (!Regex.IsMatch(model,@"\AVID_[A-F0-9]{4}&PID_[A-F0-9]{4}(?:&MI_[A-F0-9]{2})?\z",
                    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
                !Regex.IsMatch(instance,@"\A[\w.-]{1,128}\z")) return "";
            return (model+"/"+instance).ToUpperInvariant();
        }
        // The registry can retain old entries. An unidentified adapter also
        // counts as a candidate, so never guess when two entries share a COM.
        internal static void Record(IDictionary<string,string> ports,ISet<string> seen,string port,string key) {
            if(port!=null && ports.ContainsKey(port))ports[port]=seen.Add(port)?key:"";
        }
        // A device-instance path containing '&' can be topology-derived. Do
        // not identify such an adapter as a unique board after replugging.
        public static Dictionary<string,string> List() {
            var ports = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (var port in System.IO.Ports.SerialPort.GetPortNames()) ports[port]="";
            if (ports.Count==0) return ports;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                using (var usb=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB")) {
                    if (usb==null) return ports;
                    foreach (var name in usb.GetSubKeyNames().Where(k=>k.StartsWith("VID_",StringComparison.OrdinalIgnoreCase))) {
                        using (var model=usb.OpenSubKey(name)) {
                            if (model==null) continue;
                            foreach (string id in model.GetSubKeyNames()) {
                                using (var dev=model.OpenSubKey(id+@"\Device Parameters")) {
                                    if (dev==null) continue;
                                    var port=dev.GetValue("PortName") as string;
                                    Record(ports,seen,port,UsbIdentity(name,id));
                                }
                            }
                        }
                    }
                }
                return ports;
            } catch (UnauthorizedAccessException) { }
              catch (System.Security.SecurityException) { }
              catch (IOException) { }
            foreach (string port in ports.Keys.ToArray()) ports[port]="";
            return ports;
        }
    }
}

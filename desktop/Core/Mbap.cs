using System;
using System.Linq;

namespace ZeroEmbed {
    internal sealed class MbapReader {
        readonly byte[] buffer=new byte[260];
        readonly byte[] request;
        readonly int tx;
        int pos,wanted;
        public int Ignored { get; private set; }
        public byte[] Frame { get; private set; }
        public static byte[] Request(int transaction,int unit,int fn,int start,int count) {
            if(transaction<0 || transaction>65535 || unit<0 || unit>255 || unit>247 && unit!=255)
                throw new FormatException("TCP 事务号或单元标识无效。");
            // Reuse the function-specific limits. Only the PDU is shared.
            var checkedRead=Rtu.Request(1,fn,start,count);
            var adu=new byte[12];
            adu[0]=(byte)(transaction>>8);adu[1]=(byte)transaction;
            adu[5]=6;adu[6]=(byte)unit;
            Array.Copy(checkedRead,1,adu,7,5);
            return adu;
        }
        public MbapReader(int transaction,int unit,int fn,int start,int count) {
            tx=transaction;request=Request(tx,unit,fn,start,count).Skip(6).ToArray();
        }
        public Reply Feed(byte[] bytes) {
            if(Frame!=null)throw new InvalidOperationException("本次事务已完成。");
            foreach(byte b in bytes) {
                buffer[pos++]=b;
                if(pos==6) {
                    if(Rtu.Read16(buffer,2)!=0)throw new FormatException("MBAP 协议标识不是 0。");
                    wanted=6+Rtu.Read16(buffer,4);
                    if(wanted<9 || wanted>buffer.Length)throw new FormatException("MBAP 长度无效。");
                }
                if(pos<6 || pos!=wanted)continue;
                pos=0;
                if(Rtu.Read16(buffer,0)!=tx){++Ignored;continue;}
                Frame=buffer.Take(wanted).ToArray();
                if(request[0]!=255 && buffer[6]!=request[0])throw new FormatException("MBAP 单元标识与请求不符。");
                var body=Frame.Skip(6).ToArray();
                return Rtu.DecodeBody(request,body,body.Length);
            }
            return null;
        }
    }
}

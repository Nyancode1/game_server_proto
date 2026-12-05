using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace DodgeballPrototype
{
    // Short room codes ("K7Q2-9XMA") instead of showing an IP address. There is no matchmaking server, so the code
    // carries the host's address and port in scrambled form plus a check byte that catches typos. The default port
    // gives an 8 character code; any other port adds 4 more characters. Letters that look alike (0/O, 1/I) are not used.
    public static class RoomCodes
    {
        public const int DefaultPort=7777;
        const string Alphabet="23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        static readonly byte[] Key={0x5A,0xC3,0x91,0x2E,0x7B,0xD4,0x68};

        public static string Encode(string address,int port)
        {
            if(!IPAddress.TryParse(address,out IPAddress ip)||ip.AddressFamily!=AddressFamily.InterNetwork||port<1||port>65535)return "";
            bool standard=port==DefaultPort;
            var data=new byte[standard?5:7];
            Array.Copy(ip.GetAddressBytes(),data,4);
            if(!standard){data[4]=(byte)(port>>8);data[5]=(byte)port;}
            data[data.Length-1]=Check(data,data.Length-1);
            byte previous=0x3C;
            for(int i=0;i<data.Length;i++){data[i]^=(byte)(Key[i]^previous);previous=data[i];}
            string text=ToBase32(data);
            return string.Join("-",Enumerable.Range(0,text.Length/4).Select(i=>text.Substring(i*4,4)));
        }

        public static bool TryDecode(string code,out string address,out int port)
        {
            address="";port=0;
            if(string.IsNullOrWhiteSpace(code))return false;
            string clean=new string(code.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            int bytes=clean.Length==8?5:clean.Length==12?7:0;
            if(bytes==0||!FromBase32(clean,bytes,out byte[] data))return false;
            byte previous=0x3C;
            for(int i=0;i<data.Length;i++){byte cipher=data[i];data[i]^=(byte)(Key[i]^previous);previous=cipher;}
            if(Check(data,data.Length-1)!=data[data.Length-1])return false;
            address=new IPAddress(new[]{data[0],data[1],data[2],data[3]}).ToString();
            port=bytes==5?DefaultPort:data[4]<<8|data[5];
            return port>=1024;
        }

        // The PC's address on its home network, for rooms the router would not open to the internet.
        public static string LanAddress()
        {
            try
            {
                foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(adapter.OperationalStatus!=OperationalStatus.Up||adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                    var properties=adapter.GetIPProperties();
                    if(!properties.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork&&!g.Address.Equals(IPAddress.Any)))continue;
                    var address=properties.UnicastAddresses.FirstOrDefault(a=>a.Address.AddressFamily==AddressFamily.InterNetwork);
                    if(address!=null)return address.Address.ToString();
                }
            }
            catch(NetworkInformationException){}
            return "";
        }

        // FNV-1a folded to one byte: any single wrong character changes it with high probability.
        static byte Check(byte[] data,int count)
        {
            uint h=2166136261;for(int i=0;i<count;i++){h^=data[i];h*=16777619;}
            return (byte)(h^h>>8^h>>16^h>>24);
        }

        static string ToBase32(byte[] data)
        {
            var text=new System.Text.StringBuilder();int buffer=0,bits=0;
            foreach(byte b in data)
            {
                buffer=buffer<<8|b;bits+=8;
                while(bits>=5){text.Append(Alphabet[buffer>>(bits-5)&31]);bits-=5;}
                buffer&=(1<<bits)-1;
            }
            if(bits>0)text.Append(Alphabet[buffer<<(5-bits)&31]);
            return text.ToString();
        }
        static bool FromBase32(string text,int count,out byte[] data)
        {
            data=new byte[count];int buffer=0,bits=0,index=0;
            foreach(char c in text)
            {
                int value=Alphabet.IndexOf(c);if(value<0)return false;
                buffer=buffer<<5|value;bits+=5;
                if(bits>=8){if(index<count)data[index++]=(byte)(buffer>>(bits-8));bits-=8;}
                buffer&=(1<<bits)-1;
            }
            return index==count&&buffer==0;   // unused padding bits must be zero
        }
    }
}

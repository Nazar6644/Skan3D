using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Skan3D
{
    /// Той самий захищений канал, що й у додатку (Sources/SecureLink.swift).
    class Tunnel : IDisposable
    {
        const int Idle = 15000;
        readonly TcpClient tcp;
        readonly NetworkStream net;
        byte[] sendEnc, sendMac, getEnc, getMac;
        long sent, got;

        public Tunnel(TcpClient tcp) { this.tcp = tcp; tcp.NoDelay = true; net = tcp.GetStream(); }
        public void Dispose() => tcp.Close();

        public static byte[] Random(int n)
        {
            var b = new byte[n];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            return b;
        }
        public static byte[] KeyFrom(string code, byte[] salt)
        {
            using (var k = new Rfc2898DeriveBytes(Encoding.ASCII.GetBytes(code), salt, 200000, HashAlgorithmName.SHA256)) return k.GetBytes(32);
        }
        public static byte[] Mac(byte[] key, params byte[][] parts)
        {
            using (var h = new HMACSHA256(key)) return h.ComputeHash(Join(parts));
        }
        public static byte[] Id(byte[] key) => Mac(key, Encoding.ASCII.GetBytes("id")).Take(16).ToArray();
        static byte[] Join(params byte[][] parts)
        {
            var o = new byte[parts.Sum(p => p.Length)];
            int n = 0;
            foreach (var p in parts) { Buffer.BlockCopy(p, 0, o, n, p.Length); n += p.Length; }
            return o;
        }
        static byte[] Be(long v, int n)
        {
            var o = new byte[n];
            for (int i = n - 1; i >= 0; i--) { o[i] = (byte)v; v >>= 8; }
            return o;
        }

        public void Secure(byte[] key, byte[] client, byte[] server, bool asPhone)
        {
            byte[] K(string l) => Mac(key, Encoding.ASCII.GetBytes(l), client, server);
            byte[] ce = K("c2s enc"), cm = K("c2s mac"), se = K("s2c enc"), sm = K("s2c mac");
            if (asPhone) { sendEnc = se; sendMac = sm; getEnc = ce; getMac = cm; }
            else { sendEnc = ce; sendMac = cm; getEnc = se; getMac = sm; }
        }

        async Task<T> Limit<T>(Task<T> t)
        {
            if (await Task.WhenAny(t, Task.Delay(Idle)) == t) return await t;
            tcp.Close();
            _ = t.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted);
            throw new TimeoutException();
        }

        public async Task<byte[]> Exact(int n)
        {
            var b = new byte[n];
            for (int i = 0; i < n;)
            {
                int k = await Limit(net.ReadAsync(b, i, n - i));
                if (k == 0) throw new EndOfStreamException();
                i += k;
            }
            return b;
        }
        public async Task Raw(params byte[][] parts)
        {
            var b = Join(parts);
            await Limit(net.WriteAsync(b, 0, b.Length).ContinueWith(t => { t.GetAwaiter().GetResult(); return 0; }));
        }

        public async Task Send(byte[] data, int count)
        {
            using (var a = Aes.Create())
            {
                a.Key = sendEnc;
                a.IV = Random(16);
                byte[] ct;
                using (var e = a.CreateEncryptor()) ct = e.TransformFinalBlock(data, 0, count);
                var size = Be(16 + ct.Length + 32, 4);
                await Raw(size, a.IV, ct, Mac(sendMac, Be(sent++, 8), size, a.IV, ct));
            }
        }

        public async Task<byte[]> Receive()
        {
            var head = await Exact(4);
            int n = head[0] << 24 | head[1] << 16 | head[2] << 8 | head[3];
            if (n < 64 || n > 1100000) throw new CryptographicException();
            var body = await Exact(n);
            byte[] sealedPart = body.Take(n - 32).ToArray(), tag = Mac(getMac, Be(got++, 8), head, sealedPart);
            int diff = 0;
            for (int i = 0; i < 32; i++) diff |= tag[i] ^ body[n - 32 + i];
            if (diff != 0) throw new CryptographicException();
            using (var a = Aes.Create())
            {
                a.Key = getEnc;
                a.IV = sealedPart.Take(16).ToArray();
                using (var d = a.CreateDecryptor()) return d.TransformFinalBlock(sealedPart, 16, sealedPart.Length - 16);
            }
        }
    }
}

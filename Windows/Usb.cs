using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Skan3D
{
    /// З'єднання з додатком через кабель. Користується службою Apple, яку ставить iTunes.
    static class Usb
    {
        public static int ServicePort = 27015;

        public const string NoService = "service", NoPhone = "phone", Seen = "seen";
        /// Що з кабелем: немає служби Apple, немає телефона, телефон видно.
        public static async Task<string> State()
        {
            try { return (await Devices()).Count > 0 ? Seen : NoPhone; } catch (SocketException) { return NoService; } catch (Exception e) when (e is IOException || e is TimeoutException) { return NoPhone; }
        }

        static async Task<string> Ask(Tunnel t, string fields)
        {
            var xml = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict>"
                + "<key>ClientVersionString</key><string>Skan3D</string><key>ProgName</key><string>Skan3D</string>"
                + "<key>kLibUSBMuxVersion</key><integer>3</integer>" + fields + "</dict></plist>");
            // Заголовок: довжина, версія 1, тип 8 (plist), номер.
            await t.Raw(BitConverter.GetBytes(16 + xml.Length), BitConverter.GetBytes(1), BitConverter.GetBytes(8), BitConverter.GetBytes(1), xml);
            var head = await t.Exact(16);
            int n = BitConverter.ToInt32(head, 0) - 16;
            if (n < 0 || n > 10000000) throw new InvalidDataException();
            return Encoding.UTF8.GetString(await t.Exact(n));
        }

        static async Task<TcpClient> Service()
        {
            var c = new TcpClient();
            try { await c.ConnectAsync("127.0.0.1", ServicePort); return c; } catch { c.Close(); throw; }
        }

        static async Task<List<int>> Devices()
        {
            using (var t = new Tunnel(await Service()))
            {
                var xml = await Ask(t, "<key>MessageType</key><string>ListDevices</string>");
                var ids = new List<int>();
                // Кожен пристрій має DeviceID і тип з'єднання; беремо лише USB.
                foreach (Match m in Regex.Matches(xml, @"<key>ConnectionType</key>\s*<string>USB</string>.*?</dict>", RegexOptions.Singleline))
                {
                    int from = xml.LastIndexOf("<key>DeviceID</key>", m.Index, StringComparison.Ordinal);
                    var id = from < 0 ? Match.Empty : Regex.Match(xml.Substring(from), @"^<key>DeviceID</key>\s*<integer>(\d+)</integer>");
                    if (id.Success && !ids.Contains(int.Parse(id.Groups[1].Value))) ids.Add(int.Parse(id.Groups[1].Value));
                }
                return ids;
            }
        }

        public static async Task<TcpClient> Connect(int port)
        {
            foreach (var id in await Devices())
            {
                var c = await Service();
                var t = new Tunnel(c);
                try
                {
                    int swapped = (port & 0xff) << 8 | port >> 8;
                    var r = await Ask(t, $"<key>MessageType</key><string>Connect</string><key>DeviceID</key><integer>{id}</integer><key>PortNumber</key><integer>{swapped}</integer>");
                    if (Regex.IsMatch(r, @"<key>Number</key>\s*<integer>0</integer>")) return c;
                }
                catch (Exception e) when (e is IOException || e is TimeoutException) { }
                c.Close();
            }
            throw new IOException("iPhone не під'єднано кабелем");
        }
    }
}

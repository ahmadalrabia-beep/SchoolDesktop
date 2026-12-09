using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class EpsonControl
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(int destIP, int srcIP, byte[] pMacAddr, ref int phyAddrLen);

        private static readonly byte[] Handshake = Encoding.ASCII.GetBytes("ESC/VP.net\x10\x03\x00\x00\x00\x00");

        public static void StartBackgroundScanner()
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    try { await ScanAndPollAllAsync(); } catch { }
                    await Task.Delay(15000);
                }
            });
        }

        public static async Task ScanAndPollAllAsync()
        {
            string prefix = Store.LocalIP.Contains('.') ? Store.LocalIP[..(Store.LocalIP.LastIndexOf('.') + 1)] : "10.5.50.";
            var tasks = new List<Task>();
            for (int i = 1; i <= 254; i++)
            {
                string ip = prefix + i;
                if (ip == Store.LocalIP) continue;
                tasks.Add(ProbeProjectorAsync(ip));
            }
            await Task.WhenAll(tasks);

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var p in Store.Projectors.Values)
            {
                if ((now - p.last_seen) > 40)
                {
                    p.power_state = "offline";
                    p.status_text = "🔴 منقطع الاتصال";
                }
            }
        }

        private static async Task ProbeProjectorAsync(string ip)
        {
            string pwr = await SendCommandAsync(ip, "PWR?");
            if (string.IsNullOrEmpty(pwr) || !pwr.Contains("PWR=")) return;

            string mac = GetMacFromIp(ip);
            if (string.IsNullOrEmpty(mac)) mac = "IP_" + ip;

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            bool isNew = !Store.Projectors.TryGetValue(mac, out var proj);
            if (isNew)
            {
                proj = new ProjectorDevice
                {
                    mac_address = mac,
                    name = $"بروجكتر إبسون ({Store.Projectors.Count + 1})",
                    ip_address = ip
                };
                Store.Projectors[mac] = proj;
            }

            proj.ip_address = ip;
            proj.last_seen = now;

            if (pwr.Contains("PWR=01"))
            {
                string src = await SendCommandAsync(ip, "SOURCE?");
                proj.source_code = src;
                if (src.Contains("SOURCE=51") || src.Contains("SOURCE=52") || src.Contains("SOURCE=53"))
                {
                    proj.power_state = "teacher";
                    proj.status_text = "🟡 مشغول (يستخدمه المعلم USB/LAN)";
                }
                else if (src.Contains("SOURCE=30") || src.Contains("SOURCE=A0"))
                {
                    proj.power_state = "box";
                    proj.status_text = "🟢 يعمل (على البوكس HDMI)";
                }
                else
                {
                    proj.power_state = "on";
                    proj.status_text = $"🟢 يعمل (مصدر {src.Replace("SOURCE=", "").Trim()})";
                }
            }
            else if (pwr.Contains("PWR=02"))
            {
                proj.power_state = "warmup";
                proj.status_text = "⏳ جاري الإحماء والتشغيل...";
            }
            else
            {
                proj.power_state = "standby";
                proj.status_text = "💤 في حالة سبات (Standby)";
            }

            if (isNew) Store.SaveProjectors();
        }

        public static async Task<string> SendCommandAsync(string ip, string cmd)
        {
            try
            {
                using var tcp = new TcpClient();
                var connTask = tcp.ConnectAsync(ip, 3629);
                if (await Task.WhenAny(connTask, Task.Delay(600)) != connTask || !tcp.Connected) return "";

                using var stream = tcp.GetStream();
                stream.ReadTimeout = 800;
                stream.WriteTimeout = 800;

                await stream.WriteAsync(Handshake);
                byte[] buf = new byte[64];
                int r1 = await stream.ReadAsync(buf);
                if (r1 <= 0) return "";

                byte[] cmdBytes = Encoding.ASCII.GetBytes(cmd + "\r");
                await stream.WriteAsync(cmdBytes);
                int r2 = await stream.ReadAsync(buf);
                return r2 > 0 ? Encoding.ASCII.GetString(buf, 0, r2).Trim() : "OK";
            }
            catch { return ""; }
        }

        public static async Task SwitchAllForAnnouncementAsync(int durationSeconds)
        {
            await Task.Delay(1500);
            var activeProjs = Store.Projectors.Values.Where(p => p.power_state == "teacher" || p.power_state == "on").ToList();
            foreach (var p in activeProjs)
            {
                p.was_teacher_usb = (p.power_state == "teacher");
                await SendCommandAsync(p.ip_address, "SOURCE 30");
            }

            if (durationSeconds > 0 && activeProjs.Any(x => x.was_teacher_usb))
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay((durationSeconds + 2) * 1000);
                    foreach (var p in activeProjs.Where(x => x.was_teacher_usb))
                    {
                        await SendCommandAsync(p.ip_address, "SOURCE 51");
                        p.was_teacher_usb = false;
                    }
                });
            }
        }

        private static string GetMacFromIp(string ip)
        {
            try
            {
                byte[] ipBytes = System.Net.IPAddress.Parse(ip).GetAddressBytes();
                int destIp = BitConverter.ToInt32(ipBytes, 0);
                byte[] macAddr = new byte[6];
                int len = macAddr.Length;
                if (SendARP(destIp, 0, macAddr, ref len) == 0)
                    return string.Join(":", macAddr.Select(b => b.ToString("X2")));
            }
            catch { }
            return "";
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class EzvizControl
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(int destIP, int srcIP, byte[] pMacAddr, ref int phyAddrLen);

        public static void StartBackgroundScanner()
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    try { await ScanAllCamerasAsync(); } catch { }
                    await Task.Delay(20000);
                }
            });
        }

        public static async Task ScanAllCamerasAsync()
        {
            string prefix = Store.LocalIP.Contains('.') ? Store.LocalIP[..(Store.LocalIP.LastIndexOf('.') + 1)] : "10.5.50.";
            var tasks = new List<Task>();
            for (int i = 1; i <= 254; i++)
            {
                string ip = prefix + i;
                if (ip == Store.LocalIP) continue;
                tasks.Add(ProbeCameraAsync(ip));
            }
            await Task.WhenAll(tasks);

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var c in Store.Cameras.Values)
            {
                if ((now - c.last_seen) > 50)
                {
                    c.is_online = false;
                    c.status_text = "🔴 غير متصلة بالشبكة";
                }
            }
        }

        private static async Task ProbeCameraAsync(string ip)
        {
            // كاميرات EZVIZ / Hikvision تستجيب على المنفذ 8000 (SDK) أو 554 (RTSP)
            bool port8000 = await CheckPortAsync(ip, 8000, 450);
            bool port554 = !port8000 && await CheckPortAsync(ip, 554, 450);
            if (!port8000 && !port554) return;

            string mac = GetMacFromIp(ip);
            if (string.IsNullOrEmpty(mac)) mac = "CAM_" + ip;

            // استبعاد أجهزة الكمبيوتر أو البوكسات إذا لم يكن الماك خاصاً بكاميرا (اختياري عبر فحص التجاوب)
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            bool isNew = !Store.Cameras.TryGetValue(mac, out var cam);
            if (isNew)
            {
                cam = new CameraDevice
                {
                    mac_address = mac,
                    name = $"كاميرا EZVIZ ({Store.Cameras.Count + 1})",
                    ip_address = ip
                };
                Store.Cameras[mac] = cam;
            }

            cam.ip_address = ip;
            cam.last_seen = now;
            cam.is_online = true;
            cam.status_text = cam.auto_power_proj ? "🟢 متصلة (مرتبطة بأتمتة البروجكتر)" : "🟢 متصلة وجاهزة (RTSP/SDK)";

            if (isNew) Store.SaveCameras();
        }

        private static async Task<bool> CheckPortAsync(string ip, int port, int timeoutMs)
        {
            try
            {
                using var tcp = new TcpClient();
                var task = tcp.ConnectAsync(ip, port);
                return await Task.WhenAny(task, Task.Delay(timeoutMs)) == task && tcp.Connected;
            }
            catch { return false; }
        }

        public static async Task<bool> TriggerMotionTestAsync(CameraDevice cam)
        {
            if (string.IsNullOrEmpty(cam.linked_proj_mac) || !Store.Projectors.TryGetValue(cam.linked_proj_mac, out var proj))
                return false;

            string res = await EpsonControl.SendCommandAsync(proj.ip_address, "PWR ON");
            return !string.IsNullOrEmpty(res);
        }

        private static string GetMacFromIp(string ip)
        {
            try
            {
                byte[] ipBytes = IPAddress.Parse(ip).GetAddressBytes();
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

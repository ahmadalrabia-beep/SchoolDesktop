using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static partial class WebServer
    {
        public static void Start()
        {
            Task.Run(() =>
            {
                try { Process.Start(new ProcessStartInfo("netsh", "advfirewall firewall add rule name=\"SchoolServer UDP 8895\" dir=in action=allow protocol=UDP localport=8895 profile=any") { CreateNoWindow = true, UseShellExecute = false }); } catch { }
                try
                {
                    using var udp = new UdpClient(8895);
                    while (true)
                    {
                        var ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = udp.Receive(ref ep);
                        if (Encoding.UTF8.GetString(data).Contains("FIND_SCHOOL_SERVER"))
                        {
                            byte[] reply = Encoding.UTF8.GetBytes("SCHOOL_SERVER_HERE|" + Store.LocalIP);
                            udp.Send(reply, reply.Length, ep);
                        }
                    }
                }
                catch { }
            });

            Task.Run(() =>
            {
                try { Process.Start(new ProcessStartInfo("netsh", "advfirewall firewall add rule name=\"SchoolServer 8090\" dir=in action=allow protocol=TCP localport=8090 profile=any") { CreateNoWindow = true, UseShellExecute = false }); } catch { }
                HttpListener listener = null;
                string[] prefixes = { "http://*:8090/", "http://+:8090/", $"http://{Store.LocalIP}:8090/" };
                foreach (var pref in prefixes)
                {
                    try { var l = new HttpListener(); l.Prefixes.Add(pref); l.Start(); listener = l; break; }
                    catch { }
                }
                if (listener == null) return;
                while (true) { var ctx = listener.GetContext(); _ = Task.Run(() => Handle(ctx)); }
            });
        }

        private static async Task Handle(HttpListenerContext ctx)
        {
            try
            {
                string path = ctx.Request.Url.AbsolutePath.ToLower();
                string cip = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "";

                if (path.EndsWith("/hello"))
                {
                    string mac = Uri.UnescapeDataString(ctx.Request.QueryString["mac"] ?? "").Trim().ToUpper();
                    string devName = Uri.UnescapeDataString(ctx.Request.QueryString["name"] ?? "").Trim();
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                    Room room = null;
                    if (!string.IsNullOrEmpty(mac)) room = Store.Rooms.Values.FirstOrDefault(r => r.mac_address.Equals(mac, StringComparison.OrdinalIgnoreCase));
                    if (room == null && !string.IsNullOrEmpty(cip)) room = Store.Rooms.Values.FirstOrDefault(r => r.device_ip == cip);

                    if (room == null && !string.IsNullOrEmpty(cip) && cip != "127.0.0.1")
                    {
                        int nextId = Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1;
                        string initialName = !string.IsNullOrWhiteSpace(devName) ? devName : $"جهاز ({nextId})";
                        room = new Room { id = nextId, name = initialName, device_ip = cip, mac_address = mac, last_seen = now, updated_at = now };
                        Store.Rooms[nextId] = room;
                        Store.Save();
                    }
                    else if (room != null)
                    {
                        bool changed = false;
                        if (!string.IsNullOrEmpty(mac) && room.mac_address != mac) { room.mac_address = mac; changed = true; }
                        if (!string.IsNullOrEmpty(cip) && cip != "127.0.0.1" && room.device_ip != cip) { room.device_ip = cip; changed = true; }
                        room.last_seen = now;
                        if (changed) Store.Save();
                    }
                    SendBytes(ctx, Encoding.UTF8.GetBytes("SCHOOL_SERVER_OK|" + (room?.id ?? 1) + "|" + (room?.name ?? "جهاز")), "text/plain; charset=utf-8");
                }
                else if (path.EndsWith("/api/login"))
                {
                    string u = Uri.UnescapeDataString(ctx.Request.QueryString["u"] ?? "").Trim();
                    string p = Uri.UnescapeDataString(ctx.Request.QueryString["p"] ?? "").Trim();
                    var user = Store.Users.FirstOrDefault(x => x.username.Equals(u, StringComparison.OrdinalIgnoreCase) && x.password == p);
                    if (user == null) { ctx.Response.StatusCode = 401; ctx.Response.Close(); return; }
                    SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(user)), "application/json; charset=utf-8");
                }
                else if (path.EndsWith("/api/logout"))
                {
                    string mac = Uri.UnescapeDataString(ctx.Request.QueryString["mac"] ?? "").Trim().ToUpper();
                    if (!string.IsNullOrEmpty(mac)) Store.ActiveAdmins.TryRemove(mac, out _);
                    SendBytes(ctx, Encoding.UTF8.GetBytes("LOGOUT_OK"), "text/plain");
                }
                else if (path.EndsWith("/api/rooms"))
                {
                    string who = Uri.UnescapeDataString(ctx.Request.QueryString["who"] ?? "").Trim();
                    string mac = Uri.UnescapeDataString(ctx.Request.QueryString["mac"] ?? "").Trim().ToUpper();
                    if (!string.IsNullOrEmpty(who) && !string.IsNullOrEmpty(mac)) TrackAdmin(ctx, cip, who, mac);
                    SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(Store.Rooms.Values.OrderBy(r => r.id).ToList())), "application/json; charset=utf-8");
                }
                else await HandleApi(ctx, path);
            }
            catch { try { ctx.Response.Close(); } catch { } }
        }

        private static void TrackAdmin(HttpListenerContext ctx, string cip, string userTitle, string mac)
        {
            string dev = Uri.UnescapeDataString(ctx.Request.QueryString["dev"] ?? "").Trim();
            string dtype = Uri.UnescapeDataString(ctx.Request.QueryString["type"] ?? "").Trim();
            Store.ActiveAdmins[mac] = new AdminSession
            {
                key = mac,
                user_title = userTitle,
                device_type = string.IsNullOrEmpty(dtype) ? "جهاز إداري" : dtype,
                device_name = string.IsNullOrEmpty(dev) ? "غير محدد" : dev,
                device_ip = cip,
                mac_address = mac,
                last_seen = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
        }
    }
}

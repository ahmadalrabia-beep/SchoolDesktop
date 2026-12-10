using System;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static partial class WebServer
    {
        public static async Task<bool> TryHandleProjectorApi(HttpListenerContext ctx, string path)
        {
            if (path.EndsWith("/api/unified_rooms"))
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var projs = Store.Projectors.Values.ToList();
                var cams = Store.Cameras.Values.ToList();

                var list = Store.Rooms.Values.OrderBy(r => r.id).Select(r =>
                {
                    string num = new string(r.name.Where(char.IsDigit).ToArray());
                    var proj = projs.FirstOrDefault(p =>
                        p.name.Contains(r.name, StringComparison.OrdinalIgnoreCase) ||
                        r.name.Contains(p.name, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(num) && p.name.Contains(num)));

                    var cam = cams.FirstOrDefault(c =>
                        (proj != null && c.linked_proj_mac == proj.mac_address) ||
                        c.name.Contains(r.name, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(num) && c.name.Contains(num)));

                    return new
                    {
                        r.id,
                        r.name,
                        box_online = (now - r.last_seen) < 35,
                        r.app_version,
                        r.mode,
                        r.sender,
                        proj_ip = proj?.ip_address ?? "",
                        proj_status = proj?.status_text ?? "⚪ غير مربوط",
                        proj_state = proj?.power_state ?? "none",
                        cam_status = cam != null ? (cam.is_online ? "🟢 متصلة" : "🔴 منقطعة") : "⚪ غير مربوطة"
                    };
                }).ToList();

                SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(list)), "application/json; charset=utf-8");
                return true;
            }
            if (path.EndsWith("/api/projector_cmd") && ctx.Request.HttpMethod == "POST")
            {
                string ip = ctx.Request.QueryString["ip"] ?? "all";
                string cmd = ctx.Request.QueryString["cmd"] ?? "";
                if (ip == "all")
                {
                    foreach (var p in Store.Projectors.Values.Where(x => x.power_state != "offline"))
                        _ = EpsonControl.SendCommandAsync(p.ip_address, cmd);
                }
                else if (!string.IsNullOrEmpty(ip))
                {
                    await EpsonControl.SendCommandAsync(ip, cmd);
                }
                _ = EpsonControl.ScanAndPollAllAsync();
                SendBytes(ctx, Encoding.UTF8.GetBytes("PROJ_OK"), "text/plain");
                return true;
            }
            return false;
        }
    }
}

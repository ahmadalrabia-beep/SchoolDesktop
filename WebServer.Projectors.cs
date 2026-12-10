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
            if (path.EndsWith("/api/projectors"))
            {
                var list = Store.Projectors.Values.OrderBy(p => p.name).Select(p => new
                {
                    p.mac_address,
                    p.name,
                    p.ip_address,
                    p.status_text,
                    p.power_state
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

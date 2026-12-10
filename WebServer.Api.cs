using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static partial class WebServer
    {
        private static async Task HandleApi(HttpListenerContext ctx, string path)
        {
            if (path.EndsWith("/api/command") && ctx.Request.HttpMethod == "POST")
            {
                string target = ctx.Request.QueryString["target"] ?? "all";
                string mode = ctx.Request.QueryString["mode"] ?? "idle";
                string textVal = Uri.UnescapeDataString(ctx.Request.QueryString["text"] ?? "");
                string senderVal = Uri.UnescapeDataString(ctx.Request.QueryString["sender"] ?? "الإدارة");
                int voiceOpt = int.TryParse(ctx.Request.QueryString["voice"], out int v) ? v : 0;
                int dur = int.TryParse(ctx.Request.QueryString["duration"], out int d) ? d : 0;
                int repeatCount = int.TryParse(ctx.Request.QueryString["repeat"], out int rep) ? rep : 1;
                string fileExt = ctx.Request.QueryString["ext"] ?? "";
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string content = textVal; string audioPath = "";

                if (mode == "emergency")
                {
                    target = "all";
                    if (string.IsNullOrWhiteSpace(content)) content = "🚨 تنبيه طوارئ عاجل من إدارة المدرسة — يرجى اتباع تعليمات الأمن والسلامة فوراً";
                    audioPath = await VoiceGenerator.CreateSpeechAsync(content, now, 0);
                    dur = 0;
                }
                else if (mode == "live")
                {
                    SendBytes(ctx, Encoding.UTF8.GetBytes("CMD_OK"), "text/plain");
                    _ = Task.Run(async () =>
                    {
                        var ex = await MediaExtractor.PrepareLinkAsync(textVal, now);
                        if (target == "all") foreach (var r in Store.Rooms.Values) { r.mode = ex.mode; r.content = ex.content; r.audio = ""; r.duration = 0; r.sender = senderVal; r.updated_at = now; }
                        else if (int.TryParse(target, out int tid) && Store.Rooms.TryGetValue(tid, out var r)) { r.mode = ex.mode; r.content = ex.content; r.audio = ""; r.duration = 0; r.sender = senderVal; r.updated_at = now; }
                        Store.Save();
                        _ = EpsonControl.SwitchAllForAnnouncementAsync(0);
                    });
                    return;
                }
                else if ((mode == "media" || mode == "update_apk") && !string.IsNullOrEmpty(fileExt))
                {
                    string dest = now + fileExt;
                    using (var fs = File.Create(Path.Combine(Store.UploadsDir, dest))) await ctx.Request.InputStream.CopyToAsync(fs);
                    content = "uploads/" + dest;
                    if (mode == "media" && fileExt.Equals(".mp4", StringComparison.OrdinalIgnoreCase) && repeatCount > 1)
                        content += $"#repeat={repeatCount}";
                }
                else if (mode == "text")
                {
                    audioPath = (voiceOpt == -1) ? "chime" : await VoiceGenerator.CreateSpeechAsync(textVal, now, 0);
                }
                else dur = 0;

                if (target == "all") foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.audio = audioPath; r.duration = dur; r.sender = senderVal; r.updated_at = now; }
                else if (int.TryParse(target, out int tid) && Store.Rooms.TryGetValue(tid, out var r)) { r.mode = mode; r.content = content; r.audio = audioPath; r.duration = dur; r.sender = senderVal; r.updated_at = now; }
                Store.Save();

                if (mode != "idle" && mode != "error" && mode != "update_apk") _ = EpsonControl.SwitchAllForAnnouncementAsync(dur);
                SendBytes(ctx, Encoding.UTF8.GetBytes("CMD_OK"), "text/plain");
            }
            else if (path.EndsWith("/display.php"))
            {
                int cid = int.TryParse(ctx.Request.QueryString["class"], out int c) ? c : 1;
                string mac = Uri.UnescapeDataString(ctx.Request.QueryString["mac"] ?? "").Trim().ToUpper();
                string ver = Uri.UnescapeDataString(ctx.Request.QueryString["ver"] ?? "قديم").Trim();
                string cip = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "";
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                Room room = null;
                if (!string.IsNullOrEmpty(mac)) room = Store.Rooms.Values.FirstOrDefault(r => r.mac_address.Equals(mac, StringComparison.OrdinalIgnoreCase));
                if (room == null) Store.Rooms.TryGetValue(cid, out room);
                if (room == null) { ctx.Response.StatusCode = 404; ctx.Response.Close(); return; }

                room.last_seen = now;
                if (!string.IsNullOrEmpty(ver)) room.app_version = ver;
                if (!string.IsNullOrEmpty(mac)) room.mac_address = mac;
                if (!string.IsNullOrEmpty(cip) && cip != "127.0.0.1") room.device_ip = cip;

                var payload = new
                {
                    room.id, room.name, room.mode, room.content, room.audio,
                    room.duration, room.sender, room.updated_at,
                    server_time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };
                SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload)), "application/json; charset=utf-8");
            }
                        else if (path.Contains("/uploads/"))
            {
                string fpath = Path.Combine(Store.UploadsDir, Path.GetFileName(path));
                if (File.Exists(fpath)) SendBytes(ctx, await File.ReadAllBytesAsync(fpath), "application/octet-stream");
                else ctx.Response.Close();
            }
            else if (await TryHandleProjectorApi(ctx, path)) return;
            else await HandleStream(ctx, path);
        }
    }
}



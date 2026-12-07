using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace SchoolServerApp
{
    public static class WebServer
    {
        private static List<Stream> clients = new();
        private static byte[] initChunk = null;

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

                var builder = WebApplication.CreateBuilder();
                builder.WebHost.UseKestrel(options => options.ListenAnyIP(8090));
                var app = builder.Build();

                app.Run(async ctx => await Handle(ctx));
                app.Run();
            });
        }

        private static async Task Handle(HttpContext ctx)
        {
            try
            {
                string path = ctx.Request.Path.Value?.ToLower() ?? "";
                if (path.EndsWith("/hello"))
                {
                    string cip = ctx.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var room = Store.Rooms.Values.FirstOrDefault(r => r.device_ip == cip);
                    if (room == null && !string.IsNullOrEmpty(cip) && cip != "127.0.0.1")
                    {
                        int nextId = Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1;
                        room = new Room { id = nextId, name = $"شاشة جديدة ({nextId})", device_ip = cip, last_seen = now, updated_at = now };
                        Store.Rooms[nextId] = room; Store.Save();
                    }
                    ctx.Response.ContentType = "text/plain; charset=utf-8";
                    await ctx.Response.WriteAsync("SCHOOL_SERVER_OK|" + (room?.id ?? 1) + "|" + (room?.name ?? "فصل"));
                }
                else if (path.EndsWith("/api/login"))
                {
                    string u = ctx.Request.Query["u"].ToString().Trim();
                    string p = ctx.Request.Query["p"].ToString().Trim();
                    var user = Store.Users.FirstOrDefault(x => x.username.Equals(u, StringComparison.OrdinalIgnoreCase) && x.password == p);
                    if (user == null) { ctx.Response.StatusCode = 401; return; }
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    await ctx.Response.WriteAsync(JsonSerializer.Serialize(user));
                }
                else if (path.EndsWith("/api/rooms"))
                {
                    var list = Store.Rooms.Values.OrderBy(r => r.id).ToList();
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    await ctx.Response.WriteAsync(JsonSerializer.Serialize(list));
                }
                else if (path.EndsWith("/api/command") && ctx.Request.Method == "POST")
                {
                    string target = ctx.Request.Query["target"].FirstOrDefault() ?? "all";
                    string mode = ctx.Request.Query["mode"].FirstOrDefault() ?? "idle";
                    string textVal = ctx.Request.Query["text"].ToString();
                    string senderVal = ctx.Request.Query["sender"].FirstOrDefault() ?? "الإدارة";
                    int voiceOpt = int.TryParse(ctx.Request.Query["voice"], out int v) ? v : 0;
                    int dur = int.TryParse(ctx.Request.Query["duration"], out int d) ? d : 0;
                    string fileExt = ctx.Request.Query["ext"].ToString();
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    string content = textVal; string audioPath = "";

                    if (mode == "live") { var ex = await MediaExtractor.PrepareLinkAsync(textVal, now); mode = ex.mode; content = ex.content; dur = 0; }
                    else if (mode == "media" && !string.IsNullOrEmpty(fileExt))
                    {
                        string dest = now + fileExt;
                        using (var fs = File.Create(Path.Combine(Store.UploadsDir, dest))) await ctx.Request.Body.CopyToAsync(fs);
                        content = "uploads/" + dest;
                    }
                    else if (mode == "text") audioPath = await VoiceGenerator.CreateSpeechAsync(textVal, now, voiceOpt);
                    else dur = 0;

                    if (target == "all") foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.audio = audioPath; r.duration = dur; r.sender = senderVal; r.updated_at = now; }
                    else if (int.TryParse(target, out int tid) && Store.Rooms.TryGetValue(tid, out var r)) { r.mode = mode; r.content = content; r.audio = audioPath; r.duration = dur; r.sender = senderVal; r.updated_at = now; }
                    Store.Save();
                    await ctx.Response.WriteAsync("CMD_OK");
                }
                else if (path.EndsWith("/display.php"))
                {
                    int cid = int.TryParse(ctx.Request.Query["class"], out int c) ? c : 1;
                    string cip = ctx.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    if (!Store.Rooms.TryGetValue(cid, out var room)) { ctx.Response.StatusCode = 404; return; }
                    room.last_seen = now;
                    if (!string.IsNullOrEmpty(cip) && cip != "127.0.0.1") room.device_ip = cip;
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    await ctx.Response.WriteAsync(JsonSerializer.Serialize(room));
                }
                else if (path.Contains("/uploads/"))
                {
                    string fpath = Path.Combine(Store.UploadsDir, Path.GetFileName(path));
                    if (File.Exists(fpath)) await ctx.Response.SendFileAsync(fpath);
                    else ctx.Response.StatusCode = 404;
                }
                else if (path.EndsWith("/push_stream"))
                {
                    if (ctx.Request.Query["reset"] == "1") initChunk = null;
                    var initBuf = new MemoryStream();
                    byte[] buf = new byte[32768]; int read;
                    while ((read = await ctx.Request.Body.ReadAsync(buf, 0, buf.Length)) > 0)
                    {
                        byte[] chunk = new byte[read]; Array.Copy(buf, chunk, read);
                        if (initChunk == null)
                        {
                            initBuf.Write(chunk, 0, chunk.Length);
                            if (initBuf.Length >= 262144) initChunk = initBuf.ToArray();
                        }
                        lock (clients) { for (int i = clients.Count - 1; i >= 0; i--) { try { clients[i].Write(chunk, 0, chunk.Length); clients[i].Flush(); } catch { clients.RemoveAt(i); } } }
                    }
                    if (initChunk == null && initBuf.Length > 0) initChunk = initBuf.ToArray();
                }
                else if (path.EndsWith("/live_stream"))
                {
                    ctx.Response.ContentType = "video/mp2t";
                    if (initChunk != null) { await ctx.Response.Body.WriteAsync(initChunk, 0, initChunk.Length); await ctx.Response.Body.FlushAsync(); }
                    lock (clients) clients.Add(ctx.Response.Body);
                    await Task.Delay(-1, ctx.RequestAborted);
                }
            }
            catch { }
        }
    }
}

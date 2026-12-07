using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class WebServer
    {
        private static ConcurrentDictionary<Guid, HttpListenerResponse> clients = new();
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
                HttpListener listener = null;
                string[] prefixes = { "http://*:8090/", "http://+:8090/", $"http://{Store.LocalIP}:8090/" };
                foreach (var pref in prefixes)
                {
                    try
                    {
                        var l = new HttpListener();
                        l.Prefixes.Add(pref);
                        l.Start();
                        listener = l;
                        break;
                    }
                    catch { }
                }
                if (listener == null) return;
                while (true)
                {
                    var ctx = listener.GetContext();
                    _ = Task.Run(() => Handle(ctx));
                }
            });
        }

        private static async Task Handle(HttpListenerContext ctx)
        {
            try
            {
                string path = ctx.Request.Url.AbsolutePath.ToLower();
                if (path.EndsWith("/hello"))
                {
                    string cip = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var room = Store.Rooms.Values.FirstOrDefault(r => r.device_ip == cip);
                    if (room == null && !string.IsNullOrEmpty(cip) && cip != "127.0.0.1")
                    {
                        int nextId = Store.Rooms.Keys.DefaultIfEmpty(0).Max() + 1;
                        room = new Room { id = nextId, name = $"شاشة جديدة ({nextId})", device_ip = cip, last_seen = now, updated_at = now };
                        Store.Rooms[nextId] = room; Store.Save();
                    }
                    SendBytes(ctx, Encoding.UTF8.GetBytes("SCHOOL_SERVER_OK|" + (room?.id ?? 1) + "|" + (room?.name ?? "فصل")), "text/plain; charset=utf-8");
                }
                else if (path.EndsWith("/api/login"))
                {
                    string u = Uri.UnescapeDataString(ctx.Request.QueryString["u"] ?? "").Trim();
                    string p = Uri.UnescapeDataString(ctx.Request.QueryString["p"] ?? "").Trim();
                    var user = Store.Users.FirstOrDefault(x => x.username.Equals(u, StringComparison.OrdinalIgnoreCase) && x.password == p);
                    if (user == null) { ctx.Response.StatusCode = 401; ctx.Response.Close(); return; }
                    SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(user)), "application/json; charset=utf-8");
                }
                else if (path.EndsWith("/api/rooms"))
                {
                    var list = Store.Rooms.Values.OrderBy(r => r.id).ToList();
                    SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(list)), "application/json; charset=utf-8");
                }
                else if (path.EndsWith("/api/command") && ctx.Request.HttpMethod == "POST")
                {
                    string target = ctx.Request.QueryString["target"] ?? "all";
                    string mode = ctx.Request.QueryString["mode"] ?? "idle";
                    string textVal = Uri.UnescapeDataString(ctx.Request.QueryString["text"] ?? "");
                    string senderVal = Uri.UnescapeDataString(ctx.Request.QueryString["sender"] ?? "الإدارة");
                    int voiceOpt = int.TryParse(ctx.Request.QueryString["voice"], out int v) ? v : 0;
                    int dur = int.TryParse(ctx.Request.QueryString["duration"], out int d) ? d : 0;
                    string fileExt = ctx.Request.QueryString["ext"] ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    string content = textVal; string audioPath = "";

                    if (mode == "live") { var ex = await MediaExtractor.PrepareLinkAsync(textVal, now); mode = ex.mode; content = ex.content; dur = 0; }
                    else if (mode == "media" && !string.IsNullOrEmpty(fileExt))
                    {
                        string dest = now + fileExt;
                        using (var fs = File.Create(Path.Combine(Store.UploadsDir, dest))) await ctx.Request.InputStream.CopyToAsync(fs);
                        content = "uploads/" + dest;
                    }
                    else if (mode == "text") audioPath = await VoiceGenerator.CreateSpeechAsync(textVal, now, voiceOpt);
                    else dur = 0;

                    if (target == "all") foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.audio = audioPath; r.duration = dur; r.sender = senderVal; r.updated_at = now; }
                    else if (int.TryParse(target, out int tid) && Store.Rooms.TryGetValue(tid, out var r)) { r.mode = mode; r.content = content; r.audio = audioPath; r.duration = dur; r.sender = senderVal; r.updated_at = now; }
                    Store.Save(); SendBytes(ctx, Encoding.UTF8.GetBytes("CMD_OK"), "text/plain");
                }
                else if (path.EndsWith("/display.php"))
                {
                    int cid = int.TryParse(ctx.Request.QueryString["class"], out int c) ? c : 1;
                    string cip = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    if (!Store.Rooms.TryGetValue(cid, out var room)) { ctx.Response.StatusCode = 404; ctx.Response.Close(); return; }
                    room.last_seen = now;
                    if (!string.IsNullOrEmpty(cip) && cip != "127.0.0.1") room.device_ip = cip;
                    SendBytes(ctx, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(room)), "application/json; charset=utf-8");
                }
                else if (path.Contains("/uploads/"))
                {
                    string fpath = Path.Combine(Store.UploadsDir, Path.GetFileName(path));
                    if (File.Exists(fpath)) SendBytes(ctx, await File.ReadAllBytesAsync(fpath), "application/octet-stream");
                    else ctx.Response.Close();
                }
                else if (path.EndsWith("/push_stream"))
                {
                    if (ctx.Request.QueryString["reset"] == "1") initChunk = null;
                    var initBuf = new MemoryStream();
                    byte[] buf = new byte[4096]; int read;
                    while ((read = await ctx.Request.InputStream.ReadAsync(buf, 0, buf.Length)) > 0)
                    {
                        byte[] chunk = new byte[read]; Array.Copy(buf, chunk, read);
                        if (initChunk == null)
                        {
                            initBuf.Write(chunk, 0, chunk.Length);
                            if (initBuf.Length >= 16384) initChunk = initBuf.ToArray();
                        }
                        foreach (var kv in clients)
                        {
                            try { await kv.Value.OutputStream.WriteAsync(chunk, 0, chunk.Length); await kv.Value.OutputStream.FlushAsync(); }
                            catch { clients.TryRemove(kv.Key, out _); try { kv.Value.Close(); } catch { } }
                        }
                    }
                    if (initChunk == null && initBuf.Length > 0) initChunk = initBuf.ToArray();
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/live_stream"))
                {
                    ctx.Response.ContentType = "video/mp2t"; ctx.Response.SendChunked = true;
                    if (initChunk != null) { await ctx.Response.OutputStream.WriteAsync(initChunk, 0, initChunk.Length); await ctx.Response.OutputStream.FlushAsync(); }
                    clients[Guid.NewGuid()] = ctx.Response;
                }
                else ctx.Response.Close();
            }
            catch { try { ctx.Response.Close(); } catch { } }
        }

        private static void SendBytes(HttpListenerContext ctx, byte[] data, string mime)
        {
            ctx.Response.KeepAlive = false;
            ctx.Response.ContentType = mime;
            ctx.Response.ContentLength64 = data.Length;
            ctx.Response.OutputStream.Write(data, 0, data.Length);
            ctx.Response.Close();
        }

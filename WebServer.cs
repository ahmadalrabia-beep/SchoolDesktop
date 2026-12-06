using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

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
                var listener = new HttpListener();
                listener.Prefixes.Add("http://*:80/");
                try { listener.Start(); }
                catch
                {
                    listener = new HttpListener();
                    listener.Prefixes.Add("http://localhost:8080/");
                    listener.Start();
                }
                while (true)
                {
                    var ctx = listener.GetContext();
                    Task.Run(() => Handle(ctx));
                }
            });
        }

        private static void Handle(HttpListenerContext ctx)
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
                        Store.Rooms[nextId] = room;
                        Store.Save();
                    }
                    byte[] resp = Encoding.UTF8.GetBytes("SCHOOL_SERVER_OK|" + (room?.id ?? 1) + "|" + (room?.name ?? "فصل"));
                    ctx.Response.ContentType = "text/plain; charset=utf-8";
                    ctx.Response.OutputStream.Write(resp, 0, resp.Length);
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/api/login"))
                {
                    string u = Uri.UnescapeDataString(ctx.Request.QueryString["u"] ?? "").Trim();
                    string p = Uri.UnescapeDataString(ctx.Request.QueryString["p"] ?? "").Trim();
                    var user = Store.Users.FirstOrDefault(x => x.username.Equals(u, StringComparison.OrdinalIgnoreCase) && x.password == p);
                    if (user == null)
                    {
                        ctx.Response.StatusCode = 401;
                        ctx.Response.Close();
                        return;
                    }
                    byte[] json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(user));
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    ctx.Response.OutputStream.Write(json, 0, json.Length);
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/api/rooms"))
                {
                    var list = Store.Rooms.Values.OrderBy(r => r.id).ToList();
                    byte[] json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(list));
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    ctx.Response.OutputStream.Write(json, 0, json.Length);
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/api/command") && ctx.Request.HttpMethod == "POST")
                {
                    string target = ctx.Request.QueryString["target"] ?? "all";
                    string mode = ctx.Request.QueryString["mode"] ?? "idle";
                    string textVal = Uri.UnescapeDataString(ctx.Request.QueryString["text"] ?? "");
                    string senderVal = Uri.UnescapeDataString(ctx.Request.QueryString["sender"] ?? "الإدارة");
                    string fileExt = ctx.Request.QueryString["ext"] ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    string content = textVal;

                    if (mode == "media" && !string.IsNullOrEmpty(fileExt))
                    {
                        string dest = now + fileExt;
                        string fpath = Path.Combine(Store.UploadsDir, dest);
                        using (var fs = File.Create(fpath)) ctx.Request.InputStream.CopyTo(fs);
                        content = "uploads/" + dest;
                    }

                    if (target == "all")
                    {
                        foreach (var r in Store.Rooms.Values) { r.mode = mode; r.content = content; r.sender = senderVal; r.updated_at = now; }
                    }
                    else if (int.TryParse(target, out int tid) && Store.Rooms.TryGetValue(tid, out var r))
                    {
                        r.mode = mode; r.content = content; r.sender = senderVal; r.updated_at = now;
                    }
                    Store.Save();
                    byte[] ok = Encoding.UTF8.GetBytes("CMD_OK");
                    ctx.Response.OutputStream.Write(ok, 0, ok.Length);
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/display.php"))
                {
                    int cid = int.TryParse(ctx.Request.QueryString["class"], out int c) ? c : 1;
                    string cip = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    if (!Store.Rooms.TryGetValue(cid, out var room))
                    {
                        ctx.Response.StatusCode = 404;
                        ctx.Response.Close();
                        return;
                    }
                    room.last_seen = now;
                    if (!string.IsNullOrEmpty(cip) && cip != "127.0.0.1") room.device_ip = cip;

                    byte[] json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(room));
                    ctx.Response.ContentType = "application/json; charset=utf-8";
                    ctx.Response.OutputStream.Write(json, 0, json.Length);
                    ctx.Response.Close();
                }
                else if (path.Contains("/uploads/"))
                {
                    string fpath = Path.Combine(Store.UploadsDir, Path.GetFileName(path));
                    if (File.Exists(fpath))
                    {
                        byte[] data = File.ReadAllBytes(fpath);
                        ctx.Response.OutputStream.Write(data, 0, data.Length);
                    }
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/push_stream"))
                {
                    if (ctx.Request.QueryString["reset"] == "1") initChunk = null;
                    byte[] buf = new byte[32768];
                    int read;
                    while ((read = ctx.Request.InputStream.Read(buf, 0, buf.Length)) > 0)
                    {
                        byte[] chunk = new byte[read];
                        Array.Copy(buf, chunk, read);
                        if (initChunk == null) initChunk = chunk;
                        lock (clients)
                        {
                            for (int i = clients.Count - 1; i >= 0; i--)
                            {
                                try { clients[i].Write(chunk, 0, chunk.Length); clients[i].Flush(); }
                                catch { clients.RemoveAt(i); }
                            }
                        }
                    }
                    ctx.Response.Close();
                }
                else if (path.EndsWith("/live_stream"))
                {
                    ctx.Response.ContentType = "video/mp2t";
                    ctx.Response.SendChunked = true;
                    if (initChunk != null) { ctx.Response.OutputStream.Write(initChunk, 0, initChunk.Length); ctx.Response.OutputStream.Flush(); }
                    lock (clients) clients.Add(ctx.Response.OutputStream);
                }
                else ctx.Response.Close();
            }
            catch { try { ctx.Response.Close(); } catch { } }
        }
    }
}

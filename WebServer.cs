using System;
using System.Collections.Generic;
using System.IO;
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
                if (path.EndsWith("/display.php"))
                {
                    int cid = int.TryParse(ctx.Request.QueryString["class"], out int c) ? c : 1;
                    string cip = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "";
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var room = Store.Rooms.GetOrAdd(cid, id => new Room { id = id, name = $"شاشة ({id})", updated_at = now });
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

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static partial class WebServer
    {
        private static ConcurrentDictionary<Guid, HttpListenerResponse> clients = new();
        private static byte[] initChunk = null;

        private static async Task HandleStream(HttpListenerContext ctx, string path)
        {
            if (path.EndsWith("/push_stream"))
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

        private static void SendBytes(HttpListenerContext ctx, byte[] data, string mime)
        {
            ctx.Response.KeepAlive = false;
            ctx.Response.ContentType = mime;
            ctx.Response.ContentLength64 = data.Length;
            ctx.Response.OutputStream.Write(data, 0, data.Length);
            ctx.Response.Close();
        }
    }
}

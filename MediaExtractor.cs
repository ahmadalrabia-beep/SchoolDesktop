using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class MediaExtractor
    {
        private static readonly string YtDlpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe");
        private static bool updatedOnce = false;

        public static async Task<(string mode, string content)> PrepareLinkAsync(string rawUrl, long now)
        {
            string url = rawUrl.Trim();
            if (url.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                return ("live", url);

            if (!File.Exists(YtDlpPath)) return ("live", url);

            if (!updatedOnce)
            {
                updatedOnce = true;
                _ = Task.Run(() => { try { using var p = Process.Start(new ProcessStartInfo(YtDlpPath, "-U") { CreateNoWindow = true, UseShellExecute = false }); p?.WaitForExit(15000); } catch { } });
            }

            try
            {
                string directUrl = await RunYtDlpWithTimeoutAsync($"--no-playlist -f \"best[ext=mp4][height<=720]/best[ext=mp4]/best\" -g \"{url}\"", 12000);
                if (!string.IsNullOrEmpty(directUrl) && directUrl.StartsWith("http") && !directUrl.Contains("https://googlevideo.com"))
                {
                    return ("live", directUrl);
                }
            }
            catch { }

            // في حال كان الفيديو طويلاً جداً (ساعتين) أو محمياً، نرسله مباشرة ليفتحه تطبيق يوتيوب الرسمي على الشاشة فوراً دون شاشة سوداء
            return ("live", url);
        }

        private static async Task<string> RunYtDlpWithTimeoutAsync(string args, int timeoutMs)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            var psi = new ProcessStartInfo(YtDlpPath, args)
            {
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return "";

            var readTask = p.StandardOutput.ReadToEndAsync();
            var completed = await Task.WhenAny(readTask, Task.Delay(timeoutMs, cts.Token));
            if (completed != readTask)
            {
                try { p.Kill(true); } catch { }
                return "";
            }
            string output = await readTask;
            return output.Split('\n').FirstOrDefault(l => l.Trim().StartsWith("http"))?.Trim() ?? "";
        }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class MediaExtractor
    {
        public static bool IsSocialOrYouTubeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string u = url.ToLower();
            return u.Contains("youtube.com") || u.Contains("youtu.be") ||
                   u.Contains("tiktok.com") || u.Contains("instagram.com");
        }

        public static Task<(string mode, string content)> PrepareLinkAsync(string rawUrl, long timestamp)
        {
            return Task.Run(() =>
            {
                string url = rawUrl.Trim();
                if (!IsSocialOrYouTubeUrl(url)) return ("live", url);

                string ytdlp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe");
                if (!File.Exists(ytdlp)) return ("live", url);

                try
                {
                    // فحص هل الرابط بث مباشر (Live) أم مقطع مسجل (فيديو / ريلز / تيك توك)
                    string checkOut = RunProcess(ytdlp, $"--print is_live --no-warnings \"{url}\"", 10000).Trim();
                    if (checkOut.Equals("True", StringComparison.OrdinalIgnoreCase))
                    {
                        string streamUrl = RunProcess(ytdlp, $"-f best -g --no-warnings \"{url}\"", 12000).Trim();
                        if (!string.IsNullOrEmpty(streamUrl) && streamUrl.StartsWith("http"))
                            return ("live", streamUrl.Split('\n')[0].Trim());
                        return ("live", url);
                    }

                    // تحميل المقطع المسجل بصيغة MP4 صافية بدون إعلانات إلى مجلد العرض المحلي
                    string fileName = $"vid_{timestamp}.mp4";
                    string outPath = Path.Combine(Store.UploadsDir, fileName);
                    string args = $"-f \"bestvideo[ext=mp4][height<=1080]+bestaudio[ext=m4a]/best[ext=mp4]/best\" --merge-output-format mp4 --no-playlist -o \"{outPath}\" \"{url}\"";
                    RunProcess(ytdlp, args, 60000);

                    if (File.Exists(outPath) && new FileInfo(outPath).Length > 10000)
                    {
                        return ("media", "uploads/" + fileName);
                    }
                }
                catch { }

                return ("live", url);
            });
        }

        private static string RunProcess(string exe, string args, int timeoutMs)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return "";
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(timeoutMs);
            return output;
        }
    }
}

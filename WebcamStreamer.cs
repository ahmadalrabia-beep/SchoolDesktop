using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class WebcamStreamer
    {
        private static Process previewProc;
        private static Process streamProc;
        public static bool IsStreaming => streamProc != null && !streamProc.HasExited;

        public static Task StartPreviewAsync(Action<Image> onFrame)
        {
            return Task.Run(() =>
            {
                StopPreview();
                string ffmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) return;

                var (videoDev, _) = DetectDevices(ffmpeg);
                if (string.IsNullOrEmpty(videoDev)) return;

                var psi = new ProcessStartInfo(ffmpeg, $"-f dshow -rtbufsize 100M -i video=\"{videoDev}\" -vf scale=640:-1 -r 15 -f image2pipe -vcodec mjpeg -q:v 5 -")
                {
                    RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
                };
                previewProc = Process.Start(psi);
                if (previewProc == null) return;

                var ms = new MemoryStream();
                byte[] buf = new byte[16384];
                int prev = -1;
                try
                {
                    var s = previewProc.StandardOutput.BaseStream;
                    int read;
                    while ((read = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        for (int i = 0; i < read; i++)
                        {
                            int b = buf[i];
                            if (prev == 0xFF && b == 0xD8) { ms.SetLength(0); ms.WriteByte(0xFF); }
                            ms.WriteByte((byte)b);
                            if (prev == 0xFF && b == 0xD9 && ms.Length > 100)
                            {
                                try { using var tmp = new MemoryStream(ms.ToArray()); onFrame?.Invoke(Image.FromStream(tmp)); } catch { }
                            }
                            prev = b;
                        }
                    }
                }
                catch { }
            });
        }

        public static void StopPreview()
        {
            try { if (previewProc != null && !previewProc.HasExited) { previewProc.Kill(true); previewProc.WaitForExit(1000); } } catch { }
            previewProc = null;
        }

        public static Task<bool> StartLiveAsync(string serverIp, bool audioOnly)
        {
            return Task.Run(() =>
            {
                StopPreview();
                StopLive();
                string ffmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) return false;

                var (videoDev, audioDev) = DetectDevices(ffmpeg);
                string pushUrl = $"http://{serverIp}:8090/push_stream?reset=1";
                string args = "";

                if (!audioOnly && !string.IsNullOrEmpty(videoDev))
                {
                    string inPart = !string.IsNullOrEmpty(audioDev) ? $"-f dshow -rtbufsize 150M -i video=\"{videoDev}\":audio=\"{audioDev}\"" : $"-f dshow -rtbufsize 150M -i video=\"{videoDev}\"";
                    string audPart = !string.IsNullOrEmpty(audioDev) ? "-c:a aac -b:a 160k -ar 44100" : "";
                    args = $"{inPart} -vf scale=1280:-2 -r 25 -c:v libx264 -preset veryfast -tune zerolatency -pix_fmt yuv420p -b:v 3500k -maxrate 4000k -bufsize 6000k -g 25 {audPart} -f mpegts \"{pushUrl}\"";
                }
                else if (!string.IsNullOrEmpty(audioDev))
                {
                    args = $"-f lavfi -i color=c=#0E3A40:s=854x480:r=10 -f dshow -i audio=\"{audioDev}\" -c:v libx264 -preset ultrafast -pix_fmt yuv420p -b:v 300k -g 10 -c:a aac -b:a 160k -ar 44100 -f mpegts \"{pushUrl}\"";
                }
                else return false;

                streamProc = Process.Start(new ProcessStartInfo(ffmpeg, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true });
                Thread.Sleep(1500);
                return IsStreaming;
            });
        }

        public static void StopLive()
        {
            try { if (streamProc != null && !streamProc.HasExited) { streamProc.Kill(true); streamProc.WaitForExit(1500); } } catch { }
            streamProc = null;
        }

        public static (string video, string audio) DetectDevices(string ffmpeg)
        {
            string video = "", audio = "";
            try
            {
                var psi = new ProcessStartInfo(ffmpeg, "-list_devices true -f dshow -i dummy") { RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = Process.Start(psi);
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit(4000);
                foreach (var line in err.Split('\n'))
                {
                    var m = Regex.Match(line, "\"([^\"]+)\"\\s*\\((video|audio)\\)");
                    if (m.Success)
                    {
                        if (m.Groups[2].Value == "video" && string.IsNullOrEmpty(video)) video = m.Groups[1].Value;
                        if (m.Groups[2].Value == "audio" && string.IsNullOrEmpty(audio)) audio = m.Groups[1].Value;
                    }
                }
            }
            catch { }
            return (video, audio);
        }
    }
}

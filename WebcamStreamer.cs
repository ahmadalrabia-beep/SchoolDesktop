using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class WebcamStreamer
    {
        private static Process previewProc;
        private static Process streamProc;
        public static string LastError = "";
        public static bool IsStreaming => streamProc != null && !streamProc.HasExited;

        public static Task StartPreviewAsync(Action<Image> onFrame)
        {
            return Task.Run(() =>
            {
                StopPreview();
                Thread.Sleep(350);
                string ffmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) return;

                var (videoDev, _) = DetectDevices(ffmpeg);
                if (string.IsNullOrEmpty(videoDev)) return;

                var psi = new ProcessStartInfo(ffmpeg, $"-f dshow -rtbufsize 100M -video_size 1280x720 -i video=\"{videoDev}\" -vf scale=640:-2 -r 18 -f image2pipe -vcodec mjpeg -q:v 4 -")
                {
                    RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
                };
                previewProc = Process.Start(psi);
                previewProc?.BeginErrorReadLine();
                Thread.Sleep(500);

                if (previewProc == null || previewProc.HasExited)
                {
                    previewProc = Process.Start(new ProcessStartInfo(ffmpeg, $"-f dshow -rtbufsize 100M -i video=\"{videoDev}\" -vf scale=640:-2 -r 18 -f image2pipe -vcodec mjpeg -q:v 4 -")
                    {
                        RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
                    });
                    previewProc?.BeginErrorReadLine();
                }
                if (previewProc != null) ReadMjpegStream(previewProc.StandardOutput.BaseStream, onFrame);
            });
        }

        public static void StopPreview()
        {
            try { if (previewProc != null && !previewProc.HasExited) { previewProc.Kill(true); previewProc.WaitForExit(1000); } } catch { }
            previewProc = null;
        }

        public static Task<bool> StartLiveAsync(string serverIp, bool audioOnly, double volumeGain, bool highQuality, Action<Image> onPreviewFrame)
        {
            return Task.Run(() =>
            {
                StopPreview();
                StopLive();
                Thread.Sleep(450);

                string ffmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) { LastError = "ملف ffmpeg.exe غير موجود"; return false; }

                var (videoDev, audioDev) = DetectDevices(ffmpeg);
                string pushUrl = $"http://{serverIp}:8090/push_stream?reset=1";
                string volFilter = $"-af \"volume={volumeGain.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}\"";
                string scaleOut = highQuality ? "1280:-2" : "854:-2";
                string bitrate = highQuality ? "3000k" : "1600k";

                if (!audioOnly && !string.IsNullOrEmpty(videoDev))
                {
                    string src = !string.IsNullOrEmpty(audioDev) ? $"video=\"{videoDev}\":audio=\"{audioDev}\"" : $"video=\"{videoDev}\"";
                    string audOut = !string.IsNullOrEmpty(audioDev) ? $"-map 0:a {volFilter} -c:a aac -b:a 160k -ar 44100" : "";
                    string outputs = $"-map 0:v {audOut} -vf scale={scaleOut} -r 25 -c:v libx264 -preset ultrafast -tune zerolatency -pix_fmt yuv420p -b:v {bitrate} -maxrate {bitrate} -bufsize {bitrate} -g 15 -keyint_min 15 -muxdelay 0 -muxpreload 0 -f mpegts \"{pushUrl}\" -map 0:v -vf scale=640:-2 -r 18 -f image2pipe -vcodec mjpeg -q:v 4 -";

                    if (!TryLaunchStream(ffmpeg, $"-f dshow -rtbufsize 150M -video_size 1280x720 -i {src} {outputs}"))
                    {
                        if (!TryLaunchStream(ffmpeg, $"-f dshow -rtbufsize 150M -i {src} {outputs}"))
                            return false;
                    }

                    if (streamProc != null) Task.Run(() => ReadMjpegStream(streamProc.StandardOutput.BaseStream, onPreviewFrame));
                    return true;
                }
                else if (!string.IsNullOrEmpty(audioDev))
                {
                    string args = $"-f lavfi -i color=c=#0E3A40:s=160x120:r=5 -f dshow -audio_buffer_size 20 -i audio=\"{audioDev}\" {volFilter} -c:v libx264 -preset ultrafast -pix_fmt yuv420p -b:v 50k -g 5 -c:a aac -b:a 160k -ar 44100 -muxdelay 0 -muxpreload 0 -f mpegts \"{pushUrl}\"";
                    return TryLaunchStream(ffmpeg, args);
                }

                LastError = "لم يتم العثور على كاميرا أو مايكروفون";
                return false;
            });
        }

        private static bool TryLaunchStream(string ffmpeg, string args)
        {
            var errLog = new StringBuilder();
            var psi = new ProcessStartInfo(ffmpeg, args)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
            };
            streamProc = Process.Start(psi);
            if (streamProc == null) return false;

            streamProc.ErrorDataReceived += (s, e) => { if (e.Data != null && errLog.Length < 1000) errLog.AppendLine(e.Data); };
            streamProc.BeginErrorReadLine();
            Thread.Sleep(1500);

            if (streamProc.HasExited)
            {
                LastError = errLog.ToString();
                return false;
            }
            return true;
        }

        private static void ReadMjpegStream(Stream s, Action<Image> onFrame)
        {
            var ms = new MemoryStream();
            byte[] buf = new byte[16384];
            int prev = -1;
            try
            {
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

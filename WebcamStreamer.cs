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

                var psi = new ProcessStartInfo(ffmpeg, $"-f dshow -rtbufsize 100M -vcodec mjpeg -video_size 1280x720 -i video=\"{videoDev}\" -vf scale=640:-1 -r 18 -f image2pipe -vcodec mjpeg -q:v 4 -")
                {
                    RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
                };
                previewProc = Process.Start(psi);
                Thread.Sleep(500);
                if (previewProc == null || previewProc.HasExited)
                {
                    previewProc = Process.Start(new ProcessStartInfo(ffmpeg, $"-f dshow -rtbufsize 100M -i video=\"{videoDev}\" -vf scale=640:-1 -r 18 -f image2pipe -vcodec mjpeg -q:v 4 -")
                    {
                        RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
                    });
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
                string ffmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) return false;

                var (videoDev, audioDev) = DetectDevices(ffmpeg);
                string pushUrl = $"http://{serverIp}:8090/push_stream?reset=1";
                string volFilter = $"-af \"volume={volumeGain.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}\"";
                string res = highQuality ? "1280x720" : "854x480";
                string bitrate = highQuality ? "3200k" : "1800k";

                if (!audioOnly && !string.IsNullOrEmpty(videoDev))
                {
                    string audIn = !string.IsNullOrEmpty(audioDev) ? $"-f dshow -audio_buffer_size 20 -i audio=\"{audioDev}\"" : "";
                    string audMap = !string.IsNullOrEmpty(audioDev) ? $"-map 1:a {volFilter} -c:a aac -b:a 160k -ar 44100" : "";
                    string outPart = $"-map 0:v {audMap} -c:v libx264 -preset ultrafast -tune zerolatency -pix_fmt yuv420p -b:v {bitrate} -maxrate {bitrate} -bufsize {bitrate} -g 15 -keyint_min 15 -muxdelay 0 -muxpreload 0 -f mpegts \"{pushUrl}\" -map 0:v -vf scale=640:-1 -r 18 -f image2pipe -vcodec mjpeg -q:v 4 -";

                    string cmdHd = $"-fflags nobuffer -flags low_delay -f dshow -rtbufsize 150M -vcodec mjpeg -video_size {res} -framerate 30 -i video=\"{videoDev}\" {audIn} {outPart}";
                    streamProc = Process.Start(new ProcessStartInfo(ffmpeg, cmdHd) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true });
                    Thread.Sleep(1000);

                    if (!IsStreaming)
                    {
                        string cmdFallback = $"-fflags nobuffer -flags low_delay -f dshow -rtbufsize 150M -i video=\"{videoDev}\" {audIn} -vf scale={res.Replace("x", ":")} {outPart}";
                        streamProc = Process.Start(new ProcessStartInfo(ffmpeg, cmdFallback) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true });
                        Thread.Sleep(1000);
                    }
                    if (IsStreaming && streamProc != null) Task.Run(() => ReadMjpegStream(streamProc.StandardOutput.BaseStream, onPreviewFrame));
                    return IsStreaming;
                }
                else if (!string.IsNullOrEmpty(audioDev))
                {
                    string args = $"-fflags nobuffer -flags low_delay -f lavfi -i color=c=#0E3A40:s=160x120:r=5 -f dshow -audio_buffer_size 20 -i audio=\"{audioDev}\" {volFilter} -c:v libx264 -preset ultrafast -pix_fmt yuv420p -b:v 50k -g 5 -c:a aac -b:a 160k -ar 44100 -muxdelay 0 -muxpreload 0 -f mpegts \"{pushUrl}\"";
                    streamProc = Process.Start(new ProcessStartInfo(ffmpeg, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true });
                    Thread.Sleep(1000);
                    return IsStreaming;
                }
                return false;
            });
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class WebcamStreamer
    {
        private static Process ffmpegProc;
        public static bool IsStreaming => ffmpegProc != null && !ffmpegProc.HasExited;

        public static Task<bool> StartAsync(string serverIp, bool audioOnly = false)
        {
            return Task.Run(() =>
            {
                Stop();
                string ffmpeg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) return false;

                var (videoDev, audioDev) = DetectDevices(ffmpeg);
                if (string.IsNullOrEmpty(videoDev) && string.IsNullOrEmpty(audioDev)) return false;

                string inputArgs = "";
                if (!audioOnly && !string.IsNullOrEmpty(videoDev) && !string.IsNullOrEmpty(audioDev))
                    inputArgs = $"-f dshow -rtbufsize 100M -i video=\"{videoDev}\":audio=\"{audioDev}\" -c:v libx264 -preset ultrafast -tune zerolatency -pix_fmt yuv420p -b:v 1500k -c:a aac -b:a 128k";
                else if (!audioOnly && !string.IsNullOrEmpty(videoDev))
                    inputArgs = $"-f dshow -rtbufsize 100M -i video=\"{videoDev}\" -c:v libx264 -preset ultrafast -tune zerolatency -pix_fmt yuv420p -b:v 1500k";
                else if (!string.IsNullOrEmpty(audioDev))
                    inputArgs = $"-f dshow -i audio=\"{audioDev}\" -c:a aac -b:a 128k";
                else
                    return false;

                string pushUrl = $"http://{serverIp}:8090/push_stream?reset=1";
                string args = $"{inputArgs} -f mpegts \"{pushUrl}\"";

                var psi = new ProcessStartInfo(ffmpeg, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true
                };
                ffmpegProc = Process.Start(psi);
                System.Threading.Thread.Sleep(1500);
                return IsStreaming;
            });
        }

        public static void Stop()
        {
            try
            {
                if (ffmpegProc != null && !ffmpegProc.HasExited)
                {
                    ffmpegProc.Kill(true);
                    ffmpegProc.WaitForExit(1500);
                }
            }
            catch { }
            ffmpegProc = null;
        }

        private static (string video, string audio) DetectDevices(string ffmpeg)
        {
            string video = "", audio = "";
            try
            {
                var psi = new ProcessStartInfo(ffmpeg, "-list_devices true -f dshow -i dummy")
                {
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class VoiceGenerator
    {
        private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };

        static VoiceGenerator()
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        }

        public static async Task<string> CreateSpeechAsync(string text, long timestamp, int voiceOption)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string cleanText = text.Trim();

            // الخيار 2: الصوت المحلي مباشرة بدون إنترنت
            if (voiceOption == 2)
            {
                return await CreateOfflineWindowsWavAsync(cleanText, timestamp);
            }

            // الخيار 0 (سرعة طبيعية) أو الخيار 1 (نبرة هادئة متأنية) مع التحويل التلقائي للمحلي عند انقطاع الإنترنت
            string speed = (voiceOption == 1) ? "0.75" : "1.0";
            string cloudMp3 = await CreateCloudMp3Async(cleanText, timestamp, speed);
            if (!string.IsNullOrEmpty(cloudMp3)) return cloudMp3;

            return await CreateOfflineWindowsWavAsync(cleanText, timestamp);
        }

        private static async Task<string> CreateCloudMp3Async(string text, long timestamp, string speed)
        {
            try
            {
                string fileName = $"voice_{timestamp}.mp3";
                string fullPath = Path.Combine(Store.UploadsDir, fileName);
                var chunks = SplitText(text, 180);
                string host = "translate.google." + "com";
                string baseUrl = $"https://{host}/translate_tts?ie=UTF-8&client=tw-ob&tl=ar&ttsspeed={speed}&q=";

                using (var fs = File.Create(fullPath))
                {
                    foreach (var chunk in chunks)
                    {
                        byte[] mp3Data = await http.GetByteArrayAsync(baseUrl + Uri.EscapeDataString(chunk));
                        await fs.WriteAsync(mp3Data, 0, mp3Data.Length);
                    }
                }
                return new FileInfo(fullPath).Length > 200 ? "uploads/" + fileName : "";
            }
            catch
            {
                return "";
            }
        }

        private static Task<string> CreateOfflineWindowsWavAsync(string text, long timestamp)
        {
            return Task.Run(() =>
            {
                try
                {
                    string fileName = $"voice_{timestamp}.wav";
                    string fullPath = Path.Combine(Store.UploadsDir, fileName);
                    string safeText = text.Replace("\"", " ").Replace("'", " ").Replace("\r", " ").Replace("\n", " ");
                    string ps = $"Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                                $"$v = $s.GetInstalledVoices() | Where-Object {{ $_.VoiceInfo.Culture.Name -like 'ar*' }} | Select-Object -First 1; " +
                                $"if ($v) {{ $s.SelectVoice($v.VoiceInfo.Name) }}; $s.SetOutputToWaveFile('{fullPath}'); $s.Speak('{safeText}'); $s.Dispose()";
                    string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
                    using var proc = Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -EncodedCommand {encoded}") { CreateNoWindow = true, UseShellExecute = false });
                    proc?.WaitForExit(8000);
                    return File.Exists(fullPath) && new FileInfo(fullPath).Length > 100 ? "uploads/" + fileName : "";
                }
                catch { return ""; }
            });
        }

        private static List<string> SplitText(string text, int maxLen)
        {
            var result = new List<string>();
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string current = "";
            foreach (var w in words)
            {
                if ((current.Length + w.Length + 1) > maxLen && current.Length > 0) { result.Add(current); current = w; }
                else { current = current.Length == 0 ? w : current + " " + w; }
            }
            if (current.Length > 0) result.Add(current);
            return result;
        }
    }
}

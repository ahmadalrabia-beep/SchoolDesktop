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

            // الخيار 2: الصوت المحلي مباشرة بدون إنترنت
            if (voiceOption == 2)
            {
                return await CreateOfflineWindowsWavAsync(text.Trim(), timestamp);
            }

            // الخيار 0 (صوت عربي سحابي) أو الخيار 1 (صوت بطيء واضح للإعلانات الهامة) مع التحويل التلقائي للمحلي عند انقطاع الإنترنت
            try
            {
                string fileName = $"voice_{timestamp}.mp3";
                string fullPath = Path.Combine(Store.UploadsDir, fileName);
                var chunks = SplitText(text.Trim(), 180);
                string speedParam = (voiceOption == 1) ? "&ttsspeed=0.85" : "";
                string baseUrl = "https://" + "https://google.com" + speedParam + "&q=";

                using (var fs = File.Create(fullPath))
                {
                    foreach (var chunk in chunks)
                    {
                        byte[] mp3Data = await http.GetByteArrayAsync(baseUrl + Uri.EscapeDataString(chunk));
                        await fs.WriteAsync(mp3Data, 0, mp3Data.Length);
                    }
                }
                return "uploads/" + fileName;
            }
            catch
            {
                // تحويل تلقائي فوري للصوت المحلي في حال انقطاع الإنترنت
                return await CreateOfflineWindowsWavAsync(text.Trim(), timestamp);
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
                    string psScript = $"Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                                      $"$v = $s.GetInstalledVoices() | Where-Object {{ $_.VoiceInfo.Culture.Name -like 'ar*' }} | Select-Object -First 1; " +
                                      $"if ($v) {{ $s.SelectVoice($v.VoiceInfo.Name) }}; " +
                                      $"$s.SetOutputToWaveFile('{fullPath}'); $s.Speak('{safeText}'); $s.Dispose()";

                    string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(psScript));
                    var psi = new ProcessStartInfo("powershell", $"-NoProfile -EncodedCommand {encoded}")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using var proc = Process.Start(psi);
                    proc?.WaitForExit(8000);
                    return File.Exists(fullPath) && new FileInfo(fullPath).Length > 100 ? "uploads/" + fileName : "";
                }
                catch
                {
                    return "";
                }
            });
        }

        private static List<string> SplitText(string text, int maxLen)
        {
            var result = new List<string>();
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string current = "";
            foreach (var w in words)
            {
                if ((current.Length + w.Length + 1) > maxLen && current.Length > 0)
                {
                    result.Add(current);
                    current = w;
                }
                else
                {
                    current = current.Length == 0 ? w : current + " " + w;
                }
            }
            if (current.Length > 0) result.Add(current);
            return result;
        }
    }
}

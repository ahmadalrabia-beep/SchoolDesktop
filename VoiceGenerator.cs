using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class VoiceGenerator
    {
        private static readonly HttpClient http = new() { Timeout = TimeSpan.FromMilliseconds(3500) };

        static VoiceGenerator()
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        }

        public static async Task<string> CreateSpeechAsync(string text, long timestamp, int voiceOption = 0)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            if (voiceOption == -1) return "chime";

            string cleanText = text.Trim();
            try
            {
                string fileName = $"voice_{timestamp}.mp3";
                string fullPath = Path.Combine(Store.UploadsDir, fileName);
                var chunks = SplitText(cleanText, 180);
                string host = "translate.google." + "com";
                string baseUrl = $"https://{host}/translate_tts?ie=UTF-8&client=tw-ob&tl=ar&ttsspeed=1.0&q=";

                using (var fs = File.Create(fullPath))
                {
                    foreach (var chunk in chunks)
                    {
                        byte[] mp3Data = await http.GetByteArrayAsync(baseUrl + Uri.EscapeDataString(chunk));
                        await fs.WriteAsync(mp3Data, 0, mp3Data.Length);
                    }
                }
                return new FileInfo(fullPath).Length > 200 ? "uploads/" + fileName : "chime";
            }
            catch { return "chime"; }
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

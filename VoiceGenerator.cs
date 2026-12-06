using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class VoiceGenerator
    {
        private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };

        static VoiceGenerator()
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        }

        public static async Task<string> CreateSpeechMp3Async(string text, long timestamp)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            try
            {
                string fileName = $"voice_{timestamp}.mp3";
                string fullPath = Path.Combine(Store.UploadsDir, fileName);
                var chunks = SplitText(text.Trim(), 180);
                string baseUrl = "https://" + "https://google.com";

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
                return "";
            }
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

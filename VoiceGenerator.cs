using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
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
            if (voiceOption == 2) return await CreateOfflineWindowsWavAsync(text.Trim(), timestamp);

            string voiceName = (voiceOption == 1) ? "ar-SA-ZariyahNeural" : "ar-SA-HamedNeural";
            string neuralResult = await CreateNeuralEdgeMp3Async(text.Trim(), timestamp, voiceName);
            if (!string.IsNullOrEmpty(neuralResult)) return neuralResult;

            string googleFallback = await CreateGoogleMp3Async(text.Trim(), timestamp, voiceOption == 1 ? "1.0" : "0.88");
            if (!string.IsNullOrEmpty(googleFallback)) return googleFallback;

            return await CreateOfflineWindowsWavAsync(text.Trim(), timestamp);
        }

        private static async Task<string> CreateNeuralEdgeMp3Async(string text, long timestamp, string voiceName)
        {
            try
            {
                string fileName = $"voice_{timestamp}.mp3";
                string fullPath = Path.Combine(Store.UploadsDir, fileName);
                string token = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
                long ticks = DateTime.UtcNow.ToFileTimeUtc();
                ticks -= ticks % 300_000_0000L;
                string gec = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes($"{ticks}{token}")));

                string domain = "speech.platform." + "bing.com";
                string wsUrl = $"wss://{domain}/consumer/speech/synthesize/readaloud/edge/v1?TrustedClientToken={token}&Sec-MS-GEC={gec}&Sec-MS-GEC-Version=1-130.0.2849.68";

                using var ws = new ClientWebSocket();
                ws.Options.SetRequestHeader("Origin", "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold");
                ws.Options.SetRequestHeader("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/130.0.0.0 Safari/537.36 Edg/130.0.0.0");

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                await ws.ConnectAsync(new Uri(wsUrl), cts.Token);

                string cfgMsg = "Content-Type:application/json; charset=utf-8\r\nPath:speech.config\r\n\r\n" +
                                "{\"context\":{\"synthesis\":{\"audio\":{\"metadataoptions\":{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"},\"outputFormat\":\"audio-24khz-48kbitrate-mono-mp3\"}}}}";
                await ws.SendAsync(Encoding.UTF8.GetBytes(cfgMsg), WebSocketMessageType.Text, true, cts.Token);

                string reqId = Guid.NewGuid().ToString("N");
                string safeXml = System.Security.SecurityElement.Escape(text);
                string xmlNs = "http://www.w3." + "org/2001/10/synthesis";
                string ssml = $"X-RequestId:{reqId}\r\nContent-Type:application/ssml+xml\r\nPath:ssml\r\n\r\n" +
                              $"<speak version='1.0' xmlns='{xmlNs}' xml:lang='ar-SA'><voice name='{voiceName}'>{safeXml}</voice></speak>";
                await ws.SendAsync(Encoding.UTF8.GetBytes(ssml), WebSocketMessageType.Text, true, cts.Token);

                using var fs = File.Create(fullPath);
                byte[] buf = new byte[16384];
                while (ws.State == WebSocketState.Open)
                {
                    var res = await ws.ReceiveAsync(buf, cts.Token);
                    if (res.MessageType == WebSocketMessageType.Close) break;
                    if (res.MessageType == WebSocketMessageType.Binary && res.Count > 2)
                    {
                        int headerLen = (buf[0] << 8) | buf[1];
                        int audioOffset = headerLen + 2;
                        if (res.Count > audioOffset) await fs.WriteAsync(buf, audioOffset, res.Count - audioOffset, cts.Token);
                    }
                    else if (res.MessageType == WebSocketState.Text)
                    {
                        string msg = Encoding.UTF8.GetString(buf, 0, res.Count);
                        if (msg.Contains("Path:turn.end")) break;
                    }
                }
                return new FileInfo(fullPath).Length > 200 ? "uploads/" + fileName : "";
            }
            catch
            {
                return "";
            }
        }

        private static async Task<string> CreateGoogleMp3Async(string text, long timestamp, string speed)
        {
            try
            {
                string fileName = $"voice_{timestamp}.mp3";
                string fullPath = Path.Combine(Store.UploadsDir, fileName);
                string gHost = "translate.google." + "com";
                string baseUrl = $"https://{gHost}/translate_tts?ie=UTF-8&client=tw-ob&tl=ar&ttsspeed={speed}&q=";
                byte[] mp3Data = await http.GetByteArrayAsync(baseUrl + Uri.EscapeDataString(text));
                await File.WriteAllBytesAsync(fullPath, mp3Data);
                return mp3Data.Length > 200 ? "uploads/" + fileName : "";
            }
            catch { return ""; }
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
                    using var proc = Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -EncodedCommand {encoded}") { CreateNoWindow = true, UseShellExecute = false });
                    proc?.WaitForExit(8000);
                    return File.Exists(fullPath) && new FileInfo(fullPath).Length > 100 ? "uploads/" + fileName : "";
                }
                catch { return ""; }
            });
        }
    }
}

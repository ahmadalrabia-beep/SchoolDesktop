using System;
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

            // الخيار 0: صوت رجالي سعودي (Microsoft Naayf)
            if (voiceOption == 0)
            {
                string maleWav = await CreateWinRtVoiceAsync(cleanText, timestamp, "Male");
                if (!string.IsNullOrEmpty(maleWav)) return maleWav;
                return await CreateSapiOfflineAsync(cleanText, timestamp, -2);
            }

            // الخيار 1: صوت نسائي عربي (سحابي مع تحويل تلقائي لصوت هدى المحلي عند انقطاع الإنترنت)
            if (voiceOption == 1)
            {
                string femaleMp3 = await CreateGoogleMp3Async(cleanText, timestamp, "1.0");
                if (!string.IsNullOrEmpty(femaleMp3)) return femaleMp3;
                string femaleWav = await CreateWinRtVoiceAsync(cleanText, timestamp, "Female");
                if (!string.IsNullOrEmpty(femaleWav)) return femaleWav;
                return await CreateSapiOfflineAsync(cleanText, timestamp, 0);
            }

            // الخيار 2: صوت محلي هادئ بدون إنترنت
            return await CreateSapiOfflineAsync(cleanText, timestamp, -2);
        }

        private static Task<string> CreateWinRtVoiceAsync(string text, long timestamp, string preferredGender)
        {
            return Task.Run(() =>
            {
                try
                {
                    string fileName = $"voice_{timestamp}.wav";
                    string fullPath = Path.Combine(Store.UploadsDir, fileName);
                    string safeText = text.Replace("\"", " ").Replace("'", " ").Replace("\r", " ").Replace("\n", " ");

                    string ps =
                        "Add-Type -AssemblyName System.Runtime.WindowsRuntime;" +
                        "$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0];" +
                        "Function Await($t, $r) { $m = $asTaskGeneric.MakeGenericMethod($r); $n = $m.Invoke($null, @($t)); $n.Wait(-1) | Out-Null; $n.Result };" +
                        "[Windows.Media.SpeechSynthesis.SpeechSynthesizer,Windows.Media.SpeechSynthesis,ContentType=WindowsRuntime] | Out-Null;" +
                        "[Windows.Storage.Streams.DataReader,Windows.Storage.Streams,ContentType=WindowsRuntime] | Out-Null;" +
                        "$s = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer;" +
                        $"$v = $s.AllVoices | Where-Object {{ $_.Language -like 'ar*' -and $_.Gender -eq '{preferredGender}' }} | Select-Object -First 1;" +
                        "if (-not $v) { $v = $s.AllVoices | Where-Object { $_.Language -like 'ar*' } | Select-Object -First 1 };" +
                        "if ($v) { $s.Voice = $v };" +
                        $"$stream = Await ($s.SynthesizeTextToStreamAsync('{safeText}')) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream]);" +
                        "$reader = New-Object Windows.Storage.Streams.DataReader($stream.GetInputStreamAt(0));" +
                        "Await ($reader.LoadAsync([uint32]$stream.Size)) ([uint32]) | Out-Null;" +
                        "$bytes = New-Object byte[] $stream.Size; $reader.ReadBytes($bytes);" +
                        $"[System.IO.File]::WriteAllBytes('{fullPath}', $bytes);";

                    string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));
                    using var proc = Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -EncodedCommand {encoded}") { CreateNoWindow = true, UseShellExecute = false });
                    proc?.WaitForExit(8000);
                    return File.Exists(fullPath) && new FileInfo(fullPath).Length > 200 ? "uploads/" + fileName : "";
                }
                catch { return ""; }
            });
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

        private static Task<string> CreateSapiOfflineAsync(string text, long timestamp, int rate)
        {
            return Task.Run(() =>
            {
                try
                {
                    string fileName = $"voice_{timestamp}.wav";
                    string fullPath = Path.Combine(Store.UploadsDir, fileName);
                    string safeText = text.Replace("\"", " ").Replace("'", " ").Replace("\r", " ").Replace("\n", " ");
                    string ps = $"Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; $s.Rate = {rate}; " +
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
    }
}

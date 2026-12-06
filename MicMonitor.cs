using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class MicMonitor
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] private static extern int waveInOpen(out IntPtr hwi, int uDeviceID, ref WAVEFORMATEX lpFormat, IntPtr dwCallback, IntPtr dwInstance, int fdwOpen);
        [DllImport("winmm.dll")] private static extern int waveInPrepareHeader(IntPtr hwi, ref WAVEHDR lpWaveHdr, int uSize);
        [DllImport("winmm.dll")] private static extern int waveInAddBuffer(IntPtr hwi, ref WAVEHDR lpWaveHdr, int uSize);
        [DllImport("winmm.dll")] private static extern int waveInStart(IntPtr hwi);
        [DllImport("winmm.dll")] private static extern int waveInStop(IntPtr hwi);
        [DllImport("winmm.dll")] private static extern int waveInReset(IntPtr hwi);
        [DllImport("winmm.dll")] private static extern int waveInClose(IntPtr hwi);

        private static volatile bool running;

        public static void Start(Action<int> onLevel)
        {
            Stop();
            running = true;
            Task.Run(() =>
            {
                IntPtr hwi = IntPtr.Zero;
                IntPtr bufPtr = IntPtr.Zero;
                try
                {
                    var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = 16000, wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = 32000 };
                    if (waveInOpen(out hwi, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0) return;

                    int len = 1600;
                    bufPtr = Marshal.AllocHGlobal(len);
                    var hdr = new WAVEHDR { lpData = bufPtr, dwBufferLength = (uint)len };
                    int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                    waveInPrepareHeader(hwi, ref hdr, hdrSize);
                    waveInAddBuffer(hwi, ref hdr, hdrSize);
                    waveInStart(hwi);

                    short[] samples = new short[len / 2];
                    while (running)
                    {
                        Thread.Sleep(60);
                        if ((hdr.dwFlags & 1) != 0)
                        {
                            Marshal.Copy(bufPtr, samples, 0, samples.Length);
                            int max = 0;
                            for (int i = 0; i < samples.Length; i++) { int v = Math.Abs((int)samples[i]); if (v > max) max = v; }
                            int pct = Math.Min(100, (max * 100) / 18000);
                            onLevel?.Invoke(pct);
                            hdr.dwFlags &= ~1u;
                            waveInAddBuffer(hwi, ref hdr, hdrSize);
                        }
                    }
                }
                catch { }
                finally
                {
                    if (hwi != IntPtr.Zero) { try { waveInStop(hwi); waveInReset(hwi); waveInClose(hwi); } catch { } }
                    if (bufPtr != IntPtr.Zero) Marshal.FreeHGlobal(bufPtr);
                }
            });
        }

        public static void Stop() => running = false;
    }
}

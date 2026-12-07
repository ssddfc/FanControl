using System.Runtime.InteropServices;
using FanControl.Abstractions;

namespace FanControl.Drivers.Audio;

/// <summary>采集设备信息。</summary>
public readonly record struct AudioDevice(int Index, string Name, int Channels);

/// <summary>
/// 麦克风采集（winmm waveIn，16-bit PCM 单声道）。用于风扇噪声/停转的声学判定。
/// 不引入 NuGet；采集在后台线程，主线程读 LastDb / Level 事件。
/// </summary>
public sealed class AudioCapture : IDisposable
{
    private const int WaveFormatPcm = 1;
    private const int CallbackNull = 0;
    private const uint WhdrDone = 0x00000001;

    private readonly IntPtr _handle;
    private readonly int _sampleRate;
    private readonly int _bufferBytes;
    private readonly int _bufferCount = 4;
    private readonly IntPtr[] _headers;
    private readonly IntPtr[] _buffers;
    private readonly Thread _thread;
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public double LastDb { get; private set; } = -120;

    public event Action<double>? Level;

    public int SampleRate => _sampleRate;

    private AudioCapture(IntPtr handle, int sampleRate, int bufferBytes, IntPtr[] headers, IntPtr[] buffers)
    {
        _handle = handle;
        _sampleRate = sampleRate;
        _bufferBytes = bufferBytes;
        _headers = headers;
        _buffers = buffers;
        _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "FanControl.Audio" };
        _thread.Start();
    }

    public static IReadOnlyList<AudioDevice> Enumerate()
    {
        int count = waveInGetNumDevs();
        List<AudioDevice> devices = new(count);

        for (int i = 0; i < count; i++)
        {
            WaveInCapsW caps = default;
            if (waveInGetDevCapsW(new IntPtr(i), ref caps, Marshal.SizeOf<WaveInCapsW>()) == 0)
            {
                devices.Add(new AudioDevice(i, caps.szPname ?? $"设备 {i}", caps.wChannels));
            }
        }

        return devices;
    }

    public static Result<AudioCapture> Open(int deviceIndex)
    {
        foreach (int rate in new[] { 48_000, 44_100, 16_000 })
        {
            Result<AudioCapture> attempt = TryOpen(deviceIndex, rate);
            if (attempt.IsOk)
            {
                return attempt;
            }
        }

        return Result<AudioCapture>.Fail(new AppError(
            "FC-6001", ErrorSeverity.Fault, "无法打开麦克风（采样率均不支持）"));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();
        _thread.Join(TimeSpan.FromSeconds(2));
        waveInReset(_handle);
        waveInStop(_handle);

        for (int i = 0; i < _headers.Length; i++)
        {
            waveInUnprepareHeader(_handle, _headers[i], Marshal.SizeOf<WaveHdr>());
            Marshal.FreeHGlobal(_buffers[i]);
            Marshal.FreeHGlobal(_headers[i]);
        }

        waveInClose(_handle);
        _cts.Dispose();
    }

    private static Result<AudioCapture> TryOpen(int deviceIndex, int sampleRate)
    {
        WaveFormatEx format = new()
        {
            wFormatTag = WaveFormatPcm,
            nChannels = 1,
            nSamplesPerSec = (uint)sampleRate,
            wBitsPerSample = 16,
            nBlockAlign = 2,
            nAvgBytesPerSec = (uint)(sampleRate * 2),
            cbSize = 0,
        };

        int result = waveInOpen(out IntPtr handle, deviceIndex, ref format, IntPtr.Zero, IntPtr.Zero, CallbackNull);
        if (result != 0)
        {
            return Result<AudioCapture>.Fail(new AppError(
                "FC-6002", ErrorSeverity.Fault, $"waveInOpen 失败：{deviceIndex}", $"code={result}"));
        }

        const int bufferMilliseconds = 100;
        int bufferBytes = sampleRate * 2 * bufferMilliseconds / 1000;
        int count = 4;
        IntPtr[] headers = new IntPtr[count];
        IntPtr[] buffers = new IntPtr[count];

        for (int i = 0; i < count; i++)
        {
            buffers[i] = Marshal.AllocHGlobal(bufferBytes);
            WaveHdr header = new()
            {
                lpData = buffers[i],
                dwBufferLength = (uint)bufferBytes,
            };

            headers[i] = Marshal.AllocHGlobal(Marshal.SizeOf<WaveHdr>());
            Marshal.StructureToPtr(header, headers[i], false);

            if (waveInPrepareHeader(handle, headers[i], Marshal.SizeOf<WaveHdr>()) != 0
                || waveInAddBuffer(handle, headers[i], Marshal.SizeOf<WaveHdr>()) != 0)
            {
                waveInClose(handle);
                return Result<AudioCapture>.Fail(new AppError(
                    "FC-6003", ErrorSeverity.Fault, "waveIn 缓冲区初始化失败"));
            }
        }

        if (waveInStart(handle) != 0)
        {
            waveInClose(handle);
            return Result<AudioCapture>.Fail(new AppError("FC-6004", ErrorSeverity.Fault, "waveInStart 失败"));
        }

        return Result<AudioCapture>.Ok(new AudioCapture(handle, sampleRate, bufferBytes, headers, buffers));
    }

    private void CaptureLoop()
    {
        short[] samples = new short[_bufferBytes / 2];

        while (!_cts.IsCancellationRequested)
        {
            bool processed = false;

            for (int i = 0; i < _headers.Length; i++)
            {
                WaveHdr header = Marshal.PtrToStructure<WaveHdr>(_headers[i]);
                if ((header.dwFlags & WhdrDone) == 0 || header.dwBytesRecorded == 0)
                {
                    continue;
                }

                int count = (int)(header.dwBytesRecorded / 2);
                if (count > samples.Length)
                {
                    count = samples.Length;
                }

                Marshal.Copy(header.lpData, samples, 0, count);
                double sum = 0;
                for (int s = 0; s < count; s++)
                {
                    double value = samples[s];
                    sum += value * value;
                }

                double rms = Math.Sqrt(sum / Math.Max(1, count));
                double db = rms <= 0 ? -120 : 20 * Math.Log10(rms / 32768.0);
                LastDb = db;
                Level?.Invoke(db);
                processed = true;

                header.dwFlags = 0;
                header.dwBytesRecorded = 0;
                Marshal.StructureToPtr(header, _headers[i], false);
                waveInAddBuffer(_handle, _headers[i], Marshal.SizeOf<WaveHdr>());
            }

            if (!processed)
            {
                Thread.Sleep(10);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WaveFormatEx
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WaveInCapsW
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szPname;

        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
    }

    [DllImport("winmm.dll")]
    private static extern int waveInGetNumDevs();

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int waveInGetDevCapsW(IntPtr deviceId, ref WaveInCapsW caps, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInOpen(out IntPtr handle, int deviceId, ref WaveFormatEx format, IntPtr callback, IntPtr instance, int flags);

    [DllImport("winmm.dll")]
    private static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInAddBuffer(IntPtr handle, IntPtr header, int size);

    [DllImport("winmm.dll")]
    private static extern int waveInStart(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern int waveInStop(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern int waveInReset(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern int waveInClose(IntPtr handle);
}

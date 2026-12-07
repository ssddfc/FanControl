using FanControl.Abstractions;
using FanControl.Drivers.Audio;

namespace FanControl.Cli.Commands;

/// <summary>麦克风设备列表与 dBFS 电平采样。</summary>
internal static class MicCommand
{
    public static int MicTest(int deviceIndex, int seconds, bool list, CliReporter output)
    {
        IReadOnlyList<AudioDevice> devices = AudioCapture.Enumerate();
        if (list || devices.Count == 0)
        {
            output.Write($"输入设备 {devices.Count} 个：");
            foreach (AudioDevice device in devices)
            {
                output.Write($"  [{device.Index}] {device.Name}  声道 {device.Channels}");
            }

            return devices.Count > 0 ? 0 : 3;
        }

        if (deviceIndex < 0 || deviceIndex >= devices.Count)
        {
            output.Write($"--device 超出范围 0–{devices.Count - 1}");
            return 64;
        }

        Result<AudioCapture> opened = AudioCapture.Open(deviceIndex);
        if (!opened.IsOk)
        {
            output.Write($"打开失败：{opened.Error}");
            return 3;
        }

        using AudioCapture capture = opened.Value;
        output.Write($"设备 [{deviceIndex}] {devices[deviceIndex].Name}  采样率 {capture.SampleRate} Hz");
        output.Write("dBFS：-120 为静音，-20 以上很响");

        double min = 0;
        double max = -120;
        double sum = 0;
        int samples = 0;

        for (int i = 0; i < seconds * 5; i++)
        {
            Thread.Sleep(200);
            double db = capture.LastDb;
            min = Math.Min(min, db);
            max = Math.Max(max, db);
            sum += db;
            samples++;

            int bar = (int)Math.Clamp((db + 80) / 60 * 40, 0, 40);
            output.Write($"  {i * 0.2,5:0.0}s {db,7:0.0} dB  {new string('#', bar)}");
        }

        output.Write(string.Empty);
        output.Write($"平均 {sum / Math.Max(1, samples):0.0} dB   最小 {min:0.0} dB   最大 {max:0.0} dB");
        return 0;
    }
}

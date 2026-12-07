using System.Text;

namespace FanControl.Cli;

/// <summary>命令输出：同时写控制台与内存行列表，结束时由 --out 落盘。</summary>
internal sealed class CliReporter
{
    private List<string> _lines = new();

    public void Write(string text)
    {
        Console.WriteLine(text);
        _lines.Add(text);
    }

    public void Save(string? path)
    {
        if (path is null)
        {
            return;
        }

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllLines(path, _lines, new UTF8Encoding(true));
    }
}

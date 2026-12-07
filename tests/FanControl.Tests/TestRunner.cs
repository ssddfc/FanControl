using System.Reflection;
using System.Text;

namespace FanControl.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute
{
    /// <summary>需要真实硬件（PawnIO + EC）才能跑，只有 --hardware 时才执行。</summary>
    public bool RequiresHardware { get; set; }
}

public sealed class TestFailureException : Exception
{
    public TestFailureException(string message) : base(message)
    {
    }
}

public static class Check
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new TestFailureException(message);
        }
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new TestFailureException($"{message}：期望 {expected}，实际 {actual}");
        }
    }

    public static void Close(double expected, double actual, double tolerance, string message)
    {
        if (double.IsNaN(actual) || Math.Abs(expected - actual) > tolerance)
        {
            throw new TestFailureException($"{message}：期望 {expected}，实际 {actual}");
        }
    }
}

public static class TestRunner
{
    public static int Run(string[] args)
    {
        bool hardware = args.Any(a => string.Equals(a, "--hardware", StringComparison.OrdinalIgnoreCase));
        string root = FindRepoRoot();
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string runDir = Path.Combine(root, "artifacts", "test-logs", stamp);
        string failureDir = Path.Combine(runDir, "failures");
        Directory.CreateDirectory(failureDir);
        string logPath = Path.Combine(runDir, "run.log");

        using StreamWriter log = new(logPath, false, new UTF8Encoding(false));
        int passed = 0;
        int failed = 0;
        int skipped = 0;
        List<string> failures = new();

        Line(log, $"FanControl 测试  {stamp}");
        Line(log, $"仓库 {root}");
        Line(log, $"硬件模式 {hardware}");
        Line(log, new string('-', 64));

        foreach (MethodInfo method in Discover())
        {
            TestAttribute attribute = method.GetCustomAttribute<TestAttribute>()!;
            string name = $"{method.DeclaringType!.Name}.{method.Name}";

            if (attribute.RequiresHardware && !hardware)
            {
                skipped++;
                Line(log, $"SKIP  {name}（需要 --hardware）");
                continue;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                method.Invoke(null, null);
                passed++;
                Line(log, $"PASS  {name}  {watch.ElapsedMilliseconds}ms");
            }
            catch (TargetInvocationException ex)
            {
                failed++;
                failures.Add(name);
                Exception inner = ex.InnerException ?? ex;
                Line(log, $"FAIL  {name}  {watch.ElapsedMilliseconds}ms");
                Line(log, "      " + inner.Message.Replace("\n", "\n      "));
                File.WriteAllText(
                    Path.Combine(failureDir, Sanitize(name) + ".log"),
                    $"测试：{name}{Environment.NewLine}时间：{DateTime.Now:O}{Environment.NewLine}{Environment.NewLine}{inner}{Environment.NewLine}",
                    new UTF8Encoding(false));
            }
        }

        Line(log, new string('-', 64));
        Line(log, $"PASS {passed}  FAIL {failed}  SKIP {skipped}");
        if (failed > 0)
        {
            Line(log, "失败用例：" + string.Join(", ", failures));
            Line(log, "详细堆栈见 failures/ 目录。");
        }

        Line(log, $"日志：{logPath}");
        File.WriteAllText(
            Path.Combine(runDir, "results.txt"),
            $"PASS {passed} FAIL {failed} SKIP {skipped}{Environment.NewLine}" +
            string.Concat(failures.Select(f => "FAIL " + f + Environment.NewLine)),
            new UTF8Encoding(false));

        if (passed + failed == 0)
        {
            return 2;
        }

        return failed == 0 ? 0 : 1;
    }

    private static IEnumerable<MethodInfo> Discover() =>
        typeof(TestRunner).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<TestAttribute>() is not null)
            .OrderBy(m => m.DeclaringType!.Name, StringComparer.Ordinal)
            .ThenBy(m => m.Name, StringComparer.Ordinal);

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")) ||
                Directory.Exists(Path.Combine(dir.FullName, ".git")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }

    private static string Sanitize(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    private static void Line(StreamWriter log, string text)
    {
        Console.WriteLine(text);
        log.WriteLine(text);
        log.Flush();
    }
}

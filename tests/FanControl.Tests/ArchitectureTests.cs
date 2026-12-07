using System.Reflection;
using FanControl.Abstractions;
using FanControl.Drivers;
using FanControl.Drivers.PawnIo;
using FanControl.Engine;

namespace FanControl.Tests;

/// <summary>用程序集引用把分层规矩变成红灯：任何跨层引用都会让这里失败。</summary>
public static class ArchitectureTests
{
    private static List<string> FanControlReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => n.StartsWith("FanControl.", StringComparison.Ordinal))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

    [Test]
    public static void Domain_HasNoProjectReferences()
    {
        List<string> references = FanControlReferences(typeof(FanControl.Domain.FanCurve).Assembly);
        Check.Equal(0, references.Count, "Domain 不应引用任何 FanControl 程序集：" + string.Join(", ", references));
    }

    [Test]
    public static void Abstractions_OnlyReferencesDomain()
    {
        List<string> references = FanControlReferences(typeof(Result).Assembly);
        Check.True(
            references.All(r => r == "FanControl.Domain"),
            "Abstractions 只能引用 Domain，实际：" + string.Join(", ", references));
    }

    [Test]
    public static void Drivers_DoesNotReferenceEngineOrFrontends()
    {
        List<string> references = FanControlReferences(typeof(InpOutClient).Assembly);
        string[] forbidden = { "FanControl.Engine", "FanControl.Cli", "FanControl.App", "FanControl.Host" };
        Check.True(
            references.All(r => !forbidden.Contains(r)),
            "Drivers 不应引用 " + string.Join("/", forbidden) + "，实际：" + string.Join(", ", references));
    }

    [Test]
    public static void Engine_DoesNotReferenceDriversOrFrontends()
    {
        List<string> references = FanControlReferences(typeof(ControlEngine).Assembly);
        string[] forbidden = { "FanControl.Drivers", "FanControl.Cli", "FanControl.App", "FanControl.Host" };
        Check.True(
            references.All(r => !forbidden.Contains(r)),
            "Engine 不应引用 " + string.Join("/", forbidden) + "，实际：" + string.Join(", ", references));
    }

    [Test]
    public static void EngineAndDrivers_HaveNoUiDependencies()
    {
        foreach (Assembly assembly in new[] { typeof(ControlEngine).Assembly, typeof(InpOutClient).Assembly })
        {
            List<string> references = assembly.GetReferencedAssemblies()
                .Select(a => a.Name ?? string.Empty)
                .Where(n => n.Contains("Windows.Forms", StringComparison.Ordinal)
                    || n.Contains("PresentationFramework", StringComparison.Ordinal))
                .ToList();

            Check.Equal(0, references.Count, assembly.GetName().Name + " 不应依赖 UI：" + string.Join(", ", references));
        }
    }

    [Test]
    public static void ErrorCodes_AreUniqueAndWellFormed()
    {
        List<FieldInfo> fields = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .ToList();

        Check.True(fields.Count >= 15, "错误码常量至少应有 15 个");

        List<string> values = fields.Select(f => (string)f.GetRawConstantValue()!).ToList();
        Check.Equal(values.Count, values.Distinct().Count(), "错误码不应重复");
        Check.True(values.All(v => v.StartsWith("FC-", StringComparison.Ordinal) && v.Length == 7), "格式必须是 FC-XXXX");

        foreach (FieldInfo field in fields)
        {
            string value = (string)field.GetRawConstantValue()!;
            Check.Equal("Fc" + value.Replace("FC-", string.Empty, StringComparison.Ordinal), field.Name, "常量名应与值对应");
        }
    }

    [Test]
    public static void ArchitectureTests_CanSeeAllProjects()
    {
        // 防止 typeof 被内联优化后静默失效
        Check.True(typeof(PawnIoClient).Assembly.GetName().Name == "FanControl.Drivers", "Drivers 程序集可见");
        Check.True(typeof(ControlEngine).Assembly.GetName().Name == "FanControl.Engine", "Engine 程序集可见");
    }
}

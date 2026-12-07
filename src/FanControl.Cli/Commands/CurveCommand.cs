using System.Globalization;
using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.Config;

namespace FanControl.Cli.Commands;

/// <summary>风扇曲线管理：show 列出方案，set 写入/覆盖一个方案的曲线。</summary>
internal static class CurveCommand
{
    public static int Run(string[] args, CliOptions options, CliReporter output)
    {
        string action = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "show";
        JsonConfigStore store = new(JsonConfigStore.DefaultPath);
        ConfigLoadResult loaded = store.Load();

        if (loaded.Warning is not null)
        {
            output.Write($"[警告] {loaded.Warning}");
        }

        AppConfig config = loaded.Config;

        switch (action)
        {
            case "show":
            {
                foreach (FanProfileConfig profile in config.Profiles)
                {
                    string active = profile.Id == config.ActiveProfile ? " *" : string.Empty;
                    output.Write($"{profile.Id}{active}  {profile.Name}");
                    output.Write("  " + string.Join("  ", profile.Curve.Select(p => $"{p.Celsius:0}°C→{p.Rpm}")));
                }

                return 0;
            }

            case "set":
            {
                if (string.IsNullOrWhiteSpace(options.Profile))
                {
                    output.Write("需要 --profile <id>");
                    return 64;
                }

                List<FanCurvePointConfig>? points = ParsePoints(options.Points, out string? parseError);
                if (points is null)
                {
                    output.Write($"--points 解析失败：{parseError}");
                    return 64;
                }

                bool ok = FanCurve.TryCreate(
                    points.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
                    out _,
                    out string? curveError);

                if (!ok)
                {
                    output.Write($"曲线无效：{curveError}");
                    return 64;
                }

                string name = string.IsNullOrWhiteSpace(options.ProfileName) ? options.Profile : options.ProfileName;
                FanProfileConfig profile = new(options.Profile, name, points);
                List<FanProfileConfig> profiles = config.Profiles.Where(p => p.Id != profile.Id).ToList();
                profiles.Add(profile);
                AppConfig next = config with { Profiles = profiles };

                output.Write($"方案 {profile.Id}（{profile.Name}）");
                output.Write("  " + string.Join("  ", points.Select(p => $"{p.Celsius:0}°C→{p.Rpm}")));

                if (!options.Confirmed)
                {
                    output.Write("[dry-run] 加 --yes 写入配置；之后用 fanctl apply --profile 生效。");
                    return 0;
                }

                Result<Unit> save = store.Save(next);
                output.Write(save.IsOk ? "已保存" : $"保存失败：{save.Error}");
                return save.IsOk ? 0 : 3;
            }

            default:
                output.Write("用法：fanctl curve show");
                output.Write("      fanctl curve set --profile id --points \"40:1500,60:3000\" [--name 名称] [--yes]");
                return 64;
        }
    }

    private static List<FanCurvePointConfig>? ParsePoints(string text, out string? error)
    {
        error = null;
        List<FanCurvePointConfig> points = new();

        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] pair = part.Split(':', StringSplitOptions.TrimEntries);
            if (pair.Length != 2
                || !double.TryParse(pair[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double celsius)
                || !int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int rpm))
            {
                error = $"无法解析“{part}”，格式应为 温度:转速";
                return null;
            }

            points.Add(new FanCurvePointConfig(celsius, rpm));
        }

        if (points.Count < 2)
        {
            error = "至少需要 2 个点";
            return null;
        }

        return points;
    }
}

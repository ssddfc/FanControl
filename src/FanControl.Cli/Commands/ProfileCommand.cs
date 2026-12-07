using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.Cli.Commands;

/// <summary>
/// 方案管理：list / add / rename / delete / default。
/// 只改配置，不直接操作硬件；改动后重启托盘程序或重新打开主窗口生效。
/// </summary>
internal static class ProfileCommand
{
    public static int Run(string[] args, CliOptions options, CliReporter output)
    {
        string action = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "list";
        JsonConfigStore store = new(JsonConfigStore.DefaultPath);
        ConfigLoadResult loaded = store.Load();

        if (loaded.Warning is not null)
        {
            output.Write($"[警告] {loaded.Warning}");
        }

        AppConfig config = loaded.Config;

        return action switch
        {
            "list" => List(config, output),
            "add" => Add(config, store, options, output),
            "rename" => Rename(config, store, options, output),
            "delete" => Delete(config, store, options, output),
            "default" => SetDefault(config, store, options, output),
            _ => Usage(output),
        };
    }

    private static int List(AppConfig config, CliReporter output)
    {
        foreach (FanProfileConfig profile in config.Profiles)
        {
            string active = profile.Id == config.ActiveProfile ? " *" : string.Empty;
            string kind = profile.Kind == ProfileKinds.Fixed
                ? $"固定 {profile.FixedRpm} RPM"
                : $"曲线 {profile.Curve.Count} 点";
            output.Write($"{profile.Id}{active,-2}  {profile.Name}  [{kind}]");
        }

        return 0;
    }

    private static int Add(AppConfig config, JsonConfigStore store, CliOptions options, CliReporter output)
    {
        string name = string.IsNullOrWhiteSpace(options.ProfileName) ? "新方案" : options.ProfileName;
        int? fixedRpm = options.Kind == ProfileKinds.Fixed ? options.RpmTarget : null;

        Result<AppConfig> edited = ProfileEditor.Add(config, name, options.Kind, fixedRpm, out string newId);
        if (!edited.IsOk)
        {
            output.Write($"新建失败：{edited.Error}");
            return 3;
        }

        FanProfileConfig created = edited.Value.Profiles.First(p => p.Id == newId);
        output.Write($"将新建方案 {created.Id}（{created.Name}）");
        return Persist(store, config, edited.Value, options, output, "已新建方案 " + created.Id);
    }

    private static int Rename(AppConfig config, JsonConfigStore store, CliOptions options, CliReporter output)
    {
        if (!TryRequireId(options, output, out string id))
        {
            return 64;
        }

        if (string.IsNullOrWhiteSpace(options.ProfileName))
        {
            output.Write("需要 --name <新名称>");
            return 64;
        }

        Result<AppConfig> edited = ProfileEditor.Rename(config, id, options.ProfileName);
        if (!edited.IsOk)
        {
            output.Write($"重命名失败：{edited.Error}");
            return 3;
        }

        output.Write($"将把 {id} 重命名为“{options.ProfileName.Trim()}”");
        return Persist(store, config, edited.Value, options, output, "已重命名方案 " + id);
    }

    private static int Delete(AppConfig config, JsonConfigStore store, CliOptions options, CliReporter output)
    {
        if (!TryRequireId(options, output, out string id))
        {
            return 64;
        }

        Result<AppConfig> edited = ProfileEditor.Remove(config, id);
        if (!edited.IsOk)
        {
            output.Write($"删除失败：{edited.Error}");
            return 3;
        }

        output.Write(
            $"将删除方案 {id}；默认方案变为 {edited.Value.ActiveProfile}；" +
            "若托盘正在运行请重启或重新打开主窗口");
        return Persist(store, config, edited.Value, options, output, "已删除方案 " + id);
    }

    private static int SetDefault(AppConfig config, JsonConfigStore store, CliOptions options, CliReporter output)
    {
        if (!TryRequireId(options, output, out string id))
        {
            return 64;
        }

        Result<AppConfig> edited = ProfileEditor.SetDefault(config, id);
        if (!edited.IsOk)
        {
            output.Write($"设置失败：{edited.Error}");
            return 3;
        }

        output.Write($"将把 {id} 设为启动默认方案（下次启动生效）");
        return Persist(store, config, edited.Value, options, output, "已设为默认方案 " + id);
    }

    private static bool TryRequireId(CliOptions options, CliReporter output, out string id)
    {
        id = options.Profile;
        if (!string.IsNullOrWhiteSpace(id))
        {
            return true;
        }

        output.Write("需要 --profile <方案 id>；可用 fanctl profile list 查看");
        return false;
    }

    private static int Persist(
        JsonConfigStore store,
        AppConfig before,
        AppConfig after,
        CliOptions options,
        CliReporter output,
        string doneText)
    {
        if (!options.Confirmed)
        {
            output.Write("[dry-run] 加 --yes 写入配置。");
            return 0;
        }

        Result<Unit> save = store.Save(after);
        if (!save.IsOk)
        {
            output.Write($"保存失败：{save.Error}");
            return 3;
        }

        output.Write(doneText + "；当前方案数 " + after.Profiles.Count + "（原 " + before.Profiles.Count + "）");
        return 0;
    }

    private static int Usage(CliReporter output)
    {
        output.Write("用法：");
        output.Write("  fanctl profile list");
        output.Write("  fanctl profile add --name 名称 [--kind curve|fixed] [--rpm 2500] [--yes]");
        output.Write("  fanctl profile rename --profile id --name 新名称 [--yes]");
        output.Write("  fanctl profile delete --profile id [--yes]");
        output.Write("  fanctl profile default --profile id [--yes]");
        return 64;
    }
}

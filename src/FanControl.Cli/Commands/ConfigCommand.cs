using System.Text.Encodings.Web;
using System.Text.Json;
using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.Cli.Commands;

/// <summary>配置管理：show（打印并校验）、path、reset。</summary>
internal static class ConfigCommand
{
    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int Run(string[] args, CliOptions options, CliReporter output)
    {
        string action = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "show";
        JsonConfigStore store = new(JsonConfigStore.DefaultPath);

        switch (action)
        {
            case "path":
                output.Write(store.Path);
                return 0;

            case "show":
            {
                ConfigLoadResult result = store.Load();
                if (result.Warning is not null)
                {
                    output.Write($"[警告] {result.Warning}");
                }

                output.Write(JsonSerializer.Serialize(result.Config, Indented));
                return 0;
            }

            case "reset":
            {
                if (!options.Confirmed)
                {
                    output.Write("[dry-run] 将把配置重置为默认值。加 --yes 执行。");
                    return 0;
                }

                Result<Unit> save = store.Save(AppConfig.CreateDefault());
                output.Write(save.IsOk ? "已重置为默认配置" : $"重置失败：{save.Error}");
                return save.IsOk ? 0 : 3;
            }

            default:
                output.Write("用法：fanctl config show|path|reset [--yes]");
                return 64;
        }
    }
}

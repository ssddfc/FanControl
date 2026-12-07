using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.Tests;

public static class ConfigTests
{
    [Test]
    public static void Config_MissingFile_CreatesDefault()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            JsonConfigStore store = new(path);

            ConfigLoadResult result = store.Load();

            Check.True(File.Exists(path), "应创建配置文件");
            Check.True(result.Warning is null, "首次建档不应有警告");
            Check.Equal(2, result.Config.Profiles.Count, "默认两个方案");
            Check.Equal("balanced", result.Config.ActiveProfile, "默认方案");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    [Test]
    public static void Config_SaveLoad_RoundTrips()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            JsonConfigStore store = new(path);
            AppConfig custom = AppConfig.CreateDefault() with { ActiveProfile = "quiet" };

            Check.True(store.Save(custom).IsOk, "保存应成功");
            ConfigLoadResult loaded = store.Load();

            Check.Equal("quiet", loaded.Config.ActiveProfile, "方案持久化");
            Check.True(loaded.Warning is null, "正常配置无警告");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    [Test]
    public static void Config_CorruptFile_BacksUpAndFallsBack()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            File.WriteAllText(path, "{ this is not json");

            ConfigLoadResult result = new JsonConfigStore(path).Load();

            Check.True(result.Warning is not null, "损坏应给出警告");
            Check.Equal("FC-1002", result.Warning!.Code, "错误码");
            Check.Equal(2, result.Config.Profiles.Count, "回退到默认配置");
            Check.True(
                Directory.GetFiles(directory, "config.json.broken-*").Length == 1,
                "损坏文件应被备份");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    [Test]
    public static void Config_InvalidContent_FallsBack()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            File.WriteAllText(path, "{\"schemaVersion\":1,\"activeProfile\":\"balanced\",\"profiles\":[],\"control\":{}}");

            ConfigLoadResult result = new JsonConfigStore(path).Load();

            Check.True(result.Warning is not null, "非法内容应给出警告");
            Check.Equal("FC-1003", result.Warning!.Code, "错误码");
            Check.Equal(2, result.Config.Profiles.Count, "回退到默认配置");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    private static string NewDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "fancontrol-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void SafeDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, true);
        }
        catch
        {
            // 测试清理失败不影响结果
        }
    }
}

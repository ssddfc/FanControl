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

    [Test]
    public static void Config_FixedProfileAndPowerLimit_RoundTrips()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            JsonConfigStore store = new(path);
            AppConfig config = AppConfig.CreateDefault();
            List<FanProfileConfig> profiles = new(config.Profiles)
            {
                new("fixed-1", "固定 2500", new List<FanCurvePointConfig>())
                {
                    Kind = ProfileKinds.Fixed,
                    FixedRpm = 2500,
                },
            };

            config = config with
            {
                Profiles = profiles,
                ActiveProfile = "fixed-1",
                PowerLimit = new PowerLimitSettingsConfig
                {
                    Pl1Watts = 28,
                    Pl2Watts = 40,
                    DurationSeconds = 8,
                    Locked = true,
                },
            };

            Check.True(store.Save(config).IsOk, "保存应成功");
            ConfigLoadResult loaded = store.Load();

            Check.True(loaded.Warning is null, "固定方案与 PL 设置应通过校验");
            FanProfileConfig fixedProfile = loaded.Config.Profiles.First(p => p.Id == "fixed-1");
            Check.Equal(ProfileKinds.Fixed, fixedProfile.Kind, "方案类型往返");
            Check.Equal(2500, fixedProfile.FixedRpm ?? -1, "固定转速往返");
            Check.True(loaded.Config.PowerLimit.Locked, "PL 锁定往返");
            Check.Close(28, loaded.Config.PowerLimit.Pl1Watts, 0.001, "PL1 往返");
            Check.Equal(8, loaded.Config.PowerLimit.DurationSeconds, "时间窗往返");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    [Test]
    public static void Config_FixedProfileWithoutRpm_FallsBack()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            File.WriteAllText(
                path,
                "{\"schemaVersion\":1,\"activeProfile\":\"fixed-1\",\"profiles\":" +
                "[{\"id\":\"fixed-1\",\"name\":\"固定\",\"curve\":[],\"kind\":\"fixed\"}]," +
                "\"control\":{},\"powerLimit\":{}}");

            ConfigLoadResult result = new JsonConfigStore(path).Load();

            Check.True(result.Warning is not null, "缺 fixedRpm 应回退");
            Check.Equal(ErrorCodes.Fc1003, result.Warning!.Code, "错误码");
            Check.Equal(2, result.Config.Profiles.Count, "回退默认方案");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    [Test]
    public static void Config_FixedProfileOutOfRange_FallsBack()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            File.WriteAllText(
                path,
                "{\"schemaVersion\":1,\"activeProfile\":\"fixed-1\",\"profiles\":" +
                "[{\"id\":\"fixed-1\",\"name\":\"固定\",\"curve\":[],\"kind\":\"fixed\",\"fixedRpm\":9000}]," +
                "\"control\":{},\"powerLimit\":{}}");

            ConfigLoadResult result = new JsonConfigStore(path).Load();

            Check.True(result.Warning is not null, "固定转速越界应回退");
            Check.Equal(ErrorCodes.Fc1003, result.Warning!.Code, "错误码");
        }
        finally
        {
            SafeDelete(directory);
        }
    }

    [Test]
    public static void Config_UnknownKind_FallsBack()
    {
        string directory = NewDirectory();
        try
        {
            string path = Path.Combine(directory, "config.json");
            File.WriteAllText(
                path,
                "{\"schemaVersion\":1,\"activeProfile\":\"a\",\"profiles\":" +
                "[{\"id\":\"a\",\"name\":\"A\",\"curve\":[{\"celsius\":40,\"rpm\":1500}," +
                "{\"celsius\":80,\"rpm\":5000}],\"kind\":\"auto\"}],\"control\":{},\"powerLimit\":{}}");

            ConfigLoadResult result = new JsonConfigStore(path).Load();

            Check.True(result.Warning is not null, "未知类型应回退");
            Check.Equal(ErrorCodes.Fc1003, result.Warning!.Code, "错误码");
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

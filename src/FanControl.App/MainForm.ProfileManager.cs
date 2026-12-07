using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void OpenProfileManager()
    {
        using ProfileManagerForm dialog = new(_config, PersistConfig);
        dialog.ShowDialog(this);

        if (!dialog.Changed)
        {
            return;
        }

        AppConfig config = dialog.Config;
        _config = config;

        if (_runtime.ActiveProfile is { } activeId && config.Profiles.All(p => p.Id != activeId))
        {
            _runtime.RestoreAuto();
            AddLog("正在运行的方案已被删除，已恢复固件自动控制");
        }

        if (config.Profiles.All(p => p.Id != _editingProfile))
        {
            _editingProfile = config.ActiveProfile;
        }

        RefreshProfileCombo();
        LoadProfileIntoEditor(_editingProfile);
        AddLog($"方案列表已更新（{config.Profiles.Count} 个）");
        RefreshLive();
    }

    /// <summary>保存配置并同步到运行时；失败时原配置保持不变。</summary>
    private Result<Unit> PersistConfig(AppConfig config)
    {
        Result<Unit> saved = _store.Save(config);
        if (!saved.IsOk)
        {
            return saved;
        }

        _config = config;
        _runtime.SetConfig(config);
        return saved;
    }
}

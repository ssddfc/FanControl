using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void OpenProfileManager()
    {
        if (_applying || _powerBusy)
        {
            return;
        }

        if (_dirty)
        {
            if (!ConfirmDiscard("打开方案管理"))
            {
                return;
            }

            RevertAllFromUi();
        }

        using ProfileManagerForm dialog = new(_config, PersistConfig);
        dialog.ShowDialog(this);

        if (!dialog.Changed)
        {
            return;
        }

        AppConfig config = dialog.Config;
        _config = config;
        _dirty = false;

        if (_runtime.ActiveProfile is { } activeId && config.Profiles.All(p => p.Id != activeId))
        {
            RunHardware(
                "方案已删除，正在恢复固件自动…",
                () =>
                {
                    _runtime.RestoreAuto();
                    return (true, "正在运行的方案已被删除，已恢复固件自动控制");
                },
                SyncEnableCheckbox);
        }

        if (config.Profiles.All(p => p.Id != _editingProfile))
        {
            _editingProfile = config.ActiveProfile;
        }

        RefreshProfileCombo();
        LoadProfileIntoEditor(_editingProfile);
        LoadPlFieldsFromConfig();
        LoadBatteryFieldsFromConfig();
        UpdateDirtyUi();
        UpdateInteractive();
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

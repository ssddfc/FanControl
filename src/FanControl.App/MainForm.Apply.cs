using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void MarkDirty()
    {
        if (_applying)
        {
            return;
        }

        _dirty = true;
        UpdateDirtyUi();
    }

    /// <summary>应用/撤销的可用状态与右上角提示；message 非空时显示为红色错误。</summary>
    private void UpdateDirtyUi(string? message = null)
    {
        bool idle = !_applying && !_powerBusy;
        _applyAllButton.Enabled = idle && _dirty;
        _revertAllButton.Enabled = idle && _dirty;
        _dirtyLabel.Visible = _dirty || !string.IsNullOrEmpty(message);

        if (_dirty)
        {
            _dirtyLabel.Text = message ?? "有未应用修改";
            _dirtyLabel.ForeColor = message is null
                ? Color.FromArgb(120, 122, 132)
                : Color.FromArgb(180, 60, 50);
        }
        else
        {
            _dirtyLabel.Text = message ?? string.Empty;
            _dirtyLabel.ForeColor = Color.FromArgb(120, 122, 132);
        }
    }

    /// <summary>当前方案整套内容的草稿：风扇 + 功耗墙 + 电池。</summary>
    private AppConfig? BuildDraft(out string? error)
    {
        error = null;
        Result<AppConfig> composed = ConfigDraftComposer.Compose(
            _config,
            _editingProfile,
            _editor.GetPoints().ToList(),
            (int)_fixedRpm.Value,
            (double)_pl1.Value,
            (double)_pl2.Value,
            (int)_plSeconds.Value,
            _plLock.Checked,
            _batteryEnabled.Checked,
            _batterySlider.Value);

        if (!composed.IsOk)
        {
            error = composed.Error!.Message;
            return null;
        }

        return composed.Value;
    }

    /// <summary>
    /// 右上角「应用」：一次提交当前方案的完整内容（风扇 + 功耗墙 + 电池）。
    /// 配置在 UI 线程写盘，硬件动作放后台；硬件失败时保留草稿可重试。
    /// </summary>
    private void ApplyAllFromUi(bool? enableFanOverride = null)
    {
        if (_applying || _powerBusy)
        {
            AddLog("正在处理，请稍候");
            return;
        }

        AppConfig? draft = BuildDraft(out string? error);
        if (draft is null)
        {
            _dirty = true;
            UpdateDirtyUi("应用失败：" + error);
            AddLog("应用失败：" + error);
            SyncEnableCheckbox();
            return;
        }

        FanProfileConfig after = draft.Profiles.First(p => p.Id == draft.ActiveProfile);
        FanProfileConfig? before = _config.Profiles.FirstOrDefault(p => p.Id == draft.ActiveProfile);
        bool profileChanged = before is null || !ProfileEquals(before, after);
        bool enableFan = enableFanOverride ?? _enableCheck.Checked;
        bool wasActive = _runtime.ActiveProfile == draft.ActiveProfile;
        BatteryChargeSettingsConfig previousBattery = _config.BatteryChargeFor(before);
        BatteryChargeSettingsConfig battery = draft.BatteryChargeFor(after);
        bool writeBattery = battery.Enabled || previousBattery.Enabled;

        Result<Unit> saved = PersistConfig(draft);
        if (!saved.IsOk)
        {
            _dirty = true;
            UpdateDirtyUi("保存失败：" + saved.Error!.Message);
            AddLog("保存失败：" + saved.Error!.Message);
            SyncEnableCheckbox();
            return;
        }

        _config = draft;
        _editingProfile = draft.ActiveProfile;
        _dirty = false;
        UpdateDirtyUi();

        PowerLimit limit = draft.PowerLimit.ToPowerLimit();
        bool locked = draft.PowerLimit.Locked;
        string profileId = draft.ActiveProfile;

        RunHardware(
            "正在应用（风扇 + 功耗 + 电池）…",
            () => ApplyDraftHardware(
                limit,
                locked,
                battery.Enabled,
                battery.LimitPercent,
                writeBattery,
                profileId,
                enableFan,
                profileChanged,
                wasActive),
            () =>
            {
                RefreshReadValues(fromApply: true);
                SyncEnableCheckbox();
            },
            keepDirtyOnFailure: true);
    }

    private (bool Ok, string Message) ApplyDraftHardware(
        PowerLimit limit,
        bool locked,
        bool batteryEnabled,
        int batteryLimitPercent,
        bool writeBattery,
        string profileId,
        bool enableFan,
        bool profileChanged,
        bool wasActive)
    {
        List<string> notes = new();
        bool ok = true;

        (bool powerOk, string powerMessage, PowerLimitState? powerRead) =
            _runtime.ApplyPowerLimitHardware(limit, locked);
        notes.Add(powerMessage);
        ok &= powerOk;
        if (powerRead is not null)
        {
            _lastReadPower = powerRead;
        }

        if (writeBattery)
        {
            (bool batteryOk, string batteryMessage) =
                _runtime.ApplyBatteryCharge(batteryEnabled, batteryLimitPercent);
            notes.Add(batteryMessage);
            ok &= batteryOk;
        }
        else
        {
            notes.Add("电池上限未启用");
        }

        if (enableFan)
        {
            if (!wasActive || profileChanged)
            {
                bool started = _runtime.StartProfile(profileId);
                if (started)
                {
                    notes.Add(wasActive ? "风扇曲线已热更新" : "风扇控制已启动");
                }
                else
                {
                    ok = false;
                    notes.Add("风扇控制启动失败：" + _runtime.Status);
                }
            }
            else
            {
                notes.Add("风扇控制保持运行");
            }
        }
        else if (_runtime.ActiveProfile is not null)
        {
            _runtime.RestoreAuto();
            notes.Add("已停止风扇控制，恢复固件自动");
        }
        else
        {
            notes.Add("风扇控制未启用");
        }

        return (ok, string.Join("；", notes));
    }

    private void RevertAllFromUi()
    {
        if (_applying || _powerBusy)
        {
            return;
        }

        _config = _runtime.Config;
        if (_config.FindProfile(_editingProfile) is null)
        {
            _editingProfile = _runtime.ActiveProfile ?? _config.ActiveProfile;
        }

        _dirty = false;
        RefreshProfileCombo();
        LoadProfileIntoEditor(_editingProfile);
        LoadPlFieldsFromConfig();
        LoadBatteryFieldsFromConfig();
        SyncEnableCheckbox();
        UpdateDirtyUi();
        AddLog("已撤销未应用的修改");
        RefreshLive();
    }

    private static bool ProfileEquals(FanProfileConfig a, FanProfileConfig b)
    {
        if (a.Kind != b.Kind
            || a.PowerLimit != b.PowerLimit
            || a.BatteryCharge != b.BatteryCharge)
        {
            return false;
        }

        if (a.Kind == ProfileKinds.Fixed)
        {
            return a.FixedRpm == b.FixedRpm;
        }

        if (a.Curve.Count != b.Curve.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Curve.Count; i++)
        {
            if (a.Curve[i].Celsius != b.Curve[i].Celsius || a.Curve[i].Rpm != b.Curve[i].Rpm)
            {
                return false;
            }
        }

        return true;
    }
}

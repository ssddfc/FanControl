using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Engine;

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

    /// <summary>顶部应用/撤销的可用状态与提示行；message 非空时显示为红色错误。</summary>
    private void UpdateDirtyUi(string? message = null)
    {
        bool idle = !_applying && !_powerBusy;
        _applyAllButton.Enabled = idle && _dirty;
        _revertAllButton.Enabled = idle && _dirty;

        if (_dirty)
        {
            _dirtyLabel.Text = message ?? "有未应用修改（曲线 + PL 一起生效）";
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
            _plLock.Checked);

        if (!composed.IsOk)
        {
            error = composed.Error!.Message;
            return null;
        }

        return composed.Value;
    }

    /// <summary>
    /// 顶部「应用」：一次提交当前方案（曲线/固定转速）+ PL 设置。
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
            "正在应用（风扇曲线 + PL）…",
            () => ApplyDraftHardware(limit, locked, profileId, enableFan, profileChanged, wasActive),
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
        string profileId,
        bool enableFan,
        bool profileChanged,
        bool wasActive)
    {
        List<string> notes = new();
        bool ok = ApplyPowerLimit(limit, locked, notes);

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

    private bool ApplyPowerLimit(PowerLimit limit, bool locked, List<string> notes)
    {
        if (locked)
        {
            Result<Unit> result = _runtime.EnablePowerLimitLock(limit);
            if (!result.IsOk)
            {
                notes.Add("PL 锁定失败：" + result.Error!.Message);
                return false;
            }

            PowerLimitWatchdogStatus status = _runtime.PowerLimitStatus;
            if (status.Pl1Watts is { } pl1 && status.Pl2Watts is { } pl2)
            {
                _lastReadPower = new PowerLimitState(pl1, pl2, status.DurationSeconds ?? limit.DurationSeconds);
            }

            notes.Add($"PL 已写入并锁定（{limit.Pl1Watts:0.#}/{limit.Pl2Watts:0.#} W，{limit.DurationSeconds} s）");
            return true;
        }

        _runtime.DisablePowerLimitLock();

        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            notes.Add("PL 写入失败：" + created.Error!.Message);
            return false;
        }

        using MsrPowerLimit power = created.Value;
        Result<Unit> applied = power.Apply(limit);
        if (!applied.IsOk)
        {
            notes.Add("PL 写入失败：" + applied.Error!.Message);
            return false;
        }

        Result<PowerLimitState> state = power.Read();
        if (!state.IsOk)
        {
            notes.Add("PL 已写入，但回读失败：" + state.Error!.Message);
            return true;
        }

        _lastReadPower = state.Value;
        notes.Add($"PL 已写入（{state.Value.Pl1Watts:0.#}/{state.Value.Pl2Watts:0.#} W，{state.Value.DurationSeconds:0.#} s）");
        return true;
    }

    private void RevertAllFromUi()
    {
        if (_applying || _powerBusy)
        {
            return;
        }

        _config = _runtime.Config;
        _editingProfile = _runtime.ActiveProfile ?? _config.ActiveProfile;
        _dirty = false;
        RefreshProfileCombo();
        LoadProfileIntoEditor(_editingProfile);
        LoadPlFieldsFromConfig();
        SyncEnableCheckbox();
        UpdateDirtyUi();
        AddLog("已撤销未应用的修改");
        RefreshLive();
    }

    private static bool ProfileEquals(FanProfileConfig a, FanProfileConfig b)
    {
        if (a.Kind != b.Kind)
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

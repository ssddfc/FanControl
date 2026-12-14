using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    /// <summary>
    /// 后台执行硬件动作（切换方案/启用/应用），完成后回 UI 线程。
    /// SAFETY §4：EC/MSR 写入不能放在 UI 线程。
    /// </summary>
    private void RunHardware(
        string busyText,
        Func<(bool Ok, string Message)> work,
        Action? after = null,
        bool keepDirtyOnFailure = false)
    {
        if (_applying || _powerBusy)
        {
            AddLog("正在处理，请稍候");
            return;
        }

        _applying = true;
        _dirtyLabel.Text = busyText;
        _dirtyLabel.ForeColor = Color.FromArgb(120, 122, 132);
        UpdateInteractive();

        Task.Run(() =>
        {
            (bool Ok, string Message) result;
            try
            {
                result = work();
            }
            catch (Exception ex)
            {
                result = (false, "操作异常：" + ex.Message);
            }

            void Complete()
            {
                if (IsDisposed)
                {
                    return;
                }

                _applying = false;
                after?.Invoke();

                if (result.Ok)
                {
                    // StartProfile 会把 ActiveProfile 写回 runtime.Config，UI 副本跟上。
                    _config = _runtime.Config;
                }

                if (!result.Ok && keepDirtyOnFailure)
                {
                    _dirty = true;
                    UpdateDirtyUi(result.Message);
                }
                else
                {
                    UpdateDirtyUi();
                }

                _plState.Text = result.Message;
                _plState.Visible = true;
                AddLog(result.Message);
                UpdateInteractive();
                RefreshLive();
            }

            if (IsDisposed)
            {
                return;
            }

            if (IsHandleCreated)
            {
                try
                {
                    BeginInvoke(Complete);
                }
                catch (InvalidOperationException)
                {
                    // 窗口在操作期间销毁，丢弃结果
                }
            }
            else
            {
                Complete();
            }
        });
    }

    private void UpdateInteractive()
    {
        bool idle = !_applying && !_powerBusy;
        _enableCheck.Enabled = idle;
        _profiles.Enabled = idle;
        _manageButton.Enabled = idle;
        _editor.Enabled = idle;
        _fixedRpm.Enabled = idle && _fixedPanel.Visible;
        _pl1.Enabled = idle;
        _pl2.Enabled = idle;
        _plSeconds.Enabled = idle;
        _plLock.Enabled = idle;
        _plRead.Enabled = idle;
        _batteryEnabled.Enabled = idle;
        _batteryPercent.Enabled = idle && _batteryEnabled.Checked;
        _batteryApply.Enabled = idle;
        _applyAllButton.Enabled = idle && _dirty;
        _revertAllButton.Enabled = idle && _dirty;
    }

    private void SyncEnableCheckbox()
    {
        _syncing = true;
        try
        {
            _enableCheck.Checked = _runtime.ActiveProfile is not null;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>每秒刷新时同步开关；询问/应用期间不由定时器改写用户刚点的状态。</summary>
    private void SyncEnableCheckboxIfIdle()
    {
        if (_suppressCheckboxSync || _applying)
        {
            return;
        }

        SyncEnableCheckbox();
    }

    private void LoadPlFieldsFromConfig()
    {
        PowerLimitSettingsConfig power = _config.PowerLimit;
        _syncingPower = true;
        try
        {
            _pl1.Value = (decimal)Math.Clamp(power.Pl1Watts, PowerLimitRules.MinPl1, PowerLimitRules.MaxPl1);
            _pl2.Value = (decimal)Math.Clamp(power.Pl2Watts, PowerLimitRules.MinPl2, PowerLimitRules.MaxPl2);
            _plSeconds.Value = Math.Clamp(
                power.DurationSeconds, PowerLimitRules.MinSeconds, PowerLimitRules.MaxSeconds);
            _plLock.Checked = power.Locked;
        }
        finally
        {
            _syncingPower = false;
        }
    }

    private bool ConfirmDiscard(string action)
    {
        return MessageBox.Show(
            this,
            $"有未应用的修改（风扇曲线 + PL）。{action}会丢弃这些修改，是否继续？",
            "FanControl",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Warning) == DialogResult.OK;
    }

    private string CurrentProfileName()
    {
        string id = _runtime.ActiveProfile ?? _editingProfile;
        return _config.Profiles.FirstOrDefault(p => p.Id == id)?.Name ?? id;
    }
}

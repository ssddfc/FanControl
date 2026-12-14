using System.Windows.Forms;
using FanControl.Abstractions;
using FanControl.App.Ui;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildHeader()
    {
        _title.Text = "FanControl";
        _title.Font = AppTheme.TitleFont();
        _title.AutoSize = true;
        _title.ForeColor = AppTheme.Text;

        _subtitle.Text = "星耀14 · P916F-PTL · 风扇 / 功耗 / 电池";
        _subtitle.Font = AppTheme.SmallFont();
        _subtitle.AutoSize = true;
        _subtitle.ForeColor = AppTheme.TextSecondary;

        TableLayoutPanel titleBlock = new()
        {
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Left,
        };
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.Controls.Add(_title, 0, 0);
        titleBlock.Controls.Add(_subtitle, 0, 1);

        _dirtyLabel.AutoSize = false;
        _dirtyLabel.Dock = DockStyle.Fill;
        _dirtyLabel.AutoEllipsis = true;
        _dirtyLabel.TextAlign = ContentAlignment.MiddleRight;
        _dirtyLabel.Font = AppTheme.SmallFont();
        _dirtyLabel.ForeColor = AppTheme.TextSecondary;
        _dirtyLabel.Margin = new Padding(0, 0, LogicalToDeviceUnits(14), 0);
        _dirtyLabel.Text = string.Empty;

        _revertAllButton.Text = "撤销";
        _revertAllButton.Width = LogicalToDeviceUnits(64);
        _revertAllButton.Height = LogicalToDeviceUnits(30);
        AppTheme.StyleButton(_revertAllButton);
        _revertAllButton.Enabled = false;
        _revertAllButton.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
        _revertAllButton.Click += (_, _) => RevertAllFromUi();

        _applyAllButton.Text = "应用全部";
        _applyAllButton.Width = LogicalToDeviceUnits(88);
        _applyAllButton.Height = LogicalToDeviceUnits(30);
        AppTheme.StyleButton(_applyAllButton, primary: true);
        _applyAllButton.Enabled = false;
        _applyAllButton.Margin = Padding.Empty;
        _applyAllButton.Click += (_, _) => ApplyAllFromUi();

        _logButton.Text = "运行日志";
        _logButton.Width = LogicalToDeviceUnits(84);
        _logButton.Height = LogicalToDeviceUnits(30);
        AppTheme.StyleButton(_logButton);
        _logButton.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
        _logButton.Click += (_, _) => OpenLogWindow();

        FlowLayoutPanel buttons = new()
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
        };
        buttons.Controls.Add(_logButton);
        buttons.Controls.Add(_revertAllButton);
        buttons.Controls.Add(_applyAllButton);

        _header.Dock = DockStyle.Fill;
        _header.AutoSize = true;
        _header.ColumnCount = 3;
        _header.RowCount = 1;
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _header.Margin = new Padding(
            LogicalToDeviceUnits(18), LogicalToDeviceUnits(14), LogicalToDeviceUnits(18), LogicalToDeviceUnits(6));
        _header.Padding = Padding.Empty;

        _header.Controls.Add(titleBlock, 0, 0);
        _header.Controls.Add(_dirtyLabel, 1, 0);
        _header.Controls.Add(buttons, 2, 0);

        UpdateDirtyUi();
    }

    private void OpenLogWindow()
    {
        using LogWindow window = new(_logList.Items.Cast<string>());
        window.ShowDialog(this);
    }

    private void OnProfileSelected()
    {
        if (_updatingProfiles
            || _profiles.SelectedIndex < 0
            || _profiles.SelectedIndex >= _config.Profiles.Count)
        {
            return;
        }

        FanProfileConfig profile = _config.Profiles[_profiles.SelectedIndex];
        if (profile.Id == _editingProfile)
        {
            return;
        }

        if (_dirty && !ConfirmDiscard("切换方案"))
        {
            RestoreProfileComboSelection();
            return;
        }

        _editingProfile = profile.Id;
        _dirty = false;
        LoadProfileIntoEditor(profile.Id);
        LoadPlFieldsFromConfig();
        UpdateDirtyUi();

        // 运行中：直接切换（曲线/固定转速按已保存配置生效）；未启用：只记住方案。
        if (_runtime.ActiveProfile is not null)
        {
            RunHardware(
                "正在切换方案…",
                () =>
                {
                    bool started = _runtime.StartProfile(profile.Id);
                    return (started, started
                        ? $"已切换方案：{profile.Name}"
                        : "切换方案失败：" + _runtime.Status);
                },
                SyncEnableCheckbox);
            return;
        }

        Result<Unit> saved = PersistConfig(_config with { ActiveProfile = profile.Id });
        if (saved.IsOk)
        {
            _config = _runtime.Config;
            AddLog($"已选择方案 {profile.Name}（风扇控制未启用）");
        }
        else
        {
            AddLog("记住方案失败：" + saved.Error!.Message);
        }

        RefreshLive();
    }

    private void RestoreProfileComboSelection()
    {
        _updatingProfiles = true;
        try
        {
            int index = _config.Profiles.FindIndex(p => p.Id == _editingProfile);
            _profiles.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _updatingProfiles = false;
        }
    }

    private void RefreshProfileCombo()
    {
        _updatingProfiles = true;
        try
        {
            int index = _config.Profiles.FindIndex(p => p.Id == _editingProfile);
            _profiles.Items.Clear();
            foreach (FanProfileConfig profile in _config.Profiles)
            {
                _profiles.Items.Add(ProfileLabel(profile));
            }

            _profiles.SelectedIndex = index >= 0 ? index : (_profiles.Items.Count > 0 ? 0 : -1);
        }
        finally
        {
            _updatingProfiles = false;
        }
    }

    private static string ProfileLabel(FanProfileConfig profile) =>
        profile.Kind == ProfileKinds.Fixed
            ? $"{profile.Name} · 固定 {profile.FixedRpm}"
            : profile.Name;

    private void ToggleEnableView(bool enabled)
    {
        if (_syncing || _applying || _powerBusy)
        {
            return;
        }

        if (enabled)
        {
            if (_dirty)
            {
                // 模态询问期间每秒定时器仍在跑，先屏蔽复选框同步，避免把用户刚勾上的状态改回去。
                _suppressCheckboxSync = true;
                try
                {
                    DialogResult choice = MessageBox.Show(
                        this,
                        "有未应用的修改（风扇曲线 + PL）。是否先应用这些修改，再启用风扇控制？",
                        "FanControl",
                        MessageBoxButtons.OKCancel,
                        MessageBoxIcon.Question);

                    if (choice != DialogResult.OK)
                    {
                        SyncEnableCheckbox();
                        return;
                    }
                }
                finally
                {
                    _suppressCheckboxSync = false;
                }

                ApplyAllFromUi(enableFanOverride: true);
                return;
            }

            RunHardware(
                "正在启用风扇控制…",
                () =>
                {
                    bool started = _runtime.StartProfile(_editingProfile);
                    return (started, started
                        ? $"已启用风扇控制：{CurrentProfileName()}"
                        : "启用失败：" + _runtime.Status);
                },
                SyncEnableCheckbox);
            return;
        }

        RunHardware(
            "正在恢复固件自动…",
            () =>
            {
                _runtime.RestoreAuto();
                return (true, "已停用风扇控制，恢复固件自动");
            },
            SyncEnableCheckbox);
    }
}

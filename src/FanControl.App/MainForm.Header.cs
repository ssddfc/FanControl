using FanControl.Abstractions;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildHeader()
    {
        _title.Text = "FanControl";
        _title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        _title.AutoSize = true;
        _title.Margin = new Padding(0, 0, LogicalToDeviceUnits(18), 0);
        _title.ForeColor = Color.FromArgb(30, 32, 38);

        _enableCheck.Text = "启用风扇控制";
        _enableCheck.AutoSize = true;
        _enableCheck.Anchor = AnchorStyles.Left;
        _enableCheck.Margin = new Padding(0, 0, LogicalToDeviceUnits(12), 0);
        _enableCheck.CheckedChanged += (_, _) => ToggleEnableView(_enableCheck.Checked);

        _profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        _profiles.Width = LogicalToDeviceUnits(200);
        _profiles.DropDownWidth = LogicalToDeviceUnits(260);
        _profiles.Anchor = AnchorStyles.Right;
        _profiles.Margin = new Padding(0, 0, LogicalToDeviceUnits(6), 0);
        _profiles.SelectedIndexChanged += (_, _) => OnProfileSelected();

        _manageButton.Text = "管理…";
        _manageButton.Width = LogicalToDeviceUnits(68);
        _manageButton.Height = LogicalToDeviceUnits(26);
        _manageButton.Anchor = AnchorStyles.Right;
        _manageButton.Margin = Padding.Empty;
        _manageButton.Click += (_, _) => OpenProfileManager();

        _applyAllButton.Text = "应用全部";
        _applyAllButton.Width = LogicalToDeviceUnits(84);
        _applyAllButton.Height = LogicalToDeviceUnits(26);
        _applyAllButton.Anchor = AnchorStyles.Right;
        _applyAllButton.Margin = new Padding(0, 0, LogicalToDeviceUnits(6), 0);
        _applyAllButton.Enabled = false;
        _applyAllButton.Click += (_, _) => ApplyAllFromUi();

        _revertAllButton.Text = "撤销";
        _revertAllButton.Width = LogicalToDeviceUnits(68);
        _revertAllButton.Height = LogicalToDeviceUnits(26);
        _revertAllButton.Anchor = AnchorStyles.Right;
        _revertAllButton.Margin = Padding.Empty;
        _revertAllButton.Enabled = false;
        _revertAllButton.Click += (_, _) => RevertAllFromUi();

        _dirtyLabel.AutoSize = false;
        _dirtyLabel.Dock = DockStyle.Fill;
        _dirtyLabel.AutoEllipsis = true;
        _dirtyLabel.TextAlign = ContentAlignment.MiddleLeft;
        _dirtyLabel.Font = new Font("Microsoft YaHei UI", 8.25F);
        _dirtyLabel.ForeColor = Color.FromArgb(120, 122, 132);
        _dirtyLabel.Margin = new Padding(0, LogicalToDeviceUnits(2), 0, 0);
        _dirtyLabel.Text = string.Empty;

        _header.Dock = DockStyle.Fill;
        _header.AutoSize = true;
        _header.ColumnCount = 5;
        _header.RowCount = 2;
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _header.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        _header.Margin = new Padding(
            LogicalToDeviceUnits(16), LogicalToDeviceUnits(12), LogicalToDeviceUnits(16), LogicalToDeviceUnits(4));

        _header.Controls.Add(_title, 0, 0);
        _header.Controls.Add(_enableCheck, 1, 0);
        _header.Controls.Add(_profiles, 3, 0);
        _header.Controls.Add(_manageButton, 4, 0);

        _header.Controls.Add(_dirtyLabel, 0, 1);
        _header.SetColumnSpan(_dirtyLabel, 3);
        _header.Controls.Add(_applyAllButton, 3, 1);
        _header.Controls.Add(_revertAllButton, 4, 1);

        RefreshProfileCombo();
        UpdateDirtyUi();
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

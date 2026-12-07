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
        _profiles.Width = LogicalToDeviceUnits(170);
        _profiles.Anchor = AnchorStyles.Right;
        _profiles.Margin = new Padding(0, 0, LogicalToDeviceUnits(6), 0);
        _profiles.SelectedIndexChanged += (_, _) => OnProfileSelected();

        _manageButton.Text = "管理…";
        _manageButton.Width = LogicalToDeviceUnits(68);
        _manageButton.Height = LogicalToDeviceUnits(26);
        _manageButton.Anchor = AnchorStyles.Right;
        _manageButton.Margin = Padding.Empty;
        _manageButton.Click += (_, _) => OpenProfileManager();

        _header.Dock = DockStyle.Fill;
        _header.AutoSize = true;
        _header.ColumnCount = 5;
        _header.RowCount = 1;
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.Margin = new Padding(
            LogicalToDeviceUnits(16), LogicalToDeviceUnits(12), LogicalToDeviceUnits(16), LogicalToDeviceUnits(4));

        _header.Controls.Add(_title, 0, 0);
        _header.Controls.Add(_enableCheck, 1, 0);
        _header.Controls.Add(new Panel { Dock = DockStyle.Fill }, 2, 0);
        _header.Controls.Add(_profiles, 3, 0);
        _header.Controls.Add(_manageButton, 4, 0);

        RefreshProfileCombo();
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

        _editingProfile = profile.Id;
        LoadProfileIntoEditor(_editingProfile);
        _applyState.Text = "已切换方案（未应用）";
        AddLog($"切换到方案 {profile.Name}（未应用）");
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
            ? $"{profile.Name} · 固定 {profile.FixedRpm} RPM"
            : profile.Name;

    private void ToggleEnableView(bool enabled)
    {
        if (_syncing)
        {
            return;
        }

        if (enabled)
        {
            bool started = _runtime.StartProfile(_editingProfile);
            AddLog(started ? $"已启用风扇控制：{_editingProfile}" : "启用失败：" + _runtime.Status);
        }
        else
        {
            _runtime.RestoreAuto();
            AddLog("已停用风扇控制，恢复固件自动");
        }

        RefreshLive();
    }
}

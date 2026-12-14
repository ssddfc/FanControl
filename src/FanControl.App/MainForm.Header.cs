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

        _headerTitleBlock.AutoSize = true;
        _headerTitleBlock.ColumnCount = 1;
        _headerTitleBlock.RowCount = 2;
        _headerTitleBlock.Margin = Padding.Empty;
        _headerTitleBlock.Anchor = AnchorStyles.Left;
        _headerTitleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _headerTitleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _headerTitleBlock.Controls.Add(_title, 0, 0);
        _headerTitleBlock.Controls.Add(_subtitle, 0, 1);

        // 右上角工具条：方案选择 + 方案管理 + 未应用提示 + 撤销 + 应用。
        _profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        _profiles.Font = AppTheme.BodyFont();
        _profiles.BackColor = AppTheme.Surface;
        _profiles.Width = LogicalToDeviceUnits(140);
        _profiles.Margin = new Padding(0, 0, LogicalToDeviceUnits(6), 0);
        _profiles.SelectedIndexChanged += (_, _) => OnProfileSelected();

        _manageButton.Text = "管理…";
        _manageButton.Width = LogicalToDeviceUnits(56);
        _manageButton.Height = LogicalToDeviceUnits(30);
        AppTheme.StyleButton(_manageButton);
        _manageButton.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
        _manageButton.Click += (_, _) => OpenProfileManager();

        _dirtyLabel.AutoSize = false;
        _dirtyLabel.Width = LogicalToDeviceUnits(96);
        _dirtyLabel.Height = LogicalToDeviceUnits(30);
        _dirtyLabel.AutoEllipsis = true;
        _dirtyLabel.TextAlign = ContentAlignment.MiddleRight;
        _dirtyLabel.Font = AppTheme.SmallFont();
        _dirtyLabel.ForeColor = AppTheme.TextSecondary;
        _dirtyLabel.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
        _dirtyLabel.Text = string.Empty;

        _revertAllButton.Text = "撤销";
        _revertAllButton.Width = LogicalToDeviceUnits(56);
        _revertAllButton.Height = LogicalToDeviceUnits(30);
        AppTheme.StyleButton(_revertAllButton);
        _revertAllButton.Enabled = false;
        _revertAllButton.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
        _revertAllButton.Click += (_, _) => RevertAllFromUi();

        _applyAllButton.Text = "应用全部";
        _applyAllButton.Width = LogicalToDeviceUnits(84);
        _applyAllButton.Height = LogicalToDeviceUnits(30);
        AppTheme.StyleButton(_applyAllButton, primary: true);
        _applyAllButton.Enabled = false;
        _applyAllButton.Margin = Padding.Empty;
        _applyAllButton.Click += (_, _) => ApplyAllFromUi();

        _headerToolbar.AutoSize = true;
        _headerToolbar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _headerToolbar.FlowDirection = FlowDirection.LeftToRight;
        _headerToolbar.WrapContents = false;
        _headerToolbar.Margin = Padding.Empty;
        _headerToolbar.BackColor = AppTheme.Window;
        _headerToolbar.Controls.Add(_profiles);
        _headerToolbar.Controls.Add(_manageButton);
        _headerToolbar.Controls.Add(_dirtyLabel);
        _headerToolbar.Controls.Add(_revertAllButton);
        _headerToolbar.Controls.Add(_applyAllButton);

        _header.Dock = DockStyle.Fill;
        _header.AutoSize = true;
        _header.BackColor = AppTheme.Window;
        _header.Margin = new Padding(
            LogicalToDeviceUnits(18), LogicalToDeviceUnits(14), LogicalToDeviceUnits(18), LogicalToDeviceUnits(6));
        _header.Padding = Padding.Empty;
        ConfigureHeaderLayout(wide: true);

        UpdateDirtyUi();
        RefreshProfileCombo();
    }

    /// <summary>宽窗口时标题与工具条同一行；窄窗口时工具条折到第二行，保证右上角按钮不被挤压。</summary>
    private void ConfigureHeaderLayout(bool wide)
    {
        _header.SuspendLayout();
        _header.Controls.Clear();
        _header.ColumnStyles.Clear();
        _header.RowStyles.Clear();

        if (wide)
        {
            _header.ColumnCount = 3;
            _header.RowCount = 1;
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _header.Controls.Add(_headerTitleBlock, 0, 0);
            _header.Controls.Add(_headerToolbar, 2, 0);
        }
        else
        {
            _header.ColumnCount = 1;
            _header.RowCount = 2;
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _header.Controls.Add(_headerTitleBlock, 0, 0);
            _header.Controls.Add(_headerToolbar, 0, 1);
        }

        _headerToolbar.Anchor = AnchorStyles.Right;
        _header.ResumeLayout(true);
    }

    private void OpenLogWindow()
    {
        using LogWindow window = new(_logList.Items.Cast<string>());
        window.ShowDialog(this);
    }

    /// <summary>选择方案只是切换编辑对象；内容载入后由右上角「应用」统一写硬件。</summary>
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
        LoadBatteryFieldsFromConfig();
        UpdateDirtyUi();
        UpdateInteractive();
        AddLog($"已载入方案 {profile.Name}（等待应用）");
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
                        "有未应用的修改（风扇 + 功耗 + 电池）。是否先应用这些修改，再启用风扇控制？",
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
            }

            // 启用即应用整套方案：风扇 + 功耗墙 + 电池。
            ApplyAllFromUi(enableFanOverride: true);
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

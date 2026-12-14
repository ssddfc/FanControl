using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

/// <summary>
/// 方案管理对话框：一套方案 = 风扇 + 功耗墙 + 电池上限。
/// 支持新建、编辑名称与全部内容、设为默认、删除；每次操作立即通过回调保存。
/// 布局实现在 ProfileManagerForm.Layout.cs。
/// </summary>
internal sealed partial class ProfileManagerForm : Form
{
    private readonly Func<AppConfig, Result<Unit>> _persist;
    private readonly ListBox _list = new();
    private readonly TextBox _name = new();
    private readonly ComboBox _kind = new();
    private readonly NumericUpDown _rpm = new();
    private readonly NumericUpDown _pl1 = new();
    private readonly NumericUpDown _pl2 = new();
    private readonly NumericUpDown _seconds = new();
    private CheckBox _lock = new ToggleSwitch();
    private CheckBox _batteryEnabled = new ToggleSwitch();
    private readonly NumericUpDown _batteryLimit = new();
    private readonly Label _status = new();
    private PillButton _save = new();
    private PillButton _setDefault = new();
    private PillButton _delete = new();
    private AppConfig _config;
    private bool _refreshing;

    public ProfileManagerForm(AppConfig config, Func<AppConfig, Result<Unit>> persist)
    {
        _config = config;
        _persist = persist;

        Text = "方案管理";
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.FromArgb(245, 245, 247);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(LogicalToDeviceUnits(760), LogicalToDeviceUnits(600));
        MinimumSize = new Size(LogicalToDeviceUnits(620), LogicalToDeviceUnits(520));
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;

        BuildUi();
        RefreshList();
    }

    public AppConfig Config => _config;

    public bool Changed { get; private set; }

    private FanProfileConfig? Selected =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _config.Profiles.Count
            ? _config.Profiles[_list.SelectedIndex]
            : null;

    private string SelectedKind => _kind.SelectedIndex == 1 ? ProfileKinds.Fixed : ProfileKinds.Curve;

    private void RefreshList(string? selectId = null)
    {
        string? keep = selectId ?? Selected?.Id;
        _refreshing = true;
        try
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (FanProfileConfig profile in _config.Profiles)
            {
                _list.Items.Add(ItemText(profile));
            }

            if (_list.Items.Count > 0)
            {
                int index = keep is null ? 0 : _config.Profiles.FindIndex(p => p.Id == keep);
                _list.SelectedIndex = Math.Clamp(index, 0, _list.Items.Count - 1);
            }

            _list.EndUpdate();
        }
        finally
        {
            _refreshing = false;
        }

        UpdateInputs();
    }

    private void UpdateInputs()
    {
        FanProfileConfig? profile = Selected;
        bool hasSelection = profile is not null;

        _refreshing = true;
        try
        {
            if (profile is not null)
            {
                _name.Text = profile.Name;
                _kind.SelectedIndex = profile.Kind == ProfileKinds.Fixed ? 1 : 0;
                _rpm.Value = Math.Clamp(
                    profile.FixedRpm ?? FanLimits.MinControlRpm,
                    FanLimits.MinControlRpm,
                    FanLimits.MaxFan0Rpm);

                PowerLimitSettingsConfig power = _config.PowerLimitFor(profile);
                _pl1.Value = (decimal)Math.Clamp(power.Pl1Watts, PowerLimitRules.MinPl1, PowerLimitRules.MaxPl1);
                _pl2.Value = (decimal)Math.Clamp(power.Pl2Watts, PowerLimitRules.MinPl2, PowerLimitRules.MaxPl2);
                _seconds.Value = Math.Clamp(
                    PowerLimitRules.NearestEncodableSeconds(power.DurationSeconds),
                    PowerLimitRules.MinSeconds,
                    PowerLimitRules.MaxSeconds);
                _lock.Checked = power.Locked;

                BatteryChargeSettingsConfig battery = _config.BatteryChargeFor(profile);
                _batteryEnabled.Checked = battery.Enabled;
                _batteryLimit.Value = Math.Clamp(
                    battery.LimitPercent, BatteryChargeRules.MinPercent, BatteryChargeRules.MaxPercent);
            }

            bool fanFixed = hasSelection && SelectedKind == ProfileKinds.Fixed;
            _name.Enabled = hasSelection;
            _kind.Enabled = hasSelection;
            _rpm.Enabled = fanFixed;
            _pl1.Enabled = hasSelection;
            _pl2.Enabled = hasSelection;
            _seconds.Enabled = hasSelection;
            _lock.Enabled = hasSelection;
            _batteryEnabled.Enabled = hasSelection;
            _batteryLimit.Enabled = hasSelection && _batteryEnabled.Checked;
            _save.Enabled = hasSelection;
            _setDefault.Enabled = hasSelection;
            _delete.Enabled = hasSelection && _config.Profiles.Count > 1;
        }
        finally
        {
            _refreshing = false;
        }
    }

    private PowerLimitSettingsConfig BuildPower()
    {
        return new PowerLimitSettingsConfig
        {
            Pl1Watts = (double)_pl1.Value,
            Pl2Watts = (double)_pl2.Value,
            DurationSeconds = (int)_seconds.Value,
            Locked = _lock.Checked,
        };
    }

    private BatteryChargeSettingsConfig BuildBattery()
    {
        return new BatteryChargeSettingsConfig
        {
            Enabled = _batteryEnabled.Checked,
            LimitPercent = (int)_batteryLimit.Value,
        };
    }

    private void AddProfile()
    {
        FanProfileConfig? selected = Selected;
        string typed = _name.Text.Trim();
        string name = selected is not null && typed == selected.Name ? "新方案" : typed;
        if (name.Length == 0)
        {
            name = "新方案";
        }

        string kind = SelectedKind;
        int? rpm = kind == ProfileKinds.Fixed ? (int)_rpm.Value : null;
        Result<AppConfig> edited = ProfileEditor.Add(
            _config, name, kind, rpm, out string newId, BuildPower(), BuildBattery());
        Apply(edited, "已新建方案 " + newId, newId);
    }

    private void SaveProfile()
    {
        FanProfileConfig? selected = Selected;
        if (selected is null)
        {
            return;
        }

        string kind = SelectedKind;
        int? rpm = kind == ProfileKinds.Fixed ? (int)_rpm.Value : null;
        Result<AppConfig> edited = ProfileEditor.Update(
            _config, selected.Id, _name.Text, kind, rpm, BuildPower(), BuildBattery());
        Apply(edited, "已保存方案内容", selected.Id);
    }

    private void SetDefaultProfile()
    {
        FanProfileConfig? selected = Selected;
        if (selected is null)
        {
            return;
        }

        Result<AppConfig> edited = ProfileEditor.SetDefault(_config, selected.Id);
        Apply(edited, $"已将“{selected.Name}”设为默认（下次启动生效）", selected.Id);
    }

    private void DeleteProfile()
    {
        FanProfileConfig? selected = Selected;
        if (selected is null)
        {
            return;
        }

        DialogResult confirm = MessageBox.Show(
            this,
            $"删除方案“{selected.Name}”？该操作只影响配置，不会写硬件。",
            "方案管理",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.OK)
        {
            return;
        }

        Result<AppConfig> edited = ProfileEditor.Remove(_config, selected.Id);
        Apply(edited, "已删除方案 " + selected.Id, null);
    }

    private void Apply(Result<AppConfig> edited, string doneText, string? selectId)
    {
        if (!edited.IsOk)
        {
            ShowStatus(edited.Error!.Message, true);
            return;
        }

        Result<Unit> saved = _persist(edited.Value);
        if (!saved.IsOk)
        {
            ShowStatus("保存失败：" + saved.Error!.Message, true);
            return;
        }

        _config = edited.Value;
        Changed = true;
        ShowStatus(doneText, false);
        RefreshList(selectId);
    }

    private void ShowStatus(string text, bool error)
    {
        _status.Text = text;
        _status.ForeColor = error ? AppTheme.Bad : AppTheme.TextSecondary;
    }

    private string ItemText(FanProfileConfig profile)
    {
        string kind = profile.Kind == ProfileKinds.Fixed
            ? $"固定 {profile.FixedRpm} RPM"
            : $"曲线 {profile.Curve.Count} 点";
        PowerLimitSettingsConfig power = _config.PowerLimitFor(profile);
        BatteryChargeSettingsConfig battery = _config.BatteryChargeFor(profile);
        string batteryText = battery.Enabled ? $"电池 {battery.LimitPercent}%" : "电池关";
        string mark = profile.Id == _config.ActiveProfile ? "    ★ 默认" : string.Empty;
        return $"{profile.Name}    [{kind}]    PL {power.Pl1Watts:0.#}/{power.Pl2Watts:0.#} W · {batteryText}{mark}";
    }
}

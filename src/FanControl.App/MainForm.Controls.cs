using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly CheckBox _enableCheck = new ToggleSwitch();
    private readonly ComboBox _profiles = new();
    private readonly PillButton _manageButton = new();
    private readonly PillButton _applyAllButton = new();
    private readonly PillButton _revertAllButton = new();
    private readonly PillButton _logButton = new();
    private readonly Label _dirtyLabel = new();
    private readonly TableLayoutPanel _headerTitleBlock = new();
    private readonly FlowLayoutPanel _headerToolbar = new();

    private readonly CardPanel _curveCard = new();
    private readonly Label _curveTitle = new();
    private readonly CurveEditor _editor = new();
    private readonly Panel _fixedPanel = new();
    private readonly NumericUpDown _fixedRpm = new();
    private readonly Label _curveHint = new();

    private readonly CardPanel _powerCard = new();
    private readonly NumericUpDown _pl1 = new();
    private readonly NumericUpDown _pl2 = new();
    private readonly NumericUpDown _plSeconds = new();
    private readonly CheckBox _plLock = new ToggleSwitch();

    private readonly CardPanel _batteryCard = new();
    private readonly CheckBox _batteryEnabled = new ToggleSwitch();
    private readonly PercentSlider _batterySlider = new();
    private readonly Label _batteryPercent = new();

    private readonly CardPanel _statusBar = new();
    private readonly StatusDot _statusDot = new();
    private readonly Label _statusText = new();
    private readonly Label _statusInfo = new();
    private readonly Label _plWatchdog = new();
    private readonly PillButton _readButton = new();

    private readonly ListBox _logList = new();
    private readonly TableLayoutPanel _rightStack = new();

    private bool _updatingProfiles;
    private bool _syncingProfile;
    private bool _syncingPower;
    private bool _syncingBattery;
    private bool _powerBusy;
    private bool _applying;
    private bool _dirty;
    private bool _suppressCheckboxSync;
    private string? _lastRuntimeActive;
    private PowerLimitState? _lastReadPower;

    private FanProfileConfig? EditingProfile => _config.FindProfile(_editingProfile);

    private PowerLimitSettingsConfig EditingPower => _config.PowerLimitFor(EditingProfile);

    private BatteryChargeSettingsConfig EditingBattery => _config.BatteryChargeFor(EditingProfile);

    private void AddLog(string message)
    {
        _logList.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {message}");
        while (_logList.Items.Count > 400)
        {
            _logList.Items.RemoveAt(_logList.Items.Count - 1);
        }
    }

    private Label CardTitle(string text)
    {
        Label label = new();
        StyleCardTitle(label, text);
        return label;
    }

    private void StyleCardTitle(Label label, string text)
    {
        label.Text = text;
        label.Font = AppTheme.SectionFont();
        label.AutoSize = true;
        label.ForeColor = AppTheme.Text;
    }
}

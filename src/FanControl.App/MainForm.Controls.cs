using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private readonly Label _title = new();
    private readonly CheckBox _enableCheck = new();
    private readonly ComboBox _profiles = new();
    private readonly Button _manageButton = new();
    private readonly Button _applyAllButton = new();
    private readonly Button _revertAllButton = new();
    private readonly Label _dirtyLabel = new();

    private readonly CardPanel _statusCard = new();
    private readonly Label _statusText = new();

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
    private readonly Button _plRead = new();
    private readonly CheckBox _plLock = new();
    private readonly Label _plCurrent = new();
    private readonly Label _plState = new();
    private readonly Label _plWatchdog = new();

    private readonly CardPanel _batteryCard = new();
    private readonly CheckBox _batteryEnabled = new();
    private readonly NumericUpDown _batteryPercent = new();
    private readonly Button _batteryApply = new();
    private readonly Label _batteryState = new();

    private readonly CardPanel _logCard = new();
    private readonly ListBox _logList = new();

    private bool _updatingProfiles;
    private bool _syncingProfile;
    private bool _syncingPower;
    private bool _syncingBattery;
    private bool _powerBusy;
    private bool _applying;
    private bool _dirty;
    private bool _suppressCheckboxSync;
    private PowerLimitState? _lastReadPower;

    private void AddLog(string message)
    {
        _logList.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {message}");
        while (_logList.Items.Count > 200)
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
        label.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
        label.AutoSize = true;
        label.ForeColor = Color.FromArgb(30, 32, 38);
    }
}

using FanControl.Abstractions;

namespace FanControl.App;

/// <summary>最小状态窗口：每秒刷新温度、双转速、目标与当前方案。</summary>
internal sealed class StatusForm : Form
{
    private readonly RuntimeController _runtime;
    private readonly Label _state;
    private readonly Label _temperature;
    private readonly Label _fans;
    private readonly Label _target;
    private readonly Label _profile;
    private readonly System.Windows.Forms.Timer _timer;

    public StatusForm(RuntimeController runtime)
    {
        _runtime = runtime;

        Text = "FanControl 状态";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(380, 220);
        Font = new Font("Microsoft YaHei UI", 9F);

        Label title = new()
        {
            Text = "FanControl",
            Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold),
            Location = new Point(16, 12),
            AutoSize = true,
        };

        _state = CreateLabel(16, 52);
        _temperature = CreateLabel(16, 80);
        _fans = CreateLabel(16, 108);
        _target = CreateLabel(16, 136);
        _profile = CreateLabel(16, 164);

        Button restore = new()
        {
            Text = "恢复自动",
            Location = new Point(16, 186),
            Size = new Size(100, 26),
        };
        restore.Click += (_, _) =>
        {
            _runtime.RestoreAuto();
            RefreshValues();
        };

        Button close = new()
        {
            Text = "关闭",
            Location = new Point(280, 186),
            Size = new Size(84, 26),
        };
        close.Click += (_, _) => Hide();

        Controls.Add(title);
        Controls.Add(_state);
        Controls.Add(_temperature);
        Controls.Add(_fans);
        Controls.Add(_target);
        Controls.Add(_profile);
        Controls.Add(restore);
        Controls.Add(close);

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => RefreshValues();
        _timer.Start();
        RefreshValues();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _timer.Stop();
        base.OnFormClosing(e);
    }

    private static Label CreateLabel(int x, int y) => new()
    {
        Location = new Point(x, y),
        AutoSize = true,
        Text = "-",
    };

    private void RefreshValues()
    {
        SystemSnapshot snapshot = _runtime.Snapshot;
        _state.Text = $"状态：{snapshot.State}  {(_runtime.ActiveProfile is null ? "未控制" : "控制中")}";
        _temperature.Text = $"CPU 温度：{(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")}";
        _fans.Text = $"风扇：{(snapshot.Fan0Rpm?.ToString() ?? "-")} / {(snapshot.Fan1Rpm?.ToString() ?? "-")} RPM";
        _target.Text = $"目标：{(snapshot.TargetFan0Rpm?.ToString() ?? "-")} / {(snapshot.TargetFan1Rpm?.ToString() ?? "-")} RPM";
        _profile.Text = $"方案：{_runtime.ActiveProfile ?? "-"}    模式：{(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}";
    }
}

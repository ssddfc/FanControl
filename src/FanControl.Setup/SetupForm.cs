namespace FanControl.Setup;

internal sealed class SetupForm : Form
{
    private readonly bool _uninstall;
    private readonly string _target;
    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly CheckBox _desktop = new();
    private readonly CheckBox _autostart = new();
    private readonly Button _primary = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private bool _busy;

    public SetupForm(bool uninstall, string target)
    {
        _uninstall = uninstall;
        _target = target;

        // 手动按 DPI 缩放：AutoScaleMode=None，避免“字体放大、坐标不放大”导致的挤压。
        float scale = DeviceDpi / 96f;
        int S(int value) => (int)Math.Round(value * scale);

        Text = uninstall ? "卸载 FanControl" : "FanControl 安装程序";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(S(480), S(320));
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 9F);

        _title.Text = uninstall ? "卸载 FanControl" : "FanControl 安装程序";
        _title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        _title.AutoSize = true;
        _title.Location = new Point(S(24), S(20));

        _subtitle.Text = $"版本 {Installer.Version}";
        _subtitle.AutoSize = true;
        _subtitle.ForeColor = Color.FromArgb(110, 112, 122);
        _subtitle.Location = new Point(S(26), S(58));

        _desktop.Text = "创建桌面快捷方式";
        _desktop.Checked = true;
        _desktop.AutoSize = true;
        _desktop.Location = new Point(S(26), S(92));

        _autostart.Text = "登录时自动启动并接管风扇";
        _autostart.Checked = true;
        _autostart.AutoSize = true;
        _autostart.Location = new Point(S(26), S(120));

        _primary.Text = uninstall ? "卸载" : "安装";
        _primary.Size = new Size(S(120), S(32));
        _primary.Location = new Point(S(26), S(160));
        _primary.Click += (_, _) => OnPrimary();

        _status.Text = uninstall
            ? "卸载会恢复固件自动控制，并保留用户配置。"
            : "安装到 Program Files，需要管理员权限。";
        _status.AutoSize = false;
        _status.Size = new Size(S(420), S(56));
        _status.Location = new Point(S(26), S(204));
        _status.ForeColor = Color.FromArgb(90, 92, 100);

        _progress.Location = new Point(S(26), S(280));
        _progress.Size = new Size(S(428), S(8));
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 30;
        _progress.Visible = false;

        Controls.Add(_title);
        Controls.Add(_subtitle);
        Controls.Add(_desktop);
        Controls.Add(_autostart);
        Controls.Add(_primary);
        Controls.Add(_status);
        Controls.Add(_progress);

        if (uninstall)
        {
            _desktop.Visible = false;
            _autostart.Visible = false;
        }

        Shown += (_, _) =>
        {
            if (_uninstall)
            {
                DialogResult answer = MessageBox.Show(
                    $"确定卸载 FanControl？\n\n将删除 {_target}、计划任务和快捷方式，恢复固件自动。\n用户配置与日志会保留。",
                    "卸载 FanControl", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes)
                {
                    Close();
                    return;
                }

                BeginWork();
            }
        };
    }

    private void ScheduleSelfDelete()
    {
        string? self = Environment.ProcessPath;
        if (self is null || !Path.GetFileName(self).StartsWith("FanControlUninstall-", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & del /f /q \"{self}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            });
        }
        catch
        {
            // 临时文件删不掉不影响卸载
        }
    }

    private void OnPrimary()
    {
        if (_busy)
        {
            return;
        }

        if (_primary.Text == "关闭")
        {
            Close();
            return;
        }

        BeginWork();
    }

    private async void BeginWork()
    {
        _busy = true;
        _primary.Enabled = false;
        _desktop.Enabled = false;
        _autostart.Enabled = false;
        _progress.Visible = true;
        Progress<string> progress = new(message => _status.Text = message);

        try
        {
            IReadOnlyList<string> warnings = await Task.Run(() =>
            {
                if (_uninstall)
                {
                    Installer.Uninstall(_target, message => ((IProgress<string>)progress).Report(message));
                    return (IReadOnlyList<string>)Array.Empty<string>();
                }

                return Installer.Install(_target, _desktop.Checked, _autostart.Checked,
                    message => ((IProgress<string>)progress).Report(message));
            });

            _status.Text = _uninstall ? "卸载完成。" : "安装完成，可从桌面或开始菜单启动。";
            _primary.Text = "关闭";

            if (warnings.Count > 0)
            {
                // 缺驱动时风扇控制起不来，安装最后一步就明确告知，不留“静默 Stopped”。
                MessageBox.Show(
                    this,
                    string.Join(Environment.NewLine + Environment.NewLine, warnings),
                    "FanControl 安装提示",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            if (_uninstall)
            {
                ScheduleSelfDelete();
            }
        }
        catch (Exception ex)
        {
            _status.Text = "失败：" + ex.Message;
            _primary.Text = "关闭";
        }
        finally
        {
            _busy = false;
            _primary.Enabled = true;
            _progress.Visible = false;
        }
    }
}

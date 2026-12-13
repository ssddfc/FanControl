using FanControl.Drivers.Logging;
using System.Text.RegularExpressions;
using FanControl.Abstractions;
using FanControl.Engine;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void RefreshLive()
    {
        SystemSnapshot snapshot = _runtime.Snapshot;
        string state = snapshot.State.ToString();
        string profile = _runtime.ActiveProfile is { } activeId
            ? _config.Profiles.FirstOrDefault(p => p.Id == activeId)?.Name ?? activeId
            : "未控制";

        // 托盘/其它入口切换了方案时同步编辑器（有草稿时不覆盖）。
        if (!_dirty
            && !_applying
            && !_powerBusy
            && _runtime.ActiveProfile is { } activeProfile
            && activeProfile != _editingProfile)
        {
            _editingProfile = activeProfile;
            RefreshProfileCombo();
            LoadProfileIntoEditor(activeProfile);
            LoadPlFieldsFromConfig();
            UpdateDirtyUi();
            AddLog("已同步运行中的方案：" + CurrentProfileName());
        }

        _statusText.Text =
            $"状态：{state}{FailureSuffix(snapshot)}\n" +
            $"方案：{profile}\n" +
            $"CPU：{(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")}\n" +
            $"风扇：{(snapshot.Fan0Rpm?.ToString() ?? "-")} / {(snapshot.Fan1Rpm?.ToString() ?? "-")} RPM\n" +
            $"目标：{(snapshot.TargetFan0Rpm?.ToString() ?? "-")} / {(snapshot.TargetFan1Rpm?.ToString() ?? "-")} RPM\n" +
            $"EC 模式：{(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}";

        if (snapshot.CpuCelsius is { } celsius)
        {
            _editor.SetLive(celsius, snapshot.TargetFan0Rpm);
        }

        SyncEnableCheckboxIfIdle();

        if (state != _lastLoggedState && _lastLoggedState.Length > 0)
        {
            AddLog($"状态变为 {state}：{snapshot.Message ?? "无消息"}");
        }

        _lastLoggedState = state;

        if (snapshot.Message is not null && state is "Degraded" or "SafeMode")
        {
            AddLog(snapshot.Message);
        }

        RefreshPowerLabels();
    }

    /// <summary>引擎没跑起来时把原因贴在状态行（P-16），否则界面只有“Stopped”。</summary>
    private static string FailureSuffix(SystemSnapshot snapshot)
    {
        if (snapshot.State == EngineState.Monitoring || string.IsNullOrWhiteSpace(snapshot.Message))
        {
            return string.Empty;
        }

        string message = snapshot.Message!;
        if (message.Length > 42)
        {
            message = message[..41] + "…";
        }

        return "，" + message;
    }

    /// <summary>把当天文件日志的末尾读进日志卡，重启后仍能看到历史。</summary>
    private void LoadLogHistory()
    {
        try
        {
            string? file = Directory.EnumerateFiles(FileLog.DirectoryName, "fancontrol-*.log")
                .OrderByDescending(File.GetLastWriteTime)
                .FirstOrDefault();
            if (file is null)
            {
                return;
            }

            string[] lines = File.ReadLines(file).TakeLast(80).ToArray();
            Regex pattern = new(@"^(\d{2}:\d{2}:\d{2})\.\d+\s+\w+\s+(\S+)\s+(.*)$");

            for (int i = lines.Length - 1; i >= 0; i--)
            {
                Match match = pattern.Match(lines[i]);
                if (!match.Success || match.Groups[2].Value == "config")
                {
                    continue;
                }

                string message = match.Groups[3].Value;
                if (message.Length > 90)
                {
                    message = message.Substring(0, 90) + "…";
                }

                _logList.Items.Insert(0, $"{match.Groups[1].Value}  {message}");
                if (_logList.Items.Count >= 200)
                {
                    break;
                }
            }
        }
        catch
        {
            // 历史日志失败不影响界面
        }
    }

    private void RefreshPowerLabels()
    {
        PowerLimitWatchdogStatus pl = _runtime.PowerLimitStatus;
        string when = pl.CheckedAt is { } at ? at.ToString("HH:mm:ss") : "-";

        _plState.Visible = _plState.Text.Length > 0;
        _plWatchdog.Text = pl.Enabled
            ? $"看门狗：锁定 · 重写 {pl.RewriteCount} · 漂移 {pl.DriftCount}{Environment.NewLine}最近 {when}"
            : $"看门狗：{pl.Message ?? "未锁定"}";

        if (pl.Pl1Watts is { } pl1 && pl.Pl2Watts is { } pl2)
        {
            string duration = pl.DurationSeconds is { } seconds ? $"{seconds:0.#} s" : "-";
            _plCurrent.Text = $"当前：PL1 {pl1:0.#} W / PL2 {pl2:0.#} W / {duration}（{when} 检查）";
        }
    }
}

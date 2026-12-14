using FanControl.Drivers.Logging;
using FanControl.App.Ui;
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
            ? _config.FindProfile(activeId)?.Name ?? activeId
            : "未控制";

        // 托盘/其它入口切换了方案时同步编辑器与字段（有草稿时不覆盖）；
        // 只在运行中的方案真的变了才同步，避免把用户在右上角选择的编辑对象改回去。
        string? runtimeActive = _runtime.ActiveProfile;
        bool runtimeChanged = runtimeActive != _lastRuntimeActive;
        _lastRuntimeActive = runtimeActive;
        if (runtimeChanged
            && !_dirty
            && !_applying
            && !_powerBusy
            && runtimeActive is { } activeProfile
            && activeProfile != _editingProfile)
        {
            _editingProfile = activeProfile;
            RefreshProfileCombo();
            LoadProfileIntoEditor(activeProfile);
            LoadPlFieldsFromConfig();
            LoadBatteryFieldsFromConfig();
            UpdateDirtyUi();
            UpdateInteractive();
            AddLog("已同步运行中的方案：" + CurrentProfileName());
        }

        _statusDot.DotColor = AppTheme.StateColor(snapshot.State);
        _statusText.Text =
            $"{StateLabel(snapshot.State)}{FailureSuffix(snapshot)} · {profile} · " +
            $"CPU {(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")} · " +
            $"风扇 {(snapshot.Fan0Rpm?.ToString() ?? "-")} / {(snapshot.Fan1Rpm?.ToString() ?? "-")} RPM · " +
            $"目标 {(snapshot.TargetFan0Rpm?.ToString() ?? "-")} / {(snapshot.TargetFan1Rpm?.ToString() ?? "-")} · " +
            $"EC {(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}";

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

    private static string StateLabel(EngineState state) => state switch
    {
        EngineState.Monitoring => "运行中",
        EngineState.Degraded => "降级",
        EngineState.SafeMode => "安全模式",
        _ => "未运行",
    };

    /// <summary>引擎没跑起来时把原因贴在状态行（P-16），否则界面只有“Stopped”。</summary>
    private static string FailureSuffix(SystemSnapshot snapshot)
    {
        if (snapshot.State == EngineState.Monitoring || string.IsNullOrWhiteSpace(snapshot.Message))
        {
            return string.Empty;
        }

        string message = snapshot.Message!;
        if (message is "未启动" or "未控制" or "已停止")
        {
            return string.Empty;
        }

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

        _plWatchdog.Text = pl.Enabled
            ? $"看门狗：锁定 · 重写 {pl.RewriteCount} · 漂移 {pl.DriftCount} · {when}"
            : $"看门狗：{pl.Message ?? "未锁定"}";
    }
}

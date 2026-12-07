# Changelog

## [Unreleased]

### Added

- 卡片化主窗口：状态、可交互风扇曲线（加点/拖动/右键删点/悬停坐标/90°C 温度墙/实时工作点动画）、PL 读取与应用、运行日志卡片。
- 「启用风扇控制」开关与方案下拉；编辑曲线先放内存，点「应用」才写配置并热更新。
- 单实例唤起：重复启动通过命名事件弹出已运行主窗口。
- P0 稳定性：激活方案落盘、休眠唤醒重放、全局异常兜底、按天文件日志（14 天清理）。

### Fixed

- 窄屏改为自适应高度 + 滚动，卡片设最小高度，曲线卡不再被压扁。

## [0.1.0] - 2026-12-08

### Added

- 应用图标 `src/FanControl.App/app.ico`（蓝底白色风扇，7 种尺寸），嵌入 exe 并用于托盘；`FanControl.exe --create-shortcut` 与 `tools/create-shortcut.ps1` 创建桌面快捷方式。
- PawnIO 自写 EC 模块源码 `src/PawnIoModules/MechrevoPTLEC.p`（仅 0x68/0x6C）与集成文档 `docs/PAWNIO-MODULE.md`（编译、签名、上游提交、接入步骤）。
- 发布脚本 `build/publish.ps1`：单文件产出 `FanControl.exe` / `fanctl.exe`；`fanctl --version` 输出版本 + 提交哈希。
- 状态窗口：托盘双击打开，每秒刷新状态/温度/双转速/目标/方案/EC 模式，可一键恢复自动。

### Changed

- 文件拆分：`EcController.cs` 335→259（新增 partial `EcController.Rpm.cs`）、`AcousticTests.cs` 326→156（新增 partial `AcousticTests.Pulse.cs`），全仓库单文件 ≤300 行。
- 新增 `FanControl.Host.FanRuntime`，CLI 与托盘共用唯一硬件组装入口；配置→曲线/调参收敛到 `ConfigExtensions`。
- 错误码收敛到 `ErrorCodes`（34 处引用），新增架构测试（程序集引用、UI 依赖、错误码唯一性）。
- CLI 重构：`Program.cs` 852→56 行，命令拆到 `Commands/TelemetryCommands.cs`、`WriteCommands.cs`、`LoadTestCommand.cs`、`MicCommand.cs`；参数解析移到 `CliOptions`，`--out` 落盘移到 `CliReporter`。命令名、参数、输出与退出码不变。
- 控制策略：EMA α 0.3→0.2、目标死区 150 RPM、控制下限 1000 RPM；脉冲测试最大上升 392→272、回落 1021→626、脉冲 2→0。

### Added

- 常驻托盘：`FanControl.App`（WinForms，`requireAdministrator`），启动先起 Engine 再建托盘；菜单支持方案切换、恢复自动、开机自启、打开配置、退出；`--selftest` 无界面自检；`startup.log` 记录启动阶段。
- 开机自启：计划任务 `FanControl`（ONLOGON + Highest），`--install-autostart` / `--remove-autostart`。
- `fanctl curve show|set`：自定义温度→转速曲线（校验后写入配置，`apply --profile` 生效）。
- PL 功耗墙：`PowerLimitRules`（校验/量化）、`PowerLimitMsr`（MSR 0x610 编解码）、`MsrPowerLimit`、`fanctl pl show|set`；实机读出 38/45/8 并回读一致。
- `fanctl apply`：按配置方案跑闭环控制（`--profile`/`--duration`/`--yes`），`ControlTuning` 承载下限/上限/限速/死区。
- 配置持久化：`AppConfig`（schemaVersion/方案/控制参数）、`JsonConfigStore`（原子写、损坏备份回退）、`fanctl config show|path|reset`；4 个配置测试。
- 音频采集（winmm，16-bit PCM）与 `fanctl mic`（设备列表/电平 dBFS）。
- `fanctl stall`：逐档降速找最低不停转速；`fanctl pulse`：瞬时负载下检测转速脉冲。
- **闭环控制**：`ControlEngine` 支持曲线模式（温度 EMA 0.3 → 曲线 → 峰值限幅 → 800 RPM/s 限速 → `D7/D8`），写入失败立即 `D5/10` + SafeMode；`fanctl control` 实机验证。
- `FanLimits`（7163/6933 RPM 硬上限）、`FanCurve`（插值 + 校验）、`FanRampLimiter`（800 RPM/s 限速），6 个策略测试。
- `fanctl target`：按硬上限限幅后下发 `D7/D8`，实机验证不超峰。
- `fanctl loadtest`：满核负载 + 自动模式监测（RAPL 功耗、温度、双转速、PL1/PL2），输出 CSV 与峰值摘要。
- `MsrTelemetry`：RAPL 功耗、CPU 温度、PL1/PL2 只读遥测。
- 仓库骨架：`Domain` / `Abstractions` / `Drivers` / `Engine` / `Cli` / `Tests`，构建与测试脚本、S0–S3 分级文档体系。
- PawnIO 客户端（设备打开、模块加载、按函数名执行）与内嵌 `IntelMSR.bin`、`LpcIO.bin`（LGPL-2.1）。
- inpoutx64 后端与共用 `NativeIo`；`IPortIo` / `IClock` 抽象。
- `EcController`：初始化（含残留 OBF 清理）、`E7/11` 读模式、`D5/16–19` 读转速、`D6` 直接 PWM、`D7/D8` 目标 RPM、`D5/10` 恢复自动、`ReadRpmBytes`。
- `ControlEngine`：1 Hz 只读监控、不可变快照、3 次失败降级 / 10 次安全模式。
- `fanctl`：`doctor`、`write-test`、`auto`、`sweep`、`rpm-test`（后两者用于标定）。
- 自定义测试运行器（中文断言、`artifacts/test-logs/*`、`failures/*.log`）；26 个软件测试。

### Fixed

- **转速检测反转**：本机 EC 直接返回 RPM（1:1），旧的 `2156250/count` 公式把“越快”算成“越慢”。
  已改为直接取值，并用 `D7` 目标 4000 → 读回 3930 验证；修正后待机读数 ≈2695/2591 RPM。

### Findings

- PawnIO 官方模块端口白名单不含 EC 所需的 0x68/0x6C（实机 `ioctl_pio_inb(0x6C)` → Win32=5）。
- PawnIO 仅管理员可访问；EC 端口改走 inpoutx64（ADR-006）。
- `IntelMSR` 写白名单包含 `MSR_PKG_POWER_LIMIT(0x610)`，PL 控制可用。
- `D6` 写入生效：raw 30/90/150/193 → 1480/4000/5850/6900 RPM；`D5/10` 可恢复自动。
- `D7/D8` 闭环生效：目标 4000 RPM → 读回 3930。

### Verified

- EC 初始化成功，模式 `0x03`，待机 ≈2600–2700 RPM。
- 写入 → 读回 → 恢复自动的完整链路在真机通过，探针退出码 0。
- 自动控制负载测试（16 线程 120 s）：PL1 38 W / PL2 45 W，峰值 50.6 W，末 30 s 均值 37.9 W；最高温度 88 °C；最高转速 7163 RPM。
- 峰值限幅验证：请求 9000 RPM → 限幅 7163/6933 → 实测峰值 7139/6911，未超限；`D5/10` 恢复自动。
- 闭环实机：20 s 内目标 5333→4100 RPM，实测跟随 ±200–500 RPM，停止后恢复自动。

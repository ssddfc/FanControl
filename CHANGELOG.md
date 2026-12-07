# Changelog

## [0.1.0-dev] - 2026-12-08

### Added

- 仓库骨架：`FanControl.Domain` / `Abstractions` / `Drivers` / `Tests`，以及 `tools/PawnIoProbe`。
- PawnIO 客户端：设备打开、模块加载、按函数名执行（`ioctl_read_msr`、`ioctl_pio_inb/outb`）。
- 内嵌 PawnIO.Modules 0.2.12 的 `IntelMSR.bin`、`LpcIO.bin`（LGPL-2.1，附 COPYING）。
- 自定义测试运行器：控制台摘要、`artifacts/test-logs/*/run.log`、失败堆栈落盘、退出码约定。
- 首个硬件自检工具与 10 个纯逻辑测试。
- 文档体系（S0–S3 分级）：HARDWARE、SAFETY、PITFALLS、OBSERVABILITY、ARCHITECTURE、DECISIONS、TESTING、DEVELOPMENT、ROADMAP，以及 AGENTS/STATUS/README。

### Findings

- PawnIO 官方模块的端口白名单**不包含** EC 所需的 0x68/0x6C（`LpcIO.p`、`LpcACPIEC.p` 源码核实）。
- 实机（2026-12-08，管理员）：PawnIO `select_slot(0)` 成功，`ioctl_pio_inb(0x6C)` 返回 **Win32=5**；`IntelMSR` 读 MSR 正常（CPU 52–54 °C）。
- inpoutx64 提权下可读 `0x6C=0x00`、`0x68=0x04`，作为 EC 端口通道。
- `IntelMSR` 的写白名单包含 `MSR_PKG_POWER_LIMIT(0x610)`，PL 控制可用。
- PawnIO 设备仅管理员可访问，主程序提权形态待定（ADR-005）。
- EC 端口方案定为混合后端（ADR-006）：MSR→PawnIO，EC→inpoutx64。

### Added

- `InpOutClient`（inpoutx64 后端）与共用 `NativeIo` P/Invoke。

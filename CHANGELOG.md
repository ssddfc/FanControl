# Changelog

## [0.1.0-dev] - 2026-12-08

### Added

- 仓库骨架：`FanControl.Domain` / `Abstractions` / `Drivers` / `Tests`，以及 `tools/PawnIoProbe`。
- PawnIO 客户端：设备打开、模块加载、按函数名执行（`ioctl_read_msr`、`ioctl_pio_inb/outb`）。
- 内嵌 PawnIO.Modules 0.2.12 的 `IntelMSR.bin`、`LpcIO.bin`（LGPL-2.1）。
- 自定义测试运行器：控制台摘要、`artifacts/test-logs/*/run.log`、失败堆栈落盘、退出码约定。
- 首个硬件自检工具与 10 个纯逻辑测试。

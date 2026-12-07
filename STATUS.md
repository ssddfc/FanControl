# STATUS

更新时间：2026-12-08 04:32
阶段：**P0 工程底座（进行中）**

## 已完成

- .NET 10 SDK 10.0.404：用户级安装于 `%LOCALAPPDATA%\Microsoft\dotnet`（机器 PATH 里的 dotnet 无 SDK）。
- 仓库骨架：`Domain` / `Abstractions` / `Drivers` / `Tests` / `tools/PawnIoProbe`，构建 0 警告 0 错误。
- PawnIO 客户端：打开 `\\?\GLOBALROOT\Device\PawnIO`、加载模块、按函数名执行。
- 内嵌官方签名模块 `IntelMSR.bin`、`LpcIO.bin`（PawnIO.Modules 0.2.12，LGPL-2.1）。
- 自定义测试运行器：`artifacts/test-logs/<时间戳>/run.log`、`failures/*.log`、退出码 0/1/2。
- 软件测试 **10 个全过**；硬件测试 2 个待 PawnIO。

## 阻塞

- **PawnIO 未安装**：上一次 UAC 被取消。
  执行 `tools\install-pawnio.cmd` → 点“是” → Install，然后 `tools\run-probe.cmd`。

## 下一步（按顺序）

1. 装 PawnIO，跑 `tools\run-probe.cmd`，确认能读 MSR 0x1B1/0x1A2 与端口 0x6C。
2. 把实测结果与“非提权访问是否失败”写进 `docs/HARDWARE.md`。
3. 建 Engine：1 Hz 只读监控循环（温度 + 转速），发布不可变快照。
4. 用 `fanctl doctor` 取代临时 probe。
5. 补 `SAFETY` / `PITFALLS` / `OBSERVABILITY` 文档。

## 已知问题

- `dotnet` 不在 PATH（机器 PATH 里的是无 SDK 的宿主），统一用 `build\verify.ps1`。
- PawnIO 只允许管理员访问 → 后续要定主程序形态：提权运行，还是“SYSTEM 服务 + 普通 UI”。

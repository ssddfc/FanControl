# STATUS

更新时间：2026-12-08 04:45
阶段：**P0 工程底座（进行中）**

## 已完成

- .NET 10 SDK 10.0.404（用户级：`%LOCALAPPDATA%\Microsoft\dotnet`）。
- 5 个项目骨架（Domain / Abstractions / Drivers / Tests / tools.PawnIoProbe），构建 0 警告 0 错误。
- PawnIO 客户端：打开 `\\?\GLOBALROOT\Device\PawnIO`、加载模块、执行函数。
- 内嵌官方签名模块 `IntelMSR.bin`、`LpcIO.bin`（PawnIO.Modules 0.2.12，LGPL-2.1）。
- 测试运行器 + 10 个软件测试全过；2 个硬件测试待驱动。
- 文档 11 份：AGENTS、STATUS、README、CHANGELOG、HARDWARE、SAFETY、PITFALLS、OBSERVABILITY、ARCHITECTURE、DECISIONS、TESTING、DEVELOPMENT、ROADMAP。
- 首次提交 `890dad2`。

## 重大发现（阻塞风扇控制）

**PawnIO 官方模块无法访问 EC 的 0x68/0x6C。**
`LpcIO.p` 的端口白名单只含 Super I/O 端口与其 BAR；`LpcACPIEC.p` 硬编码 0x62/0x66。
→ MSR（PL/温度）可用 PawnIO；**风扇控制需要另选端口访问方案**。
证据与选项：`docs/HARDWARE.md` §2.3、`docs/DECISIONS.md` ADR-006。

## 待用户决定

1. EC 端口方案：A 自写模块求签名 / B inpoutx64 实测 / C 回退 WinRing0 / D 混合。
2. 提权形态（ADR-005）：主程序提权 vs 服务 + UI。

## 下一步（按顺序）

1. 装 PawnIO（`tools\install-pawnio.cmd`），跑 `tools\run-probe.cmd`，确认 MSR 与端口访问的真实返回码。
2. 按 ADR-006 选定 EC 方案，写进 `DECISIONS.md`。
3. 建 Engine：1 Hz 只读监控 + 快照。
4. 用 `fanctl doctor` 替代临时 probe。
5. 补 `fanctl` 与 Engine 的测试。

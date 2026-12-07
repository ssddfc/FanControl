# AGENTS.md — FanControl

> 每次任务先读本文件，再读 `STATUS.md`。改硬件相关代码前必读 `docs/HARDWARE.md` 与 `docs/SAFETY.md`。

## 这个项目是什么

Windows 笔记本（MECHREVO 星耀14 / P916F-PTL，Intel PTL）的**风扇调速 + PL 功耗墙**工具。
驱动层用 **PawnIO**（签名驱动 + 官方签名模块），**不用 WinRing0**。
旧项目 `Documents\PLControl` 只作参考，不复制其代码。

## 当前状态

见 `STATUS.md`：做到哪个阶段、下一步三件事、已知阻塞。任务结束时更新它。

## 常用命令

| 目的 | 命令 |
|---|---|
| 构建 + 跑全部软件测试 | `.\build\verify.ps1` |
| 同上 + 硬件测试 | `.\build\verify.ps1 --hardware`（需先装 PawnIO） |
| 安装 PawnIO | `tools\install-pawnio.cmd`（会弹 UAC，请点“是”） |
| 硬件自检 | `tools\run-probe.cmd`（自动请求管理员） |
| 只读诊断（替代探针） | `tools\doctor.cmd`（`fanctl doctor`，自动请求管理员） |
| 测试日志 | `artifacts\test-logs\<时间戳>\run.log` 与 `failures\` |

本机 `dotnet` 命令指向 `C:\Program Files\dotnet`（只有运行时、没有 SDK）。
**不要直接敲 `dotnet`**，用 `build\verify.ps1`，它会把 SDK 路径找出来。

## 目录

| 路径 | 职责 |
|---|---|
| `src/FanControl.Domain` | 纯算法：曲线、温度换算、RPM、限幅。零 I/O |
| `src/FanControl.Abstractions` | 接口、`Result<T>`、`AppError`、错误码契约 |
| `src/FanControl.Drivers` | PawnIO / EC / MSR / 配置 / 日志落盘 |
| `src/FanControl.Engine` | 控制循环、安全策略、看门狗（待建） |
| `src/FanControl.ViewModels` | 页面 VM（待建） |
| `src/FanControl.App` | WinForms 界面 + 组合根（待建） |
| `src/FanControl.Cli` | `fanctl` 诊断命令（待建） |
| `tests/FanControl.Tests` | 自定义测试运行器 + 用例 |
| `tools/PawnIoProbe` | 第一个测试：PawnIO 硬件自检 |
| `docs/` | 安全、硬件、坑、架构、可观测性文档 |

## 10 条不变量（违反即 bug）

1. 硬件写入只允许由 Engine 经 `IFanController` 发起；Drivers 只提供能力。
2. 任何硬件异常 → 先尝试恢复 EC 自动控制，再降级；不允许停在低转速。
3. 测试默认不碰硬件；硬件用例必须 `--hardware` 且用例带 `RequiresHardware`。
4. 单文件 ≤300 行，单方法 ≤60 行，一个类型一个文件。
5. `Domain` 不引用 Windows API、不读文件、不联网、不依赖时钟。
6. 可预期失败返回 `Result`，不抛异常；异常只用于程序缺陷。
7. 日志器不得抛异常；S0/S1 事件必须带错误码。
8. 不新增 NuGet 依赖；模块二进制放 `Modules/` 并注明来源与许可证。
9. 魔数必须命名，并注释来源文档锚点（如 `docs/HARDWARE.md#d5-10`）。
10. 改行为必须同时改测试与 `CHANGELOG.md`。

## 任务收尾：三问（每次改动必须回答）

每次改动结束，在回复末尾固定回答三项，缺一不可：

1. **版本管理**：是否已提交？给出提交哈希与信息；是否打 tag；工作区是否干净。
2. **文件管理**：新增/修改/删除了哪些文件；是否放在正确目录；是否留下临时文件或产物。
3. **记录管理**：`STATUS.md` / `CHANGELOG.md` / `DECISIONS.md` / `PITFALLS.md` 是否更新；
   测试日志在哪；错误码是否同步到 `OBSERVABILITY.md`。

规则：

- **重要变更**（涉及硬件写入、安全策略、驱动、架构、公开接口）→ 三项展开写，给证据。
- **其余变更** → 每项一句话，简略回答。
- 做过的写“已做 + 证据”；没做的写“**未做** + 原因”，不允许含糊带过。

## 文档地图（按需读，不必全读）

| 文档 | 什么时候读 |
|---|---|
| `docs/HARDWARE.md` | 涉及 EC/MSR/PawnIO 协议 |
| `docs/SAFETY.md` | 任何写硬件的改动 |
| `docs/PITFALLS.md` | 排查异常、接新驱动 |
| `docs/ARCHITECTURE.md` | 改结构、加项目 |
| `docs/OBSERVABILITY.md` | 加日志/错误码 |
| `docs/TESTING.md` | 写测试、硬件验收 |
| `docs/DEVELOPMENT.md` | 环境、构建、git |
| `docs/DECISIONS.md` | 想知道“为什么这么定” |
| `docs/ROADMAP.md` | 判断当前优先级 |

## 已知陷阱

- PawnIO 设备只允许管理员访问；非提权打开返回 Win32=5（FC-5002）。
- 一个 PawnIO 句柄只承载一个模块；换模块必须重新 `Open`。
- 模块必须 PawnIO 官方签名，自编译的 `.bin` 会被驱动拒绝。
- `\\.\GLOBALROOT\Device\PawnIO` 路径不能写成 `\\.\PawnIO`。
- **PawnIO 的 `LpcIO`/`LpcACPIEC` 端口白名单不含 0x68/0x6C**，风扇控制不能直接走 PawnIO（PITFALLS P-05，决策见 ADR-006）。
- `.ps1` 必须 ASCII 或带 BOM，否则 Windows PowerShell 5.1 解析报错（P-02）。

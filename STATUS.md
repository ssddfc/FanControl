# STATUS

更新时间：2026-12-08 04:52
阶段：**P0 工程底座（进行中）**

## 已完成

- .NET 10 SDK 10.0.404（用户级）。
- 5 个项目骨架，构建 0 警告 0 错误；测试运行器 + 10 个软件用例全过。
- **PawnIO 2.2.0.0 已安装并实机验证**：
  - 提权可打开设备；`IntelMSR` 读 MSR 成功（TjMax=100，CPU 52–54 °C）；
  - `LpcIO` 访问 0x6C 返回 **Win32=5**（端口白名单不含 EC 口）。
- **inpoutx64 已实机验证**：提权下读 `0x6C=0x00`、`0x68=0x04`。
- EC 端口方案已定（ADR-006）：**MSR 走 PawnIO，EC 端口走 inpoutx64**。
- 文档 13 份（AGENTS/STATUS/README/CHANGELOG + docs 9 份），S0–S3 分级。

## 下一步（按顺序）

1. 抽 `IPortIo` 接口 + `InpOutPortIo` 实现，把 EC 协议层写成可单测的 `EcController`（握手、读模式、读 RPM、恢复自动）。
2. 用假端口（模拟寄存器状态机）写握手/RPM/超时测试。
3. 实机只读验证：`E7/11` 读模式、`D5/16–19` 读双风扇 RPM。
4. 建 Engine：1 Hz 只读监控 + 快照。
5. `fanctl doctor` 取代临时 probe。

## 待办/风险

- 提权形态（ADR-005）仍未定：主程序提权 vs 服务 + UI。
- inpoutx64 属旧式驱动，长期要用自写 PawnIO 模块替换（ROADMAP）。
- 硬件测试必须在**管理员终端**运行（测试运行器本身不提权）。

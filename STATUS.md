# STATUS

更新时间：2026-12-08 04:57
阶段：**P1 只读监控（完成）→ P2 风扇控制（下一步）**

## 已完成

- .NET 10 SDK 10.0.404（用户级）；7 个项目（Domain/Abstractions/Drivers/Engine/Cli/Tests + 工具）。
- **26 个软件测试全过**，3 个硬件用例默认跳过；构建 0 警告 0 错误。
- 驱动双通道：PawnIO 2.2.0.0 读 MSR；inpoutx64 读写 EC 端口（PawnIO 访问 EC 为已知限制）。
- EC 协议层 `EcController`：初始化、读模式、读双转速、直接 PWM、恢复自动。
- **`ControlEngine`**：1 Hz 只读循环，发布不可变 `SystemSnapshot`；连续 3 次失败降级、10 次进入安全模式。
- **`fanctl doctor`** 实机通过（管理员）：
  ```
  状态      Monitoring
  CPU 温度  51.0 °C
  风扇 0    615 RPM
  风扇 1    658 RPM
  EC 模式   0x03
  ```
- 文档 13 份，S0–S3 分级。

## 下一步（P2）

1. 曲线求值（Domain）+ 迟滞/限幅/斜率限制的纯函数与黄金测试。
2. `ApplyPlan`：计算目标 raw → 写入 → 回读校验 → 失败重试一次 → 恢复自动。
3. 手动模式与“恢复自动”按钮；安全策略接入 Engine。
4. `fanctl apply --dry-run` / `fanctl auto` 诊断命令。

## 风险/待办

- 提权形态（ADR-005）未定；当前所有硬件操作要求管理员。
- inpoutx64 旧驱动，长期换自写 PawnIO 模块。
- 未打 `v0.1.0` tag（等 P2 首个可控速版本）。

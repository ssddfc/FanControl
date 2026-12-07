# ROADMAP

> 重要级：S2。最后核对：2026-12-08 · v0.1.0-dev

## 阶段总览

| 阶段 | 内容 | 状态 |
|---|---|---|
| **P0** | 工程底座：仓库、构建、日志、错误模型、测试、文档、驱动探测 | ✅ 完成 |
| **P1** | 只读监控：温度、转速、模式读取；1 Hz 快照；`fanctl doctor` | ✅ 完成 |
| **P2** | 风扇控制：曲线/手动/恢复自动/安全策略 | 🟡 进行中 |
| **P3** | PL 功耗墙：MSR 读写、漂移看门狗、自启 | ⬜ |
| **P4** | UI：模式页、曲线编辑、状态面板、托盘 | ⬜ |
| **P5** | 发布：单文件、图标、版本、安装说明 | ⬜ |

## P0 明细

- [x] .NET 10 SDK（用户级）
- [x] 解决方案与 5 个项目骨架
- [x] `Result<T>` / `AppError` / 错误码
- [x] PawnIO 客户端 + 内嵌模块
- [x] 自定义测试运行器（带日志）
- [x] 第一个测试：`tools/PawnIoProbe`
- [x] 文档：AGENTS / STATUS / HARDWARE / SAFETY / PITFALLS / OBSERVABILITY / ARCHITECTURE / DECISIONS / TESTING / DEVELOPMENT
- [x] 装 PawnIO 并完成硬件实测
- [x] 确定 EC 端口访问方案（ADR-006：混合后端）
- [x] EC 协议层 `EcController` + 假端口测试 + 实机只读验证

## P1 验收

- `fanctl doctor` 能打印：驱动状态、CPU 温度、双风扇 RPM、EC 模式
- 数值与旧版/HWiNFO 一致（±10%）
- 连续 10 分钟无异常日志

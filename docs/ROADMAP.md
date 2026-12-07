# ROADMAP

> 重要级：S2。最后核对：2026-12-08 · v0.1.0-dev

## 阶段总览

| 阶段 | 内容 | 状态 |
|---|---|---|
| **P0** | 工程底座：仓库、构建、日志、错误模型、测试、文档、驱动探测 | ✅ 完成 |
| **P1** | 只读监控：温度、转速、模式读取；1 Hz 快照；`fanctl doctor` | ✅ 完成 |
| **P2** | 风扇控制：曲线/手动/恢复自动/安全策略 | ✅ 完成（含固定转速方案） |
| **P3** | PL 功耗墙：MSR 读写、漂移看门狗、自启 | 🟡 看门狗软件完成，待真机验收 |
| **P4** | UI：模式页、曲线编辑、状态面板、托盘 | 🟡 主界面完成；宽屏与方案管理待人工验收 |
| **P5** | 发布：单文件、图标、版本、安装说明 | 🟡 脚本已就绪，待 v0.2.0 定版 |

> 注意：STATUS.md 里的“P1”指 2026-12-08 这一轮功能收尾（方案管理、固定转速、PL 看门狗、UI 排版），与本表的阶段编号不是同一套序号。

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

## 当前迭代（STATUS 的 P1 收尾，2026-12-08）

- [x] 方案管理：新建/重命名/删除/设默认（`ProfileEditor` + UI 对话框 + `fanctl profile`）
- [x] 固定转速方案 `kind: fixed`（配置 / Engine / UI / CLI）
- [x] PL 漂移看门狗（10 s、0.5 W、失败与连续改回上限、锁定落盘、启动恢复）
- [x] UI 排版：PL 字段标签在上、窄宽提示省略号、PL 读写移出 UI 线程
- [ ] 真机验收：PL 锁定 10 分钟、宽屏两栏、开机自启
- [ ] v0.2.0 定版与发布包

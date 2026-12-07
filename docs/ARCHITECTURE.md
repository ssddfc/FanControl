# ARCHITECTURE — 分层与数据流

> 重要级：S1（改结构、加模块前必读）
> 最后核对：2026-12-08 · v0.1.0-dev

## 1. 分层

```
UI (WinForms)
 │  只绑定属性、触发命令
 ▼
ViewModels               ← 只引用 Abstractions
 │
 ▼
Abstractions（接口 / DTO / Result / AppError / 日志契约）
 ▲
 │ 实现
Drivers（PawnIO / EC / MSR / 配置 / 文件日志）
```

控制循环（Engine）**不放在 ViewModel**：它在自己的线程里 7×24 运行，UI 关闭也继续；
VM 只订阅 Engine 发布的不可变快照。

## 2. 项目与依赖方向

| 项目 | 引用 | 状态 |
|---|---|---|
| `FanControl.Domain` | 无 | ✅ 已建 |
| `FanControl.Abstractions` | Domain | ✅ 已建 |
| `FanControl.Drivers` | Abstractions、Domain | ✅ 已建 |
| `FanControl.Engine` | Abstractions、Domain | ✅ 已建 |
| `FanControl.Host` | Abstractions、Domain、Drivers、Engine | ✅ 已建（唯一硬件组装入口 `FanRuntime`） |
| `FanControl.ViewModels` | Abstractions | ⬜ 待建 |
| `FanControl.App` | ViewModels、Drivers、Engine | ✅ 已建（WinForms 托盘） |
| `FanControl.Cli` | Engine、Drivers | ✅ 已建 |
| `FanControl.Tests` | 全部 | ✅ 已建 |

禁止：`Drivers` 引用 `Engine`；`ViewModels` 引用 `Drivers` 或 WinForms。

## 3. 线程模型

- **Engine 线程**：唯一访问硬件的线程，1 Hz tick。
- **UI 线程**：只读快照，经 `IUiDispatcher` 切回。
- **PawnIO 句柄**：由 Drivers 持有；一个句柄一个模块，不跨线程共享。

## 4. 组合根

只有 `App.Program` 和 `Cli.Program` 允许 `new` 具体驱动：
装配 `PawnIoClient` → `EcFanController` / `MsrPowerLimit` → `ControlEngine` → `MainViewModel`。

## 5. 一次数据流（已实现的最小链路）

```
tools/PawnIoProbe
  → PawnIoModule.Open("IntelMSR.bin")
     → PawnIoClient.Open()            // \\.\GLOBALROOT\Device\PawnIO
     → LoadModule(bytes)              // IOCTL 0xA1B22084
  → Execute("ioctl_read_msr", [0x1B1], 1)   // IOCTL 0xA1B22104
  → CpuTemperature.FromMsr(therm, target)   // Domain 纯函数
  → 控制台 + 退出码
```

闭环控制（`ControlEngine` 传入曲线时启用）：

```
温度采样 → EMA(α=0.3) → FanCurve 插值 → FanLimits clamp(7163/6933)
        → FanRampLimiter(800 RPM/s) → D7/D8 下发 → 下一拍读回
        → 写入失败：立即 D5/10 恢复自动 + SafeMode
        → 连续读失败：3 次降级、10 次安全模式（同样恢复自动）
```

这条链路就是后续所有功能的模板：端口接口 → 驱动实现 → 领域计算 → 调用方。

## 6. 文件预算

| 项目 | 目标行数 | 文件上限 |
|---|---|---|
| Domain | 600 | 12 |
| Abstractions | 400 | 10 |
| Engine | 500 | 8 |
| Drivers | 800 | 12 |
| ViewModels | 600 | 10 |
| App | 1200 | 15 |
| Cli | 300 | 5 |
| Tests | 1200 | 20 |

单文件 ≤300 行、单方法 ≤60 行；一类型一文件；文件名 = 功能名。

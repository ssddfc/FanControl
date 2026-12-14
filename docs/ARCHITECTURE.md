# ARCHITECTURE — 分层与数据流

> 重要级：S1（改结构、加模块前必读）
> 最后核对：2026-12-08 · v0.2.1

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

- **Engine 线程**：唯一访问 EC/风扇的线程，1 Hz tick。
- **PL 看门狗线程**：锁定后每 10 s 读一次 MSR 0x610，必要时重写；读/写连续失败或被固件连续改回时自行停止。
- **UI 线程**：只读快照与看门狗状态；PL 读写与锁定操作走后台任务（`Task.Run`），完成后回 UI。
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

闭环控制（`ControlEngine` 传入目标来源时启用）：

```
温度采样 → EMA(α=0.2) → ITargetRpmSource
        → 曲线：FanCurve 插值 / 固定：FixedRpmTarget 常量
        → FanLimits clamp(7163/6933，下限 1000) → FanRampLimiter(800 RPM/s)
        → D7/D8 下发 → 下一拍读回
        → 写入失败：立即 D5/10 恢复自动 + SafeMode
        → 连续读失败：3 次降级、10 次安全模式（同样恢复自动）
```

PL 漂移看门狗（`PowerLimitWatchdog`，与 Engine 独立）：

```
锁定 PL → 每 10 s Read(MSR 0x610)
        → |实测 − 目标| ≤ 0.5 W：仅更新状态
        → 超过：Apply(目标) → 回读
        → 连续 3 次读/写失败 或 连续 5 次被改回 → 停止 + S1 日志
        → 锁定值写入 config.json，托盘启动时恢复
```

UI 结构（`FanControl.App`）：

```
Program（单实例/启动/全局兜底）
 ├─ TrayApp（托盘；方案菜单随 ConfigChanged 重建）
 ├─ RuntimeController（配置、风扇引擎、PL 看门狗的唯一所有者）
 └─ MainForm（12 个 partial）
     ├─ MainForm.cs            生命周期、DPI 初始尺寸/居中
     ├─ MainForm.Layout.cs     宽/窄断点、滚动与宽度钳制
     ├─ MainForm.Controls.cs   控件字段、日志、标题样式
     ├─ MainForm.Header.cs     标题/启用开关/方案下拉/应用全部/撤销
     ├─ MainForm.Cards.cs      状态卡、日志卡
     ├─ MainForm.CurveCard.cs  曲线/固定转速草稿编辑
     ├─ MainForm.PowerCard.cs  PL 草稿字段与读取
     ├─ MainForm.Apply.cs      草稿合成、应用/撤销、脏状态
     ├─ MainForm.Hardware.cs   后台硬件动作、忙碌状态、控件同步
     ├─ MainForm.PowerTasks.cs PL 读取后台任务
     ├─ MainForm.ProfileManager.cs 方案管理对话框入口
     ├─ MainForm.Live.cs       每秒刷新与运行方案同步
└─ Ui/ProfileManagerForm  方案管理对话框（新建/保存内容/删除/设默认；名称 + 风扇 + 功耗 + 电池）
```

应用流程（ADR-010）：

```
UI 草稿（曲线/固定转速 + PL） → ConfigDraftComposer 整单校验
  → 保存 config.json（UI 线程，ConfigChanged 通知托盘）
  → 后台：写 PL（锁定则启动看门狗） → 需要时重启/启动风扇控制
  → 回 UI：刷新读数、看门狗状态与开关；失败保留草稿可重试
```

这条链路就是后续所有功能的模板：端口接口 → 驱动实现 → 领域计算 → 调用方。

## 6. 文件预算

| 项目 | 目标行数 | 文件上限 |
|---|---|---|
| Domain | 700 | 13 |
| Abstractions | 500 | 13 |
| Engine | 600 | 10 |
| Drivers | 900 | 13 |
| ViewModels | 600 | 10 |
| App | 1700 | 26 |
| Cli | 400 | 6 |
| Tests | 1600 | 26 |

单文件 ≤300 行、单方法 ≤60 行；一类型一文件；文件名 = 功能名。
窗口类允许用 partial 按职责拆多文件（如 `MainForm.*.cs`），类型仍然只有一个。

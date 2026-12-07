# STATUS

更新时间：2026-12-08 05:12
阶段：**P2 风扇控制（进行中）——写入已打通，检测已修正**

## 已完成

- P0/P1：工程底座、驱动双通道、EC 协议层、1 Hz 监控、`fanctl doctor`。
- **写入通道实机验证**：
  - `D6` raw 写入生效（raw 30/90/150/193 → 1480/4000/5850/6900 RPM）；
  - `D7/D8` RPM 闭环生效（目标 4000 → 读回 3930）；
  - `D5/10` 恢复自动生效（风扇回到固件曲线）。
- **修复转速检测**：本机 EC 直接返回 RPM（1:1），旧的 `2156250/count` 公式会把快慢读反（PITFALLS P-08）。修正后 `fanctl doctor` 显示待机 ≈2695/2591 RPM。
- **负载测试（自动控制）**：16 线程满载 120 s → PL1 **38 W** / PL2 **45 W** / 时间窗 8 s；峰值 **50.6 W**、末 30 s 均值 **37.9 W**；最高温度 **88 °C**；最高转速 **7163 RPM**（风扇 0）/ 6933 RPM（风扇 1），平台期 ≈7100/6900。CSV：`artifacts/loadtest-120s.csv`。
- **峰值作为控制上限**：`FanLimits`（7163/6933 RPM）已进 Domain；请求 9000 RPM 实机验证被限幅到 7163/6933，实测峰值 7139/6911，未超限。
- **闭环控制实机验证**：`fanctl control` 20 s，温度 EMA 平滑 → 曲线 → 限幅 → 限速 → `D7/D8`；目标 5333→4100 RPM，实测跟随误差 ±200–500 RPM；停止后恢复自动。
- Domain 新增 `FanCurve`（线性插值 + 校验）与 `FanRampLimiter`（800 RPM/s 限速），共 6 个策略测试。
- **声学与低转速测试**：winmm 采集两个麦克风可用；但麦克风电平不随转速变化（P-09），声学判定不可用。
- **最低稳定转速**：目标 1000 → 实测 980/982 RPM 稳定；800 时一路 1089、一路 791；600 时冲到 2279/1135。未发生停转。
- **配置持久化**：`%APPDATA%\FanControl\config.json`，默认「平衡/静音」两套曲线；损坏自动备份 `.broken-时间戳` 并回退默认；`fanctl config show|path|reset`。
- **脉冲现象已压住**：加 150 RPM 迟滞、EMA α 0.2、控制下限 1000 RPM 后重测——最大上升 392→**272 RPM**、最大回落 1021→**626 RPM**、脉冲次数 2→**0**。
- **配置驱动闭环**：`fanctl apply --profile quiet` 实机 10 s，目标 1593–1800 RPM、实测 1448–1911，退出恢复自动；`ControlTuning` 让下限/上限/限速/死区全部来自配置。
- **PL 功耗墙**：`fanctl pl show` 读出 38 W / 45 W / 8 s；`pl set` 写入同值回读一致；校验规则与 MSR 编解码有 8 个单测。
- **自定义曲线**：`fanctl curve show|set`，示例方案 `custom`（45→1200 / 60→2200 / 75→4200 / 90→6500 / 100→7163）已写入配置并通过 apply dry-run。
- **常驻形态**：`FanControl.App`（WinForms 托盘，`requireAdministrator`）——启动即拉起 Engine（先控制、后建托盘），托盘含状态/方案切换/恢复自动/开机自启/打开配置/退出；`--selftest` 实机 8 s 验证通过（目标 2673–3167、实测 2678–3185，退出恢复自动）。
- **开机自启**：计划任务 `FanControl`（ONLOGON + Highest）已创建，但**当前环境里任务计划程序起不了进程**（连 `cmd /c echo` 的测试任务也不执行），需真实登录/重启验证；`%LOCALAPPDATA%\FanControl\startup.log` 记录启动耗时点。
- **模块化补齐**：新增 `FanControl.Host`（唯一硬件组装入口 `FanRuntime`），Cli/App 共用；配置→曲线/调参收敛为扩展方法；错误码收敛到 `ErrorCodes`（34 处引用、19 个码、0 处字面量散落）；新增 7 个架构/错误码测试，跨层引用会直接红灯。
- **状态窗口**：托盘双击打开，每秒刷新状态/温度/双转速/目标/方案/EC 模式，可一键恢复自动。
- **发布打包**：`build\publish.ps1` 产出单文件 `FanControl.exe`（308 KB）与 `fanctl.exe`（345 KB），`fanctl --version` 显示 `0.1.0+提交哈希`。
- **PawnIO 自写模块**：`src/PawnIoModules/MechrevoPTLEC.p` 已完成（只放行 0x68/0x6C 两个端口，握手逻辑仍留 C#），编译/签名/接入步骤写在 `docs/PAWNIO-MODULE.md`；**阻塞在上游签名**，期间继续用 inpoutx64。
- **图标与快捷方式**：`app.ico`（256/128/64/48/32/24/16）已嵌入 exe，托盘复用同一图标；`FanControl.exe --create-shortcut` 或 `tools\create-shortcut.ps1` 在桌面创建 `FanControl.lnk`（已实测创建成功）。
- 测试 59 PASS / 0 FAIL / 3 SKIP。

## 下一步（P4 收尾）

1. 真机重启验证自启接管（看 `startup.log`，待你操作）。
2. 长期项：自写 PawnIO 模块替换 inpoutx64。
3. 低转速自适应（1000 RPM 以下 EC 失稳的补偿）。

## 风险/待办

- **文件规模达标**：`EcController` 335→259（拆出 `EcController.Rpm.cs`、`AcousticTests` 326→156（拆出 `AcousticTests.Pulse.cs`），全仓库最大文件 288 行。
- 耳麦（Realtek 麦克风）当前 `state=8` 不在线，只有麦克风阵列可用。
- 低转速段（<1000 RPM）EC 闭环不稳，控制下限必须限制。
- 声学不可用（P-09），停转/脉冲判定以 EC 转速为准。
- 提权形态（ADR-005）未定；硬件操作均需管理员。
- inpoutx64 旧驱动，长期换自写 PawnIO 模块。
- 未打 `v0.1.0` tag。

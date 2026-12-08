# STATUS

更新时间：2026-12-08 14:00
阶段：**P1 功能完成；安装版 `4aba6d9` 运行中；PawnIO 2.2.0 与 PL 读取已验证；待 v0.2.0 定版**

## 已完成

- **安装版（本机）**：`artifacts\publish\0.1.0` 已更新为 commit `b633935`（ProductVersion `0.1.0+b633935…`，含统一应用/模式切换/开机时序日志），桌面快捷方式路径不变；更新前备份在 `artifacts\publish\0.1.0-backup-*`。200% DPI 真机启动、主窗口与实时数据验收通过。
- **开机接管验收准备（2026-12-08 14:06）**：计划任务 `FanControl` 为 ONLOGON / Highest / 用户 aaaa，指向安装版 exe `--tray`；已改为允许电池启动、拔电不停止、`ExecutionTimeLimit=PT0S`、`StartWhenAvailable=true`、`Priority=4`。当前配置 `ActiveProfile=quiet`、PL 12/20 未锁定——开机只接管风扇曲线，不写 PL。预期证据：`startup.log` 三行带 `bootMs/startupMs`，`fancontrol-*.log` 的 `首次下发目标 ... bootMs=`。
- **PawnIO（本机已安装，无需重装）**：2.2.0，服务 `PawnIO` Running，驱动来自 DriverStore，安装包签名有效（namazso）。管理员 `fanctl pl show` 读到 **PL1 38 W / PL2 45 W / 8 s**；`fanctl doctor` 读到 **CPU 54 °C / 风扇 2255 / 2202 RPM / EC 0x03**；主窗口「读取」显示同值。
- **统一应用（本轮行为）**：顶部「应用全部」一次提交当前方案（曲线/固定转速）+ PL；`ConfigDraftComposer` 先整单校验，再保存并后台写 PL、按需重启/启动风扇控制。曲线卡与 PL 卡各自的「应用」已删除；PL「读取」只填草稿。
- **模式切换**：运行中切换方案下拉立即后台 `StartProfile`；未启用时只把选择写回配置。有草稿时切换/打开方案管理会先确认丢弃。
- **草稿状态**：曲线/固定转速/PL 改动后顶部显示「有未应用修改（曲线 + PL 一起生效）」，「应用全部」「撤销」随状态启用；硬件失败时保留草稿可重试。
- **核心功能**：监控（温度/双转速/模式）、曲线闭环（EMA 0.2、限幅 1000–7163/6933、限速 800 RPM/s、死区 150）、PL 读写与校验、JSON 配置（损坏回退）、自定义曲线、托盘常驻、状态/PL/日志卡片、开机自启任务（待真机重启验证）。
- **P1（本轮）**：
  - **方案管理**：`ProfileEditor` 纯函数（新建/重命名/删除/设默认，名称去重、最后一条不可删、删默认自动改选）＋主窗口「管理…」对话框＋`fanctl profile list|add|rename|delete|default`。
  - **固定转速方案** `kind: fixed`：配置 `kind`/`fixedRpm`；`ITargetRpmSource`/`FixedRpmTarget`；Engine 复用限幅/限速/安全模式；UI 固定转速输入；CLI 新建与 apply 支持；旧配置无 `kind` 按曲线兼容。
  - **PL 漂移看门狗**：`PowerLimitWatchdog`（10 s、容差 0.5 W、连续 3 次失败或连续 5 次被改回停止）；锁定设置落盘并在托盘启动时恢复；PL 卡「锁定并监视漂移」+ 状态行；`fanctl pl lock|unlock`。
  - **UI 排版**：PL 字段改为标签在上 / 输入框在下；曲线卡提示独立成行 + 省略号，窄宽不裁字；PL 读写移出 UI 线程。
- **P0 稳定性（上一轮）**：激活方案写回 `config.json`、休眠唤醒重放、全局异常兜底、按天文件日志（14 天清理）。
- **单实例**：重复启动通过 `Local\FanControl.Show` 命名事件唤起已运行主窗口并退出；唤起动作只置位，由 UI 线程定时器显示（监听线程无消息循环，直接显示会得到白窗口）。
- **高 DPI**：初始窗口按 `DeviceDpi` 放大、`OnShown` 按 WorkingArea 重新居中；本机 200% 下窗口 993×715 逻辑像素、两栏布局正常。
- **开机接管时序（待本次重启验收）**：`startup.log` 记录 `bootMs`/`boot≈`/`startupMs`，控制引擎首次成功下发目标时写 `fancontrol-*.log` 的 `首次下发目标 ... bootMs=`；计划任务已改为允许电池启动、不因拔电停止、执行时限无限、错过登录补启动。验收目标：开机后尽快接管，缩短固件自动控制的高转速时间。
- **质量**：构建 0 警告 0 错误；**98 PASS / 0 FAIL / 3 SKIP**；架构测试守住分层与错误码；UI 冒烟（两种断点构造主窗口与方案管理框）、UI 应用行为（草稿同时包含曲线+PL、撤销恢复）与 UI 快照（560/900/1120 + 固定转速 + 脏状态 + 方案管理框）；全仓库单文件 ≤300 行。
- **UI 排版（本轮修正）**：表头高度 100→31（空 spacer 撑高）、PL 字段与输入框不再重叠、锁定开关独占一行（900px 宽不再被裁）、曲线卡标题随类型切换、温度墙标签移到底部、窄屏根容器宽度钳制、方案管理对话框统一配色。

## 已知问题

1. **PL 看门狗未跑满 10 分钟验收**：PawnIO 2.2.0 已安装且读 PL/温度正常；还需管理员执行 `fanctl pl lock --pl1 30 --pl2 38 --pl-seconds 8 --yes`（或界面勾选锁定后点「应用全部」）观察漂移重写、连续失败停止与日志。
2. **UI 已在 200% DPI 真机验收**（窗口 993×715 逻辑、两栏、表头/PL/曲线/日志正常，截图 `artifacts/ui-review/live-installed-final.png`）；150% 缩放与多显示器 DPI 切换未验证（当前只处理了启动时的 DPI 尺寸/居中，未处理 `OnDpiChanged`）。
3. **声学不可用**（P-09），停转/脉冲判定以 EC 转速为准。
4. **inpoutx64 仍是 EC 后端**；自写 PawnIO 模块源码就绪（`src/PawnIoModules/MechrevoPTLEC.p`），待上游签名。
5. **开机自启待本次重启验收**：计划任务 `FanControl` 已存在（ONLOGON / Highest），但原任务设置会在电池供电时拒绝启动、72 小时后被结束；本次已改为允许电池启动、不因拔电停止、执行时限无限。

## 下一步

1. 真机验收统一应用/模式切换：曲线应用、PL 未锁定写入、PL 锁定、运行中切换方案、脏状态撤销。PL 读取已验证；「应用全部」的 PL 写入与失败提示待点击验收。
2. 真机验收：PL 锁定看门狗（10 分钟无异常、连续失败会停）、宽屏两栏、开机自启。
3. 自写 PawnIO EC 模块签名后替换 inpoutx64（ADR-006 长期项）。
4. 发版 v0.2.0：`CHANGELOG` 定版、版本号与发布包，真机跑一轮硬件验收清单（`docs/TESTING.md §4`）。
5. 需要声学判定时改用 WASAPI raw 模式（P-09）。

## 校验命令

```powershell
.\build\verify.ps1          # 构建 + 90 个测试
.\build\publish.ps1         # 单文件发布
FanControl.exe --show-ui    # 直接打开主窗口（管理员）
fanctl profile list         # 方案列表（新）
fanctl pl show              # PL 当前值 + 锁定状态（新）

# UI 快照（无硬件）：输出 PNG 与控件边界到 artifacts\ui-review\
$env:FC_UI_SNAPSHOT="artifacts\ui-review"; .\build\verify.ps1
```

> 若 PowerShell 报“禁止运行脚本”，先执行 `Set-ExecutionPolicy -Scope Process Bypass -Force`（P-11）。

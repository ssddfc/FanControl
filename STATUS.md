# STATUS

更新时间：2026-12-14 22:10
阶段：**v0.5.1：扁平卡片（去投影/动画），开关改为简洁无伪影样式**

## 已完成

- **去动画/去阴影（2026-12-14，v0.5.1）**：按用户反馈移除卡片悬停放大与投影（子控件不会跟着缩放，观感不对）、
  按钮/开关/滑块过渡动画与曲线工作点插值；卡片改扁平白底 + 细边框；开关简化为纯色轨道 + 白圆钮，
  修复 200% DPI 下内阴影线被看成底部横线的问题。`verify.ps1` → **126 PASS / 0 FAIL / 3 SKIP**。
- **方案完整内容 + 右上角应用（2026-12-14，v0.5.0）**：`FanProfileConfig` 增加 `PowerLimit` / `BatteryCharge`，
  旧配置经 `JsonConfigStore.Load → NormalizeProfiles()` 自动迁移；`ConfigDraftComposer` 一次合成风扇 + PL + 电池，
  `ProfileEditor.Add/Update` 校验完整内容；主窗口方案下拉只切换编辑对象，「应用」「管理…」移到右上角，
  状态栏「读取」「运行日志」；电池卡去掉独立「应用」；方案管理对话框可编辑名称/风扇/PL/电池与新建多个方案；
  托盘切换走 `ApplyProfileBundle`（功耗 + 电池 + 风扇）；CLI `pl`/`battery` 同步当前方案。
  卡片阴影改径向渐变 + 悬停轻微放大；开关改凹槽拟物样式。`verify.ps1` → **126 PASS / 0 FAIL / 3 SKIP**。
- **拟物悬浮卡片（2026-12-14，v0.4.4）**：Apple Store 风格——大圆角白卡 + 多层柔和投影、悬停投影加深（带过渡动画）；
  新增 `PillButton`（圆角、主/次按钮、悬停与按下过渡）；开关滑动动画、滑块拇指放大；底部状态栏改为悬浮卡片；
  配色 `#F5F5F7` / `#0071E3` / Apple 状态色；曲线图同步。修复 200% DPI 下按钮圆角黑块与电池提示裁剪（P-19）。
  `verify.ps1` → **117 PASS / 0 FAIL / 3 SKIP**。
- **界面重做（2026-12-14，v0.4.3）**：参考 Windows 11 设置 / macOS 的浅色卡片风格统一 `AppTheme`；移除「状态」与「运行日志」卡片
  （日志改为头部按钮打开独立窗口）；「启用 / 锁定 / 上限」开关就近放到各自功能卡；电池上限改为滑块；新增底部状态栏与
  唯一「读取」按钮（一次读 PL + EC 充电上限 + Windows 电量/电源）；修复最小化还原布局错乱（P-18）。
  `verify.ps1` → **117 PASS / 0 FAIL / 3 SKIP**。
- **电池充电上限（2026-12-14，v0.4.2）**：同主板项目 `kylecug/xingyao-perf` 的 PM2 协议线索落地——`EcController.Battery.cs`
  新增 `F1 12/13/14` 读、`F1 10→F3→F2→F1 11` 写（回显+回读校验、失败回滚），`BatteryChargeRules` 限 80–100%，
  `fanctl battery show|set|off`、主窗口卡片、配置落盘、启动重放；本机 BIOS 1.00 实测写入 80% 回读 `1/80/100`。
  `verify.ps1` → **117 PASS / 0 FAIL / 3 SKIP**（新增 9 条电池测试）。
- **PL1 上限收敛（2026-12-14，v0.3.7）**：需求「PL1 最高 38 W」原本已由 `PowerLimitRules.MaxPl1 = 38` 与 CLI 校验执行，
  但 UI 里有 `2/38/5/50/1/16` 字面量（含 `Math.Clamp(..., 2, 38)`）；现统一引用规则常量，并加 2 条测试锁死边界
  （`PowerLimit_Pl1UpperBound_Is38Watts`、`Ui_PowerInputs_UsePowerLimitRulesBounds`）。`verify.ps1` → **108 PASS / 0 FAIL**。
- **重装系统后安装测试（2026-12-14）**：系统 01:23 全新安装，SDK 10.0.405 + 运行时 10.0.16 就位；
  发现 0.3.5 在“首次启动时驱动未就绪 / inpoutx64 未安装”两种情况下都会静默停在 `Stopped`（P-16）。
  0.3.6 修复：启动前等驱动、失败落日志（错误码 + Win32）、状态行显示原因、安装器装完检查两个驱动。
  `.\build\verify.ps1` → **106 PASS / 0 FAIL / 3 SKIP**（新增 3 条 DriverProbe 单测）。
  同一轮安装/卸载测试还发现 `--silent-uninstall` 会残留安装目录，已一并修复（v0.3.6）。
  本机已装 inpoutx64（服务 Running、Automatic），安装后引擎 118 ms 接管、`fanctl doctor` 读到 46 °C / 2216 RPM。
- **v0.2.1 发布并安装**：tag `v0.2.1`；产物 `artifacts\publish\0.2.1`，安装到 `C:\Program Files\FanControl\0.2.1`（嵌 `5a24f8d`）（用户只读 RX、Administrators/SYSTEM 完全控制，替换 exe 需管理员）；桌面快捷方式与计划任务均指向安装目录。旧 0.2.0/0.1.0 目录保留可回滚。
- **安装版（本机）**：0.2.1 由计划任务手动触发，`startup.log` 显示 Main→引擎 90 ms、托盘 209 ms；`fancontrol-*.log` 记录 `首次下发目标 风扇0=1400 风扇1=1400 RPM`（quiet）。
- **开机接管出现的问题（2026-12-08 18:10 首次重启）**：托盘与引擎都起来了，但 `inpoutx64` 服务为 DEMAND_START、重启后未加载，`引擎启动` 报 `FC-5011 打不开 inpoutx64：服务未启动`，风扇一直固件自动（没有 `首次下发目标` 日志）。已把 `inpoutx64` 与 `PawnIO` 服务改为 **Automatic** 并启动；代码新增 `DriverService.TryStart`：设备打开 Win32=2 时 `sc start` 兜底重试一次。warm start 复测：引擎 OK 135 ms、首次下发 370 ms、目标 1867 RPM。
- **EC 争用（2026-12-08 18:16 定位）**：厂商 `StarCenter.Next --autostart` 轮询 EC，造成 `FC-2001 EC 有未取走的输出`，控制每 10–20 秒在手动/自动之间切换。已移除其 Run 自启并退出（原值备份 `artifacts\update\starcenter-run-backup.txt`）；`EcController.Exchange` 现在遇到残留 OBF 先消费再重试。停掉后 80+ 秒无错误，待重启整轮复验。
- **开机接管时序日志**：`startup.log` 三行带 `bootMs/boot≈/startupMs`；控制引擎首次成功下发目标写 `fancontrol-*.log` 的 `首次下发目标 ... bootMs=`。首次重启实测 `boot→Main` 18.7 s（主要是登录）、Main→引擎 OK 5.96 s（失败在 inpoutx64）；修复后需再重启验证。
- **PawnIO（本机已安装，无需重装）**：2.2.0，服务 `PawnIO` Running，驱动来自 DriverStore，安装包签名有效（namazso）。管理员 `fanctl pl show` 读到 **PL1 38 W / PL2 45 W / 8 s**；`fanctl doctor` 读到 **CPU 54 °C / 风扇 2255 / 2202 RPM / EC 0x03**；主窗口「读取」显示同值。
- **统一应用**：右上角「应用」一次提交当前方案（风扇 + 功耗墙 + 电池）；`ConfigDraftComposer` 先整单校验，再保存并后台写 PL、写/关电池上限、按需重启/启动风扇控制。状态栏「读取」只读不写。
- **模式切换**：方案下拉只切换编辑对象并载入整套字段；点「应用」才写硬件。托盘切换方案会同时应用功耗 + 电池 + 风扇。有草稿时切换/打开方案管理会先确认丢弃。
- **草稿状态**：曲线/固定转速/PL/电池改动后右上角显示「有未应用修改」，「应用」「撤销」随状态启用；硬件失败时保留草稿可重试。
- **核心功能**：监控（温度/双转速/模式）、曲线闭环（EMA 0.2、限幅 1000–7163/6933、限速 800 RPM/s、死区 150）、PL 读写与校验、JSON 配置（损坏回退）、自定义曲线、托盘常驻、状态/PL/日志卡片、开机自启任务（待真机重启验证）。
- **P1（本轮）**：
  - **方案管理**：`ProfileEditor` 纯函数（新建/重命名/删除/设默认，名称去重、最后一条不可删、删默认自动改选）＋主窗口「管理…」对话框＋`fanctl profile list|add|rename|delete|default`。
  - **固定转速方案** `kind: fixed`：配置 `kind`/`fixedRpm`；`ITargetRpmSource`/`FixedRpmTarget`；Engine 复用限幅/限速/安全模式；UI 固定转速输入；CLI 新建与 apply 支持；旧配置无 `kind` 按曲线兼容。
  - **PL 漂移看门狗**：`PowerLimitWatchdog`（10 s、容差 0.5 W、连续 3 次失败或连续 5 次被改回停止）；锁定设置落盘并在托盘启动时恢复；PL 卡「锁定并监视漂移」+ 状态行；`fanctl pl lock|unlock`。
  - **UI 排版**：PL 字段改为标签在上 / 输入框在下；曲线卡提示独立成行 + 省略号，窄宽不裁字；PL 读写移出 UI 线程。
- **P0 稳定性（上一轮）**：激活方案写回 `config.json`、休眠唤醒重放、全局异常兜底、按天文件日志（14 天清理）。
- **单实例**：重复启动通过 `Local\FanControl.Show` 命名事件唤起已运行主窗口并退出；唤起动作只置位，由 UI 线程定时器显示（监听线程无消息循环，直接显示会得到白窗口）。
- **高 DPI**：初始窗口按 `DeviceDpi` 放大、`OnShown` 按 WorkingArea 重新居中；本机 200% 下窗口 993×715 逻辑像素、两栏布局正常。
- **0.3.5 发布（23:39）**：机型校验（SMBIOS 不匹配拒绝接管）+ 开源规范文件（LGPL 全文、CONTRIBUTING/SECURITY/CoC、Issue/PR 模板）；`FanControl-Setup-0.3.5.exe` 已打包，待安装验证。\n- **图形安装器（23:08）**：`artifacts\setup\FanControl-Setup-0.3.4.exe`，双击安装、注册“设置→应用”卸载项、开始菜单卸载；静默安装/卸载已实测，200% DPI 界面已修正。生产 0.3.4 现由 Setup.exe 安装。\n- **0.3.4 已安装（22:51，任务模式）**：新增 `OnDpiChanged`，切显示器/缩放时重算断点与卡片高度；驱动缺失测试（22:50）证明 `sc start` 兜底能自动拉起。\n- **0.3.3 已安装（22:48，任务模式）**：日志卡加载当天 `fancontrol-*.log` 末尾 80 行（过滤 config 噪音、长行截断）并启用横向滚动；重启后仍能看到历史。\n- **0.3.2 已安装（22:45，任务模式）**：修复 PL 卡文字遮挡（时间窗提示缩短、当前值省略号、看门狗两行、左列 180/252）；200% DPI 实测截图 `artifacts/ui-clip2.png` 无裁切。\n- **0.3.1 已安装（22:38，任务模式）**：修复时间窗只能编码 1/2/4/8/16 s 的问题（UI 吸附 + 组合校验 + CLI 拒绝）；配置已对齐为 12 W/20 W/8 s。服务仍为删除状态，任务指向 0.3.1。\n- **硬件写入清单（22:19，部分）**：raw 120 写入/回读一致（5085/4770 RPM），`D5/10` 恢复后 1166/1183；raw 15 被安全规则拒绝；同时跑 CLI 与 GUI 引擎会触发 `FC-2002` 超时（测试时应先停 GUI）。\n- **PL 看门狗验收通过（22:06–22:16）**：锁定 30/38/8 后外部改写 35/45，看门狗 2 s 内检测 7 W 漂移并重写；10 分钟无失败、无停止；结束仍 30/38/8；22:18 解锁并重启 GUI 关闭看门狗。\n- **回滚决定（2026-12-08 22:04）**：服务版只快 1.4 s（15.4 s vs 16.8 s），但多一个常驻进程与一套 SCM 生命周期，判定不值得；`build\\rollback.ps1` 已删除 `FanControlEngine`，两个任务与快捷方式指回 `0.3.0`，当前仅 1 个 FanControl 进程。\n- **服务版实测（v0.4.1，21:59 重启）**：服务进程 21:59:25 创建（开机 21:59:11，SCM 延迟 14 s），`首次下发目标 3839 RPM bootMs=15.4 s`；同机 `svchost` 也在 21:59:24–25 才创建，说明是本机 SCM/启动阶段整体晚，不是服务本身慢。GUI 交接 58 ms。ONSTART 任务在 21:59:27 启动并因锁被占用退出，兜底逻辑正常。\n- **服务版开机引擎（v0.4.0）**：`FanControlEngine` 服务（AUTO_START / LocalSystem / 依赖 `PawnIO`、`inpoutx64`）由 SCM 在开机早期启动无界面引擎；GUI 交接后服务保持 RUNNING 但空闲、不持锁。热测：服务接管 1800 RPM，GUI 交接 63 ms。ONSTART 任务 `FanControlBoot` 保留为兜底（服务失败时约 14 s 接管）。回滚：`build\\rollback.ps1` 停止并删除服务，回到纯 ONSTART 模式。\n- **开机无界面引擎（v0.3.0）**：`FanControlBoot`（ONSTART / SYSTEM）在登录前启动无界面引擎并接管风扇；GUI 登录后写 `%ProgramData%\\FanControl\\engine.stop`，开机引擎恢复自动并退出（锁文件释放），GUI 再启动自己的引擎。热测：开机引擎首次下发 1733 RPM，交接 251 ms，随后 GUI 引擎 OK，全程仅一个进程写 EC。开机引擎日志在 `%ProgramData%\\FanControl\\logs`。\n- **启动优化（v0.2.4 冷启动实测）**：21:37:28 开机 → 21:37:44 任务触发（16 s 登录）→ Main 21:37:47.9（进程加载 3.9 s）→ 配置 `read=3/parse=136/validate=32 ms` 但入口到读完仍有 ~1.2 s 未计时（疑似 `File.Exists`/Defender）→ 引擎 0.1 s → 首次下发 bootMs=21.9 s。\n- **启动优化（v0.2.2）**：驱动并行打开 + ReadyToRun + 任务优先级 0；停服务冷启动实测 `phase open=237 ms / engine=2 ms`，Main→首次下发 0.6 s（优化前 4.5–5.8 s）。`fancontrol-*.log` 新增 `phase open/engine` 计时。\n- **登录触发（2026-12-08 21:22 重启验证）**：系统 21:22:11 启动 → 任务 21:22:27 触发（15 s，Last Result=267009 运行中）→ `startup.log` Main bootMs=19.7 s / 引擎 4.5 s / 托盘 5.9 s → `首次下发目标 6265 RPM` 于 bootMs=24.5 s（冷启动 CPU 热，quiet 曲线在 90°C 附近触顶，属预期）。\n- **开机自启任务**：ONLOGON / Highest / 用户 aaaa，XML 注册（`Command` 不带引号、`Arguments=--tray`），指向 `C:\Program Files\FanControl\0.2.1\FanControl.exe`；允许电池启动、拔电不停止、`ExecutionTimeLimit=PT0S`、`StartWhenAvailable=true`、`Priority=4`。**18:10 首次登录未拉起（Last Result=-1、无 --tray 日志）**；改为 XML 注册后 `schtasks /Run` 验证成功：Last Result=267009、`startupMs=2`、引擎 90 ms、首次下发 1400 RPM。登录触发仍待重启复核。
- **质量**：构建 0 警告 0 错误；**99 PASS / 0 FAIL / 3 SKIP**；架构测试守住分层与错误码；UI 冒烟（两种断点构造主窗口与方案管理框）、UI 应用行为（草稿同时包含曲线+PL、撤销恢复）与 UI 快照（560/900/1120 + 固定转速 + 脏状态 + 方案管理框）；全仓库单文件 ≤300 行。
- **UI 排版（本轮修正）**：表头高度 100→31（空 spacer 撑高）、PL 字段与输入框不再重叠、锁定开关独占一行（900px 宽不再被裁）、曲线卡标题随类型切换、温度墙标签移到底部、窄屏根容器宽度钳制、方案管理对话框统一配色。

## 已知问题

1. **PL 看门狗未跑满 10 分钟验收**：PawnIO 2.2.0 已安装且读 PL/温度正常；还需管理员执行 `fanctl pl lock --pl1 30 --pl2 38 --pl-seconds 8 --yes`（或界面勾选锁定后点「应用全部」）观察漂移重写、连续失败停止与日志。
2. **UI 已在 200% DPI 真机验收**（窗口 993×715 逻辑、两栏、表头/PL/曲线/日志正常，截图 `artifacts/ui-review/live-installed-final.png`）；150% 缩放与多显示器 DPI 切换未验证（当前只处理了启动时的 DPI 尺寸/居中，未处理 `OnDpiChanged`）。
3. **声学不可用**（P-09），停转/脉冲判定以 EC 转速为准。
4. **inpoutx64 仍是 EC 后端**；自写 PawnIO 模块源码就绪（`src/PawnIoModules/MechrevoPTLEC.p`），待上游签名。
5. ~~登录触发待重启复核~~ **已验证通过**（21:22 重启：15 s 触发、19.7 s Main、24.5 s 首次下发）。
6. **电池充电上限（v0.4.2 已实现，P-17）**：PM2 厂商命令 `F1 12/13/14` 读、`F1 10`→`F3 100`→`F2 <limit>`→`F1 11` 写；
   本机 BIOS 1.00 实测：读 `0/0/0` → 写 80% → 回读 `enabled=1 lower=80 upper=100`。范围 80–100%（100=关闭）；
   CLI `fanctl battery show|set|off` + 主窗口「电池充电上限」卡片；配置 `batteryCharge`；托盘启动重放。
   **插电验证（19:49）**：上限 88% 时停在 Windows 读数 87%（AC=True、Charging=False、ChargeRate=0）；
   临时改 90% 后 20 s 内恢复充电（ChargeRate≈34.9 W），改回 88% 后 12 s 内停止（ChargeRate=0）。
   待观察：80% 及 60% / 关闭路径、长时间保持与重启后保持。

## 下一步

1. ~~真机验收统一应用/模式切换~~ **用户确认通过（2026-12-08）**。
2. ~~「应用全部」的 PL 写入与失败提示~~ 已随 GUI 验收通过。
3. 自写 PawnIO EC 模块签名后替换 inpoutx64（ADR-006 长期项）。
4. v0.2.1 验收：按 `docs/TESTING.md §4` 跑硬件清单；通过后进入下一阶段（PawnIO 模块签名后替换 inpoutx64）。
5. 需要声学判定时改用 WASAPI raw 模式（P-09）。
6. 电池充电上限已实现（v0.4.2）；待验证插电停在设定值、关机重启后保持（EC 自身持久化）。

## 校验命令

```powershell
.\build\verify.ps1          # 构建 + 99 个测试
.\build\publish.ps1         # 单文件发布（默认 0.2.1）\n.\build\install.ps1        # 安装到 Program Files + ACL 硬化 + 重建任务/快捷方式（需管理员）
FanControl.exe --show-ui    # 直接打开主窗口（管理员）
fanctl profile list         # 方案列表（新）
fanctl pl show              # PL 当前值 + 锁定状态（新）

# UI 快照（无硬件）：输出 PNG 与控件边界到 artifacts\ui-review\
$env:FC_UI_SNAPSHOT="artifacts\ui-review"; .\build\verify.ps1
```

> 若 PowerShell 报“禁止运行脚本”，先执行 `Set-ExecutionPolicy -Scope Process Bypass -Force`（P-11）。

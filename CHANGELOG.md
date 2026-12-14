# Changelog

## [0.5.1] - 2026-12-14

### Changed

- **取消界面动画与阴影**（按反馈调整）：
  - 移除卡片悬停放大/抬升、投影与所有定时器动画；卡片改为扁平白底 + 细边框圆角卡；
  - 按钮去掉颜色过渡动画，只保留即时的悬停/按下颜色变化；
  - 开关去掉滑动动画与投影，简化为纯色轨道 + 带细边的白色圆钮；修复 200% DPI 下内阴影线条看起来像底部横线的问题；
  - 滑块去掉悬停放大动画；曲线图当前工作点直接跟随实时值（不再插值动画）。
- 版本 0.5.1；`verify.ps1` → **126 PASS / 0 FAIL / 3 SKIP**。

## [0.5.0] - 2026-12-14

### Changed

- **方案升级为完整配置**：每个 `FanProfileConfig` 现在同时包含风扇（曲线/固定转速）、功耗墙（PL1/PL2/时间窗/锁定）与电池充电上限（启用/百分比）。
  - 旧配置启动时自动迁移：全局 `powerLimit` / `batteryCharge` 复制进各方案，全局字段继续作为旧接口镜像。
  - 「应用」一次提交整套方案：写 PL、写/关电池上限、按需启停/热更新风扇；电池卡不再单独「应用」。
  - 方案下拉只切换编辑对象（载入风扇/PL/电池字段），点右上角「应用」才写硬件并设为当前方案。
  - 托盘菜单切换方案走 `RuntimeController.ApplyProfileBundle`（功耗 + 电池 + 风扇一起生效）。
  - CLI `pl lock/unlock`、`battery set/off` 同步写回当前方案的功耗/电池设置；启动时的 PL 锁定与电池重放按启动方案读取。
- **方案管理对话框**：支持自定义名称与完整内容（风扇类型/固定转速、功耗墙、电池上限）；「保存」写回所选方案，「新建」按当前字段新建整套方案；列表显示 PL 与电池摘要。
- **右上角工具条**：方案下拉、「管理…」、未应用提示、「撤销」、「应用」统一放在窗口右上角；「运行日志」移到状态栏；窄窗口时工具条自动折到第二行。
- **视觉效果**：卡片阴影改为径向渐变的环境投影 + 贴边阴影（更自然）；鼠标悬停卡片时轻微放大并加深投影；
  开关改为凹槽拟物样式（轨道内阴影 + 凸起圆钮带投影），并修正圆钮显示。
- 版本 0.5.0；测试新增方案内容/迁移/电池草稿用例，`verify.ps1` → **126 PASS / 0 FAIL / 3 SKIP**。

## [0.4.4] - 2026-12-14

### Changed

- 界面升级为「Apple Store 式拟物悬浮卡片」：
  - 卡片改为大圆角（18）+ 多层柔和投影，悬停时投影加深（抬升感，带 16 ms 过渡动画）；
  - 底部状态栏也改为悬浮卡片；右侧 PL / 电池卡片等高铺满，窗口缩放时保持均衡；
  - 配色换成 Apple 浅色：背景 `#F5F5F7`、强调蓝 `#0071E3`、状态绿 `#34C759` / 橙 `#FF9F0A` / 红 `#FF3B30`；
  - 曲线图配色同步（强调蓝曲线、橙色温度墙）。
- 新增 `PillButton`：圆角按钮，主按钮强调蓝实心、次按钮白底细边框；悬停颜色过渡、按下轻微下沉；
  头部「运行日志 / 撤销 / 应用全部」、卡片内「管理… / 应用」、状态栏「读取」全部换用。
- 交互细节：开关勾选有滑动动画；滑块悬停/拖动时拇指放大；卡片悬停投影加深；
  卡片内容器显式铺白底，圆角与投影不再露出黑边。
- 修复 200% DPI 下电池提示文字被裁剪；提示改为自动省略。
- 版本 0.4.4。

## [0.4.3] - 2026-12-14

### Changed

- 界面重做（参考 Windows 11 设置 / macOS 的浅色卡片风格，统一到 `AppTheme`）：
  - 头部只保留标题、副标题、「运行日志」「撤销」「应用全部」；
  - 「风扇控制」卡片：启用开关紧跟卡片标题，方案选择/管理移入卡片，曲线编辑占主区域；
  - 「功耗墙 PL」卡片：只保留 PL1 / PL2 / 时间窗与「锁定并监视漂移」开关；
  - 「电池充电上限」卡片：启用开关在卡头，80–100% 改为滑块 + 百分比 + 应用；
  - 原「状态」卡片与「运行日志」卡片移除，日志改由头部「运行日志」按钮打开独立窗口；
  - 新增底部状态栏（状态圆点 + 运行状态/温度/风扇/目标 + 读取结果 + 看门狗），
    新增唯一的「读取」按钮：一次读取 PL（MSR）、EC 充电上限、Windows 电量/电源并显示在状态栏。
- 新控件：`ToggleSwitch`（Windows 11 风格开关）、`PercentSlider`（极简滑块）、`StatusDot`；浅灰背景 + 白色圆角卡片 + 强调蓝。
- 修复最小化后还原时布局错乱：最小化期间不重排，还原后按窗口宽度重算宽/窄断点；滚动改由内容区承担，状态栏固定在底部。
- 版本 0.4.3。

## [0.4.2] - 2026-12-14

### Added

- 电池充电上限（80–100%，可调）：`fanctl battery show | set --limit <N> [--yes] | off [--yes]`，以及主窗口
  「电池充电上限」卡片（启用开关 + 数值 + 应用 + EC 回读状态）。协议为 PM2 厂商命令 `F1 12/13/14` 读、
  `F1 10 → F3 100 → F2 <limit> → F1 11` 写（`docs/HARDWARE.md §9`），写入 80% 本机实测回读
  `enabled=1 lower=80 upper=100`。`BatteryChargeRules` 校验 80–100；写入失败尽力回滚；写后回读比对。
- 电池充电上限写入 EC（`EcController.Battery.cs`，与风扇共用端口与进程内互斥 `EcGate`）；托盘启动时按配置重放一次。
- 配置 `batteryCharge { enabled, limitPercent }`（旧配置缺字段=关闭）；`fanctl battery` 与 UI 都会落盘。
- 新增错误码 FC-6001/6002/6003/6004（EC 读取异常 / 回显不一致 / 回读不一致 / 参数越界）。
- 9 条电池测试（规则 + FakePortIo 模拟 EC 协议）。

### Changed

- 版本 0.4.2；`build/publish.ps1` 默认版本同步。
- 文档：HARDWARE §9、SAFETY §6、OBSERVABILITY 错误码、PITFALLS P-17 更新。

## [0.3.7] - 2026-12-14

### Changed

- PL1 上限（**38 W**）收敛到单一来源：`MainForm` 的数值框上下限与「读取」回填不再写死
  `2/38/5/50/1/16`，统一引用 `PowerLimitRules` 常量，UI 不再有机会长出第二个上限。
- 新增 2 条测试锁死边界：`PowerLimit_Pl1UpperBound_Is38Watts`（PL1 38 通过、38.5 拒绝、`MaxPl1 == 38`）、
  `Ui_PowerInputs_UsePowerLimitRulesBounds`（PL1/PL2/时间窗输入框上下限 == 规则常量）。
- 版本 0.3.7；`build/publish.ps1` 默认版本同步。

## [0.3.6] - 2026-12-14

### Fixed

- 首次启动抢跑：托盘启动前先等 PawnIO / inpoutx64 就绪（服务未安装则立即返回，不空等），
  避免“重装系统后第一次启动必然失败并停在 Stopped”（P-16）。
- 引擎启动失败原因不落日志：现在写 `fancontrol-*.log`，带错误码与 Win32 详情。
- 主窗口状态行在非 Monitoring 时直接显示失败原因（截断到 42 字），不再只有 `Stopped`。
- `fanctl doctor` 在 inpoutx64 不可用时同时报告 PawnIO 状态，一次看清缺哪个驱动。
- 静默卸载（`FanControlUninstall.exe --silent-uninstall`）从安装目录直接运行时残留卸载器与目录：
  现在卸载后若目录仍在，交给 `cmd rmdir` 在进程退出后删除。

### Added

- 安装器安装完成后检查 `PawnIO` / `inpoutx64` 服务是否存在：缺失时图形安装器弹窗、`--silent` 输出警告。
- 3 条 `DriverProbe.WaitUntil` 单测（注入探测函数，不需要硬件）。

### Changed

- 版本 0.3.6；`build/publish.ps1` 默认版本同步。
- 文档：README 新增「环境要求」（含 inpoutx64 安装步骤）、DEVELOPMENT 环境表按重装后的实机更新、PITFALLS 新增 P-16。

## [0.3.4] - 2026-12-08

### Added

- 多显示器/DPI 切换：`OnDpiChanged` 重新计算断点、卡片最小高度与曲线绘制，并写日志；切到 150%/外接屏后布局按新 DPI 重排。

## [0.3.3] - 2026-12-08

### Added

- 运行日志卡片启动时加载当天 `fancontrol-*.log` 的末尾 80 行，重启后仍可看到历史；新日志继续实时插入。

## [0.3.2] - 2026-12-08

### Fixed

- PL 卡片文字被遮挡：时间窗提示改为短标签、看门狗状态拆成两行、卡片高度 252 逻辑像素；状态与日志不再互相挤压。

## [0.3.1] - 2026-12-08

### Fixed

- 时间窗只能编码 1/2/4/8/16 s，但 UI/CLI 允许 1–16 任意值：写入 12 s 实际落成 8 s，回读不一致，看起来“无法应用”。UI 现在自动吸附到最近可编码值并在提示行说明；`ConfigDraftComposer` 与 `fanctl pl set/lock` 直接拒绝非法值并给出最接近值。

## [0.3.5] - 2026-12-08

### Added

- 机型校验：写入前校验 SMBIOS `SystemProductName`（只接受 XINGYAO / P916F / MECHREVO），不匹配拒绝接管；`FANCONTROL_ALLOW_UNSUPPORTED=1` 可强制放行。新增 2 条测试。
- 开源规范文件：LGPL-2.1 全文、CONTRIBUTING、SECURITY、CODE_OF_CONDUCT、Issue/PR 模板。

### Changed

- `tools/make-icon.py` 改用相对路径，去掉本机绝对路径。

## [Unreleased]

### Added

- 只读 EC 电池探测脚本 `tools\ec-battery-probe.ps1`（+ `.cmd`）：ACPI EC 0x80 读 RAM（支持 PM2 0x6C/0x68、
  ACPI 0x66/0x62 两个接口、可 dump 区间），不写任何 EC；用于电池充电上限的可行性确认（PITFALLS P-17）。
  结论：标准 EC 0x80 通道本机不通，厂商 ControlCenter 也无充电上限选项，该功能暂不实现。
- 机型校验：写入前读取 SMBIOS `SystemProductName`，只接受 `XINGYAO` / `P916F` / `MECHREVO`；不匹配时拒绝接管（只读诊断不受影响），可用 `FANCONTROL_ALLOW_UNSUPPORTED=1` 强制放行。新增 2 条测试。
- 图形安装器 `FanControl-Setup-<version>.exe`：内嵌 payload，双击安装（UAC → 选项 → 进度 → 完成）；写入 Program Files、ACL 硬化、登录/开机任务、桌面与开始菜单快捷方式，并在“设置 → 应用”注册卸载项。卸载器恢复固件自动后清理文件/任务/注册表/快捷方式，用户配置与日志保留。
- 静默模式 `--silent` / `--silent-uninstall`；`build/make-setup.ps1` 一键打包。

### Fixed

- 安装器界面在 200% DPI 下字体放大、坐标不放大导致文字重叠；改为按 `DeviceDpi` 手动缩放整套尺寸。

### Changed

- 生产回滚到 0.3.0 任务模式：删除 FanControlEngine 服务，保留 FanControl（登录）与 FanControlBoot（开机）两个任务；uild/rollback.ps1 支持指定版本并重建任务/快捷方式。

## [0.4.1] - 2026-12-08

### Changed

- 服务不再强依赖 PawnIO/inpoutx64（依赖会把启动拖到约 14 s）；改为尽早启动并在 20 s 内每 300 ms 探测驱动，就绪后立刻加锁接管。
- 新增 DriverProbe；开机任务兜底逻辑不变。

## [0.4.0] - 2026-12-08

### Added

- Windows 服务 FanControlEngine（自动启动、LocalSystem）：由 SCM 在开机早期启动无界面引擎，绕过 Task Scheduler 的 ONSTART 延迟；ONSTART 任务 FanControlBoot 保留为兜底（服务失败时 14 s 后接管）。
- uild/rollback.ps1：停止并删除服务，回到纯 ONSTART 任务模式。

### Changed

- 抽出 HeadlessEngine，开机任务与服务共用接管/交接逻辑。
- 服务在 GUI 交接后保持运行但空闲，不再持有引擎锁。

## [0.3.0] - 2026-12-08

### Added

- 开机无界面引擎：FanControlBoot 计划任务（ONSTART / SYSTEM）在登录前接管风扇，目标是把接管时间从 ~22 s 压到数秒。
- GUI 与开机引擎交接：锁文件 + 停止文件；开机引擎收到停止信号后恢复自动并退出，GUI 再启动自己的引擎，实测交接间隔 28 ms。
- 新增 --boot-engine、--config、--log-dir、--engine-lock、--engine-stop 参数；开机引擎日志写入 %ProgramData%\\FanControl\\logs。

### Changed

- RuntimeController 支持指定配置路径，并可禁用激活方案回写（开机引擎以 SYSTEM 运行时不改用户配置）。
- 版本 0.3.0。

## [0.2.4] - 2026-12-08

### Changed

- 配置读写改用 System.Text.Json 源生成（AppConfigJsonContext），去掉冷启动反射建元数据。
- 配置加载新增 load read/parse/validate 分段耗时日志。

## [0.2.3] - 2026-12-08

### Changed

- 引擎启动提前到 WinForms 初始化之前：UI 冷启动（约 4 s）不再占在开机控速的关键路径上。
- startup.log 新增「配置加载完成」「WinForms 初始化完成」计时，便于区分进程/配置/UI/引擎各段。

## [0.2.2] - 2026-12-08

### Changed

- 启动优化：温度源（PawnIO）与 EC 端口（inpoutx64）并行打开；冷启动阶段 open=237 ms、engine=2 ms，App 侧接管由 4.5 s 降到 0.6 s。
- 发布启用 ReadyToRun（单文件体积约翻倍，换取 .NET 启动更快）。
- 计划任务优先级 4 → 0，登录风暴期更早拿到 CPU。
- FanRuntime 增加 phase open/engine 计时日志，便于继续定位。

## [0.2.1] - 2026-12-08

### Added

- 安装脚本 `build/install.ps1`：安装到 `%ProgramFiles%\FanControl\<version>`，用户组只读 RX、Administrators/SYSTEM 完全控制，替换 exe 需管理员；快捷方式与计划任务一并指向安装目录。
- 文件日志单文件 5 MB 上限，超出轮转为 `.old`。

### Changed

- 计划任务改用 XML 注册：`Command` 不带引号、`Arguments=--tray`，修复 `/TR` 引号路径导致任务返回 0 却不启动进程。
- 版本号 0.2.0 → 0.2.1。

### Fixed

- 安装脚本 ACL 清空问题：`icacls /T` 会把文件 DACL 置空导致管理员也无法覆盖；改为安装前 `/reset /T`、硬化只作用于安装根目录。
- `DriverService.TryStart` 异步读取 `sc.exe` 输出，避免管道填满。
- `tools/create-shortcut.ps1` 默认目标改为 Program Files 下最新安装，不再写死 0.1.0。

## [0.2.0] - 2026-12-08

### Added

- **统一应用**：顶部「应用全部」一次提交当前方案（曲线或固定转速）+ PL 设置；`ConfigDraftComposer` 负责校验与组装，任何一项非法就整单拒绝，不再出现“曲线已应用、PL 没应用”的半套状态。
- **模式切换即时生效**：运行中切换方案下拉会直接重启控制到新方案（后台线程），未启用时只记住默认方案；有未应用草稿时先弹确认，取消则恢复到原方案。
- **草稿状态**：曲线/固定转速/PL 字段改动后顶部显示“有未应用修改（曲线 + PL 一起生效）”，「应用全部」「撤销」随状态启用；读 PL 只填充草稿，不直接写硬件。
- **方案管理**：`ProfileEditor` 纯函数（新建/重命名/删除/设默认；名称去重、最后一条不可删、删默认自动改选）＋主窗口「管理…」对话框＋`fanctl profile list|add|rename|delete|default`。配置新增 `kind`/`fixedRpm`，没有该字段的旧配置按曲线方案兼容。
- **固定转速方案**（`kind: fixed`）：`ITargetRpmSource` / `FixedRpmTarget`；Engine 对曲线与固定转速共用限幅、800 RPM/s 限速与安全模式；UI 提供固定转速输入；`fanctl profile add --kind fixed --rpm 2500`；`fanctl apply` 支持固定方案。
- **PL 漂移看门狗**：`PowerLimitWatchdog` 每 10 s 读 MSR 0x610，漂移 >0.5 W 重写；连续 3 次读/写失败或连续 5 次被固件改回即停止并记 S1；锁定设置写入配置 `powerLimit`，托盘启动时自动恢复锁定；PL 卡新增「锁定并监视漂移」与看门狗状态；新增 `fanctl pl lock|unlock`。
- 错误码 FC-1005（方案不存在）、FC-1006（名称重复）、FC-1007（不能删除最后一个方案）。
- 测试 59 → 99：`ProfileEditorTests`（11）、`PowerLimitWatchdogTests`（11）、`ConfigDraftComposerTests`（6）、固定转速引擎用例（2）、配置往返/回退用例（4）、EC 残留输出消费（1）、无硬件 UI 冒烟（2）、UI 应用行为（2）、UI 快照（1）。
- **开机接管时序日志**：`startup.log` 的 Main/引擎/托盘三行都带 `bootMs`、`boot≈`、`startupMs`；控制引擎首次成功下发目标时在 `fancontrol-*.log` 写 `首次下发目标 ... bootMs=`，可直接计算开机到接管风扇的耗时。
- **UI 快照工具**：设置 `FC_UI_SNAPSHOT=<目录>` 后，`verify.ps1` 会把主窗口（窄屏/900px/宽屏/固定转速/脏状态）与方案管理框渲染成 PNG，并输出控件边界清单，便于无硬件检查排版。
- 卡片化主窗口：状态、可交互风扇曲线（加点/拖动/右键删点/悬停坐标/90°C 温度墙/实时工作点动画）、PL 读取、运行日志卡片。
- 「启用风扇控制」开关与方案下拉；编辑内容进入草稿，点顶部「应用全部」写配置并热更新。
- 单实例唤起：重复启动通过命名事件弹出已运行主窗口。
- P0 稳定性：激活方案落盘、休眠唤醒重放、全局异常兜底、按天文件日志（14 天清理）。

### Changed

- 主窗口按职责拆成 12 个 partial（生命周期、DPI/断点布局、控件、Header、Cards、CurveCard、PowerCard、PowerTasks、ProfileManager、Live、Apply、Hardware），单文件全部回到 300 行内；方案管理对话框独立为 `Ui/ProfileManagerForm`。
- 应用入口收敛：删除曲线卡与 PL 卡各自的「应用」，只保留顶部「应用全部」和「撤销」；曲线卡不再占一行按钮，图表更高。
- 「启用风扇控制」在有草稿时先询问是否应用；没有草稿时后台启动/停止，失败会自动把开关同步回真实状态。
- UI 排版修正（基于快照逐项核对 560 / 900 / 1120 三种宽度）：
  - 表头空 spacer 的默认高度把整行撑到 100px，导致标题与控件上下错位；改为纯百分比空列后表头 31px；
  - PL 字段改为「标签在上 + 输入框在下」的直接网格，数值框固定宽度，宽屏左栏不再互相重叠；
  - 「锁定并监视漂移」独占一行，900px 宽时不再被裁；PL 卡高度按内容收到 210；
  - 曲线卡标题随方案类型切换（曲线 / 固定转速），固定方案不再显示空图表标题；
  - 温度墙标签从图顶部移到图底部，避免压住 85–100°C 的工作点；
  - 窄屏根容器宽度钳制到可视宽度（含滚动条），消除横向溢出；
  - 方案管理对话框统一浅色背景。
- PL 读写移到后台线程，完成后回 UI 更新；托盘「方案」菜单随配置变化重建；配置内存副本统一由 `RuntimeController.SetConfig` 同步，避免 UI 与运行时各持一份导致保存覆盖。
- `FanRuntime.Start` 参数由 `FanCurve` 改为 `ITargetRpmSource`；删除 `MainForm.Ui.cs`。

### Fixed

- 窄屏改为自适应高度 + 滚动，卡片设最小高度，曲线卡不再被压扁。
- `ErrorCodes` 补上文档已列但代码缺失的 FC-1001。
- **重复启动唤起主窗口显示空白**：单实例监听线程没有消息循环，直接 `Show()` 得到的窗口只画背景、不重绘。改为只置位 `_showRequested`，由 UI 线程的每秒定时器真正创建/显示（最多延迟 1 秒）。
- **高 DPI 下窗口过小**：200% 屏幕上仍按 980×680 设备像素创建，实际只有 490×340 逻辑像素，表头拥挤、卡片被压成单列。改为 `OnLoad` 按 `DeviceDpi` 放大初始尺寸与最小尺寸（96 DPI 不变）。
- **高 DPI 下窗口偏出屏幕**：`StartPosition=CenterScreen` 按缩放前尺寸计算，放大后右边/下边出屏；改为 `OnShown` 按屏幕 WorkingArea 与实际窗口尺寸重新居中，超大时贴左上角。
- **模式切换不生效**：方案下拉原来只切换编辑器，运行中的控制不会跟着换；现在运行中直接后台 `StartProfile` 切换，未启用时保存为默认方案。
- **应用半套状态**：曲线「应用」只保存曲线、PL「应用」只写 PL；现在顶部「应用全部」先校验整单再保存，PL 失败会保留草稿可重试，风扇部分成功/失败在日志与状态行分别说明。
- **窗口最小化后再次启动唤不起来**：单实例唤起只调用 `Show()`，最小化状态不会恢复；现先恢复 `WindowState.Normal` 再 `Show/Activate`。
- **启用开关被定时器改回**：有草稿时勾选“启用”会弹确认，模态期间每秒刷新仍按真实运行状态改写复选框；询问与后台应用期间暂停该同步，应用完成后再对齐。
- **开机自启任务在电池模式下不可靠**：原计划任务默认 `DisallowStartIfOnBatteries=True`、`StopIfGoingOnBatteries=True`、执行时限 72 小时；现在改为允许电池启动、拔电不停止、执行时限无限、错过登录后补启动、优先级 Normal。
- **重启后 inpoutx64 未加载，风扇控制接管失败**：`inpoutx64`/`PawnIO` 默认 DEMAND_START，重启后设备打开返回 Win32=2，`引擎启动` 报 FC-5011，风扇一直固件自动。服务已设为 Automatic；`InpOutClient`/`PawnIoClient` 在打开失败（Win32=2）时用 `sc start` 兜底并重试一次（`DriverService`）。
- **厂商控制中心争用 EC 导致反复降级**：`StarCenter.Next --autostart` 轮询 EC 造成 `FC-2001 EC 有未取走的输出`，控制每 10–20 秒降级/安全模式。已移除其自启（备份原 Run 值）并退出；`EcController.Exchange` 遇到残留 OBF 先消费一次再重试，容忍偶发第三方读取。

### Verified

- PawnIO **2.2.0 已安装**（服务 `PawnIO` Running、namazso 签名有效）；管理员 `fanctl pl show` 读到 PL1 38 W / PL2 45 W / 8 s，`fanctl doctor` 读到 CPU 54 °C、风扇 2255 / 2202 RPM、EC 0x03；主窗口「读取」显示同值。PL 写入/锁定与看门狗仍未真机验收。

## [0.1.0] - 2026-12-08

### Added

- 应用图标 `src/FanControl.App/app.ico`（蓝底白色风扇，7 种尺寸），嵌入 exe 并用于托盘；`FanControl.exe --create-shortcut` 与 `tools/create-shortcut.ps1` 创建桌面快捷方式。
- PawnIO 自写 EC 模块源码 `src/PawnIoModules/MechrevoPTLEC.p`（仅 0x68/0x6C）与集成文档 `docs/PAWNIO-MODULE.md`（编译、签名、上游提交、接入步骤）。
- 发布脚本 `build/publish.ps1`：单文件产出 `FanControl.exe` / `fanctl.exe`；`fanctl --version` 输出版本 + 提交哈希。
- 状态窗口：托盘双击打开，每秒刷新状态/温度/双转速/目标/方案/EC 模式，可一键恢复自动。

### Changed

- 文件拆分：`EcController.cs` 335→259（新增 partial `EcController.Rpm.cs`）、`AcousticTests.cs` 326→156（新增 partial `AcousticTests.Pulse.cs`），全仓库单文件 ≤300 行。
- 新增 `FanControl.Host.FanRuntime`，CLI 与托盘共用唯一硬件组装入口；配置→曲线/调参收敛到 `ConfigExtensions`。
- 错误码收敛到 `ErrorCodes`（34 处引用），新增架构测试（程序集引用、UI 依赖、错误码唯一性）。
- CLI 重构：`Program.cs` 852→56 行，命令拆到 `Commands/TelemetryCommands.cs`、`WriteCommands.cs`、`LoadTestCommand.cs`、`MicCommand.cs`；参数解析移到 `CliOptions`，`--out` 落盘移到 `CliReporter`。命令名、参数、输出与退出码不变。
- 控制策略：EMA α 0.3→0.2、目标死区 150 RPM、控制下限 1000 RPM；脉冲测试最大上升 392→272、回落 1021→626、脉冲 2→0。

### Added

- 常驻托盘：`FanControl.App`（WinForms，`requireAdministrator`），启动先起 Engine 再建托盘；菜单支持方案切换、恢复自动、开机自启、打开配置、退出；`--selftest` 无界面自检；`startup.log` 记录启动阶段。
- 开机自启：计划任务 `FanControl`（ONLOGON + Highest），`--install-autostart` / `--remove-autostart`。
- `fanctl curve show|set`：自定义温度→转速曲线（校验后写入配置，`apply --profile` 生效）。
- PL 功耗墙：`PowerLimitRules`（校验/量化）、`PowerLimitMsr`（MSR 0x610 编解码）、`MsrPowerLimit`、`fanctl pl show|set`；实机读出 38/45/8 并回读一致。
- `fanctl apply`：按配置方案跑闭环控制（`--profile`/`--duration`/`--yes`），`ControlTuning` 承载下限/上限/限速/死区。
- 配置持久化：`AppConfig`（schemaVersion/方案/控制参数）、`JsonConfigStore`（原子写、损坏备份回退）、`fanctl config show|path|reset`；4 个配置测试。
- 音频采集（winmm，16-bit PCM）与 `fanctl mic`（设备列表/电平 dBFS）。
- `fanctl stall`：逐档降速找最低不停转速；`fanctl pulse`：瞬时负载下检测转速脉冲。
- **闭环控制**：`ControlEngine` 支持曲线模式（温度 EMA 0.3 → 曲线 → 峰值限幅 → 800 RPM/s 限速 → `D7/D8`），写入失败立即 `D5/10` + SafeMode；`fanctl control` 实机验证。
- `FanLimits`（7163/6933 RPM 硬上限）、`FanCurve`（插值 + 校验）、`FanRampLimiter`（800 RPM/s 限速），6 个策略测试。
- `fanctl target`：按硬上限限幅后下发 `D7/D8`，实机验证不超峰。
- `fanctl loadtest`：满核负载 + 自动模式监测（RAPL 功耗、温度、双转速、PL1/PL2），输出 CSV 与峰值摘要。
- `MsrTelemetry`：RAPL 功耗、CPU 温度、PL1/PL2 只读遥测。
- 仓库骨架：`Domain` / `Abstractions` / `Drivers` / `Engine` / `Cli` / `Tests`，构建与测试脚本、S0–S3 分级文档体系。
- PawnIO 客户端（设备打开、模块加载、按函数名执行）与内嵌 `IntelMSR.bin`、`LpcIO.bin`（LGPL-2.1）。
- inpoutx64 后端与共用 `NativeIo`；`IPortIo` / `IClock` 抽象。
- `EcController`：初始化（含残留 OBF 清理）、`E7/11` 读模式、`D5/16–19` 读转速、`D6` 直接 PWM、`D7/D8` 目标 RPM、`D5/10` 恢复自动、`ReadRpmBytes`。
- `ControlEngine`：1 Hz 只读监控、不可变快照、3 次失败降级 / 10 次安全模式。
- `fanctl`：`doctor`、`write-test`、`auto`、`sweep`、`rpm-test`（后两者用于标定）。
- 自定义测试运行器（中文断言、`artifacts/test-logs/*`、`failures/*.log`）；26 个软件测试。

### Fixed

- **转速检测反转**：本机 EC 直接返回 RPM（1:1），旧的 `2156250/count` 公式把“越快”算成“越慢”。
  已改为直接取值，并用 `D7` 目标 4000 → 读回 3930 验证；修正后待机读数 ≈2695/2591 RPM。

### Findings

- PawnIO 官方模块端口白名单不含 EC 所需的 0x68/0x6C（实机 `ioctl_pio_inb(0x6C)` → Win32=5）。
- PawnIO 仅管理员可访问；EC 端口改走 inpoutx64（ADR-006）。
- `IntelMSR` 写白名单包含 `MSR_PKG_POWER_LIMIT(0x610)`，PL 控制可用。
- `D6` 写入生效：raw 30/90/150/193 → 1480/4000/5850/6900 RPM；`D5/10` 可恢复自动。
- `D7/D8` 闭环生效：目标 4000 RPM → 读回 3930。

### Verified

- EC 初始化成功，模式 `0x03`，待机 ≈2600–2700 RPM。
- 写入 → 读回 → 恢复自动的完整链路在真机通过，探针退出码 0。
- 自动控制负载测试（16 线程 120 s）：PL1 38 W / PL2 45 W，峰值 50.6 W，末 30 s 均值 37.9 W；最高温度 88 °C；最高转速 7163 RPM。
- 峰值限幅验证：请求 9000 RPM → 限幅 7163/6933 → 实测峰值 7139/6911，未超限；`D5/10` 恢复自动。
- 闭环实机：20 s 内目标 5333→4100 RPM，实测跟随 ±200–500 RPM，停止后恢复自动。

# PITFALLS — 踩过的坑

> 重要级：**S0/S1（排查异常、写新驱动前必读）**
> 格式固定：编号 · 严重级 · 症状 · 根因 · 做法 · 证据

---

## P-01 · S1 · `dotnet` 找不到 SDK

- **症状**：`dotnet build` 报 “No .NET SDKs were found”，但 `dotnet --list-runtimes` 正常。
- **根因**：机器 PATH 里 `C:\Program Files\dotnet\`（只有运行时）排在用户级 SDK 目录之前。
- **做法**：统一用 `build\verify.ps1`；它按 `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe` 找 SDK。
- **证据**：`(Get-Command dotnet).Source` → `C:\Program Files\dotnet\dotnet.exe`。

## P-02 · S1 · PowerShell 脚本解析报错、中文乱码

- **症状**：`verify.ps1` 报 `Unexpected token`，错误信息里的中文是乱码。
- **根因**：Windows PowerShell 5.1 按 ANSI 读取无 BOM 的 UTF-8 脚本。
- **做法**：`.ps1` 只用 ASCII；或保存为 UTF-8 with BOM。`.cs`/`.md` 不受影响。
- **证据**：本次 `build/verify.ps1` 首版即因此报错。

## P-03 · S1 · PawnIO 打开失败（Win32=5）

- **症状**：非提权进程打开 `\\?\GLOBALROOT\Device\PawnIO` 失败。
- **根因**：设备默认 ACL 只授予管理员。
- **做法**：探测与写入进程必须提权；后续要决定“主程序提权”还是“服务 + UI 分离”。
- **证据**：驱动源码 `driver.cpp` 使用 `IoCreateDevice`（未显式放宽 DACL）。

## P-04 · S1 · 换了模块却还在用旧句柄

- **症状**：加载第二个模块后，调用函数返回 `STATUS_INVALID_PARAMETER` / 找不到函数。
- **根因**：PawnIO 一个句柄只承载一个模块，`LoadBinary` 覆盖当前模块。
- **做法**：每个模块独立 `Open` + `Load`，用完 `Dispose`。
- **证据**：LHM 的 `LpcIo`/`IntelMsr` 各自持有独立 `PawnIo` 实例。

## P-05 · S0 · PawnIO 现有模块无法访问 EC 的 0x68/0x6C

- **症状**：`ioctl_pio_inb(0x6C)` 返回 `STATUS_ACCESS_DENIED`（或 `DEVICE_NOT_READY`，若没先 `select_slot`）。
- **根因**：`LpcIO.p` 的 `is_port_allowed()` 只允许 Super I/O 端口与其 BAR；`LpcACPIEC.p` 硬编码 0x62/0x66。0x68/0x6C 不在任何允许集合内。
- **做法**：见 `DECISIONS.md` ADR-006：MSR 走 PawnIO，EC 端口改走 inpoutx64。
- **证据**：`LpcIO.p` L171–194、`LpcACPIEC.p` L21–23；2026-12-08 实机 `ioctl_pio_inb(0x6C)` 返回 Win32=5。

## P-06 · S2 · 自动化里拉 UAC 会被取消

- **症状**：`Start-Process -Verb RunAs` 报 “The operation was canceled by the user”。
- **根因**：UAC 弹在安全桌面，无人确认或误点“否”。
- **做法**：给用户一键脚本（`tools/install-pawnio.cmd`），不要反复自动弹窗。
- **证据**：2026-12-08 首次安装尝试。

## P-07 · S0 · WinRing0 已被微软列入易受攻击驱动名单

- **症状**：系统更新或开启“内存完整性”后，旧程序无法打开驱动。
- **根因**：WinRing0 提供任意端口/物理内存访问。
- **做法**：本项目弃用，迁移到 PawnIO（但见 P-05 的能力限制）。
- **证据**：微软推荐驱动阻止列表；旧项目依赖 NBFC 自带驱动。

## P-08 · S0 · 转速公式错误，把“越快”读成“越慢”

- **症状**：写入 raw 193 时风扇明显满速、声音很大，程序却显示 312 RPM；梯度扫描里 raw 越大读数越小。
- **根因**：照搬参考项目的 `RPM = 2156250 / count`。本机（BIOS 1.00）EC 直接返回 RPM 数值本身，套用倒数公式后单调性被反转。
- **做法**：`EcRpm.FromCount` 直接返回原值（上限 16000）。验证方法：`D7` 设目标 4000 RPM → 读回 3930，说明是 1:1。
- **证据**：`artifacts\sweep.txt`（raw 30/90/150/193 → 1480/4000/5850/6900）、`artifacts\rpm-test.txt`。
- **教训**：**先用已知目标验证编码，再谈控制策略**；不能只看数值“像不像”。

## P-09 · S1 · 麦克风电平不随转速变化，声学判定失效

- **症状**：风扇目标从 3000 降到 600 RPM，麦克风阵列全程恒定 **-54.0 dB**（Realtek 麦克风恒 -78 dB）。
- **根因**：Windows 音频增强（降噪/AGC/回声消除 APO）或麦克风拾音位置，导致采集流里听不到风扇噪声。
- **做法**：声学暂不作为判据，停转/脉冲一律以 EC 转速为准；后续若要声学，需要 WASAPI raw 模式或关闭音频增强。
- **证据**：`artifacts/stall-test.txt` 全程 -54.0 dB；`fanctl mic` 对两设备实测。

## P-10 · S1 · 批量改源码把中文写坏

- **症状**：用 PowerShell 批量替换错误码后，9 个文件编译报 `CS1010 常量中有换行符` / `CS8086 内插字符串未转义`。
- **根因**：Windows PowerShell 5.1 的 `Get-Content`/`Set-Content` 默认按 ANSI 处理无 BOM 的 UTF-8，中文被拆成非法字节，引号与花括号随之错位。
- **做法**：批量改源码一律用 `[IO.File]::ReadAllText(path, UTF8)` + `WriteAllText(path, text, UTF8(no BOM))`，且**改完立刻编译**；损坏时 `git checkout -- src` 回滚重做。
- **证据**：本次错误码收敛（19 个码、34 处引用）第一遍即触发，回滚后改用 .NET API 一次通过。

## P-11 · S2 · `verify.ps1` 被 PowerShell 执行策略拦住

- **症状**：`.\build\verify.ps1` 报“无法加载文件 … 在此系统上禁止运行脚本”（SecurityError）。
- **根因**：本机执行策略各 Scope 均为 Undefined（默认 Restricted）。
- **做法**：在当前进程临时放开，不改机器策略：`Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force`，再运行脚本。
- **证据**：2026-12-08 本轮首次运行 `verify.ps1` 即触发；进程级 Bypass 后正常。

## P-12 · S1 · 临时 `$env:APPDATA` 不能隔离 CLI 的配置路径

- **症状**：为端到端测 `fanctl` 把 `$env:APPDATA` 指向临时目录，`fanctl config path` 仍指向 `C:\Users\<user>\AppData\Roaming\FanControl\config.json`，测试改动写进了真实配置。
- **根因**：`Environment.GetFolderPath(SpecialFolder.ApplicationData)` 在 Windows 上走已知文件夹 API，不跟随子进程的 `APPDATA` 环境变量。
- **做法**：测 CLI 前备份真实 `config.json`，跑完还原；或给工具加 `--config <path>`；测试代码一律用 `new JsonConfigStore(临时路径)` 显式指定文件。
- **证据**：2026-12-08 本轮 `fanctl profile add/delete` 误改真实配置（已删除测试方案、恢复 `activeProfile=balanced`）。

## P-13 · S0 · 重启后 `inpoutx64` 未加载，开机接管失败

- **症状**：重启登录后 FanControl 托盘正常起来，但风扇一直是固件自动（很吵）；`startup.log` 显示 `引擎启动 打不开 inpoutx64：服务未启动`，`fancontrol-*.log` 没有 `首次下发目标`。
- **根因**：`inpoutx64` 服务是 `DEMAND_START`，重启后不会自动加载；`InpOutClient.Open` 只调 `CreateFile`，不会启动服务。`PawnIO` 同样是 `DEMAND_START`（本次靠设备打开顺带启动，但同样不可靠）。
- **做法**：
  1. `sc config inpoutx64 start= auto`、`sc config PawnIO start= auto`（管理员）；
  2. 代码在 `CreateFile` 返回 Win32=2 时用 `sc start <服务>` 兜底并重试一次（`DriverService.TryStart`）。
- **证据**：2026-12-08 18:10 重启，Main→引擎失败 5956 ms、无接管；改 Automatic 后 18:12:58 冷启动进程（非重启）引擎 OK 135 ms、首次下发 370 ms、目标 1867 RPM。

## P-14 · S1 · 厂商控制中心 StarCenter 与 FanControl 争用 EC

- **症状**：控制启动后周期性 `Degraded` / `SafeMode`，日志 `FC-2001 EC 有未取走的输出，拒绝发送新命令`；风扇在手动与固件自动之间来回切换。
- **根因**：`StarCenter.Next.exe --autostart`（MECHREVO 控制中心）持续轮询 EC 0x68/0x6C，OBF 被它置位或未取走，FanControl 的下一条命令被拒绝。
- **做法**：
  1. 移除 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\StarCenter.Next` 自启并退出进程（原值备份 `artifacts\update\starcenter-run-backup.txt`，需要时手动启动控制中心）；
  2. `EcController.Exchange` 遇到 OBF 先消费一次并重新确认空闲，再发命令（容忍偶发第三方读取）。
- **证据**：2026-12-08 停掉 StarCenter 后 80+ 秒无 EC 错误；此前 18:13–18:16 每 10–20 秒一次降级/安全模式。
## P-15 · S2 · 时间窗只能编码 1/2/4/8/16 秒

- **症状**：把 PL 时间窗改成 12 s 并点「应用全部」，PL 卡片回读变成 8 s，看起来“改了不生效”。
- **根因**：MSR 0x610 的时间窗是 2^n/1024 编码，硬件只能表示 **1/2/4/8/16 s**；UI 允许 1–16 任意整数，写入时 `NearestEncodableSeconds` 把 12 取成 8，回读与设定不一致。
- **做法**：
  1. `PowerLimitRules.IsEncodableSeconds` 暴露可编码集合；
  2. UI 输入非可编码值时自动吸附到最近值，并在 PL 卡提示“只支持 1/2/4/8/16 s”；
  3. `ConfigDraftComposer` 与 `fanctl pl set/lock` 直接拒绝，并提示最接近值；新增 2 条测试。
- **证据**：2026-12-08 配置为 12 s、锁定日志打印 12 s、硬件回读 8 s；0.3.1 修复后 `fanctl pl set --pl-seconds 12` 退出 64 并提示“最接近的是 8 s”。

## P-16 · S0 · 重装系统后缺 inpoutx64，引擎“静默 Stopped”

- **症状**：重装 Windows 后装好 FanControl，双击图标有托盘、有主窗口，但状态卡永远是
  `状态：Stopped / 方案：未控制 / CPU：- / 风扇：-/- RPM / EC 模式：-`；点「启用风扇控制」提示
  `启用失败：打不开 inpoutx64：服务未启动（sc start inpoutx64）`。
- **根因**：
  1. `inpoutx64` 是 EC 端口后端（ADR-006，PawnIO 白名单不含 0x68/0x6C），而它**不在备份包/安装包里**；
     重装系统后没人装它，`\\.\inpoutx64` 打开失败，`FanRuntime.Start` 要求 PawnIO + inpoutx64 **同时**成功，因此必然失败。
  2. 首次启动时 PawnIO 驱动可能**还没装完**（实测差 4 s），那次启动注定失败，而引擎失败后不会自动重试。
  3. 0.3.5 之前 `StartProfile` 失败只写 `Status`（界面一行字），**不落日志**，所以 `fancontrol-*.log`
     里只有 driver 的 warn，看不出主因。
- **做法**（0.3.6）：
  1. 装 inpoutx64（README「环境要求」），`sc config inpoutx64 start= auto`；
  2. 托盘启动前 `DriverProbe.WaitUntilReady` 等驱动（服务没装则立即返回，不空等）；
  3. `RuntimeController.StartProfile` 失败写 `FileLog.Warn("control", "引擎启动失败：" + error)`（带错误码与 Win32 详情）；
  4. 主窗口状态行在非 Monitoring 时直接显示原因，不再只有 `Stopped`；
  5. 安装器装完检查 `HKLM\SYSTEM\CurrentControlSet\Services\{PawnIO,inpoutx64}`，缺失时弹窗/静默输警告；
  6. 新增 3 条 `DriverProbe.WaitUntil` 单测（注入探测函数，不碰硬件）。
- **证据**：2026-12-14 重装系统（01:23）后 03:15:31 首次启动，`startup.log`
  `引擎启动 打不开 PawnIO 设备：驱动未安装或未启动`（PawnIO 03:15:35 才装）；`fancontrol-20261214.log`
  多条 `inpoutx64 服务未运行，尝试 sc start`；`sc query inpoutx64` → `FAILED 1060`（服务不存在）。

## P-17 · S1 · EC 充电上限：标准 0x80 读 EC RAM 这条路本机不通（待定位真实通道）

- **症状**：`tools\ec-battery-probe.ps1` 只读探测（ACPI EC 命令 0x80）——PM2 接口（0x6C/0x68）对任何地址
  都返回 0（0x0000–0x00FF、0x0700–0x0800 全是 0）；ACPI EC 接口（0x66/0x62）写 0x80 后等不到 OBF，
  状态恒 0x00（查询命令 0x84 后状态变成 0x08）。
- **背景（查证，非本机实测）**：机械革命同门机型（无界14X）的充电上限是 EC RAM `0x07B9`（60–100）
  加 `0x07C3`/`0x0742` 门控，Linux 下通过 ACPI 方法 `\_SB.INOU.ECRR/ECRW` 访问（Uniwill 文档：
  `INOU0000` 设备的 EC RAM 字节读写，地址 ≤0xFFF）；另一条 Windows 路径是 Uniwill WMI 类
  `AcpiTest_MULong.GetSetULong(Data)`（`Data` = 地址(16) | 数据(16) | 操作(0x0100 读/0x0000 写)<<32）。
- **本机现状**：PnP 里**没有** `INOU0000`，`root\wmi` 里**没有** `AcpiTest_MULong`；只有通用
  `ACPI\PNP0C14\HWMI`（`OemWMIMethod` 实例 `HWMI_0/_1`，方法 `OemWMIfun/OemWMIfunEx`），
  没有厂商 MOF 类。也就是说本机是另一套 EC/ACPI 接口，不能照搬同门机型的偏移量或 WMI 通道。
- **结论**：**不要**在确认通道前写 `0x07B9`/`0x07C3`。
- **下一步**：
  1. ~~找到本机 ControlCenter，观察它如何设置充电上限~~ **关闭（2026-12-14，用户确认）**：
     本机 ControlCenter **没有充电上限选项**，厂商这条入口不存在，不用再查；
  2. 取 DSDT 里 `HWMI` 设备与相关 `_WED`/`_WDG` 的方法编号和参数，或找 EC 私有命令；
  3. 通道确认后再实现写路径，先只读回读，再写，写后回读比对，并提供一键恢复 100%。
- **状态**：厂商通道已排除；只剩 DSDT/EC 级逆向，风险与工作量都高，**暂不实现**。
- **2026-12-14 线索更新（同主板项目，未本机实测）**：GitHub `kylecug/xingyao-perf`
  （同为 `XINGYAO Series-P916F-PTL` / Core Ultra X7 358H，BIOS 1.01）验证了本机的充电阈值走
  **PM2 厂商命令**（与风扇同一组 0x68/0x6C 端口，**不是** 0x80 EC RAM）：
  读 `F1 12/13/14` = 启用标志 / 下限（停止充电 %）/ 上限；写顺序 `F1 10` 关闭 → `F3 <upper>`
  → `F2 <lower>` → `F1 11` 启用（F2/F3 有回显校验）。实测设 80% 充到 79% 停充、关机重启后保持。
  来源标注为 `clmslgs/open-revo` `ptl_pmc.rs`（PR #166，BIOS 1.00）。
  下一步：先在本机只读 `F1 12/13/14` 确认，再实现 80–100 可调 + 一键恢复 100。
- **2026-12-14 本机已实现并实测**：本机（BIOS 1.00）只读 `enabled=0 lower=0 upper=0`；写入 80% 后回读
  `enabled=1 lower=80 upper=100`（`fanctl battery set --limit 80 --yes`）。实现见 HARDWARE.md §9、
  `EcController.Battery.cs`、`BatteryChargeRules`；`fanctl battery show|set|off` 与主窗口「电池充电上限」卡片。
- **2026-12-14 插电验证**：上限 88% 时，插入电源后 Windows 读数停在 87%（`AC=True Charging=False ChargeRate=0`，
  与设定值差 1%，和 xingyao-perf 的 80%→79% 一致）；临时改 90% 后 20 s 内恢复充电（ChargeRate≈34.9 W），
  改回 88% 后 12 s 内停止（ChargeRate=0）。

## P-18 · S2 · 最小化再还原后主窗口布局错乱

- **症状**：主窗口最小化后切回，卡片变大/内容溢出窗口底部、电池卡片消失，需再切换一次才恢复。
- **根因**：`MainForm.OnResize` 在最小化期间也调用 `ApplyBreakpoint`，用最小化时的 0/异常宽度重算宽窄断点，
  并把 `AutoScroll`/`AutoSize`/`Dock` 切到窄屏模式；还原时 `_wide` 缓存与容器状态不同步，布局错位。
- **做法**（0.4.3）：`OnResize` 在 `WindowState == Minimized` 时直接返回；`ApplyBreakpoint` 也忽略最小化状态；
  滚动从窗体移到 `_content` 面板，状态栏固定在窗口底部，不再依赖 `AutoSize`/`Dock=Top` 切换。
- **证据**：2026-12-14 用户复现，截图 `diag\ui-before.png`（溢出）对比修复后 `diag\ui-after-restore.png`（正常）。

## P-19 · S2 · 自绘控件在 200% DPI 下的三个坑

- **子控件的 `DeviceDpi` 在构造期还是 96**：`LogicalToDeviceUnits` 会算出 1× 尺寸（窗体侧的 `LogicalToDeviceUnits` 才是真实 2×），
  自定义控件的布局/留白要在有句柄后或用窗体侧换算，否则 96 DPI 快照正常、192 DPI 实机错位。
- **透明背景 + `TextRenderer.DrawText`**：在 192 DPI 实机上文字会带黑底；自绘控件文字用 `Graphics.DrawString`（透明底），
  或干脆把文字拆到普通 `Label`（0.4.4 的 `ToggleSwitch` 采用后者）。
- **圆角按钮不能只画圆角矩形**：`BackColor = Transparent` 的 Button 圆角外会露出黑块；必须先在 `OnPaint` 里用所在容器的
  实色铺满客户区再画圆角（见 `PillButton.FillSurfaceBackground`）。

## P-20 · S2 · 方案内容扩展后旧配置的读取入口

- **背景**：0.5.0 起 `FanProfileConfig` 多了可空 `PowerLimit` / `BatteryCharge`；旧配置只有顶层 `PowerLimit` / `BatteryCharge`。
- **坑**：任何绕过 `JsonConfigStore.Load` 直接构造/反序列化 `AppConfig` 的路径，方案里的这两个字段都可能是 null；
  直接用 `profile.PowerLimit.Pl1Watts` 会 NRE，或读到 null 后把全局设置写成空。
- **做法**：统一用 `AppConfig.PowerLimitFor(profile)` / `BatteryChargeFor(profile)` 取有效值；`JsonConfigStore.Load` 调
  `NormalizeProfiles()` 迁移并同步全局镜像；写回用 `ConfigDraftComposer` / `ProfileEditor.Update` / `WithActiveProfileSettings`。
- **另一个坑**：配置文件实际是 **PascalCase**（`JsonSourceGenerationOptions` 未设命名策略）；测试里若用 camelCase
  手写 JSON，会被当成非法/空配置回退——`ConfigTests` 里几条 `*_FallsBack` 用例就是这种“非法内容”样本。

## P-21 · S3 · WinForms 自绘卡片不要做缩放/投影动画

- **症状**：卡片悬停“放大”只放大了背景表面，里面的子控件不跟着缩放，看起来像内边距被压扁；自绘多层投影在浅色背景上容易脏；
  开关的“内阴影”线在 200% DPI 实机上被看成开关底部多了一条横线。
- **结论**（0.5.1）：按用户要求全部取消——卡片改为扁平白底 + 细边框，按钮只保留即时颜色变化，开关为纯色轨道 + 白圆钮，滑块静态；
  曲线当前工作点直接跟随实时值。WinForms 子控件是独立窗口，缩放/投影类动画要么只作用于背景，要么需要整套自定义控件，成本高且易出伪影。
- **证据**：2026-12-14 探测报告 `artifacts\ec-battery-probe\ec-probe-20261214-190808.txt`
  （PM2 0x80 全 0）、`ec-probe-20261214-190933.txt`（ACPI 0x66/0x62 OBF 超时）；
  `Get-CimClass root\wmi AcpiTest_MULong` → 不存在；`Win32_PnPEntity` 无 `INOU*`。

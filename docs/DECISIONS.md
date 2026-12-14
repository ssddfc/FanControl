# DECISIONS — 架构决策记录（ADR）

> 重要级：S3（参考）。新决策追加在末尾，不改写历史。

---

## ADR-001 · 驱动层改用 PawnIO

- **日期**：2026-12-08
- **背景**：旧版依赖 NBFC 自带 WinRing0；该驱动已被微软列入易受攻击驱动名单，系统更新后可能被拦。
- **决定**：驱动层使用 PawnIO（签名驱动 + 官方签名模块）。
- **代价**：PawnIO 只允许管理员进程访问；模块能力受官方签名模块限制（见 ADR-006）。
- **状态**：部分成立（MSR 可用，EC 端口受限）。

## ADR-002 · 拆成 8 个程序集

- **日期**：2026-12-08
- **背景**：旧项目单文件最大 1756 行，同一套 EC 协议复制 8 遍。
- **决定**：Domain / Abstractions / Engine / Drivers / ViewModels / App / Cli / Tests。
- **理由**：用编译器强制依赖方向；每个文件 ≤300 行，便于人和 AI 局部理解。
- **代价**：项目数偏多，构建仍有约 3–6 秒。

## ADR-003 · 零 NuGet 依赖

- **日期**：2026-12-08
- **决定**：不引入第三方包；JSON 用 `System.Text.Json`，日志与测试自写。
- **理由**：离线可构建、供应链面小、失败格式可完全自控。
- **代价**：没有 xUnit、Serilog 的现成能力，需要自己维护约 200 行测试框架。

## ADR-004 · 自定义测试运行器

- **日期**：2026-12-08
- **决定**：自写反射运行器，输出中文 + 错误码 + 每次运行日志目录。
- **理由**：满足“测试必须有报错和日志文件”，且不依赖 NuGet。
- **代价**：无参数化用例、无并行、无覆盖率统计（后续可补）。

## ADR-005 · 提权形态（未决）

- **背景**：PawnIO 只允许管理员访问，旧版“双击即用”不再成立。
- **选项**：
  - A. 主程序清单 `requireAdministrator`，开机自启用计划任务“最高权限”；
  - B. SYSTEM 服务持有驱动 + 普通权限 UI 走命名管道。
- **倾向**：先用 A 打通，P4 再评估 B。
- **状态**：待定（等 EC 访问方案确定后一并决定）。

## ADR-006 · EC 0x68/0x6C 端口访问（已定：混合后端）

- **背景**：PawnIO 官方模块的端口白名单不包含 0x68/0x6C（PITFALLS #P-05），而风扇控制必须访问这两个端口。
- **实机证据（2026-12-08，管理员）**：
  - PawnIO：`select_slot(0)` OK，`ioctl_pio_inb(0x6C)` → **Win32=5 ACCESS_DENIED**；
  - inpoutx64：读取 `0x6C=0x00`、`0x68=0x04`，正常。
- **决定（临时）**：
  - **MSR / PL / 温度 → PawnIO（`IntelMSR`）**；
  - **EC 端口 → inpoutx64**（本机已安装，SHA256 与参考项目一致，需管理员）。
- **理由**：PawnIO 拿不到 EC 端口，写模块求签名周期不可控；inpoutx64 已验证可用，先打通功能。
- **长期**：自写 `MechrevoPTLEC` PawnIO 模块（只暴露 EC 读/写/命令），提交上游由 namazso 签名后替换 inpoutx64。
  **进展（2026-12-08）**：模块源码已写好（`src/PawnIoModules/MechrevoPTLEC.p`，只放行 0x68/0x6C），编译/签名/接入步骤见 `docs/PAWNIO-MODULE.md`；签名与实机验证依赖上游。
- **代价**：同时装载两个内核驱动；inpoutx64 属旧式驱动，风险与 WinRing0 同级。
- **状态**：已定（临时方案），长期项进 ROADMAP。

## ADR-007 · 方案用 `kind` 区分曲线与固定转速

- **日期**：2026-12-08
- **背景**：P1 需要“手动固定转速”，同时保留现有曲线方案；方案要能共存、可切换、可持久化。
- **选项**：
  - A. 每个方案增加 `kind`（curve / fixed）＋`fixedRpm`；
  - B. 在 `control` 里加“全局固定转速”开关，脱离方案体系。
- **决定**：A。`FanProfileConfig.Kind` 缺省 `"curve"`，旧配置无字段时按曲线加载；Engine 侧抽出 `ITargetRpmSource`（`FanCurve` / `FixedRpmTarget`），固定转速仍走限幅、800 RPM/s 限速与 SafeMode。
- **理由**：方案是用户可见的最小切换单位，固定转速天然属于方案；用接口隔离避免 Engine 里出现分支。
- **代价**：配置 schema 增加字段。**降级风险**：v0.1.0 不认识 `kind`，会把 `curve: []` 的固定方案判为非法，回退默认配置并备份；需要回退版本时先手工删除固定方案。
- **状态**：已实施（`ProfileEditorTests`、`ConfigTests`、固定转速引擎用例）。

## ADR-008 · PL 漂移看门狗策略

- **日期**：2026-12-08
- **背景**：实测固件/厂商服务会改写 MSR 0x610；用户要求“锁定后保持”，但不能与固件无限对写。
- **决定**：
  - 每 10 s 读一次，PL1/PL2 与目标差 >0.5 W 才重写；
  - 重写后回读，差 >1.5 W 计一次“被改回”，连续 5 次停止；
  - 连续 3 次读/写失败停止；
  - 停止保留当前 PL，不回滚；锁定值写入 `config.json`，托盘启动时恢复；
  - CLI 只负责写一次并落盘，不常驻。
- **理由**：10 s 是漂移可见性与驱动负载的折中；停止上限保证失败可观测、可恢复。
- **代价**：最长 10 s 的漂移窗口；关闭托盘后无人监视。
- **状态**：已实施，软件测试覆盖；**未真机验收**（本机 PawnIO 未安装）。

## ADR-009 · 配置单一所有权

- **日期**：2026-12-08
- **背景**：`MainForm` 与 `RuntimeController` 原来各持一份 `AppConfig`。新增/删除方案后，运行时“记住激活方案”会用旧副本保存，可能把新方案覆盖掉。
- **决定**：保存成功后统一调用 `RuntimeController.SetConfig` 同步内存副本并触发 `ConfigChanged`；托盘据此重建方案菜单；运行时不再用旧快照写盘。
- **代价**：事件驱动的额外刷新（每秒定时器仍保留）。
- **状态**：已实施。

## ADR-010 · 统一应用模型（草稿 + 应用全部）

- **日期**：2026-12-08
- **背景**：曲线卡与 PL 卡各自有「应用」，模式下拉只切换编辑器不切换控制；用户看到“曲线已应用、PL 没应用”“切了模式风扇不变”的半套状态。
- **决定**：
  - 曲线/固定转速/PL/电池字段都只是草稿；右上角「应用全部」一次校验（`ConfigDraftComposer`）、一次保存，再后台依次写 PL、写/关电池上限、按需重启/启动风扇控制。
  - 方案下拉只切换编辑对象（载入整套方案内容，不立即写硬件）；切换/打开方案管理前若有草稿需确认丢弃。
  - 「启用风扇控制」无草稿时直接后台启停；有草稿时询问是否先应用。按钮状态始终以 `RuntimeController.ActiveProfile` 为准。
  - 状态栏「读取」只读取、不写硬件；写硬件只发生在应用/启用/托盘切换方案。
- **代价**：应用是单次较长操作（PL + 电池 + 风扇），失败时配置已保存但保留草稿可重试。
- **状态**：已实施；`ConfigDraftComposerTests`、`ProfileContentTests`、`UiApplyTests` 覆盖。

## ADR-011 · 方案 = 风扇 + 功耗 + 电池的完整配置

- **日期**：2026-12-14
- **背景**：用户希望“方案”是可保存、可自定义名称与内容的完整预设，而不是只包含风扇曲线；切换方案应同时决定功耗墙与电池上限。
- **决定**：
  - `FanProfileConfig` 增加可空 `PowerLimit` / `BatteryCharge`；`JsonConfigStore.Load` 调 `AppConfig.NormalizeProfiles()` 把旧配置的全局设置迁入各方案，并把全局字段同步为默认方案的值（兼容旧 CLI/旧读取代码）。
  - 新代码读取方案设置统一用 `AppConfig.PowerLimitFor(profile)` / `BatteryChargeFor(profile)`；写入通过 `ConfigDraftComposer` / `ProfileEditor.Update` / `WithActiveProfileSettings`，同步更新全局镜像。
  - `ConfigDraftComposer.Compose` 增加可选电池参数（旧调用不传时保留方案原电池设置）；`ProfileEditor.Add/Update` 支持完整内容与校验（PL：`PowerLimitRules`；电池：`BatteryChargeRules`，越界返回 FC-6004）。
  - 主窗口「应用全部」是唯一写硬件的 UI 入口（PL + 电池 + 风扇）；托盘切换与启动按方案内容重放。
- **代价**：旧格式与 `powerLimit`/`batteryCharge` 顶层字段仍需保留；新增方案字段可空带来的回退逻辑集中在 `AppConfig`。
- **状态**：已实施；`ProfileContentTests`、`ConfigTests`、`UiApplyTests` 覆盖。

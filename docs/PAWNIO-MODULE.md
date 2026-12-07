# PAWNIO-MODULE — 自写 EC 模块（替换 inpoutx64）

> 重要级：S1。最后核对：v0.1.0 · 2026-12-08

## 1. 为什么

当前 EC 端口访问依赖 `inpoutx64`（旧式驱动，允许任意端口 I/O）。长期目标是换成 PawnIO 模块：

- PawnIO 驱动是签名的，模块只能访问白名单内的端口；
- 模块把我们需要的两个端口写死（0x68 / 0x6C），不暴露任意 I/O；
- 握手、超时、命令编码仍留在 C#，已有 59 个测试覆盖，不需要重写。

## 2. 模块

源码：`src/PawnIoModules/MechrevoPTLEC.p`

| 项目 | 值 |
|---|---|
| 语言 | Pawn（PawnIO 模块 DSL） |
| 导出 ioctl | `ioctl_ec_inb(1) → 1`、`ioctl_ec_outb(2) → 0` |
| 允许端口 | `0x68`（数据）、`0x6C`（命令/状态），其余返回 `STATUS_ACCESS_DENIED` |
| 架构检查 | 非 x64 返回 `STATUS_NOT_SUPPORTED` |
| 许可证 | LGPL-2.1-or-later（与上游模块一致） |

设计取舍：**不把 PM2 握手放进模块**。协议逻辑放 C# 的好处是可用 `FakePortIo` 做边界测试；
模块只做“两个端口的读写”，攻击面最小，也最容易让上游接受。

## 3. 编译与签名

```bash
# 在 PawnIO.Modules 仓库内
pawncc MechrevoPTLEC.p -iinclude -C64 -;+ -(+ -p   # 产出 MechrevoPTLEC.amx
```

- `pawncc` 由上游 `_pawn/pawn-*.x86_64.rpm` 提供（Linux 环境；CI 用 oraclelinux 容器）。
- **签名由上游维护者完成**：CI 只上传未签名 `.amx`，发布版 `.bin` 是其私钥签名的产物。
  我们自己签的模块会被驱动拒绝（`STATUS_INVALID_IMAGE_HASH` 一类）。

## 4. 上游提交清单

1. Fork `namazso/PawnIO.Modules`，把 `MechrevoPTLEC.p` 放到仓库根目录。
2. 按仓库 CI 的编译参数确认能产出 `.amx`（PR 里附编译日志）。
3. PR 描述里写明：机型 `MECHREVO P916F-PTL`、端口 0x68/0x6C、只做读/写、无任意 I/O。
4. 等待签名发布（时间不可控）。签名后把 `.bin` 放进本项目 `src/FanControl.Drivers/PawnIo/Modules/`。

## 5. 本项目接入步骤（签名后）

1. `MechrevoPTLEC.bin` 作为 EmbeddedResource 加入 `FanControl.Drivers`。
2. 新增 `PawnIoPortIo : IPortIo`：`PawnIoModule.Open("MechrevoPTLEC.bin")` → `Execute("ioctl_ec_inb"/"ioctl_ec_outb")`。
3. `FanRuntime` 增加后端选择：`auto`（优先 PawnIO，失败回退 inpoutx64）/`pawnio`/`inpoutx64`。
4. 跑现有 59 个测试（协议层不变）+ 硬件冒烟（doctor/apply）。
5. 更新 `docs/DECISIONS.md` ADR-006：inpoutx64 降级为 fallback。

## 6. 风险

| 风险 | 说明 |
|---|---|
| 签名不可控 | 上游是否接受、多久签名，无法保证；期间继续用 inpoutx64 |
| 无法本地编译验证 | 本机无 `pawncc`（仅 Linux RPM），语法只能靠对照上游模块保证 |
| 端口语义差异 | 若模块只做端口读写，行为应与 inpoutx64 完全一致，风险低 |
| 驱动策略变化 | 若 PawnIO 也进黑名单，需要再找替代（概率低于 WinRing0/inpoutx64） |

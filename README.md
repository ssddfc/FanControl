# FanControl

MECHREVO 星耀14（P916F-PTL，Intel PTL）的**风扇调速 + PL 功耗墙**工具。
驱动层使用 **PawnIO**（签名驱动 + 官方签名模块），不再使用 WinRing0。

![主界面](docs/images/main-window.png)

**功能**：曲线 / 固定转速闭环、PL1/PL2/时间窗读写与漂移看门狗、电池充电上限（80–100%）、方案管理、托盘常驻、状态窗口、开机接管、配置持久化、运行日志。

| 普通用户 | 开发者 |
|---|---|
| [下载最新安装包](https://github.com/ssddfc/FanControl/releases/latest) 双击安装 | `.\build\verify.ps1`（构建 + 测试） |
| 卸载走「设置 → 应用」 | `.\build\make-setup.ps1`（打包安装器） |

- 当前进度与阻塞：见 [STATUS.md](STATUS.md)
- 开发约定与不变量：见 [AGENTS.md](AGENTS.md)
- 参与贡献：[CONTRIBUTING.md](CONTRIBUTING.md) · 安全报告：[SECURITY.md](SECURITY.md) · 行为准则：[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)
- 架构 / 决策 / 踩坑：[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) · [docs/DECISIONS.md](docs/DECISIONS.md) · [docs/PITFALLS.md](docs/PITFALLS.md)

## 环境要求

| 组件 | 作用 | 说明 |
|---|---|---|
| .NET 10 桌面运行时 | 运行（framework-dependent 发布） | 只装运行时即可；自己编译需 **.NET 10 SDK** |
| [PawnIO](https://github.com/namazso/PawnIO) 2.x | CPU 温度、PL 功耗墙（MSR） | `tools\install-pawnio.cmd`，需要管理员 |
| inpoutx64 | EC 端口读写 → **风扇控制** | 安装包**不携带**，需单独安装，见下 |
| 管理员权限 | 打开两个内核驱动设备 | 主程序 manifest 为 `requireAdministrator`，每次启动过 UAC |

inpoutx64（EC 端口后端）需从 <https://www.highrez.co.uk/downloads/inpout32/> 下载 InpOutBinaries，
解压后以管理员运行 `Win32\InstallDriver.exe`（64 位系统也用它），然后确认服务存在并设为自动启动：

```powershell
sc query inpoutx64
sc config inpoutx64 start= auto
```

缺任一驱动时程序仍能启动，但引擎不会接管（状态显示 `Stopped` 并给出原因），
详见 [docs/PITFALLS.md](docs/PITFALLS.md) P-16。

## 支持机型与免责声明

**仅支持 MECHREVO 星耀14（P916F-PTL，SMBIOS `XINGYAO Series`）。** EC 命令与风扇寄存器是机型相关的，换机型使用可能写错寄存器，导致风扇异常、过热甚至硬件风险。

程序在启动写入前会校验 SMBIOS，不匹配时拒绝接管（只读诊断不受影响）。开发调试可设环境变量 `FANCONTROL_ALLOW_UNSUPPORTED=1` 强制放行。

本项目按 MIT “按现状（AS IS）”提供，不附带任何担保；作者不对硬件损坏、数据丢失或保修失效承担责任。使用前请阅读 [docs/SAFETY.md](docs/SAFETY.md)。

## 快速开始

```powershell
.\build\verify.ps1          # 构建 + 软件测试
tools\install-pawnio.cmd    # 安装 PawnIO（需要管理员）
tools\doctor.cmd            # 硬件自检（自动请求管理员）
```

## 常驻使用

```powershell
src\FanControl.App\bin\Debug\net10.0-windows\FanControl.exe --tray
FanControl.exe --install-autostart    # 登录自启（计划任务，最高权限，无 UAC）
FanControl.exe --remove-autostart
FanControl.exe --create-shortcut      # 在桌面创建带图标的快捷方式
```

托盘图标右键：状态、方案切换、恢复自动、开机自启、打开配置目录、退出。
启动阶段记录在 `%LOCALAPPDATA%\FanControl\startup.log`。

## 安装与卸载（普通用户）

1. 双击 `FanControl-Setup-<version>.exe`
2. UAC 选“是”
3. 勾选是否创建桌面快捷方式 / 开机自启，点“安装”
4. 完成后从桌面或开始菜单启动

卸载：Windows“设置 → 应用 → 已安装的应用 → FanControl → 卸载”，或开始菜单里的“卸载 FanControl”。
卸载会恢复固件自动控制，删除安装目录、计划任务和快捷方式；**用户配置与日志保留**。

## 构建安装包（开发）

```powershell
.\build\publish.ps1      # 先发布程序
.\build\make-setup.ps1   # 生成 artifacts\setup\FanControl-Setup-<version>.exe
```

- 安装包内嵌 payload，双击即装，不要求用户会用 PowerShell。
- 静默安装/卸载：`--silent` / `--silent-uninstall`。
- 备用纯脚本方式：`build\install.ps1` / `build\uninstall.ps1`（`-DryRun` 可预演）。

## 自定义曲线与固定转速

```powershell
fanctl curve show                                   # 列出方案与曲线点
fanctl curve set --profile my --name 我的曲线 `
    --points "45:1200,60:2200,75:4200,90:6500,100:7163" --yes
fanctl apply --profile my --duration 60 --yes       # 按该方案跑闭环

fanctl profile list                                 # 列出所有方案（含类型与默认标记）
fanctl profile add --name 游戏 --kind fixed --rpm 3000 --yes   # 固定转速方案
fanctl profile add --name 夜间 --kind curve --yes   # 复制默认曲线
fanctl profile rename --profile custom-1 --name 夜间静音 --yes
fanctl profile default --profile fixed-1 --yes      # 下次启动使用
fanctl profile delete --profile custom-1 --yes      # 最后一个方案不可删
```

曲线约束：至少 2 点、温度 30–100 °C 且严格递增、转速自动限幅到 1000–7163/6933 RPM。
固定转速约束：1000–7163 RPM，忽略温度，但仍受限幅、800 RPM/s 限速与安全模式保护。

主窗口顶部「应用全部」一次提交当前方案（曲线或固定转速）与 PL 设置；有改动时才会启用，「撤销」恢复已保存值。运行中切换方案下拉会立即切换风扇控制；「管理…」提供方案新建/重命名/删除/设默认。

## PL 功耗墙与漂移锁定

```powershell
fanctl pl show                                          # 当前 PL + 是否锁定
fanctl pl set --pl1 30 --pl2 38 --pl-seconds 8 --yes     # 只写一次
fanctl pl lock --pl1 30 --pl2 38 --pl-seconds 8 --yes    # 写入 + 落盘锁定
fanctl pl unlock --yes                                  # 解除锁定（PL 当前值不变）
```

锁定后托盘程序每 10 s 检查 MSR 0x610，漂移超过 0.5 W 自动重写；连续 3 次读写失败或连续 5 次被固件改回会停止并写 S1 日志（见 `docs/SAFETY.md §5`）。CLI 本身不常驻，看门狗只在托盘程序中运行。

## 电池充电上限

```powershell
fanctl battery show                    # 读 EC 里的启用标志 / 下限 / 上限
fanctl battery set --limit 80 --yes    # 充到 80% 停止（80–100%，100 = 关闭）
fanctl battery off --yes               # 关闭上限，恢复满充
```

阈值写在 EC 里，关机和重启后保持；主窗口「电池充电上限」卡片可切换启用、调 80–100% 并应用。
协议是 PM2 厂商命令 `F1/F2/F3`（`docs/HARDWARE.md §9`），与风扇共用 EC 通道；写入前读原状态，失败回滚，
写后回读比对。关闭上限写入 `enabled=0, 0/0/0`（满充）。配置项 `batteryCharge { enabled, limitPercent }`。

## 许可证

原创代码采用 [MIT](LICENSE)。仓库内的 PawnIO 模块二进制为 LGPL-2.1-or-later，详见 [THIRD-PARTY.md](THIRD-PARTY.md)。

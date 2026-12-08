# FanControl

MECHREVO 星耀14（P916F-PTL，Intel PTL）的**风扇调速 + PL 功耗墙**工具。
驱动层使用 **PawnIO**（签名驱动 + 官方签名模块），不再使用 WinRing0。

- 当前进度与阻塞：见 [STATUS.md](STATUS.md)
- 开发约定与不变量：见 [AGENTS.md](AGENTS.md)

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

## 发布、安装与卸载

```powershell
.\build\publish.ps1                  # 发布最新版本到 artifacts\publish\<version>
.\build\install.cmd                  # 双击：提权安装最新发布版（任务模式）
.\build\install.ps1 -Version 0.3.4   # 或显式指定版本
.\build\install.ps1 -WithService     # 可选：额外注册开机引擎服务（实验，不建议）
.\build\uninstall.cmd                # 双击：提权卸载（保留用户数据）
.\build\uninstall.ps1 -RemoveUserData  # 连配置与日志一起删
.\build\uninstall.ps1 -DryRun        # 只打印将执行的动作，不改动系统
```

- **安装**：复制到 `%ProgramFiles%\FanControl\<version>`、ACL 硬化（用户只读）、注册 `FanControl`（登录）与 `FanControlBoot`（开机）任务、重建桌面快捷方式。
- **卸载**：先恢复固件自动（约 30 s），再停进程、删服务/任务/快捷方式/安装目录与 `%ProgramData%\FanControl`；配置与日志默认保留。
- 安装脚本默认不带服务；`-WithService` 仅用于实验（v0.4.x 已证明只快约 1.4 s）。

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

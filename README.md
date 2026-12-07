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

## 自定义曲线

```powershell
fanctl curve show                                   # 列出方案与曲线点
fanctl curve set --profile my --name 我的曲线 `
    --points "45:1200,60:2200,75:4200,90:6500,100:7163" --yes
fanctl apply --profile my --duration 60 --yes       # 按该方案跑闭环
```

曲线约束：至少 2 点、温度 30–100 °C 且严格递增、转速自动限幅到 1000–7163/6933 RPM。

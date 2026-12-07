# FanControl

MECHREVO 星耀14（P916F-PTL，Intel PTL）的**风扇调速 + PL 功耗墙**工具。
驱动层使用 **PawnIO**（签名驱动 + 官方签名模块），不再使用 WinRing0。

- 当前进度与阻塞：见 [STATUS.md](STATUS.md)
- 开发约定与不变量：见 [AGENTS.md](AGENTS.md)

## 快速开始

```powershell
.\build\verify.ps1          # 构建 + 软件测试
tools\install-pawnio.cmd    # 安装 PawnIO（需要管理员）
tools\run-probe.cmd         # 硬件自检（自动请求管理员）
```

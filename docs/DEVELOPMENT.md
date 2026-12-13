# DEVELOPMENT — 环境与工作流

> 重要级：S2。最后核对：2026-12-14 · v0.3.6

## 1. 环境

| 组件 | 位置/版本 |
|---|---|
| .NET SDK | `C:\Program Files\dotnet`，**10.0.405**（2026-12-14 重装系统后安装；`global.json` 要求 10.0.404，`rollForward: latestFeature` 命中 10.0.405） |
| 桌面运行时 | 同目录 `shared\Microsoft.WindowsDesktop.App\10.0.16`（运行已发布程序所需） |
| Git | `C:\Program Files\Git\cmd\git.exe`（2.56.1，**未入 PATH**，用全路径） |
| GitHub 代理 | 本机 `http://127.0.0.1:7899`；`git config --local http.proxy` 已设，`ls-remote` 已验证 |
| PawnIO | 2.2.0，服务 Running，启动类型 **Manual（DEMAND_START）**；`tools\install-pawnio.cmd` 可重装 |
| inpoutx64 | **未安装**（2026-12-14 重装系统后缺失，见 P-16）；装法见 README「环境要求」 |

> 重装系统后 `%LOCALAPPDATA%\Microsoft\dotnet` 那套 SDK 已不存在；`verify.ps1` 会依次找
> `DOTNET_EXE` → `%LOCALAPPDATA%\Microsoft\dotnet` → `C:\Program Files\dotnet`，只要 `sdk\` 与
> `dotnet.exe` 同级即可（P-01 仍适用：PATH 里的 `dotnet` 未必带 SDK）。

## 2. 日常命令

```powershell
.\build\verify.ps1              # 构建 + 测试（推荐入口）
.\build\verify.ps1 --hardware   # 含硬件用例
tools\install-pawnio.cmd        # 安装 PawnIO（UAC）
tools\run-probe.cmd             # 硬件自检（自动提权）
```

> 若报“禁止运行脚本”，先 `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force`（P-11）。
> 端到端测 `fanctl` 前备份真实 `%APPDATA%\FanControl\config.json`；临时改 `$env:APPDATA` 不生效（P-12）。

## 3. 目录约定

```
src/<项目>/            一个程序集 = 一个目录
tests/FanControl.Tests/ 用例与运行器
tools/                 一次性诊断工具、安装脚本
build/                 构建与验证脚本
docs/                  按重要级分级的设计文档
artifacts/             构建/测试产物（git 忽略）
```

## 4. 提交与分支

- `main` 永远可构建；改动走 `feat/xxx`、`fix/xxx`，合并前跑 `verify.ps1`。
- 提交信息：`feat: ...` / `fix: ...` / `docs: ...` / `refactor: ...` / `test: ...`。
- 一个提交只做一件事；改行为必须同时更新测试与 `CHANGELOG.md`。
- 每阶段结束打 tag（`v0.1.0`、`v0.2.0`）。

## 5. 编码约定

- 文件 ≤300 行、方法 ≤60 行、一类型一文件。
- `nullable` 开启；可预期失败用 `Result`，不用异常。
- 魔数命名并注释来源（如 `docs/HARDWARE.md#d5-10`）。
- `.ps1` 只用 ASCII（P-02）；`.cs`/`.md` 用 UTF-8。

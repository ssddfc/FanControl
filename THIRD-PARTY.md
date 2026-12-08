# Third-party notices

本项目原创代码采用 MIT（见 [LICENSE](LICENSE)）。仓库内还包含以下第三方内容：

| 内容 | 位置 | 许可证 | 说明 |
|---|---|---|---|
| PawnIO 模块 `IntelMSR.bin` / `LpcIO.bin` | `src/FanControl.Drivers/PawnIo/Modules/` | LGPL-2.1-or-later（全文见 [licenses/LGPL-2.1.txt](licenses/LGPL-2.1.txt)） | 来自 [namazso/PawnIO.Modules](https://github.com/namazso/PawnIO.Modules)，未修改；源码与许可证见上游仓库 |
| PawnIO 驱动/服务 | 未随仓库分发 | 上游许可证 | 由用户通过 `tools/install-pawnio.cmd` 单独安装 |
| inpoutx64 | 未随仓库分发 | 上游许可证 | 由驱动安装包单独安装，本项目只做 P/Invoke |
| .NET 10 运行时 | 未随仓库分发 | MIT | 发布产物为 framework-dependent，需要目标机器已安装 |

如果重新分发本项目的二进制产物，请同时保留本文件与上游许可证要求。

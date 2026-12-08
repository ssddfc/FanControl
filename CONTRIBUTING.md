# 贡献指南 / Contributing

感谢愿意帮忙。这个项目直接操作 EC 与 MSR，**安全优先于功能**。

## 开发环境

- Windows 10/11 x64
- .NET 10 SDK（`build\verify.ps1` 会自动找用户级 SDK，也可设 `DOTNET_EXE`）
- PawnIO 2.x（只读诊断也需要管理员权限）

```powershell
.\build\verify.ps1          # 构建 + 全部测试（当前 103 个）
.\build\publish.ps1         # 发布
.\build\make-setup.ps1      # 打包安装器
```

## 提交前必须满足

1. `build\verify.ps1` 全绿（0 警告、0 失败）。
2. 分层不变量：`Domain` 无项目引用；`Drivers/Engine` 只依赖 `Abstractions`、`Domain`；硬件组装只在 `Host`。
3. 单文件 ≤300 行；错误码走 `ErrorCodes` 常量，不写字面量。
4. 涉及写入（EC/MSR）的改动必须：
   - 说明测试机型与风险；
   - 包含失败路径（写失败 → 恢复自动 / 安全模式）；
   - 不缩小 `PowerLimitRules` 的安全边界。
5. 更新 `CHANGELOG.md`（`[Unreleased]`），必要时更新 `STATUS.md`。
6. 不要提交 `artifacts/`、日志、配置、密钥或本机绝对路径。

## PR

- 一个 PR 只做一件事；描述里写清“为什么”和“怎么验证”。
- 硬件相关 PR 请附 `fanctl doctor` / 日志片段（脱敏）。
- 我可能会要求补测试或收敛范围。

## 不支持的行为

- 绕过机型校验、把工具当作通用笔记本风扇工具分发；
- 扩大写入面（任意端口、任意 MSR）；
- 引入 WinRing0 等已知高风险驱动。

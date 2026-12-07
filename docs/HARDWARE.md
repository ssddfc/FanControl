# HARDWARE — 硬件与驱动协议

> 重要级：**S0（涉及硬件写入必读）**
> 最后核对：2026-12-08 · v0.1.0-dev
> 关联：SAFETY.md、PITFALLS.md #05

## 1. 目标平台

| 项 | 值 | 来源 |
|---|---|---|
| 机型 | MECHREVO 星耀14 | 系统 |
| 主板 | `XINGYAO Series-P916F-PTL` | BIOS 注册表 |
| BIOS | `1.00`（2026-03-14） | BIOS 注册表 |
| CPU | Intel Panther Lake（PTL） | 参考项目 |
| 参考验证 | 同主板，BIOS **1.01** | FanControl.MechrevoPtl |

## 2. 驱动层：PawnIO

### 2.1 用户态接口（已核实，来自 PawnIOLib / LibreHardwareMonitor）

| 项 | 值 |
|---|---|
| 设备路径 | `\\?\GLOBALROOT\Device\PawnIO`（**不是** `\\.\PawnIO`） |
| 加载模块 | IOCTL `0xA1B22084`（`41394<<16 | 0x821<<2`） |
| 执行函数 | IOCTL `0xA1B22104`（`41394<<16 | 0x841<<2`） |
| 输入布局 | 32 字节 ASCII 函数名 + `long[]` 参数（小端） |
| 输出 | `long[]`，长度 = `bytesReturned / 8` |
| 访问控制 | **仅管理员**（设备默认 ACL） |
| 模块签名 | 必须由 PawnIO 官方签名，自编译模块会被拒绝 |

### 2.2 模块能力（决定能做什么）

| 模块 | 函数 | 能力 | 限制 |
|---|---|---|---|
| `IntelMSR.bin` | `ioctl_read_msr(1)→1` | 读任意 MSR | — |
| | `ioctl_write_msr(2)→0` | 写 MSR | 仅白名单：`MSR_PKG_POWER_LIMIT(0x610)`、`IA32_TEMPERATURE_TARGET(0x1A2)`、VR/OC/Turbo 若干 |
| `LpcIO.bin` | `ioctl_select_slot(0|1)` | 选中 Super I/O，slot0=`0x2E`，slot1=`0x4E` | 必须先调用，否则 `is_ready()` 为假 |
| | `ioctl_find_bars(0)` | 扫描 Super I/O BAR | — |
| | `ioctl_pio_inb(port)` / `ioctl_pio_outb(port,val)` | 端口读写 | **只允许** 0x2E/0x4E、0x25C/0x25D、以及 find_bars 找到的 8 字节 BAR；PCI 配置口 0xCF8–0xCFF 禁止 |
| `LpcACPIEC.bin` | `ioctl_pio_read/write` | ACPI EC 端口读写 | **硬编码只允许 0x62/0x66** |

### 2.3 结论（2026-12-08 实机确认）

EC 风扇协议使用 **0x68（数据）/ 0x6C（命令与状态）**，PawnIO 现有模块**无法访问**：

- `LpcIO` 的 `is_port_allowed()` 不包含 0x68/0x6C（源码 `LpcIO.p` L171–194）；
- 实机：提权运行 `ioctl_select_slot(0)` 成功，随后 `ioctl_pio_inb(0x6C)` 返回 **Win32=5（拒绝访问）**；
- `LpcACPIEC` 硬编码只认 0x62/0x66；`IsaBridgeEC` 走 Super I/O MMIO。

→ **MSR 走 PawnIO，EC 端口走 inpoutx64**（见 §2.4，决策见 ADR-006）。

### 2.4 inpoutx64（EC 端口通道）

| 项 | 值 |
|---|---|
| 设备 | `\\.\inpoutx64` |
| 服务 | `inpoutx64`，`Start=3`（按需），需管理员 `sc start` |
| 读字节 | IOCTL `0x9C402004`：输入 2 字节端口，输出 1 字节 |
| 写字节 | IOCTL `0x9C402008`：输入 3 字节（端口+值），输出缓冲 ≥16 字节 |
| 本机 | 已安装，SHA256 与参考项目验证值一致 |
| 实测 | 提权下 `0x6C => 0x00`、`0x68 => 0x04`（EC 空闲，数值合理） |

## 3. EC 风扇协议（PM2，来自旧项目实测）

| 命令 | 参数 | 行为 |
|---|---|---|
| `D6` | raw PWM | 双风扇直接 PWM，同一目标 |
| `D7` | RPM/100 | 风扇 0 闭环 |
| `D8` | RPM/100 | 风扇 1 闭环 |
| `D5` | `10` | 清除手动目标，恢复自动 |
| `D5` | `16/17` | 风扇 1 转速低/高字节 |
| `D5` | `18/19` | 风扇 0 转速低/高字节 |
| `E7` | `11` | 读散热模式（1/2/3） |
| `D5` | `12` | 读自定义曲线标志（0/8） |

握手：等 IBF(bit1) 清零 → 写 0x6C 命令 → 等 IBF 清零 → 写 0x68 参数 → 读命令等 OBF(bit0) 置位 → 读 0x68。
状态 `0xFF` 视为异常；超时 1 秒。

本机实测（2026-12-08，BIOS 1.00，经 inpoutx64）：
`Initialize` 成功 → `E7/11` 返回 **0x03**（性能模式）→ 风扇 0 **615 RPM**、风扇 1 **654 RPM**。

派生值：

- **转速：本机 EC 直接返回 RPM 数值本身（16 位）**，不需要换算。
  实测：`D7` 目标 4000 RPM → 读回 **3930**；`D6` raw 193 → 读回 **6900**（声音明显最大）。
  旧参考公式 `2156250 / count` 在本机不成立，会把读数算反（见 PITFALLS P-08）。
- raw 范围 **15–193**（旧版实测；本机梯度见下表）
- 转速上限判定 16000

| `D6` raw | 读回 RPM（本机实测） |
|---|---|
| 30 | ≈1480 |
| 90 | ≈4000 |
| 150 | ≈5850 |
| 193 | ≈6900 |
| 固件自动（待机） | ≈2600–2700 |

## 4. MSR

| MSR | 用途 | 位域 |
|---|---|---|
| `0x610` | PL1/PL2 | PL1 bits0–14、PL2 bits32–46、时间窗 bits49–53、使能 bits15/47/55（单位 1/8 W） |
| `0x1B1` | 封装热状态 | readout bits16–22 |
| `0x1A2` | TjMax | bits16–23 |
| `0x606` | RAPL 单位 | bits8–12 |
| `0x611` | RAPL 能量 | 低 32 位 |

温度：`TjMax − readout`，合理范围 −10…120 °C。

## 5. 已验证 / 未验证

| 事项 | 状态 |
|---|---|
| PawnIO 设备路径、IOCTL、模块加载布局 | ✅ 源码核实 + 实机通过 |
| `IntelMSR` 读 0x1B1/0x1A2 | ✅ 实机：TjMax=100，温度 52–54 °C |
| `IntelMSR` 写 0x610 | ✅ 模块白名单允许，待实机写测 |
| `LpcIO` 访问 0x68/0x6C | ❌ 实机 Win32=5（拒绝访问） |
| `inpoutx64` 读 0x68/0x6C | ✅ 实机：0x6C=0x00、0x68=0x04 |
| EC PM2 命令与 raw 范围 | ✅ 旧项目实机验证（BIOS 1.01） |
| 本机 BIOS 1.00 是否同协议 | ✅ 实机：模式 0x03，待机 ≈2600–2700 RPM |
| 转速编码（RPM=count） | ✅ 实机：D7 4000→3930、D6 193→6900 |
| `D6` raw 写入与恢复自动 | ✅ 实机：写入生效、`D5/10` 后回到固件控制 |
| `D7/D8` RPM 闭环 | ✅ 实机：目标 4000 → 3930 |

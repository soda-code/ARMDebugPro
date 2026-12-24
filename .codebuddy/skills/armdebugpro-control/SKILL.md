---
name: armdebugpro-control
description: 通过本地 HTTP 网关驱动正在运行的 ARMDebugPro 桌面程序，用于问题排查与自动化测试。当需要诊断连接/暂停/烧录/寄存器/内存/弹窗等问题、通过接口批量设定参数或读取全部运行数据（内存搜索、RTT 日志过滤、故障健康度）、验证 J-Link 原生弹窗是否被抑制、或以可复现方式脚本化一次调试会话时使用。触发词：ARMDebugPro、J-Link、探针连接、网关控制、寄存器/内存读写、参数接口设定、内存搜索、RTT 日志、诊断报告、调试自动化、check-popup。
---

# ARMDebugPro 控制与排障

## 概述

ARMDebugPro 启动后会在本机回环地址开一个 Kestrel HTTP 网关，并用 `session.json` 广播接入信息。本 skill 提供纯标准库 CLI `scripts/armpro.py`，通过该网关查询状态、连接/暂停/运行探针、读写 ARM 内核寄存器与内存、烧录、读日志，并在 Windows 上检测是否弹出了 J-Link/SEGGER 原生模态框。全程无需对被测程序做任何修改。

## 何时使用

- 排查“连不上 / 暂停失败 / 烧录报错 / 读寄存器返回 TARGET_NOT_HALTED”等现场问题。
- 验证某次改动（如 v4.42 的 `SuppressGUI 1`）后，J-Link 原生弹窗是否确实不再出现。
- 用脚本复现一次完整的“连接→暂停→读寄存器→运行”回归流程，作为自动化测试。
- 批量读取多个寄存器/内存块，或解析一次系统状态快照。

## 前置条件

1. ARMDebugPro 已在运行（GUI 或 `--headless`）。首次使用先确认会话文件存在并可读：
   - 默认路径 `%USERPROFILE%\.armdebugpro\session.json`；也可用 `--session` 或环境变量 `ARMDEBUG_SESSION` 指定。
   - 该文件含 `endpoint` / `wsEndpoint` / `mcpEndpoint` / `token` / `pid` / `startedAt`。
2. 已安装 Python 3（仅标准库，无需 pip）。PowerShell 下建议先 `$env:PYTHONUTF8=1` 以避免中文乱码。

## 快速开始

```bash
# 等待网关就绪（轮询 /system/status），随后一次体检
python scripts/armpro.py wait-ready
python scripts/armpro.py doctor

# 连接探针 → 暂停内核 → 读内核寄存器 → 恢复运行
python scripts/armpro.py connect
python scripts/armpro.py halt
python scripts/armpro.py core-regs
python scripts/armpro.py run
```

`armpro.py` 的完整子命令、参数与退出码见下方“命令速查”，端点级细节见 `references/api_reference.md`。

## 排障工作流（问题查找）

按顺序缩小范围，任一步失败即据错误码定位：

1. **确认进程与网关**：`doctor`。若读不到 `session.json` 或 pid 已退出，说明实例没起来或已换新实例——重开程序或重新 `wait-ready`。
2. **确认探针状态**：`status` 看 `state`（`Disconnected` / `Connecting` / `ConnectedHalted` / `ConnectedRunning`）与 `dllVersion` / `dllPath`。未连接先 `connect`。
3. **确认目标是否暂停**：读内核寄存器前必须已暂停。若 `core-regs` / 读 PC 返回 `TARGET_NOT_HALTED`，先 `halt`（后端刻意拦截运行态读 PC，以防触发 J-Link 原生弹框，属预期行为）。
4. **检测原生弹窗**：请求超时（退出码 4）或操作卡住时，运行 `check-popup --seconds 5`。检出即说明有 J-Link/SEGGER 模态框阻塞，应检查 `SuppressGUI` 相关参数与 DLL 版本。
5. **看日志**：`logs --n 40` 读取审计/运行日志定位失败点；设备侧 RTT 串流用 `rtt-logs --levels ERROR --regex <pattern> --raw` 过滤，`diag-report` 快速判断是否处于 Fault。
6. **读写验证**：`reg-read` / `mem-read` 核对地址与宽度；怀疑数据被写坏时用 `mem-search` 定位命中位置；写操作确认 `verify` 语义。

## 测试工作流（自动化回归）

用脚本串起可复现的断言，退出码即判定结果：

```bash
python scripts/armpro.py wait-ready || exit 1
python scripts/armpro.py connect    || exit 1
python scripts/armpro.py halt       || exit 1
# CPUID @0xE000ED00 应可读（Cortex-M7 常见值 0x411FC272）
python scripts/armpro.py reg-read 0xE000ED00 --width 4
python scripts/armpro.py run
# 断言：无 J-Link 原生弹窗（退出码 2 表示检出，视为失败）
python scripts/armpro.py check-popup --seconds 3
```

- 期望 `ok=false` 的场景（负向用例）用 `--json` 读取完整信封再判定 `error.code`。
- Windows 下弹窗检测依赖 `EnumWindows`，仅在 Windows 生效；其他平台会返回未检出。

## 人工操作确认（人工介入检查点）

测试流程中遇到「按键 / 刷卡 / 触摸屏 / 重启」等必须由人动手的检查点时，用 `confirm` 让桌面程序在 WebView2 界面弹一个模态框，请求会**阻塞**到人工点「确定/取消」：

```bash
# 弹框让操作员按下按键；最多等 30 秒，超时自动放行
python scripts/armpro.py confirm --kind button --title "请按下 KEY1" --message "按下后点确定" --hold 30
# 触摸屏检查点
python scripts/armpro.py confirm --kind touch --title "请触摸屏幕左上角" --hold 45
```

- `--kind`：`custom`(默认) / `button` / `card` / `touch` / `restart`，决定默认标题。
- **结合现场变量做校验**：弹框前读取目标变量展示在弹框表格里，人工确认后再读一次做前后对比与期望校验，结果随响应返回供自动化断言：
  ```bash
  # 指定变量并给出期望值（操作员按下 KEY1 后状态应变为 1）
  python scripts/armpro.py confirm --kind button --title "请按下 KEY1" --hold 30 --var "g_motor.state=1"
  # 显式地址 + 类型；未指定 variables 时默认带入当前 watch 列表（最多 16 项）
  python scripts/armpro.py confirm --kind touch --var "@0x24000000:u32" --var "g_cnt>=5" --no-watch
  ```
  规格写法：`NAME[=期望]` / `@ADDR[:TYPE][=期望]`，运算符支持 `=` `!=` `>=` `<=` `>` `<` `~`(包含)；期望可为数值（支持 `0x` 十六进制）或显示文本。
- 语义：**超时自动放行**（继续后续流程），只有操作员显式点「取消」才中止——此时退出码 `1`。
- `--hold` 为等待秒数（默认 60），会被换算成端点的 `timeoutMs`；客户端超时自动放宽到 `hold+5s`。
- 无界面（`--headless`）或未注入确认器时，端点直接放行，返回 `reason="no-ui"`。
- 每个变量结果状态：`OK` / `MISMATCH` / `READ_FAILED` / `UNRESOLVED`；CLI 逐项打印 `before -> after [状态]` 并汇总 `变量校验: matched/total`，`--json` 可读 `allMatched`、`matchedCount`、`changedCount`、`variables[]`。

## 参数与数据全量接口化

原则：桌面 UI 上能设的参数都在 `ParameterStore` 注册，可用 `GET /params` 读、`PATCH /params` 设定；UI 上能看到的数据都有对应 GET 端点可读。排障时先"用接口复现 UI 里的改动"，再用读接口断言，避免依赖人工点界面。

```bash
# 全部可设参数：类型、默认值、取值范围、是否只读
python scripts/armpro.py params-schema
# 按前缀查看 + 改键（--dry-run 只校验不落盘）
python scripts/armpro.py params --prefix mem.
python scripts/armpro.py set-param mem.xipGuardEnabled false --dry-run
python scripts/armpro.py set-param mem.xipGuardEnabled false
# 快照导出/导入（Windows 下用 --out 直接写 UTF-8，避免 PowerShell `>` 重定向生成 UTF-16）
python scripts/armpro.py params-export --out params.json
python scripts/armpro.py params-import params.json
```

数据读取：

```bash
# 内存搜索：十六进制（0x 前缀不计入长度，允许空格/短横线）或文本
python scripts/armpro.py mem-search 0x20000000 0x0000 --length 0x1000
python scripts/armpro.py mem-search 0x08000000 "SysTick"
# RTT 日志：级别/正则/增量过滤
python scripts/armpro.py rtt-logs --levels ERROR --regex "hard ?fault" --limit 50 --raw
python scripts/armpro.py rtt-logs --since-seq 1200 --limit 200 --raw
# 故障现场健康度（实时读 CFSR/HFSR）
python scripts/armpro.py diag-report
```

- `set-param` / `params-import`：非法/越界/类型无法转换/只读键 → `400 INVALID_PARAM_RANGE`；`params-import` 会**自动跳过只读/派生键**（如 `probe.deviceFamily`），返回的 `imported` 为实际写入计数，通常比快照键数少。
- `mem-read` / `mem-write`：`address` 非法、或 `data` 非偶数长度十六进制 → `400 INVALID_PARAM_RANGE`；`mem-read`/`mem-search` 的 `--length` 支持 `0x` 前缀（如 `--length 0x1000`）。
- `mem-search`：奇数长度的十六进制串返回 `400 INVALID_PARAM_RANGE`；命中 XIP `0x90000000..0x9FFFFFFF` 返回 `409 XIP_NOT_MAPPED`，加 `--bypass-xip` 跳过；最多返回 1024 个命中地址。
- `rtt-logs`：`--limit` 夹取 `[1,5000]`，取最新 N 条；`--regex` 大小写不敏感，非法正则被忽略；`--since-seq` 用于增量拉取。
- `diag-report`：探针断开时 `health=Unknown`（`reason=TARGET_DISCONNECTED`），否则为 `Healthy`/`Fault`。

## 命令速查

| 子命令 | 作用 | 关键参数 |
|---|---|---|
| `wait-ready` | 轮询直到网关就绪 | `--timeout` `--interval` |
| `status` | 系统/探针状态 | — |
| `doctor` | 状态 + 最近日志 + 弹窗自检 | — |
| `connect` / `disconnect` | 连接/断开探针 | `--reset`（连接时复位） |
| `halt` / `run` / `reset` / `resetandhalt` | 内核控制 | `--core` `--sync-all` |
| `core-regs` | 读 ARM 内核寄存器组 | `--core` |
| `core-reg-write` | 写内核寄存器（需已暂停） | `index` `value` |
| `reg-read` / `reg-write` | 按地址读写寄存器 | `--width`(1/2/4) `--mask` `--no-verify` |
| `reg-batch` | 批量按地址读 | 多个 address |
| `mem-read` / `mem-write` | 读写内存 | `--length`（支持 `0x`）/ 十六进制数据 |
| `mem-search` | 内存搜索（十六进制或文本） | `--length` `--encoding` `--bypass-xip` |
| `diag` | 触发诊断（读 SCB CFSR/HFSR/MMFAR/BFAR） | — |
| `diag-report` | 实时健康度（读 CFSR/HFSR） | — |
| `flash` / `erase` | 烧录/擦除 | `--erase-mode` `--run` |
| `logs` | 最近审计日志 | `--n` |
| `rtt-logs` | 带过滤的 RTT 日志 | `--channel` `--levels` `--regex` `--since-seq` `--limit` `--raw` |
| `params` / `set-param` | 读/改参数 | `--prefix` `--keys` / `--dry-run` |
| `params-schema` / `params-export` / `params-import` / `params-reset` | 参数模式、导出、导入（跳过只读键）、重置 | `--out`（export，写 UTF-8）/ `file`（import）/ `--prefix`（reset） |
| `check-popup` | 检测 J-Link/SEGGER 原生窗口 | `--seconds` `--interval` `--pid` |
| `confirm` | 界面弹模态框等待人工操作确认（按键/刷卡/触摸屏/重启等），弹框前后读取现场变量做校验，超时自动放行 | `--kind` `--title` `--message` `--confirm-text` `--cancel-text` `--hold` `--var` `--no-watch` |
| `get` / `post` | 任意端点逃生口 | path + JSON |

全局参数：`--session` `--bearer` `--timeout` `--json`。

## 认证与安全性

- 默认发送 `X-ArmDebug-LocalUI: 1`，被网关视为本地 UI：既绕过 Bearer 校验，又跳过 FullAutomation 写操作门禁。这是脚本能执行写操作的原因。
- 传 `--bearer` 则改用 `session.json` 的 Bearer Token：受安全模式约束，`ReadOnly` 模式下写操作会返回 `403 SECURITY_MODE_RESTRICTED`。
- 网关仅绑定 `127.0.0.1`，跨站 `Origin` 一律拒绝。`session.json` 已收紧 ACL。

## 退出码

| 码 | 含义 |
|---|---|
| 0 | 成功（`ok=true`） |
| 1 | 接口返回 `ok=false`（据 `error.code` 定位） |
| 2 | 检出 J-Link/SEGGER 原生弹窗（`check-popup`/`post` 解析失败） |
| 3 | 网络/连接失败（网关未起、端口变化、session 失效） |
| 4 | 请求超时（疑似原生弹窗阻塞） |

## 资源

- `scripts/armpro.py` — 唯一交付脚本，纯标准库 CLI，覆盖上表全部子命令。可直接运行，也可读入按需修改。
- `references/api_reference.md` — 网关端点、请求字段、响应信封、错误码、端口与会话发现、探针状态枚举的完整参考。排查到端点级问题时查阅。

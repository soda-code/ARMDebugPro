---
name: armdebugpro-control
description: 通过本地 HTTP 网关驱动正在运行的 ARMDebugPro 桌面程序，用于问题排查与自动化测试。**调用本 skill 的前提是 ARMDebugPro 软件必须已打开（脚本内置硬门禁：检测不到软件/网关即报错退出，不自动启动、要求先打开软件）；随后必须先确认单片机型号、并确保已连上真实目标（preflight 门禁，连不上不许继续、不许判通过）**。当需要诊断连接/暂停/烧录/寄存器/内存/弹窗等问题、通过接口批量设定参数或读取全部运行数据（内存搜索、RTT 日志过滤、故障健康度、watch 变量快照与采样时序）、在自动化测试中结合实际操作与寄存器/内存/变量变化判定是否成功（读基线→操作→复读比对 / mcuTick 递增 / confirm --var 期望校验）、排查 bug 时同样以寄存器/内存/变量的前后变化定位根因、需要物理采样/人工激励时用 confirm 弹框让人操作并前后比对、验证 J-Link 原生弹窗是否被抑制、或以可复现方式脚本化一次调试会话时使用。当只读观测不足以定位、需要临时往程序中注入打印或临时全局变量时，可按下文「临时插桩」流程执行：必须先确认芯片空间有余量（对比 artifacts/summary 插桩前后 flashUsedBytes/ramUsedBytes 增量）并经用户同意，注入点统一标记 DBG-INJECT / dbg_tmp_，且在完成相应工作后强制全部删除、重编译重烧录、通过源码 0 命中与占用回归基线的清理校验。触发词：ARMDebugPro、J-Link、探针连接、网关控制、寄存器/内存读写、参数接口设定、内存搜索、RTT 日志、诊断报告、调试自动化、check-popup、变量变化、寄存器变化、内存变化、前后对比、watch 快照、mcuTick、confirm 变量校验、查 bug、排障定位、物理采样、人工激励、前置门禁、确认型号、确保连接、preflight、打开软件、open-app、启动软件、注入打印、临时全局变量、临时插桩、DBG-INJECT、dbg_tmp_、插桩清理。
---

# ARMDebugPro 控制与排障

## 概述

ARMDebugPro 启动后会在本机回环地址开一个 Kestrel HTTP 网关，并用 `session.json` 广播接入信息。本 skill 提供纯标准库 CLI `scripts/armpro.py`，通过该网关查询状态、连接/暂停/运行探针、读写 ARM 内核寄存器与内存、烧录、读日志，并在 Windows 上检测是否弹出了 J-Link/SEGGER 原生模态框。

默认只做**运行时观测**，不改动被测程序。仅当只读手段（watch / 内存 / 寄存器 / 现有 RTT 日志）无法定位时，才允许按「临时插桩」一节往里注入打印或临时全局变量；这类注入属于**临时手段**，工作结束后必须全部删除、重新编译烧录，并通过清理校验，详见 `references/instrumentation.md`。

## 何时使用

- 排查“连不上 / 暂停失败 / 烧录报错 / 读寄存器返回 TARGET_NOT_HALTED”等现场问题。
- 验证某次改动（如 v4.42 的 `SuppressGUI 1`）后，J-Link 原生弹窗是否确实不再出现。
- 用脚本复现一次完整的“连接→暂停→读寄存器→运行”回归流程，作为自动化测试。
- 在回归测试中**结合实际操作与寄存器/内存/变量变化判定是否成功**：操作前后读寄存器/内存/变量做前后对比、确认 `mcuTick` 递增、或用 `confirm --var` 校验人工操作后变量是否达到期望值。
- **排查 bug 时同样以寄存器/内存/变量的前后变化定位根因并判定**，而不是只看日志/错误码；**当需要物理采样/人工激励（按键、拔插、断电重启、外部信号等）时，用 `confirm` 弹框**让人在正确时机操作并在前后比对现场数据。
- 批量读取多个寄存器/内存块，或解析一次系统状态快照。

## 前置条件

1. **ARMDebugPro 软件必须已打开**（GUI 或 `--headless`）——这是调用本 skill 的**硬前提**：软件没开就没有网关，脚本会直接报错退出（退出码 `3`），**不会**替你判通过或空跑。首次使用先确认会话文件存在并可读：
   - 默认路径 `%USERPROFILE%\.armdebugpro\session.json`；也可用 `--session` 或环境变量 `ARMDEBUG_SESSION` 指定。
   - 该文件含 `endpoint` / `wsEndpoint` / `mcpEndpoint` / `token` / `pid` / `startedAt`。
   - 软件没开时：先手动打开桌面程序；或运行 `python scripts/armpro.py open-app` 一键启动并等待就绪；或在任意命令加 `--auto-launch` 让其自动拉起。
2. 已安装 Python 3（仅标准库，无需 pip）。PowerShell 下建议先 `$env:PYTHONUTF8=1` 以避免中文乱码。

## 强制前提：先打开软件（软件没开 → 脚本直接拒绝）

**调用本 skill 做任何测试/排障/操作前，ARMDebugPro 软件必须已经在运行。** 该约束由脚本硬性执行：除 `open-app` / `check-popup` 外，任何子命令在启动时都会探测网关；**检测不到软件/网关可用就打印错误并以退出码 `3` 拒绝执行**，绝不静默继续。默认**不会自动启动软件**（避免在未经确认时拉起进程）；如确需自动拉起可显式加 `--auto-launch`，或用 `open-app`：

```bash
# 方式一：手动打开软件后，确认网关就绪
python scripts/armpro.py wait-ready || exit 3

# 方式二：脚本一键启动软件（优先本 skill 自带的 bin/ARMDebugPro.exe，其次仓库 dist/；可用 --app 指定）
python scripts/armpro.py open-app            # 有 GUI
python scripts/armpro.py open-app --headless # 无 GUI（网关托管内嵌前端）

# 方式三：任意命令加 --auto-launch，未检测到软件时自动拉起再执行
python scripts/armpro.py --auto-launch preflight --expect-device STM32H7R7L8Hx --verify-idcode
```

> 退出码 `3` 且提示「调用本 skill 前必须先打开 ARMDebugPro 软件」= 软件没开或网关不可用，应先打开软件再重试，**不得**据此判定被测程序有缺陷或测试通过。

## 运行顺序（强制）：第一步采集参数，第二步确保连接

软件就绪后，严格按下面两步执行；任一步未完成，不得进入排障/测试：

### 第一步：采集芯片型号、下载算法与打印方式
先确认并向用户报告这三项（缺一不可，最终写入「测试前自测点」的「环境与版本基线」）：

1. **芯片型号**：`status.device` / `status.deviceFamily`；用户未指定时先问清，最终以 `preflight --expect-device` 比对 + `DBGMCU_IDCODE` 交叉核验为准。
2. **下载算法**：本次烧录/擦除使用的 Flash 算法（J-Link 按 `device` 自动选择；自定义算法须记录算法名与地址范围）。
3. **打印方式**：RTT / 串口(UART) / RS485 / 网络(TCP/UDP) / 其他；记录通道号、波特率、端口、帧格式等实际参数。RTT 可用 `rtt-logs` 直读（配置见 `rtt.*`）；UART / RS485 / 网络打印不在参数库内，须由用户提供外部采集方式（工具不直读）。

采集依据（**不要凭猜测填写**）：`status`（version / probes / device / deviceFamily / state）、`params-schema` / `params --prefix <前缀>`（查 `probe.*` / `flash.*` / `rtt.*`；当前参数库前缀为 `probe/flash/mem/rtt/symbols/svd/watch/diag/gateway/logs/bus/recorder/ui`，无 `serial.*`）。

```bash
python scripts/armpro.py status
python scripts/armpro.py params-schema
```

### 第二步：确保芯片能连接
1. `connect`（必要时 `--reset`）→ 必须 `connected=true` 且 `state` 为 `ConnectedHalted` / `ConnectedRunning`。
2. `preflight --expect-device <型号> --verify-idcode` → 必须输出 `PRECHECK OK`，且 `DBGMCU_IDCODE` 有效（非 `0x00000000` / `0xFFFFFFFF`）。
3. 连不上（exit 3 / `TARGET_DISCONNECTED` / 握手 `code -1`）→ 先 `check-popup`、`status`、`logs --n 40` 定位；**未连接不得继续排障/测试，更不得判通过**。

> 两步都通过后，才进入下方「前置门禁」细节校验与「测试前置自测报告」。

## 前置门禁（强制，任何测试/排障/操作前必做）

**在运行任何测试、排障或写操作之前，必须已完成上一步（软件已打开），并确定单片机型号、确保已连上真实目标；连不上就不许继续，更不许判“通过”。** 该门禁由 `preflight` 子命令强制执行，未通过时退出码非 0，调用方应视同“未连接、不通过”立即中止：

```bash
# 1) 确保网关就绪
python scripts/armpro.py wait-ready || exit 1

# 2) 未连接先连接（connect 成功会进入 ConnectedHalted/Running）
python scripts/armpro.py connect || exit 3

# 3) 门禁：必须已连接 +（建议）严格校验型号 + 交叉核验真实芯片
python scripts/armpro.py preflight --expect-device STM32H7R7L8Hx --verify-idcode || exit 3
```

`preflight` 会读取 `/system/status` 并逐项校验：
- **已连接**：`connected==true` 且 `state` 为 `ConnectedHalted`/`ConnectedRunning`（`Disconnected` 直接判失败，退出码 `3`）。
- **型号**：`device` 非空；传 `--expect-device <型号>` 时与实际 `probe.device` 严格比对（大小写不敏感），不符判失败（退出码 `1`）。
- **真实芯片交叉核验**（`--verify-idcode`）：读 `DBGMCU_IDCODE(0x5C001000)`，读到 `0x00000000`/`0xFFFFFFFF` 等无效值说明探针未真正连到目标（退出码 `1`）。
- `--require-halted`：额外要求内核已暂停（`state==ConnectedHalted`）。

> 通过后输出 `PRECHECK OK`（含 version / state / device / 探针型号与 SN / IDCODE）留痕，才可进入下方测试或排障流程。**没有 `PRECHECK OK` 就不得报告“测试通过”或“功能正常”。**

## 快速开始

```bash
# 软件没开先打开（或手动打开桌面程序）；再等待网关就绪（轮询 /system/status），随后一次体检
python scripts/armpro.py open-app
python scripts/armpro.py wait-ready
python scripts/armpro.py doctor

# 第一步：采集芯片型号 / 下载算法 / 打印方式（写入自测报告基线）
python scripts/armpro.py status
python scripts/armpro.py params-schema          # 按需查 probe./flash./rtt. 相关键
# 第二步：连接探针 → 前置门禁（型号+连接交叉核验）→ 暂停内核 → 读内核寄存器 → 恢复运行
python scripts/armpro.py connect
python scripts/armpro.py preflight --expect-device STM32H7R7L8Hx --verify-idcode || exit 3
python scripts/armpro.py halt
python scripts/armpro.py core-regs
python scripts/armpro.py run
```

`armpro.py` 的完整子命令、参数与退出码见下方“命令速查”，端点级细节见 `references/api_reference.md`。

## 排障工作流（问题查找）

按顺序缩小范围，任一步失败即据错误码定位。**动手前先过前置门禁**：`python scripts/armpro.py preflight --expect-device <型号> --verify-idcode`，确认已连真实目标且型号正确，否则先解决连接问题再排障。**定位根因不能只看日志/错误码——查 bug 同样要"读基线 → 复现 → 复读比对"寄存器 / 内存 / 变量的前后变化来判定故障是否真实发生、发生在哪**（各维度读法与判据见下方「三个必看维度」表）：

1. **确认进程与网关**：`doctor`。若读不到 `session.json` 或 pid 已退出，说明实例没起来或已换新实例——重开程序或重新 `wait-ready`。
2. **确认探针状态**：`status` 看 `state`（`Disconnected` / `Connecting` / `ConnectedHalted` / `ConnectedRunning`）与 `dllVersion` / `dllPath`。未连接先 `connect`。
3. **确认目标是否暂停**：读内核寄存器前必须已暂停。若 `core-regs` / 读 PC 返回 `TARGET_NOT_HALTED`，先 `halt`（后端刻意拦截运行态读 PC，以防触发 J-Link 原生弹框，属预期行为）。
4. **采集基线再复现，前后比对着找根因**：复现前先记录现场——`diag-report`（CFSR/HFSR）、`core-regs`（PC/SP/LR/xPSR）、可疑外设寄存器（`reg-read`）、关键变量（`watch/snapshot`）、可疑内存块（`mem-read`/`mem-search`）；复现动作后再读一次逐项比对。典型证据：`PC` 落在非法/保留地址、`CFSR`/`HFSR` 由 `0` 变非 `0`、关键变量或内存块被意外改写——变化点即故障点。
5. **检测原生弹窗**：请求超时（退出码 4）或操作卡住时，运行 `check-popup --seconds 5`。检出即说明有 J-Link/SEGGER 模态框阻塞，应检查 `SuppressGUI` 相关参数与 DLL 版本。
6. **看日志**：`logs --n 40` 读取审计/运行日志定位失败点；设备侧 RTT 串流用 `rtt-logs --levels ERROR --regex <pattern> --raw` 过滤，`diag-report` 快速判断是否处于 Fault。
7. **读写验证**：`reg-read` / `mem-read` 核对地址与宽度；怀疑数据被写坏时用 `mem-search` 定位命中位置；`mem-write` 无内建校验，写后必须读回比对，`reg-write` 可用 `verify` 语义校验。
8. **需要物理采样/人工激励时用采集弹框**：故障复现或验证依赖人工物理动作（按键、刷卡、拔插线缆、断电重启、给外部信号激励、用万用表/示波器读点等）时，用 `confirm` 弹框提示人在正确时机操作；**弹框无任何按钮**，由网关持续采集变量/内存/寄存器并自动判定，返回逐项 `before -> after`、`allMatched`/`changedCount` 与 `reason`（见下节「现场采集确认与物理采样」）。

## 测试前置：先出自测点清单，确认后再落盘并执行（强制）

**两段式（强制）**：
① 先在对话中给出「测试前自测点」清单（范围、环境基线、门禁、基线快照、分组自测点、风险、确认请求），**显式等待用户确认**；
② 用户确认后，才把清单落盘到 `软件测试/NN-测试前自测点-<主题>.md`，随后才开始执行用例。
未确认前**不得落盘、不得执行**任何用例。模板见 `references/self_test_report_template.md`。

**落盘位置（强制）**：被测工程根目录的 `软件测试/` 文件夹，命名为 `01-测试前自测点-<主题>.md`；同一功能重复测试时按 `03-`、`04-` 递增编号，**不覆盖历史结论**。不要只留在对话里，也不要散落到 `docs/`。
配套的截图、寄存器/内存/变量读数等证据统一放 `软件测试/证据/`，文件名带用例编号（如 `TC-07-自动确认弹框.png`），便于报告内引用与长期追溯。
用户另行指定目录或命名时以用户指定为准。

自测点清单必须包含：

1. **测试目标与范围**：验证什么，以及明确「不测什么」。
2. **环境与版本基线**：`status` 的 version / 探针型号与 SN / DLL 版本与路径 / device / deviceFamily / state / securityMode，以及第一步采集的**下载算法**（自动/自定义算法名）与**打印方式**（RTT / UART / RS485 / 网络及通道、波特率、端口）。
3. **门禁结论**：`preflight --expect-device <型号> --verify-idcode` 的原始输出（须含 `PRECHECK OK` 与 `DBGMCU_IDCODE`）；未通过则写明「阻塞」，不得进入测试。
4. **现场基线快照（before）**：`diag-report`、`core-regs`（PC/SP/LR/xPSR）、关键 `mem-read`、`watch/snapshot`、`check-popup`——作为操作后复读比对的基准。
5. **自测点清单与判定标准**：按「**可执行（无硬件依赖）/ 需界面取证 / 依赖真机（阻塞） / 静态核对**」分组，逐条写编号 +「操作 → 预期可观测变化 → 断言读法 → 失败信号」；阻塞项先标明，不得事后才说没跑。
6. **风险与影响与插桩计划**：哪些用例会写内存/写寄存器/烧录/擦除/复位，覆盖谁的数据、是否先备份、失败如何回滚；**若本次使用临时插桩，必须附插桩台账（文件/行号/类型/内容/观测方式/预计 Flash 与 RAM 增量）与空间余量结论，并取得用户对插桩的明确同意**（规范见 `references/instrumentation.md`）。
7. **确认请求**：以一句话明确请用户确认，例如「以上为测试前自测点，确认后我先落盘到 `软件测试/`，再开始执行用例。」

> 若基线快照本身已异常（`core-regs` 返回字符串/填充值、SP 不在 RAM 区间、`diag-report=Fault`），必须写入「已知异常」并先征求用户意见：是修环境，还是把该异常本身作为被测对象。**不得带病开测，更不得把异常算作通过。**

## 测试工作流（自动化回归）

**先过门禁**：任何测试开始前必须先 `python scripts/armpro.py preflight --expect-device <型号> --verify-idcode` 通过（确认已连真实目标且型号正确），否则立即中止、不得判通过。**门禁通过后先在对话中给出「测试前自测点」并等待用户确认（见上节）；确认前不得落盘、不得执行任何用例。**

**判定原则**：一次测试成功 = 实际操作确实执行 **且** 目标产生可观测的**预期变化**（寄存器 / 内存 / 变量，任选或组合）**且** 无异常信号（原生弹窗 / 故障 / 错误日志）。统一按「读基线 → 执行操作 → 复读比对」判定，退出码与期望值共同作为断言，不能只看接口是否返回 `ok`：

- **读基线**：操作前读取相关寄存器 / 内存 / 变量，记录 `before`。
- **执行操作**：`connect` / `halt` / `run` / `resetandhalt` / `flash` / `confirm`（人工按键等）。
- **复读比对**：再读一次得到 `after`，比较差值或与期望值比对；`before`/`after` 任一读取失败（`valid=false`、`error!=null`、`display="--"`）即判失败。
- **无异常才通过**：`check-popup` 未检出原生弹窗、`diag-report` 为 `Healthy`、`rtt-logs` 无命中错误。

> 读内核寄存器/PC **必须先 `halt`**：运行态会被后端拦截返回 `TARGET_NOT_HALTED`；判断“内核在跑”这类活性改用 `watch/timing` 的 `mcuTick` 递增（运行态可采）。

### 三个必看维度

| 维度 | 读法（命令） | 成功判据 | 失败信号 |
|---|---|---|---|
| 寄存器 | `reg-read <addr> --width 4`、`core-regs`（需 `halt`）、`reg-batch` | 关键值符合预期：CPUID(`0xE000ED00`)=Cortex-M7 `0x411FC272`；SP 落在 RAM 区间（如 `0x2400_0000` 起）、PC 落在 Flash/XIP 区间（`0x0800_0000`/`0x9000_0000` 起，视设备）；写后读回一致 | `TARGET_NOT_HALTED`、`REGISTER_READ_FAILED`、读回值≠写入值 |
| 内存 | `mem-read <addr> --length <n>`、`mem-search`、`mem-write` | 写入后读回一致；期望数据块/模式出现或消失；结构体字段随操作更新 | `MEMORY_ACCESS_FAULT`、`XIP_NOT_MAPPED`、读回不一致 |
| 变量 | `--json get /api/v1/watch/snapshot`、`--json get /api/v1/watch/timing`、`confirm --var` | 目标变量 `value` 达到期望或发生预期变化；`mcuTick`/`mcuTickHz` 递增说明在运行 | `valid=false`（读失败）、值未变、`confirm` 的 `allMatched=false` |

> 若寄存器/内存大面积读到 `0xA5A5A5A5`（或 `0xAAAAAAAA`）之类填充值，通常说明后端未接真实目标或该区域未初始化，**不能据此判成功**，应先确认探针/目标连接。

### 组合判定示例（读基线 → 操作 → 复读）

```bash
python scripts/armpro.py wait-ready || exit 1
python scripts/armpro.py connect    || exit 1
python scripts/armpro.py preflight --expect-device STM32H7R7L8Hx --verify-idcode || exit 3
python scripts/armpro.py halt       || exit 1

# 寄存器基线：CPUID=0x411FC272；内核 PC/SP 是否落在合理区间
python scripts/armpro.py reg-read 0xE000ED00 --width 4
python scripts/armpro.py core-regs

# 内存读写自检：写模式→读回比对（示例地址：换成目标中确定空闲的 RAM，勿覆盖栈/全局变量）
python scripts/armpro.py mem-write 0x24001000 A5A5A5A5
python scripts/armpro.py mem-read  0x24001000 --length 4      # 应读回 A5A5A5A5

# 变量基线（每项含 path/address/value/display/valid）
python scripts/armpro.py --json get /api/v1/watch/snapshot

# 实际操作：复位并运行
python scripts/armpro.py resetandhalt
python scripts/armpro.py run

# 变量/活性复读：mcuTick 递增 => 内核确在运行；watch 变量按预期变化
python scripts/armpro.py --json get /api/v1/watch/timing
python scripts/armpro.py --json get /api/v1/watch/snapshot

# 异常信号巡检：无原生弹窗、无 Fault
python scripts/armpro.py check-popup --seconds 3
python scripts/armpro.py diag-report
```

- 期望 `ok=false` 的负向用例：用 `--json` 读取完整信封判定 `error.code`；**`--json` 是全局参数，须写在子命令之前**（如 `--json get /api/v1/watch/snapshot`，写成 `... snapshot --json` 会报 `unrecognized arguments`）。
- Windows 下弹窗检测依赖 `EnumWindows`，仅在 Windows 生效；其他平台返回未检出。
- 人工介入步骤（按键/刷卡/触摸屏/重启）用 `confirm --var NAME[=期望]` 一次完成“弹框→操作→前后变量比对”；**弹框无按钮，判定由网关自动完成**，见下节。

## 测试结束：输出自测报告（软件分析角度）

**全部用例跑完（或中止）后，必须输出一份自测报告；结论只能基于「读基线 → 操作 → 复读比对」的实际证据。** 报告面向软件分析，回答「哪些能力真的可用、坏在哪、怎么修」。模板见 `references/self_test_report_template.md`。

**落盘位置与测试前自测点同一目录**：`软件测试/NN-测试后自测报告-<主题>.md`（紧接着测试前编号，如自测点 `04-…` → 报告 `05-…`），便于按时间线对照「承诺的自测点」与「实际结果」。
阻塞项必须在报告中显式标注，且**不得**因为「另一份报告已写通过」而略过；同一功能重复测试时继续递增编号，不覆盖历史结论。

报告必须包含：

1. **总结论**：通过 / 部分通过 / 不通过 / 阻塞（含通过率），一句话点明最严重问题。
2. **用例执行明细**：每条一行，列 `用例 | 操作 | 基线 before | 复读 after | 判定 | 证据`；判定只用「通过/失败/跳过/阻塞」，证据给具体值或错误码。
3. **缺陷清单（按严重度排序）**：每条写 `现象`、`复现步骤`、`证据（寄存器/内存/变量/日志/错误码）`、`影响面`、`初步定位（文件/函数/端点）`、`建议修法`。
4. **与文档/约定的一致性核对**：文档承诺 vs 实测，逐条判定「一致 / 文档缺陷 / 实现缺陷」。
5. **未覆盖与受限项**：因环境/权限/风险未执行的用例，写明原因，**不得默认算通过**。
6. **后续建议**：按优先级排序的修复与补测清单。
7. **插桩清理结论**（仅当本次使用临时插桩）：台账逐项勾销、源码检索 `DBG-INJECT|dbg_tmp_` 为 0 命中、重新编译烧录后 `artifacts/summary` 的 `flashUsedBytes` / `ramUsedBytes` 与 `sha256` 回到插桩前基线。任一项未通过则记「插桩未清理」，整体**不得**判通过。

> 判定口径复用本 skill「判定原则」与「三个必看维度」：接口 `ok=true` 但目标无预期变化、读到填充值（`0xA5A5A5A5`/`0xAAAAAAAA`）、寄存器落在非法区间，一律不得判通过。

## 现场采集确认与物理采样（弹框无按钮）

测试流程或排障复现中，遇到「按键 / 刷卡 / 触摸屏 / 断电重启 / 拔插线缆 / 外部信号激励」等必须由人动手的**物理采样 / 人工激励**检查点时，用 `confirm` 弹提示框。**弹框里没有任何按钮**（既无「确定」也无「取消」）：判定完全交给网关，它持续采集变量 / 内存 / 内核寄存器，满足条件即自动继续，**超时按失败结束**。

```bash
# 期望模式：等 g_flag 变成 1 才继续（最长 20 秒）
python scripts/armpro.py confirm --kind button --title "请按下 KEY1" --hold 20 --var "g_flag=1"
# 变化检测模式：不给期望值，任一项相对基线变化即继续
python scripts/armpro.py confirm --kind touch --hold 30 --var "g_touch_cnt" --var "g_key"
# 内存 + 寄存器组合
python scripts/armpro.py confirm --hold 15 --mem "0x20000000:u32=0xA5A5" --reg R0=0x20000000 --no-watch
# 脚本主动中止（弹框没有取消按钮，只能走接口）
python scripts/armpro.py confirm-cancel --id auto-0f3c...
```

- `--kind`：`custom`(默认) / `button` / `card` / `touch` / `restart`，决定弹框默认标题。
- **三类观测项**（合计上限 48）：`--var NAME[=期望]`（符号 / `@地址` / `reg:R0`）、`--mem 0xADDR[:TYPE][=期望]`、`--reg R0[=期望]`（`R0-R15 / SP / LR / PC / xPSR / MSP / PSP`）。运算符支持 `=` `!=` `>=` `<=` `>` `<` `~`(包含)，期望可为数值（支持 `0x`）或显示文本。
- **两种判定模式**：带期望值 → `expect` 模式，**全部**期望项满足才继续（`reason=auto-confirmed`）；不带期望值 → `change` 模式，任一项相对基线变化即继续（`reason=auto-changed`）。
- 未给观测项时默认带入当前 watch 列表（≤16）+ 内核寄存器（仅目标已 Halt 时可读）；`--no-watch` / `--no-registers` 分别关闭。
- 语义：**超时表示判定条件未满足，按失败处理**（`timedOut=true`、退出码 `1`），绝不自动放行；被 `confirm-cancel` 中止返回 `reason=auto-cancelled`、退出码 `1`。
- 错误码：无任何可采集项 → `400 INVALID_PARAM_RANGE`；变化模式全部不可读（无可比基线）→ `409 CONFIRM_FAILED`（CLI 会打印补救提示）。
- `--hold` 为判定上限秒数（默认 60），换算成端点 `timeoutMs`；客户端超时自动放宽到 `hold+5s`；轮询间隔 `--poll-ms`（默认 200，范围 50-5000）。
- 无界面（`--headless`）时没有可视化弹框，**判定逻辑完全一致**，自动化脚本同样可用。
- 每项状态：`OK` / `MISMATCH` / `READ_FAILED` / `UNRESOLVED`；CLI 逐项打印 `[来源] name @addr: before -> after [状态]`，并汇总「期望值校验 x/y」或「变化检测 n 项变化」；`--json` 可读 `id`、`mode`、`allMatched`、`matchedCount`、`expectCount`、`changedCount`、`elapsedMs`、`variables[]`。
- **无需再单独做前后取证**：响应已带每项 `before` / `after`；若还需其他寄存器/内存，可在 `confirm` 前后各跑一次 `reg-read` / `mem-read` 比对（读内核寄存器前仍须 `halt`）。
- `--auto` / `--confirm-text` / `--cancel-text` 已废弃，仅为兼容旧脚本保留（弹框无按钮，恒为自动判定）。

## 临时插桩（注入打印 / 临时全局变量，完成后必须删除）

**定位：最后手段。** 只有只读手段（`watch/snapshot`、`mem-read`、`reg-read`、`diag-report`、现有 `rtt-logs`）已用尽仍无法定位时才允许，且必须同时满足：**用户明确同意**、**芯片空间有余量**、**插桩版固件绝不作为交付物**。

ARMDebugPro 只烧录成品、只做运行时观测，不编译源码——插桩代码由人或 AI 写入工程源码，编译由工程自身构建流程完成。

### 空间检查（先测基线再估算，不得凭感觉）

```bash
# 插桩前基线：记录 flashUsedBytes / ramUsedBytes / sha256 / filePath
python scripts/armpro.py --json get /api/v1/artifacts/summary
```

工具不提供芯片总容量（`flash.*` 只有区域基址），因此按「增量法」判断。阈值：**单次插桩 Flash ≤ 2 KB、RAM ≤ 256 B；打印 ≤ 8 处、临时变量 ≤ 8 个**；超出即视为空间可能不够，须找用户确认。能拿到链接脚本容量（`LR_IROM`/RAM 区大小）时要求**余量 ≥ 预算 × 3**；拿不到就**不得自行假定容量**，须在自测报告写明「容量未知，仅按增量预算控制」并请用户确认工程仍有余量。

插桩并重编译烧录后复读 `summary`：`sha256` 必须已变化（证明读到的是新产物），增量应与预算同数量级（远超预算说明插桩写多了）。

### 标记约定（清理校验的唯一依据，漏标记等于埋隐患）

| 类型 | 约定 |
|---|---|
| 打印 | 行尾 `// DBG-INJECT`；格式串以 `[DBG]` 开头并带唯一标签，如 `"[DBG] foc.step=%d\r\n"` |
| 临时变量 | 统一前缀 `dbg_tmp_`，必须 `volatile`，且至少一处**实际写入**（否则被 `--gc-sections`/LTO 丢弃，watch 读不到或读到恒定值） |

打印必须复用工程**已有**通道（RTT / 现有 `printf` 重定向），不得引入新依赖；**不得**放在 >1 kHz 的高频路径（中断、控制环、每 tick 回调），必要时加计数器降频并记入台账；不得使用阻塞模式 RTT；避免 `%f`（浮点格式化会让 Flash 占用抬高数 KB）。插桩只做「读值 → 输出/记录」，不得改控制流、不得加延时、不得改外设配置。

### 强制流程（缺任一步不得报告完成）

1. **建台账**（随自测报告输出）：`文件 | 行号 | 类型 | 内容 | 观测方式 | 预期观测 | 已删除`，并记录基线占用与预算合计。**没有台账不得插桩。**
2. 插桩 → 重新编译 → 烧录（保持 `flash.verifyAfterWrite=true`）→ 用 `rtt-logs` / `watch` 观测取证。
3. **逐项删除**（不得用注释掉代替删除）。
4. **源码校验 0 命中**：

   ```powershell
   Select-String -Path (Get-ChildItem -Recurse -Include *.c,*.h,*.cpp,*.hpp,*.s -File) -Pattern 'DBG-INJECT|dbg_tmp_'
   ```

5. **重新编译（建议先 clean）→ 重新烧录 → 跑一遍基本功能**，再读 `artifacts/summary`：`flashUsedBytes` / `ramUsedBytes` 与 `sha256` 必须回到插桩前基线；回不去或差值无法解释即为清理不彻底。
6. 从 watch 列表移除 `dbg_tmp_*` 临时变量，避免残留观测项。

> 清理校验任一项未通过，测试报告只能写「插桩未清理」，**不得判通过**。完整规范、代码模板与台账样例见 `references/instrumentation.md`。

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
# 监控变量快照（path/address/value/display/valid）与采样时序（hz/mcuTick）
python scripts/armpro.py --json get /api/v1/watch/snapshot
python scripts/armpro.py --json get /api/v1/watch/timing
# 编译产物占用（flashUsedBytes/ramUsedBytes/sha256）：临时插桩的空间基线与回归校验依据
python scripts/armpro.py --json get /api/v1/artifacts/summary
```

- `set-param` / `params-import`：非法/越界/类型无法转换/只读键 → `400 INVALID_PARAM_RANGE`；`params-import` 会**自动跳过只读/派生键**（如 `probe.deviceFamily`），返回的 `imported` 为实际写入计数，通常比快照键数少。
- `mem-read` / `mem-write`：`address` 非法、或 `data` 非偶数长度十六进制 → `400 INVALID_PARAM_RANGE`；`mem-read`/`mem-search` 的 `--length` 支持 `0x` 前缀（如 `--length 0x1000`）。
- `mem-search`：奇数长度的十六进制串返回 `400 INVALID_PARAM_RANGE`；命中 XIP `0x90000000..0x9FFFFFFF` 返回 `409 XIP_NOT_MAPPED`，加 `--bypass-xip` 跳过；最多返回 1024 个命中地址。
- `rtt-logs`：`--limit` 夹取 `[1,5000]`，取最新 N 条；`--regex` 大小写不敏感，非法正则被忽略；`--since-seq` 用于增量拉取。
- `diag-report`：探针断开时 `health=Unknown`（`reason=TARGET_DISCONNECTED`），否则为 `Healthy`/`Fault`。

## 命令速查

| 子命令 | 作用 | 关键参数 |
|---|---|---|
| `open-app` | **启动 ARMDebugPro 软件**（调用 skill 前必须先打开软件；优先 skill 自带 `bin/ARMDebugPro.exe`，其次仓库 `dist/ARMDebugPro.exe`） | `--headless` `--pid` `--app` |
| `wait-ready` | 轮询直到网关就绪 | `--timeout` `--interval` |
| `preflight` | **前置门禁**：确认已连真实目标 + 型号正确，未通过则退出码非 0、禁止继续 | `--expect-device` `--verify-idcode` `--require-halted` |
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
| `confirm` | 界面弹采集提示框（按键/刷卡/触摸屏/断电重启/拔插/物理采样等）：**无任何按钮**，由网关采集变量/内存/寄存器自动判定（有期望值=全部满足，无期望值=任一项相对基线变化） | `--kind` `--title` `--message` `--hold` `--var` `--reg` `--mem` `--no-watch` `--no-registers` `--id` `--poll-ms` |
| `confirm-cancel` | 中止进行中的确认会话（弹框没有取消按钮，只能走该接口） | `--id` |
| `get` / `post` / `delete` | 任意端点逃生口（`delete` 用于移除 watch 临时变量等） | path（+ JSON 正文，仅 post） |

全局参数：`--session` `--bearer` `--timeout` `--json` `--auto-launch` `--app`。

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
| 3 | 网络/连接失败（**软件未打开/网关未起**、端口变化、session 失效） |
| 4 | 请求超时（疑似原生弹窗阻塞） |

## 资源

- `scripts/armpro.py` — 唯一交付脚本，纯标准库 CLI，覆盖上表全部子命令。可直接运行，也可读入按需修改。
- `scripts/armpro.exe` — 由 `armpro.py` 经 PyInstaller 打包的单文件独立可执行版（**目标机无需安装 Python**）；用法与 `python scripts/armpro.py` 完全一致，把命令里的 `python scripts/armpro.py` 换成 `scripts\armpro.exe` 即可（如 `scripts\armpro.exe wait-ready`）。
- `bin/ARMDebugPro.exe` — 随 skill 分发的 ARMDebugPro 发布版（单文件自包含）。`open-app` 与 `--auto-launch` **优先使用它**，因此本 skill 脱离 `E:\ARMDebugPro` 仓库也能直接拉起软件；该目录由 `.gitignore` 排除，不随仓库同步。
- `references/api_reference.md` — 网关端点、请求字段、响应信封、错误码、端口与会话发现、探针状态枚举的完整参考。排查到端点级问题时查阅。
- `references/self_test_report_template.md` — 测试前自测点 / 测试后自测报告模板（自测点先在对话确认、再落盘并执行；报告按软件分析角度输出）。
- `references/instrumentation.md` — 临时插桩（注入打印 / 临时全局变量）的完整规范：空间检查与预算、命名标记约定、插桩台账模板、强制清理与校验清单、禁止事项。

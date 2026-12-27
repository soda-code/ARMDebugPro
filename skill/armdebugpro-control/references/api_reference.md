# ARMDebugPro 网关 API 参考

本文件记录 `scripts/armpro.py` 及任意 HTTP 客户端可调用的网关接口细节。所有路径均以 `/api/v1` 为前缀（除非另注）。排查到端点级问题、或需要用 `get` / `post` 逃生口调未封装接口时查阅本文件。

## 1. 端口与会话发现

- 网关为 Kestrel，仅绑定 `IPAddress.Loopback`（`127.0.0.1`），不对外网暴露。
- 端口取自参数 `gateway.port`（默认 **5080**）；若该端口被占用（`IOException`）则回退到系统动态端口（0）。
- 启动后把接入信息原子写入会话文件，供外部工具发现：
  - 路径：`%USERPROFILE%\.armdebugpro\session.json`（写入临时文件+收紧 ACL 后替换）。
  - 字段：
    ```json
    {
      "endpoint":   "http://127.0.0.1:<port>",
      "wsEndpoint": "ws://127.0.0.1:<port>/ws/stream",
      "mcpEndpoint":"http://127.0.0.1:<port>/mcp",
      "token":      "<bearer>",
      "pid":        12345,
      "startedAt":  "2026-12-23T..."
    }
    ```
- **不要硬编码端口**：从 `session.json` 的 `endpoint` 取。`--session` 可指向其他路径。

## 2. 认证

- 请求头 `X-ArmDebug-LocalUI: 1` → 网关判定为本地 UI：**绕过 Bearer 校验**，且**跳过 FullAutomation 写操作门禁**。`armpro.py` 默认使用它。
- 请求头 `Authorization: Bearer <token>` → 受安全模式约束；`ReadOnly` 模式下写操作返回 `403 SECURITY_MODE_RESTRICTED`。用 `--bearer` 切换。
- 安全中间件：跨站 `Origin` 一律 403（本地 UI 合法 Origin 为 `https://armdebugpro.test`，属 RFC 6761 保留域）。

## 3. 响应信封

每个 `/api` 响应均为 `ApiEnvelope`：

```json
{
  "ok": true,
  "traceId": "tr-20261223-...",
  "timestampUs": 1766400000000000,
  "securityMode": "FullAutomation",
  "data": { ... },
  "error": null
}
```

失败时 `ok=false`、`data=null`、`error={ "code": "...", "message": "...", "details": ... }`。
`securityMode` 取值如 `FullAutomation` / `ReadOnly`。`armpro.py` 的 `emit()` 在非 `--json` 下只打印 `data`；`--json` 打印完整信封（去掉内部 `_status`）。

## 4. 错误码（`error.code`）

| 码 | 场景 |
|---|---|
| `TARGET_DISCONNECTED` | 探针未连接 |
| `TARGET_NOT_HALTED` | 运行态下执行仅暂停可用的操作（如读内核寄存器/PC） |
| `FLASH_EXCLUSIVE_BUSY` | 烧录排他锁占用 |
| `XIP_NOT_MAPPED` | 访问未映射的 XIP 区域 |
| `PERIPHERAL_CLOCK_DISABLED` | 外设时钟未开 |
| `READ_TO_CLEAR_GUARDED` | 读清寄存器受保护拦截 |
| `SECURITY_MODE_RESTRICTED` | 安全模式禁止该写操作 |
| `MEMORY_ACCESS_FAULT` | 内存访问异常 |
| `REGISTER_READ_FAILED` / `REGISTER_WRITE_FAILED` / `REGISTER_VERIFY_FAILED` | 寄存器操作失败 |
| `ARM_REG_INDEX_OUT_OF_RANGE` | 内核寄存器索引越界 |
| `ARM_REG_WRITE_UNSUPPORTED` | 该内核寄存器不可写 |
| `SYMBOL_NOT_FOUND` / `SYMBOL_NOT_ADDRESSABLE` / `SYMBOL_TYPE_REQUIRED` | 符号相关 |
| `INVALID_PARAM_RANGE` / `INVALID_DEVICE_ID` / `INVALID_DLL_DIR` | 参数/设备/DLL 目录非法 |
| `INVALID_ELF_FILE` / `INVALID_MAP_FILE` / `INVALID_SVD_FILE` / `INVALID_FLM_ALGO` | 文件/算法非法 |
| `DWARF_INFO_MISSING` / `ARTIFACT_PARSE_FAILED` | 符号解析失败 |
| `FLASH_ERASE_FAILED` / `FLASH_PROGRAM_FAILED` / `FLASH_VERIFY_FAILED` | 烧录阶段失败 |
| `RULE_EXPRESSION_INVALID` | 触发规则表达式非法 |
| `CONFIRM_FAILED` | 确认会话无法判定（无任何可读观测项 / 无可比基线）或确认链路异常 |

## 5. 探针状态枚举（`state`）

`Disconnected` → `Connecting` → `ConnectedHalted` / `ConnectedRunning`。`connected` 字段为 `state.StartsWith("Connected")`。

## 6. 端点分组

### 6.1 系统与参数

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/system/status` | 返回 `version`、`probes`、`state`、`connected`、`dllVersion`、`dllPath`、`device`(默认 STM32H7R7L8)、`deviceFamily`(默认 stm32h7)、`cores`、`swdLoadPct`、`watchHz`、`rttHz`、`rawVariableCount`、`coalescedBatchCount`、`savedReads`、`flashProgressPct` 等 |
| GET | `/params?prefix=&keys=` | 查询参数；`keys` 逗号分隔。可用 `/params/schema` 取模式 |
| PATCH | `/params` | 正文 `{ "updates": { "<key>": <value> }, "dryRun": bool }`；返回 `{applied,dryRun}`（`applied` 为实际写入的键值对）。非法/越界/类型无法转换/只读键 → `400 INVALID_PARAM_RANGE`；`dryRun=true` 只校验不落盘 |
| POST | `/params/reset` | 重置（可带 `{prefix}`） |
| GET | `/params/export` / POST `/params/import` | 导出/导入全量参数。`import` **自动跳过只读/派生键**（如 `probe.deviceFamily`、`symbols.svdSourceMode`），返回 `{imported}` 为实际写入计数（通常比快照键数少）；键类型/取值非法 → `400 INVALID_PARAM_RANGE` |
| GET | `/probe/dll/candidates` | 返回候选 SEGGER DLL 目录与已加载 `loadedPath`/`loadedVersion` |

> **前置门禁数据源**：`/system/status` 是 `armpro.py preflight` 的判定来源——`connected`、`state`（见 §5）、`device`、`deviceFamily`、`probes[].serialNumber/model/dllVersion`。门禁规则：`connected!=true` 或 `state==Disconnected` 判失败；`device` 为空或与实际不符（`--expect-device`）判失败；`--verify-idcode` 时读 `DBGMCU_IDCODE(0x5C001000)` 交叉核验，值为 `0x00000000`/`0xFFFFFFFF` 视为未真正连到目标。**未通过不得继续任何测试/写操作，也不得报告“通过”。**

### 6.2 探针连接与内核控制

| 方法 | 路径 | 正文/查询 |
|---|---|---|
| POST | `/probe/connect` | `{ "resetUnderConnect": bool }` |
| POST | `/probe/disconnect` | `{}` |
| POST | `/core/control` | `{ "action": "halt"\|"stop"\|"run"\|"go"\|"reset"\|"resetandhalt", "coreIndex": int, "syncAllCores": bool }` |

> `action` **不含 `step`**。单步不在网关暴露。`halt` 与 `stop` 等价，`run` 与 `go` 等价。

### 6.3 寄存器

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/core/registers?coreIndex=` | 读 ARM 内核寄存器组（**需已暂停**，否则 `TARGET_NOT_HALTED`） |
| POST | `/core/registers/write` | `{ "index": int, "value": int, "coreIndex": int, "verify": bool }`（需已暂停） |
| GET | `/registers/read?address=&width=&coreIndex=` | 按地址读，`width` ∈ 1/2/4 |
| POST | `/registers/write` | `{ "address": hex, "value": hex, "width": 1\|2\|4, "mask": hex?, "coreIndex": int, "verify": bool }` |
| POST | `/registers/batch/read` | `{ "items": [ { "address": hex, "width": int } ], "coreIndex": int }` |
| GET | `/svd/registers/*` | 按 SVD 外设/寄存器名访问（需先加载 SVD） |

地址为十六进制：以字符串传入（如 `"0xE000ED00"`）或以 `TryParseAddress`/`TryParseNumber` 兼容的 `0x` 前缀。数值支持 `0x` / 十进制。

### 6.4 内存

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/memory/read?address=&length=&coreIndex=` | 读内存，`length` 字节（夹取 `[1,16384]`，默认 256）；`address` 非法 → `400 INVALID_PARAM_RANGE`；命中 XIP 守卫未 bypass → `409 XIP_NOT_MAPPED` |
| POST | `/memory/write` | `{ "address": hex, "data": "<hex 字符串>" }`；缺字段 / `address` 非法 / `data` 为空或非偶数长度十六进制 → `400 INVALID_PARAM_RANGE` |
| GET | `/memory/search?startAddress=&length=&pattern=&encoding=&bypassXipGuard=` | 内存搜索：`length` 夹取 `[1,16384]`（默认 1024）；`encoding=hex` 或 `pattern` 以 `0x` 开头时按十六进制解析（`0x` 前缀不计入长度，允许空格/短横线分隔；奇数长度报 `400`），否则按 UTF-8 文本搜索；命中 XIP `0x90000000..0x9FFFFFFF` 且 `mem.xipGuardEnabled` 时返回 `409 XIP_NOT_MAPPED`，可用 `bypassXipGuard=true` 跳过。返回 `{ startAddress, length, pattern, encoding: "hex"\|"text", matchCount, matches[] }`（最多 1024 个命中） |

> **判成功的读写校验**：`/memory/write` 没有内建校验，写后必须再 `/memory/read` 读回比对；`/registers/write` 可传 `verify=true` 由后端回读，不一致返回 `REGISTER_VERIFY_FAILED`。`/registers/read`、`/core/registers`（内核寄存器组）在运行态会返回 `TARGET_NOT_HALTED`，读前先 `/core/control {action:"halt"}`。

### 6.5 诊断

| 方法 | 路径 | 说明 |
|---|---|---|
| POST | `/diagnostics/run` | 读取 SCB 的 CFSR/HFSR/MMFAR/BFAR 等故障寄存器，返回结构化诊断 |
| GET | `/diagnostics/report` | 实时读 `CFSR(0xE000ED28)`/`HFSR(0xE000ED2C)`，返回 `{ cfsr, hfsr, health: Healthy\|Fault, lastCheck }`；探针断开时 `health=Unknown, reason=TARGET_DISCONNECTED`。若后端未接真实目标（读到填充值如 `0xAAAAAAAA`），会判为 `Fault` |

### 6.6 烧录与产物

| 方法 | 路径 | 正文 |
|---|---|---|
| POST | `/flash/program` | `{ "filePath": str, "targetScope": str?, "eraseMode": "Sector"\|"Chip"\|"Page"?, "verify": bool, "resetAndRun": bool }` |
| POST | `/flash/erase` | `{ "eraseMode": "Sector"\|"Chip"\|"Page" }` |
| GET | `/flash/algorithms` | 可用 FLM 算法列表 |
| GET | `/artifacts/summary?coreIndex=0` | 编译产物摘要：`filePath`、`format`、`toolchain`、`sha256`、`symbolCount`、**`flashUsedBytes` / `ramUsedBytes`**、`segments[]`（含 `vma`/`lma`/`size`/`routeTarget`）。**不提供芯片总容量**——判断空间是否够只能对比插桩前后增量（见 `instrumentation.md`） |
| GET | `/artifacts/sections?type=` | 段表与 `PT_LOAD` 烧录路由表（`all`/`loadable`/`sections`），返回每段 `name`/`vma`/`lma`/`size`/`flags`/`crc32` 与 `routeTarget` |
| GET | `/artifacts/symbols/type?symbol=&maxDepth=` | 惰性展开复合符号（结构体/联合体/数组/位域/枚举）定义 |
| GET | `/artifacts/addr2line?address=` | 按地址反查符号：严格按 `[address, address+size)` 判定（优先查独立函数符号索引，Thumb 已掩 bit0），返回 `found`/`symbol`/`typeName`/`offset`/`size`；未命中 `found=false` 且各字段为 `null`，不做最近符号猜测；`file`/`line` 恒为 `null` |
| GET | `/artifacts/*` / `/rules` / `/recorder/*` | 产物缓存清理、触发规则、录制相关 |

### 6.7 变量监控（Watch）与符号

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/watch/symbols/search?q=&coreIndex=&source=&onlyAddressable=&onlyRam=&includeCode=&limit=` | 符号搜索；`includeCode` 默认 false（函数不参与） |
| POST | `/watch/symbols/add` | `{ "coreIndex": int, "plotEnabled": bool, "items": [ { "path": str, "address": "0x..", "dataType": str, "byteSize": int, "bitOffset": int, "bitWidth": int, "isComposite": bool, "fields": [...] } ] }`；`address` 必须由符号表提供 |
| DELETE | `/watch/symbols/{name}` | 移除监控项 |
| GET | `/watch/snapshot` | 采样所有监控变量（合并相邻区间批量读），返回 `path/address/value/display/valid/fields` |
| GET | `/watch/timing` | 采样频率、后端耗时、`mcuTick` 实时值等自检信息 |
| GET | `/watch/waveform` | 波形通道列表 |
| POST | `/watch/write` | `{ "symbol": str, ... }`；`ReadOnly` 模式（非 LocalUI）下 403 |

### 6.8 实时与终端

| 路径 | 说明 |
|---|---|
| GET `/ws/stream` | WebSocket 实时流（24 字节二进制帧） |
| GET `/mcp` | MCP 工具目录 |
| GET `/rtt/logs?channel=&levels=&regex=&sinceSeq=&limit=` | RTT 日志读取：`levels` 逗号分隔（如 `ERROR,WARN`）、`regex` 大小写不敏感（非法正则忽略）、`sinceSeq` 增量拉取、`limit` 夹取 `[1,5000]`（默认 500，取最新 N 条）；每条为 `{ seq, ts, ch, level, text }` |
| `/rtt/*` | RTT 读取/配置 |
| `/serial/*` | 串口收发 |

### 6.9 现场采集确认与物理采样（无按钮，网关自动判定）

> 弹框**没有任何按钮**：既没有「确定」，也没有「取消」，前端不再回传任何点击。
> 判定完全由网关完成——持续采集变量 / 内存 / 内核寄存器，满足条件即放行，超时按**失败**结束。

| 方法 | 路径 | 正文 |
|---|---|---|
| POST | `/api/v1/ui/confirm-human-action` | `{ "kind": "custom"\|"button"\|"card"\|"touch"\|"restart", "title"?: str, "message"?: str, "timeoutMs"?: int, "pollIntervalMs"?: int, "id"?: str, "variables"?: [ str \| { name?, address?, type?, size?, expect?, compare? } ], "memory"?: [ str \| obj ], "registers"?: [ str \| { register?/name?, expect?, compare? } ], "includeWatch"?: bool, "includeRegisters"?: bool }` |
| POST | `/api/v1/ui/confirm-cancel` | `{ "id": str }` 或 `?id=<会话 id>`；中止进行中的会话，返回 `{ id, cancelled }` |

语义：调用即**阻塞**。界面只做展示（`ui.confirm` 弹出采集表 → `ui.confirm.progress` 每轮刷新 → `ui.confirm.close` 结束），不参与判定。

**观测项（可组合，合计最多 48 项）**

| 来源 | 写法 | 说明 |
|---|---|---|
| 变量 / 符号 | `variables: ["g_flag=1", "@0x20000000:u32=5", "reg:R0=0x20000000"]` | 解析优先级：监控列表 → 已加载符号表（精确名优先）→ 显式地址 |
| 内存 | `memory: ["0x20000010:u16=0x1234"]` | 必须给显式地址，`类型` 决定解码宽度 |
| 寄存器 | `registers: ["R0=0x20000000", "PC", "xPSR!=0"]` | 别名 `R0-R15 / SP(13) / LR(14) / PC(15) / xPSR(16) / MSP(17) / PSP(18)` |

- 三类都不给时：默认「监控列表变量（≤16）+ 内核寄存器（仅目标已 Halt 时可读）」；`includeWatch=false` / `includeRegisters=false` 分别关闭
- 字符串写法通用形式：`TARGET[=期望]`；地址支持 `0x` 前缀，类型如 `u8/u16/u32/s32/f32`；`reg:` / `$` 前缀显式指定寄存器
- `compare` 取值 `eq`（默认）/`ne`/`gt`/`lt`/`ge`/`le`/`contains`（字符串比较忽略大小写）；期望数值支持 `0x` 十六进制，`ne` 带 `1e-9` 容差
- 一轮读取内多个寄存器共享同一份快照，避免每个寄存器各触发一次批量读取

**判定模式**

| 模式 | 触发条件 | 放行条件 | 成功 reason |
|---|---|---|---|
| `expect` | 任一项带期望值 | **全部**带期望值的项都满足 | `auto-confirmed` |
| `change` | 全部不带期望值 | 任一项相对基线发生变化 | `auto-changed` |

**错误与超时**

- 无任何可采集项 → `400 INVALID_PARAM_RANGE`（附写法提示）
- `change` 模式下所有观测项都读不到（无可比基线）→ `409 CONFIRM_FAILED`（附探针/Halt/改用期望值的提示）
- 超时未满足 → `confirmed=false, timedOut=true, reason="auto-timeout"`（**不会**被当成通过）
- 被 `confirm-cancel` 中止 → `confirmed=false, timedOut=false, reason="auto-cancelled"`
- 取消语义：只有**真实存在**的会话才返回 `cancelled=true`；未知 id 返回 `false`；缺 id 返回 `400`
- 时序：先登记会话、再推送 `show`，因此界面/脚本拿到 `id` 后立即取消也能命中；`finally` 同时清理登记与取消标记，id 复用不会被误取消
- `timeoutMs` 缺省 60000，夹取 `[1000, 600000]`；`pollIntervalMs` 缺省 200，夹取 `[50, 5000]`

**响应 `data`**

`{ id, confirmed, timedOut, reason, mode: "expect"|"change", elapsedMs, allMatched, matchedCount, expectCount, changedCount, variables: [ { name, address, type, size, expect, compare, source: "watch"|"symbol"|"address"|"memory"|"register", before: { valid, value, display, error }, after: { valid, value, display, error }, changed, matched, status, error } ] }`

- `status`：`OK` / `MISMATCH` / `READ_FAILED` / `UNRESOLVED`；读不到时 `matched=null`、`allMatched=false`
- `before` / `after` 各自含 `{ valid, value, display, error }`，可直接做前后差异断言
- 审计日志：期望模式记 `x/y 项符合预期`，变化模式记 `n 项变化`；通过记 `INFO`，超时/取消记 `WARN`

**CLI**

```bash
armpro.py confirm --hold 20 --var "g_flag=1"                       # 期望模式
armpro.py confirm --hold 15 --var "g_cnt" --var "g_key"            # 变化检测模式
armpro.py confirm --hold 15 --mem "0x20000000:u32=0xA5A5" --no-watch
armpro.py confirm --hold 15 --reg R0 --reg "PC!=0" --no-registers  # 只用寄存器
armpro.py confirm-cancel --id auto-0f3c...                         # 脚本主动中止
```

- `--auto` / `--confirm-text` / `--cancel-text` 已废弃，仅为兼容旧脚本保留（弹框无按钮，恒为自动判定）
- headless（`--headless`）时没有可视化弹框，但判定逻辑完全一致，自动化脚本同样可用

**用于物理采样/人工激励**：按键、刷卡、拔插线缆、断电重启、外部信号激励等仍需人动手，只是**不再需要点按钮**——给出与该动作对应的变量/寄存器/内存期望值即可（如按键后 `g_key=1`、刷卡后 `g_card_id!=0`），网关自动判定并返回前后值；若还需额外的寄存器/内存取证，可在调用前后另用 `/registers/read`、`/memory/read` 各读一次比对（读内核寄存器前须先 `halt`）。

## 7. 逃生口

需要调用未在 `armpro.py` 封装的接口时，用通用子命令直接透传：

```bash
python scripts/armpro.py --json get  /api/v1/watch/snapshot
python scripts/armpro.py post /api/v1/core/control '{"action":"resetandhalt","coreIndex":0}'
```

`get`/`post` 与其余命令同样遵循信封解析、退出码与认证规则（默认 `X-ArmDebug-LocalUI: 1`）。

> 注意：`--json` / `--session` / `--bearer` / `--timeout` 是**全局参数，须写在子命令之前**。`armpro.py get ... --json` 会因 `get` 子解析器不认识 `--json` 而报 `unrecognized arguments`。

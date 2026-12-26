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
| `CONFIRM_FAILED` | 人工确认界面异常（WebView2 弹框链路出错） |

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

### 6.9 人工操作确认与物理采样（human-in-the-loop）

| 方法 | 路径 | 正文 |
|---|---|---|
| POST | `/api/v1/ui/confirm-human-action` | `{ "kind": "custom"\|"button"\|"card"\|"touch"\|"restart", "title": str?, "message": str?, "confirmText": str?, "cancelText": str?, "timeoutMs": int?, "autoConfirm": bool?, "pollIntervalMs": int?, "includeWatch": bool?, "variables": [ str \| { name?, address?, type?, size?, expect?, compare? } ] }` |
| POST | `/api/v1/ui/confirm-cancel` | `{ "id": str }` 或 `?id=<自动确认 id>`；中止进行中的自动确认，返回 `{ id, cancelled }` |

语义：调用即**阻塞**。`autoConfirm=false`（默认）由桌面宿主在 WebView2 界面弹出模态确认框，直到人工点「确定/取消」；`autoConfirm=true` 时弹框**不显示「确定」**，改由网关轮询 `variables` 的期望值，全部满足即自动放行，界面只保留「取消」。

- `kind` 缺省 `custom`；`button/card/touch/restart` 各带默认标题（“请按下按键 / 请刷卡 / 请触摸屏幕 / 请重启设备”）。
- `timeoutMs` 缺省 60000，夹取范围 `[1000, 600000]`。
- **人工模式**：超时自动放行（`timedOut=true`、`confirmed=true`），只有显式「取消」才返回 `confirmed=false`。
- **自动模式**：必须有至少一个带 `expect` 的变量，否则 `400 INVALID_PARAM_RANGE`；`pollIntervalMs` 缺省 200，夹取 `[50, 5000]`。判定通过返回 `confirmed=true, reason="auto-confirmed"`；超时仍未满足返回 `confirmed=false, timedOut=true, reason="auto-timeout"`（**不会**被当成通过）；被 `confirm-cancel` 中止返回 `confirmed=false, reason="auto-cancelled"`。
- 无界面/headless 或未注入确认器时：人工模式直接放行（`reason="no-ui"`）；自动模式仍按期望值轮询判定，只是没有可视化提示。
- 弹框链路自身异常时返回 `500 CONFIRM_FAILED`。

**现场变量（弹框前读取 + 确认后校验）**：弹框前实时读取目标变量并随 `ui.confirm` 展示在弹框表格中，人工确认后再次读取，做前后对比与期望值校验。

- `variables` 最多 16 项；字符串写法 `NAME[=期望]` 或 `@ADDR[:TYPE][=期望]`（地址支持 `0x` 前缀；类型如 `u8/u16/u32/s32/f32`），期望内可内嵌运算符；对象写法支持 `name/address/type/size/expect/compare`。
- `compare` 取值 `eq`（默认）/`ne`/`gt`/`lt`/`ge`/`le`/`contains`（字符串比较忽略大小写）；期望数值支持 `0x` 十六进制，`ne` 带 `1e-9` 容差。
- 未给 `variables` 时默认带入当前 watch 列表（最多 16 项），`includeWatch=false` 可关闭。
- 变量解析优先级：watch 列表 → 已加载符号表（`includeCode=false`）→ 显式地址。
- 响应 `data`：`{ confirmed, timedOut, reason, allMatched: bool, matchedCount: int, changedCount: int, variables: [ { name, address, type, size, expect, compare, source, before: { valid, value, display, error }, after: { valid, value, display, error }, changed: bool, matched: bool\|null, status: "OK"\|"MISMATCH"\|"READ_FAILED"\|"UNRESOLVED", error: str\|null } ] }`。
- 审计日志追加 `，变量 x/y 符合预期`。
- 对应 CLI：`armpro.py confirm --kind ... --hold <秒> [--var NAME[=期望] ...] [--no-watch]`。
- **用于物理采样/人工激励**：故障复现或验证依赖人工物理动作（按键、刷卡、拔插线缆、断电重启、外部信号激励、万用表/示波器读点等）时，用本弹框让人在正确时机操作；端点仅对 `variables` 做弹框前后校验，若还需寄存器/内存前后取证，应在调用前后另用 `/registers/read`、`/memory/read` 各读一次比对（读内核寄存器前须先 `halt`）。

## 7. 逃生口

需要调用未在 `armpro.py` 封装的接口时，用通用子命令直接透传：

```bash
python scripts/armpro.py --json get  /api/v1/watch/snapshot
python scripts/armpro.py post /api/v1/core/control '{"action":"resetandhalt","coreIndex":0}'
```

`get`/`post` 与其余命令同样遵循信封解析、退出码与认证规则（默认 `X-ArmDebug-LocalUI: 1`）。

> 注意：`--json` / `--session` / `--bearer` / `--timeout` 是**全局参数，须写在子命令之前**。`armpro.py get ... --json` 会因 `get` 子解析器不认识 `--json` 而报 `unrecognized arguments`。

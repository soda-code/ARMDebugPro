# ARMDebugPro — 参数、外部 API 与 MCP 规范 (External API v1.12 · V1.0.03.R)

> 拆分自原 `armdebugpro_v4_12.md` 第三部分（2026-12-22 校准）。口径基准：`/api/v1/memory/read` 单次上限 **16384 B**；`symbols.symbolSourcePriority` 默认 **Auto**；`ui.activePage` 支持 8 页（含 `net`）。

## 第三部分：全量参数外部配置与数据读取接口规范 (External API v1.12)

> **实现状态说明**：第 8~10 章定义的 Kestrel `:5080` 网关、REST API、WebSocket 二进制子协议及 MCP 工具集为 `ARMDebugPro.Core` 的标准外部接口契约（在无探针或 `--mock` 模式下由内置仿真后端提供完整响应，且 `/api/v1/artifacts/*` 与 `/api/v1/watch/symbols/*` 始终执行真实本地编译产物解析与符号检索；在 `--hardware` 模式下直连 `JLinkBusArbiter`）。

### 8. 通信基座、鉴权与安全门禁规范

内置 Kestrel 网关默认监听 `127.0.0.1:5080`，启动时生成 256-bit 本地 Bearer Token 写入 `~/.armdebugpro/session.json`，并严格拦截携带浏览器 `Origin` 请求头的跨站访问。

#### 8.1 硬件写入三级安全门禁 (`gateway.securityMode`)

| 安全模式 | 参数配置权限 (`PATCH /params`) | 硬件数据、编译产物与符号添加权限 | 硬件写入、程序下载与内核控制权限 |
| :--- | :--- | :--- | :--- |
| **`ReadOnly`（默认）** | 仅允许修改 `ui.*`、`rtt.*`、`mem.*` 视图查看参数 | 允许读取全量遥测、RTT、编译产物段表/符号/行号、搜索并添加只读监控变量、SVD 寄存器、原始内存转储与诊断报告 | **全部拦截**（返回 `403 SECURITY_MODE_RESTRICTED`） |
| **`AllowList`** | 允许修改采样周期、触发条件、端侧保护规则、`symbols.*` 解析参数等；**禁止修改 `.flm` 算法路径与 `probe.dllDir`** | 允许读取全量数据（含原始内存与编译产物解析、搜索并添加监控变量） | 仅允许写入标记为 `Writeable` 且在 `[minValue, maxValue]` 物理范围内的变量 |
| **`FullAutomation`** | 允许修改全部参数域（修改 `gateway.securityMode` 自身除外） | 允许读取全量数据（含原始内存、编译产物解析与符号管理） | 开放片内/片外 Flash 程序下载（含自定义 `.flm`）与擦除、寄存器位域写入、原始内存写入与芯片复位控制 |

#### 8.2 统一 JSON 响应信封与错误码

```json
{
  "ok": true,
  "traceId": "tr-20261211-210715-9f2a",
  "timestampUs": 1796994435120450,
  "securityMode": "FullAutomation",
  "data": {},
  "error": null
}
```

* **标准业务错误码**：`INVALID_PARAM_RANGE`、`INVALID_DEVICE_ID`、`INVALID_DLL_DIR`、`INVALID_ELF_FILE`、`INVALID_MAP_FILE`、`INVALID_SVD_FILE`、`INVALID_FLM_ALGO`、`UNSUPPORTED_ARTIFACT_FORMAT`、`DWARF_INFO_MISSING`、`ARTIFACT_PARSE_FAILED`、`SYMBOL_NOT_ADDRESSABLE`、`SYMBOL_TYPE_REQUIRED`、`SECURITY_MODE_RESTRICTED`、`TARGET_DISCONNECTED`、`FLASH_EXCLUSIVE_BUSY`、`XIP_NOT_MAPPED`、`PERIPHERAL_CLOCK_DISABLED`、`READ_TO_CLEAR_GUARDED`、`SYMBOL_NOT_FOUND`、`FLASH_ERASE_FAILED`、`FLASH_PROGRAM_FAILED`、`FLASH_VERIFY_FAILED`、`MEMORY_ACCESS_FAULT`、`RULE_EXPRESSION_INVALID`。

---

### 9. 全量参数外部配置接口 (`ParameterStore` API)

所有界面下拉控件、采集周期、J-Link DLL 目录、`.elf`/`.axf`/`.out`/`.map` 编译产物路径与解析策略、内存检视地址、片内/片外 Flash 算法路径、触发条件、总线仲裁阈值、钉选宏及界面状态均映射为点分路径键名，支持全量查询、Schema 自省、原子事务修改及自动草稿恢复。

#### 9.1 参数管理接口列表与草稿持久化

| 方法与路径 | 功能说明 | 关键参数 / 请求体说明 |
| :--- | :--- | :--- |
| `GET /api/v1/params` | 查询当前生效的参数键值 | Query: `prefix=symbols.` 或 `prefix=watch.`（按域过滤）、`keys=a,b`（精确查询）、`includeMeta=true` |
| `GET /api/v1/params/schema` | 获取全量参数元数据字典 | 返回所有参数键的数据类型、默认值、动态枚举引用（`enumSource`）及通配符集合定义（如 `watch.symbols[*].*`） |
| `PATCH /api/v1/params` | **原子批量修改参数** | Body: `{"updates": {...}, "dryRun": false}`；任一校验失败则整批回滚并双向同步 UI |
| `POST /api/v1/params/reset` | 重置参数为默认值 | Body: `{"prefix": "symbols."}`（省略 `prefix` 则全量重置） |
| `GET /api/v1/params/export` | 导出完整工程配置 JSON | 返回与 `.armproj` 结构一致的全量快照 |
| `POST /api/v1/params/import` | 导入并应用完整工程配置 | Body: 完整工程 JSON 对象，校验通过后一次性刷新全局状态与界面 |

* **`probe.device` 与 `symbols.svdPath` 原子切换语义**：写入 `probe.device` 或外部 `symbols.svdPath` 时，需在**同一事务**内完成「器件族/外部 SVD 解析 → 片内 Flash 默认基址与 SRAM 算法边界同步 → 外设/寄存器表重建 → `svd.selectedPeripheral` 合法化 → `svd.*` 快照与对比模式归零」；任一环节失败整批回滚并返回 `INVALID_DEVICE_ID` 或 `INVALID_SVD_FILE`。
* **动态键名与 Schema 自省规范**：对于包含特殊字符（如 C++ 模板、点号 `.`、数组下标 `[0]` 或空格）的符号配置项 `watch.symbols['<name>'].*`，键名采用单引号包裹转义；`GET /api/v1/params/schema` 对动态集合统一返回 `watch.symbols[*].*` 通配符模板，对动态外设/通道枚举返回 `enumSource: "/api/v1/svd/peripherals"` 引用，避免静态 Schema 膨胀。
* **意外断连草稿自动持久化（Crash Recovery）**：所有 `ParameterStore` 变更经 `500ms` 防抖后自动快照保存至 `%LOCALAPPDATA%\ARMDebugPro\last-session.armproj`；程序异常关闭或目标板强干扰复位重启后，支持一键恢复上次未保存的调试现场。

#### 9.2 全参数域点分路径键名清单

* **探针与芯片 (`probe.*`)**：`probe.projectPath`、`probe.vendor`、`probe.device`、`probe.deviceFamily`（**只读**，由 `probe.device` 推导）、`probe.coreIndex`（AMP 当前活动内核索引 `0..3`）、`probe.ampSyncHalt`、`probe.serialNumber`、`probe.dllDir`（J-Link DLL 文件所在目录，支持全局设置页目录选择与自动探测校验）、`probe.interface`（`SWD`/`JTAG`）、`probe.speedKhz`（`100..50000`，选型弹框写入时钳制 `1..50000`）、`probe.resetMode`（`Normal`/`ConnectUnderReset`/`CoreReset`）、`probe.targetPower`、`probe.autoConnect`。
* **总线仲裁与录制 (`bus.*`, `recorder.*`)**：`bus.lowIntrusionMode`、`bus.utilizationWarnThreshold`（`50..95`）、`bus.maxTimeSliceMs`（`1..20`）、`recorder.enabled`、`recorder.ringBufferMinutes`（`1..60`）。
* **编译产物与符号配置 (`symbols.*`)**：
  * 产物路径：`symbols.elfPath`（主核 `.elf`/`.axf`/`.out` 路径）、`symbols.mapPath`（主核 `.map` 链接映射文件路径，支持 Keil MDK / IAR / GCC LD 格式）、`symbols.core1ElfPath`（AMP 从核 `.elf`/`.axf`/`.out` 路径）、`symbols.core1MapPath`（AMP 从核 `.map` 路径）、`symbols.svdPath`、`symbols.svdSourceMode`（**只读**，`ExternalXml` / `BuiltinFamily`）。
  * 解析策略：`symbols.symbolSourcePriority`（`Auto` / `ElfFirst` / `MapFirst` / `Merge`，默认 `Auto`，ELF 优先、MAP 补齐）、`symbols.dwarfParseMode`（`FullDwarf` / `SymtabOnly`，默认 `FullDwarf`）、`symbols.demangleCpp`（布尔，默认 `true`）、`symbols.autoLocateRttFromElf`（布尔，默认 `true`，从已加载 ELF 自动定位 `_SEGGER_RTT` 地址）、`symbols.autoReloadElf`（布尔，默认 `true`，同时监听 `.elf`/`.axf`/`.out`/`.map`/`.hex` 文件变更并热重载）、`symbols.hotReloadDebounceMs`（`100..5000`，默认 `400`）、`symbols.cacheEnabled`（布尔，默认 `true`，启用 SHA-256 符号缓存）、`symbols.coalesceGapBytes`（`0..1024`，默认 `64`；相邻变量合并为批量读取，单个合并块上限 `4096 B` 且不跨 `512 MB` 内存区域，避免 SRAM 与外设寄存器误合并）。
* **内存查看 (`mem.*`)**：`mem.viewAddress`（当前检视起始地址，如 `"0x20000000"`）、`mem.viewLength`（单页读取字节数 `64..16384`，默认 `256`）、`mem.wordWidth`（`8` / `16` / `32`）、`mem.endianness`（`Little` / `Big`）、`mem.xipGuardEnabled`（布尔，默认 `true`，片外 XIP 映射未就绪时自动拦截读取）、`mem.autoPollEnabled`（布尔，默认 `false`）、`mem.pollIntervalMs`（`100..5000`）。
* **程序下载：片内与片外 Flash (`flash.*`)**：
  * 通用策略：`flash.targetScope`（`All` / `InternalOnly` / `ExternalOnly`）、`flash.eraseMode`（`Sector` / `Chip` / `None`）、`flash.skipUnchangedSectors`（布尔）、`flash.verifyAfterWrite`（布尔）、`flash.resetAndRunAfterFlash`（布尔）。
  * **片内 Flash (`flash.internal.*`)**：`flash.internal.enabled`（布尔，默认 `true`）、`flash.internal.images`（镜像数组 `[{path, baseAddress, coreIndex, enabled}]`，支持 `.elf`/`.axf`/`.out`/`.hex`/`.srec`/`.bin` 及 AMP 双核双 Bank 多镜像合并下载）。
  * **片外 Flash (`flash.external.*`)**：`flash.external.enabled`（布尔，默认 `false`）、`flash.external.algoSource`（`BuiltinPreset` / `CustomFlm`）、`flash.external.algoPresetId`（如 `"W25Q64JV_QSPI"`）、`flash.external.algoFlmPath`（自定义 `.flm` 路径，受 `FullAutomation` 门禁保护）、`flash.external.baseAddress`（如 `"0x90000000"`）、`flash.external.algoRamStart`（算法运行 SRAM 起始地址，默认 `"0x20000000"`）、`flash.external.algoRamSize`（算法运行 SRAM 字节大小，默认 `16384`）、`flash.external.imageSourceMode`（`SplitFromMainElf` / `StandaloneFile`）、`flash.external.firmwarePath`（独立外部镜像路径）、`flash.external.fileOffset`（如 `"0x00000000"`）。
* **终端日志 (`rtt.*`)**：`rtt.searchMode`、`rtt.controlBlockAddress`、`rtt.pollIntervalMs`（`1..100`）、`rtt.activeChannel`（`0..15`）、`rtt.logLevelFilter`、`rtt.regexFilter`、`rtt.autoScroll`、`rtt.maxBufferLines`、`rtt.macros`、`rtt.pinnedMacros`。
* **变量波形 (`watch.*`)**：`watch.pollIntervalMs`（`1..5000`，默认 `120`）、`watch.bufferDepth`（`500..100000`）、`watch.viewMode`（`Waveform`/`Table`/`Replay`）、`watch.triggerMode`（`FreeRun`/`RisingEdge`/`FallingEdge`/`Threshold`）、`watch.triggerSymbol`、`watch.triggerThreshold`、`watch.preTriggerRatio`、`watch.symbols['<name>'].{coreIndex, sourceType, dataType, bitOffset, bitWidth, plotEnabled, radix, scaleExpr, exposeToSkill, minValue, maxValue}`。
* **外设寄存 (`svd.*`)**：`svd.selectedPeripheral`（**枚举值集合随当前芯片或外部 `.svd` 动态重建**）、`svd.pinnedPeripherals`、`svd.viewMode`（`RegisterTable`/`BitFieldEditor`）、`svd.selectedRegister`、`svd.autoPollEnabled`、`svd.pollIntervalMs`（`20..5000`）、`svd.skipReadToClear`、`svd.skipUnclockedPeripherals`、`svd.diffMode`（`None`/`Snapshot`/`ResetValue`）。
* **诊断、日志与界面 (`diag.*`, `logs.*`, `gateway.*`, `ui.*`)**：`diag.viewMode`（`Troubleshoot`/`EdgeRules`/`AuditLogs`）、`diag.autoPollEnabled`、`diag.pollIntervalMs`（`50..5000`）、`logs.pollIntervalMs`（`10..1000`）、`gateway.port`、`gateway.securityMode`、`ui.activePage`（`rtt`/`watch`/`svd`/`memory`/`flash`/`net`/`diag`/`settings`，底层路由 ID 保持向后兼容）、`ui.sidebarCollapsed`、`ui.sidebarGrouped`（布尔，默认 `true`，控制是否显示三段式功能域分割线）、`ui.navShortcutsEnabled`（布尔，默认 `true`，控制 `Alt+1..8` / `Ctrl+B` 快捷键）、`ui.inactivePageThrottleMs`。

---

### 10. 全量硬件数据读取、编译产物解析、控制与 MCP 接口规范

#### 10.1 系统、程序下载、端侧规则与黑匣子录制接口

| 方法与路径 | 功能说明 | 请求体 / 返回说明 |
| :--- | :--- | :--- |
| `GET /api/v1/system/status` | 获取全局硬件与仲裁器遥测 | 返回探针列表（含 SN 与当前加载的 J-Link DLL 版本）、连接态与烧录进度百分比、目标芯片、已加载编译产物摘要、各 AMP 内核状态（`Running`/`Halted`/`Held`/`HardFault`）、`swdLoadPct` 及各模块实测采样率（Hz） |
| `POST /api/v1/probe/connect` | 连接目标芯片（日常调试使用通用 Cortex 内核低内存连接；失败自动回退精确型号，连接成功后默认暂停内核） | `{"resetUnderConnect": false}` |
| `POST /api/v1/probe/disconnect` | 断开探针连接 | `{}` |
| `POST /api/v1/core/control` | 内核运行与硬件复位控制（支持指定 AMP 核心） | `{"action": "halt" \| "stop" \| "run" \| "step" \| "reset" \| "resetAndHalt", "coreIndex": 0, "syncAllCores": false}`（`stop` 与 `halt` 等价，均对应界面 `⏹ 停止` 动作；`reset` 对应 J-Link 浮层 `↻ 硬件复位`） |
| `GET /api/v1/flash/algorithms` | 查询片内 Flash 分区及可用片外 `.flm` 算法列表 | 返回当前芯片片内 Flash 几何参数（起止地址/扇区大小）、合法 SRAM 算法边界及内置/已加载片外 Flash Loader 信息 |
| `POST /api/v1/flash/program` | **执行片内/片外 Flash 程序下载与校验**（烧录期间临时切换为精确器件型号，完成后恢复低内存连接） | `{"targetScope": "All" \| "InternalOnly" \| "ExternalOnly", "eraseMode": "Sector", "verify": true, "resetAndRun": true}`（`IsBusy` 串行化，烧录期间并发读写返回 `FLASH_EXCLUSIVE_BUSY`） |
| `POST /api/v1/flash/erase` | 独立擦除片内或片外 Flash 区域（临时切换为精确器件型号，完成后恢复低内存连接） | `{"targetScope": "ExternalOnly", "eraseMode": "Chip"}` 或 `{"targetScope": "InternalOnly", "startAddress": "0x08000000", "length": 131072}` |
| `POST /api/v1/rules` | 注册端侧 `<2ms` 硬件保护规则 | `{"id": "ovp_guard", "condition": "watch.i_phase_a > 25.0", "debounceSamples": 3, "hysteresis": 1.0, "cooldownMs": 1000, "actions": ["core.halt", "svd.snapshot:TIM1", "diagnostics.run"]}` |
| `GET /api/v1/rules` | 查询已注册保护规则及触发历史 | 返回规则状态、触发次数及最近触发时间戳 |
| `POST /api/v1/recorder/export` | 导出 `.armrec` 离线录制包 | `{"lastMs": 5000, "outputPath": "D:/Logs/fault_capture.armrec"}` |
| `POST /api/v1/recorder/load` | 加载 `.armrec` 进入离线回放 | `{"filePath": "D:/Logs/fault_capture.armrec"}` |

* **探针低内存与对话框策略**：`POST /api/v1/probe/connect` 优先以通用 Cortex 内核连接（`JLinkLowMemoryDeviceMap` 覆盖 60 款内置 Cortex-M 器件），避免 J-Link DLL 加载完整型号库；通用内核失败时自动回退精确型号，连接成功后默认暂停内核。`POST /api/v1/flash/program` 与 `POST /api/v1/flash/erase` 通过精确器件引用计数会话临时切换为 `probe.device`，流程结束或异常时恢复低内存连接。J-Link DLL 的错误/警告输出由回调接管，所有失败统一通过 JSON 信封返回，不弹出原生模态对话框。

#### 10.2 编译产物解析与符号检视接口 (`/api/v1/artifacts`)

| 方法与路径 | 功能说明 | 请求参数 / 响应说明 |
| :--- | :--- | :--- |
| `POST /api/v1/artifacts/load` | 加载并解析编译产物（`.elf`/`.axf`/`.out`/`.map`/`.hex`/`.srec`/`.bin`） | Body: `{"filePath": "D:/Build/motor.elf", "coreIndex": 0, "baseAddress": null, "mapPath": null}`；返回工具链、架构/大小端、DWARF 版本、SHA-256、`_SEGGER_RTT` 地址与符号统计 |
| `GET /api/v1/artifacts/summary` | 获取当前已加载编译产物的元信息与内存占用摘要 | Query: `coreIndex=0`；返回 Flash/RAM 静态占用字节与百分比、工具链、DWARF 状态、缓存命中态与文件更新时间 |
| `GET /api/v1/artifacts/sections` | 查询编译产物的段表与 `PT_LOAD` 烧录路由表 | Query: `coreIndex=0`、`type=all\|loadable\|sections`；返回每段的 `name`、`vma`、`lma`、`size`、`flags`、`crc32` 及建议路由目标（`InternalFlash` / `ExternalFlash` / `Sram`） |
| `GET /api/v1/artifacts/symbols/type` | **惰性展开复合符号（结构体/联合体/数组/位域/枚举）定义** | Query: `symbol=g_motor_ctrl`、`coreIndex=0`、`maxDepth=2`；返回各成员名称、相对偏移、绝对地址、基础类型、位域偏移/位宽及枚举键值表 |
| `GET /api/v1/artifacts/addr2line` | **按指令/数据地址反查所属函数或全局变量** | Query: `address=0x08004A2C`、`coreIndex=0`；以符号区间 `[address, address+size)` 判定命中（优先查独立存放的函数符号索引，Thumb 函数已掩掉 `st_value` 的 bit0），返回 `found`、`symbol`、`typeName`、`offset`、`size`。未命中时返回 `found=false` 且各字段为 `null`，不做任何最近符号猜测。`file`/`line` 暂不提供（`ArtifactSymbol` 未携带 DWARF 行号表），恒为 `null` |
| `POST /api/v1/artifacts/cache/clear` | 清理本地 SHA-256 编译产物解析缓存 | Body: `{}`；返回清理的缓存文件数与释放字节数 |

#### 10.3 子界面全量数据读取、符号搜索添加与写入接口

* **RTT 终端日志 (`/api/v1/rtt`)**：`GET /channels`、`GET /logs`（支持 `channel`、`levels`、`regex`、`sinceSeq`、`limit`）、`POST /send`。
* **变量与示波器波形 (`/api/v1/watch`)**：
  * `GET /api/v1/watch/symbols/search`：**从已加载的 `.elf`/`.axf`/`.out`/`.map` 毫秒级搜索可监控符号**。
    * **Query 参数**：`q=motor`（模糊名/驼峰/地址/文件名）、`coreIndex=0`、`source=all|dwarf|symtab|map`、`onlyAddressable=true`、`onlyRam=false`、`limit=100`、`offset=0`。
    * **响应示例**：返回匹配的符号数组（含 `name`、`sourceType`、`address`、`size`、`typeName`、`isComposite`、`alreadyWatched`、`sourceFile`）。
  * `POST /api/v1/watch/symbols/add`：**批量添加编译产物符号至变量监控列表与示波器**（支持结构体成员路径、位域、数组切片及无类型 `.map`/`[SYM]` 符号的显式 `dataType` 指定）。
    * **请求体示例**：
      ```json
      {
        "coreIndex": 0,
        "plotEnabled": true,
        "items": [
          { "path": "g_motor_ctrl.foc.id_ref" },
          { "path": "g_motor_ctrl.flags.ovp" },
          { "path": "adc_dma_buf[0..3]" },
          { "path": "g_raw_counter", "dataType": "u32" }
        ]
      }
      ```
    * **响应**：返回成功添加的展开符号清单（含解析后的绝对地址、字节/位宽与分配颜色）及跳过的重复/不可寻址项明细，并自动触发 `JLinkBusArbiter` 读合并重算。
  * `DELETE /api/v1/watch/symbols/{name}`：从监控列表中移除指定符号（支持 URL 编码的复合路径）。
  * `GET /api/v1/watch/snapshot`、`GET /api/v1/watch/waveform`（支持 `sinceSeq` / `lastMs` 与 Min-Max 峰值降采样，返回 `droppedSamples` 流控统计）、`POST /api/v1/watch/write`。
* **SVD 外设寄存器 (`/api/v1/svd`)**：`POST /load`（显式加载并校验外部 `.svd` XML 文件）、`GET /peripherals`（外设清单与基址）、`GET /registers/read?peripheral=TIM1&register=CR1`（SVD 语义读取，未加载 SVD 时可改用 `address` 参数）、`POST /registers/write`（SVD 语义写入，支持 `mask` / `verify`）。
* **寄存器级读写 (`/api/v1/registers`)**（「所有参数都有设置接口、所有数据都有读取接口」的底层通道）：
  * `GET /api/v1/registers/read?address=0x58020000&width=4&coreIndex=0`：读任意内存映射寄存器（`width` = 1/2/4 字节），返回 `{address,width,value,hex,bytes}`。
  * `POST /api/v1/registers/write`：`{address, value, width?, mask?, verify?, coreIndex?}`；`mask` 非全宽时先读再按位合并（Read-Modify-Write，只改目标位），`verify` 默认 `true` 做回读校验，返回 `{value,hex,readback,verified,warning}`。
  * `POST /api/v1/registers/batch/read`：`{items:[{address,width}], coreIndex?}`，一次 HTTP 读多个寄存器，逐项返回 `{ok,value,hex,error}`。
  * `POST /api/v1/core/registers/write`：`{index,value,verify?}`，写 `R0-R15/xPSR/MSP/PSP`（J-Link `JLINKARM_WriteReg`，要求已 Halt），返回 `{index,name,value,hex,readback,verified}`。
  * **错误码**：`TARGET_DISCONNECTED` / `FLASH_EXCLUSIVE_BUSY` / `TARGET_NOT_HALTED` / `REGISTER_READ_FAILED` / `REGISTER_WRITE_FAILED` / `ARM_REG_WRITE_UNSUPPORTED` / `INVALID_PARAM_RANGE`。
* **原始内存查看与写入 (`/api/v1/memory`)**：
  * `GET /api/v1/memory/read`：按任意总线地址读取片内 SRAM / 片内 Flash / 片外 QSPI/OSPI XIP 映射区数据（受 `MemoryRegionGuard` 保护）。
    * **Query 参数**：`address=0x90000000`、`length=256`（单次上限 `16384` 字节，超出部分自动钳制）、`encoding=hex`（`hex` / `base64` / `u8_array` / `u16_array` / `u32_array`）、`coreIndex=0`、`bypassXipGuard=false`。
    * **响应示例**：
      ```json
      {
        "ok": true,
        "data": {
          "address": "0x90000000",
          "length": 16,
          "regionName": "External QSPI Flash (XIP)",
          "accessWidth": 32,
          "readDurationUs": 1420,
          "hex": "41524D440100000000100090DEADBEEF",
          "words": ["0x444D5241", "0x00000001", "0x90001000", "0xEFBEADDE"]
        }
      }
      ```
  * `GET /api/v1/memory/search`：在指定地址区间内搜索字节特征码或 ASCII 字符串（Query: `startAddress`、`length`、`pattern`、`encoding=hex|ascii`）。
  * `POST /api/v1/memory/write`：向可写 RAM 或外设地址写入原始数据（需 `FullAutomation` 门禁），Body: `{"address": "0x20000000", "encoding": "hex", "data": "01020304", "verify": true}`。
* **故障诊断与审计 (`/api/v1/diagnostics`, `/api/v1/audit`)**：`POST /diagnostics/run`（支持 `coreIndex`，自动附带基于 DWARF 的调用栈与源码行号）、`GET /diagnostics/report`、`GET /audit/logs`。

#### 10.4 标准 MCP (Model Context Protocol) 工具映射

| MCP Tool 名称 | 底层映射接口 | 核心用途 |
| :--- | :--- | :--- |
| `armdebug_get_params` | `GET /api/v1/params` | 查询当前调试器参数与采集周期配置 |
| `armdebug_set_params` | `PATCH /api/v1/params` | 原子批量修改探针速率、DLL 目录、`.elf`/`.map` 路径、解析策略、采样周期、内存地址、Flash 算法路径或当前外设 |
| `armdebug_system_status` | `GET /api/v1/system/status` | 获取探针连接态、各内核运行状态与 SWD 负载率 |
| `armdebug_inspect_artifact` | `POST /api/v1/artifacts/load` & `/summary` & `/sections` | 加载并解析 `.elf`/`.axf`/`.out`/`.map`/`.hex`/`.srec` 编译产物，获取段表、Flash/RAM 占用与工具链信息 |
| `armdebug_resolve_symbol` | `GET /api/v1/artifacts/symbols/type` & `/addr2line` | 按符号名展开 DWARF 结构体/位域/数组偏移，或按地址反查函数名与源码文件:行号 |
| `armdebug_search_watch_symbols` | `GET /api/v1/watch/symbols/search` | **从 `.elf`/`.axf`/`.out`/`.map` 中模糊检索可监控的全局/静态变量与地址** |
| `armdebug_add_watch_symbols` | `POST /api/v1/watch/symbols/add` | **批量将指定符号、结构体成员路径、位域或数组切片添加到变量监控与波形视图** |
| `armdebug_core_control` | `POST /api/v1/core/control` | 控制目标芯片（单核或 AMP 全核同步）停止 (`halt`/`stop`)、继续运行 (`run`) 或硬件复位 (`reset`) |
| `armdebug_read_memory` | `GET /api/v1/memory/read` | 读取任意内存地址（片内 SRAM/Flash、片外映射存储区）的原始字节或字序列 |
| `armdebug_write_memory` | `POST /api/v1/memory/write` | 在 `FullAutomation` 模式下向指定内存地址写入原始数据 |
| `armdebug_flash_program` | `POST /api/v1/flash/program` | 执行片内 Flash（含 AMP 多镜像）与片外 Flash（QSPI/OSPI `.flm`）固件下载与校验 |
| `armdebug_flash_erase` | `POST /api/v1/flash/erase` | 擦除指定片内或片外 Flash 扇区/全片 |
| `armdebug_register_rule` | `POST /api/v1/rules` | 注册端侧 `<2ms` 硬件保护与故障自动抓拍规则 |
| `armdebug_read_rtt` | `GET /api/v1/rtt/logs` | 增量读取或正则检索 RTT 嵌入式终端日志 |
| `armdebug_send_rtt` | `POST /api/v1/rtt/send` | 向目标芯片下发终端调试命令 |
| `armdebug_read_watch` | `GET /api/v1/watch/snapshot` & `/waveform` | 读取监控变量实时值或提取波形数据序列 |
| `armdebug_write_watch` | `POST /api/v1/watch/write` | 在安全边界内调整运行中固件的控制参数 |
| `armdebug_read_svd` | `GET /api/v1/svd/registers/read` | 按「外设名 + 寄存器名」读取外设寄存器（或 `address` + `width` 直连） |
| `armdebug_write_svd` | `POST /api/v1/svd/registers/write` | 按 SVD 语义写入外设寄存器，`mask` 走 Read-Modify-Write，默认回读校验 |
| `armdebug_read_register` | `GET /api/v1/registers/read` | 读任意内存映射寄存器（1/2/4 字节），返回 value/hex/bytes |
| `armdebug_write_register` | `POST /api/v1/registers/write` | 写任意寄存器（支持 mask 读-改-写与回读校验，需 FullAutomation 或本地 UI） |
| `armdebug_read_registers_batch` | `POST /api/v1/registers/batch/read` | 批量读取多个寄存器地址，一次 HTTP 返回逐项结果 |
| `armdebug_write_core_register` | `POST /api/v1/core/registers/write` | 写 ARM 内核寄存器 R0-R15/xPSR/MSP/PSP（要求已 Halt） |
| `armdebug_diagnose_fault` | `POST /api/v1/diagnostics/run` | 触发硬件体检并获取 HardFault 调用栈回溯与源码行号报告 |
| `armdebug_export_recording` | `POST /api/v1/recorder/export` | 导出 `.armrec` 离线黑匣子录制文件用于时空复盘 |

---

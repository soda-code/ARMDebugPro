# ARMDebugPro — 硬件访问、编译产物解析与器件库规范 (V1.0.03.R)

> 拆分自原 `armdebugpro_v4_12.md` 第二部分（2026-12-22 校准）。H7R/S 内置模型由 `buildH7rsPeripherals()` 重建为 **70 外设 / 814 寄存器**（基于 H743 的 47 / 669 模板重映射与补齐）。

## 第二部分：底层硬件调度、编译产物解析与高可靠工程规范

### 4. 单通道总线仲裁器与真机/仿真双模抽象

#### 4.1 硬件抽象层 (`IProbeBackend`) 与双模启动

为保障前后端契约一致并支持脱机验证，在 `ARMDebugPro.Core` 内部建立 `IProbeBackend` 抽象层：
* **双模启动参数 (`--mock` / `--hardware`)**：默认以真机模式启动；当未连接物理探针或传入 `--mock` 时，无缝切换至与内置仿真总线行为一致的 Mock 后端（内置仿真片内/片外 Flash 存储区与虚拟内存映射，支持模拟烧录进度与内存读写回显；即使在 `--mock` 模式下，`BuildArtifactParserEngine` 依然执行真实的本地 `.elf`/`.axf`/`.out`/`.map`/`.hex` 文件解析与符号搜索添加），使自动化 UI 冒烟测试与脱机演示无需维护两套逻辑。
* **动态 DLL 目录加载**：真机模式下按 `probe.dllDir` 优先加载指定目录内的 `JLink_x64.dll`（64 位进程优先）或 `JLinkARM.dll`，目录为空时回退至系统 PATH 与 SEGGER 默认安装目录；加载前校验架构位数（x64）与导出符号完整性，失败时返回 `INVALID_DLL_DIR`。
* **低内存器件连接策略**：J-Link DLL（实测 V9.70）执行具体芯片型号选择时会加载约 150 MB 器件库，日常调试连接优先通过 `JLinkLowMemoryDeviceMap`（覆盖内置目录 60 款 Cortex-M 器件）映射为通用 `Cortex-Mx` 内核选择；通用内核连接失败时自动回退到 `probe.device` 精确型号。`JLinkProbeBackend` 在加载 DLL 后通过 `JLINKARM_SetErrorOutHandler` / `JLINKARM_SetWarnOutHandler` 接管错误与警告输出；由于 `InitTarget()` 脚本错误、`CPU_REG_Set()` 寄存器告警等硬性错误会绕过回调直接弹出原生模态框（阻塞界面），因此在每次 `JLINKARM_Open()` **之前**执行 SEGGER 官方 GUI 抑制命令 `SuppressGUI 1` + `SuppressControlPanel`，从根源确保 DLL 全程不弹出任何原生对话框，连接/烧录失败仅以返回文本与日志反馈。
* **USB/SWD 物理通道隔离与断线重连状态机**：
  * `JLinkBusArbiter` 独占专用高优先级操作系统线程（`ThreadPriority.AboveNormal`），严禁线程池任务直接调用 `JLinkARM.dll` 非线程安全 API。
  * 探针生命周期状态机：`Disconnected` → `Connecting` → `Connected_Running` / `Connected_Halted` / `Connected_Fault` → `Reconnecting`（烧录期间由 `FlashProgrammerEngine.IsBusy` 串行化：并发读写直接返回 `FLASH_EXCLUSIVE_BUSY`，烧录结束后释放）。
  * **AMP 多核（Asymmetric Multi-Processing）会话复用**：针对双核 MCU（如 STM32H745/H755、i.MX RT1176、LPC55S69），仲裁器通过单一物理 J-Link 句柄的 CoreSight AP（Access Port）切换在同一时间片周期内轮询多个内核的调试寄存器与各自内存空间（区分调试停止 `Halted` 与门控未释放 `Held` 状态）。

#### 4.2 严格优先级时间片调度队列

所有子界面共享同一条 J-Link USB/SWD 物理通道，由仲裁器按优先级合并调度：
1. `P0` **端侧保护规则与内核状态**：最高优先级检测 Fault 异常、端侧触发规则与紧急停止/写入指令（响应 `< 2ms`）。
2. `P1` **RTT 环形缓冲区读写**：保障高吞吐终端日志不丢帧。
3. `P2` **变量波形内存合并块与按需单次内存转储**：按 `symbols.coalesceGapBytes` 自动将相邻地址合并为单次连续 SWD 批量读；手动单次内存读取插入本级队列即时返回。
4. `P3` **SVD 外设寄存器组与连续内存刷新**：低优先级读取；切离外设寄存、内存查看或故障诊断页面时自动降频至 `ui.inactivePageThrottleMs`（默认 `1000 ms`）。

#### 4.3 片内/片外 Flash 编程引擎 (`FlashProgrammerEngine`)

* **双引擎协同架构**：
  * **片内 Flash 引擎**：调用 J-Link 原生 Flash 下载接口（`JLINK_DownloadFile` / `JLINK_EraseChip`），接收 `BuildArtifactParserEngine` 提取的连续烧录块，支持多镜像合并（如 AMP 双核双 Bank 固件）及智能扇区对比跳过未变更块。烧录/擦除由 `FlashProgrammerEngine` 通过 `EnterExactDeviceMode/ExitExactDeviceMode` 引用计数会话临时切换回 `probe.device` 精确型号以加载正确 Flash 算法，流程结束或异常时恢复低内存通用内核连接。
  * **片外 Flash 算法引擎（CMSIS `.flm` Loader）**：复用 `BuildArtifactParserEngine` 解析标准 ARM CMSIS-Pack `.flm`（ELF 格式）算法文件，提取 `Init`、`UnInit`、`EraseSector`、`EraseChip`、`ProgramPage`、`Verify` 函数入口与 `FlashDevice` 描述结构体，将其动态加载至经过芯片 SRAM 边界校验的 `algoRamStart..algoRamStart+algoRamSize` 工作区中运行。
  * **安全与边界硬约束**：
    1. 加载 `.flm` 前校验 `FlashDevice` 结构体签名及目标算法 RAM 区间是否完全落入当前芯片合法可执行 SRAM 范围内，越界立即拒绝并返回 `INVALID_FLM_ALGO`；
    2. 在 `AllowList` 安全门禁下禁止外部 API 动态修改 `.flm` 算法路径，仅 `FullAutomation` 模式允许变更外部算法；
    3. 自动地址路由：加载多段 `.elf`/`.axf`/`.out`/`.hex`/`.srec` 时按烧录物理地址（LMA）自动切片，片内地址段路由至片内引擎，片外映射地址段路由至片外 `.flm` 引擎。

---

### 5. 高频波形二进制传输与渲染降采样管线

针对多通道高采样率（`1 kHz ~ 10 kHz`）及 `> 1,000,000` 点 `.armrec` 离线波形缩放，升级 WebSocket 高频通道与 Canvas 2D 渲染管线：

#### 5.1 WebSocket 二进制帧子协议（含序列号与背压流控，`ws://127.0.0.1:5080/ws/stream`）

* **帧头结构（固定 24 字节 Little-Endian）**：
  * `Magic (2B)`: `0xAD 0x50`（ARMDebugPro 二进制帧标识）
  * `TopicId (1B)`: `0x01 = watch.waveform`，`0x02 = rtt.raw`
  * `ChannelCount (1B)`: 通道数 `N`
  * `SequenceId (4B, uint32)`: 严格递增的帧序列号，用于前端检测网络/跨进程丢帧与乱序
  * `DroppedSamples (4B, uint32)`: 自上一帧以来因 USB 总线拥塞或前端渲染背压丢弃的采样点数（正常为 `0`；`> 0` 时前端在时间轴绘制琥珀色断流虚线标记）
  * `SampleCount (4B, uint32)`: 本帧包含的采样点数 `M`
  * `BaseTimestampUs (8B, uint64)`: 本帧首个采样点的微秒基准时间戳
* **载荷布局**：紧随 24 字节帧头之后为 `M` 个相对时间偏移量（`uint32[]`，单位 `µs`）及 `N × M` 个单精度浮点值（`float32[]`，按通道连续排列）。前端直接通过 `ArrayBuffer` 映射为 `Float32Array`，零 JSON 解析开销。

#### 5.2 视口分辨率自适应降采样 (`Min-Max Envelope` & `Mipmap`)

* **渲染点数上限约束**：前端 Canvas 2D 单次绘制点数严格锁定为**视口像素宽度的 2 倍**（如 `1200px` 宽画布最多绘制 `2400` 个顶点），保障 60fps 流畅渲染。
* **双级降采样策略**：
  * **实时流模式**：采样速率高于界面帧率时，仲裁器执行 **Min-Max 峰值包络降采样**（每个时间桶保留最大值与最小值），确保 PWM 开关毛刺与过流尖峰 100% 不丢失；若环形队列水位超过 `80%`，自动合并历史桶并累加 `DroppedSamples` 计数通知前端。
  * **离线 `.armrec` 缩放检视模式**：对历史波形构建多级金字塔索引（Mipmap），拖拽/缩放时间轴时按当前视口时间跨度向 `GET /api/v1/watch/waveform` 请求对应分辨率切片。

---

### 6. 多格式编译产物与符号解析引擎 (`BuildArtifactParserEngine`)

`BuildArtifactParserEngine` 内置于 `ARMDebugPro.Core`（纯托管 C# 实现，零外部 `arm-none-eabi-objdump` / `gdb` 进程依赖），统一为「变量波形（含符号搜索添加）」「终端日志」「内存查看」「程序下载」「故障诊断」及外部 API/MCP 提供毫秒级编译产物解析能力。

#### 6.1 支持格式与主流嵌入式工具链兼容矩阵

| 文件格式 | 常见后缀 | 支持工具链 / 标准 | 核心提取内容 | 适用功能域 |
| :--- | :--- | :--- | :--- | :--- |
| **ELF 可执行与链接格式** | `.elf` / `.axf` / `.out` | GCC (`arm-none-eabi-gcc`)、Keil MDK (`ARMCC v5` / `ARMCLANG v6`)、IAR EWARM (`.out`)、LLVM/Clang、SEGGER Embedded Studio | ELF 头与架构/大小端、`PT_LOAD` 程序段（VMA/LMA 烧录数据）、节头表（`.text`/`.rodata`/`.data`/`.bss`）、`.symtab`/`.strtab` 符号表、**DWARF v2/v3/v4/v5 类型树与行号表**、`_SEGGER_RTT` 自动寻址 | 变量波形（搜索添加）、程序下载、内存查看、终端日志、故障诊断 |
| **CMSIS Flash 算法** | `.flm` / `.elf` | Keil MDK / CMSIS-Pack / STM32CubeProgrammer | `FlashDevice` 描述结构体（器件名、页大小、扇区表、超时）及 `Init`/`EraseSector`/`ProgramPage`/`Verify` 代码段 | 片外 Flash 程序下载 |
| **链接映射文件** | `.map` | Keil MDK (`armlink`)、GCC GNU LD（含 `--cref`）、IAR EWARM (`ilinkarm`) | 全局/静态变量与函数地址、字节大小、所属段与目标文件（`.o`）、模块级 Flash/RAM 占用统计 | 变量波形（无 ELF 或 Stripped 兜底/互补）、内存检索、故障函数名反查 |
| **Intel HEX 镜像** | `.hex` / `.ihex` | I8HEX / I16HEX / I32HEX（Record Type `00`/`01`/`02`/`04`/`05`） | 逐行校验和验证、32-Bit 线性地址重组、连续块合并、起始入口地址（`Start Linear Address`） | 程序下载（片内/片外自动路由）、内存对比 |
| **Motorola S-Record** | `.s19` / `.s28` / `.s37` / `.srec` / `.mot` | S0/S1/S2/S3/S7/S8/S9 记录格式 | 逐行校验和验证、地址段提取与连续块合并 | 程序下载（车规/工业固件） |
| **原始二进制镜像** | `.bin` | 通用 Raw Binary | 按用户指定 `baseAddress` 映射为单一连续烧录段并计算 CRC32/SHA-256 | 片内/片外独立镜像烧录 |

#### 6.2 ELF 结构与 DWARF v2~v5 深度解析管线

1. **ELF 头部校验与段/节映射（VMA vs. LMA）**：
   * 校验 `0x7F 'E' 'L' 'F'` 魔数、`EI_CLASS`（32/64-bit）、`EI_DATA`（Little/Big Endian）与 `e_machine`（`EM_ARM = 40` / `EM_AARCH64 = 183`）；自动识别编译工具链版本（读取 `.comment` 与 `DW_AT_producer`）。
   * **烧录段精准提取**：严格遍历 `PT_LOAD` Program Headers（而非简单读取 Section），使用物理加载地址 **`p_paddr` (LMA)** 作为 Flash 烧录目标地址、虚拟地址 **`p_vaddr` (VMA)** 作为运行时地址，确保初始化全局变量（`.data` 段 LMA 在 Flash、VMA 在 SRAM）及片外 XIP 资源段 100% 准确烧录。
   * **静态内存占用统计**：按节属性（`SHF_ALLOC` / `SHF_EXECINSTR` / `SHF_WRITE`）与芯片 Flash/RAM 边界自动汇总 `.text`、`.rodata`、`.data`、`.bss` 字节数及占比。
2. **DWARF v2/v3/v4/v5 完整类型系统还原（按需惰性展开）**：
   * 解析 `.debug_info`、`.debug_abbrev`、`.debug_str`（含 DWARF v5 `.debug_str_offsets` 与 `.debug_line_str`），构建全局符号到 DIE（Debugging Information Entry）的索引表。
   * **支持全量 C/C++ 复合类型**：
     * 基础数值类型（`DW_TAG_base_type`：`int8..64`/`uint8..64`/`float`/`double`/`bool`）；
     * 结构体与类（`DW_TAG_structure_type` / `DW_TAG_class_type`，计算每个成员的 `DW_AT_data_member_location` 精确字节偏移）；
     * 联合体（`DW_TAG_union_type`）与位域（`DW_TAG_bit_size` / `DW_AT_data_bit_offset` / `DW_AT_bit_offset`，在变量波形中自动按掩码位移提取位域实时值）；
     * 多维数组（`DW_TAG_array_type` + `DW_TAG_subrange_type`，支持按索引展开如 `adc_dma_buf[0..15]`）；
     * 枚举（`DW_TAG_enumeration_type` + `DW_TAG_enumerator`，支持在变量列表与波形悬停提示中同时显示枚举名与数值）；
     * 指针（`DW_TAG_pointer_type`，支持查看指针地址本身或勾选「运行时解引用」追踪指向对象）与 `typedef` / `const` / `volatile` 穿透。
   * **C++ 符号反修饰**：内置轻量 Itanium C++ ABI Demangler，自动将 `_ZN5Motor3FOC6UpdateEf` 还原为 `Motor::FOC::Update(float)`。
3. **源码行号与调用栈反查（`.debug_line` + `.debug_frame`）**：
   * 解析 `.debug_line` 状态机建立 `PC 地址区间 → (源文件路径, 行号, 列号)` 映射表，供故障诊断与 `GET /api/v1/artifacts/addr2line` 毫秒级反查。
   * 解析 `.debug_frame` / `.eh_frame` CFI（Call Frame Information）及 ARM Thumb-2 异常帧（`EXC_RETURN`），配合故障诊断页从 `SP`/`LR`/`PC` 自动回溯多层调用栈。
4. **降级与容错策略**：
   * 若 `.elf` 被剥离调试段（Stripped，无 `.debug_info`），引擎自动无报错降级至 `.symtab` 符号表（`[SYM]`）或联合 `.map` 文件提取地址与大小，并在界面提示 `无 DWARF 调试信息，已降级为基础符号模式`。
   * 对于开启 `-flto` 或 `-O2/-O3` 导致的被优化变量，识别无有效内存位置表达式（非 `DW_OP_addr`）的符号并在搜索列表标注 `[寄存器/已优化]`，防止误监控非法地址。

#### 6.3 多源符号合并、热重载防抖与 SHA-256 索引缓存

* **三模符号源合并策略 (`symbols.symbolSourcePriority`)**：
  * `Auto`（默认，与 `ElfFirst` 同路径）：优先采用 `.elf` DWARF/符号表定义，仅补充 `.map` 中存在但 `.elf` 缺失的链接器生成符号（如 `_estack`、`__bss_end__`）；
  * `MapFirst`：优先使用 `.map` 符号地址与大小，存在同名 DWARF 类型定义时自动嫁接类型信息；
  * `Merge`：保留全部双源符号并标注来源角标（`[DWARF]`/`[SYM]`/`[MAP]`）。
* **SHA-256 持久化索引缓存**：大型 RTOS/GUI 固件 `.elf` 体积常达 `10~80 MB`。引擎首次全量解析后，将紧凑的符号索引、段表与行号压缩索引按文件内容 SHA-256 写入 `%LOCALAPPDATA%\ARMDebugPro\symbol-cache\<sha256>.adidx`；后续重复打开同一固件时二次加载耗时 **`< 150 ms`**，内存峰值可控（惰性展开结构体子树），并自动清理超过 14 天未访问的旧缓存。
* **编译产物热重载守卫 (`ArtifactWatchdog`)**：
  * 通过 `FileSystemWatcher` 监听当前加载的 `.elf`/`.axf`/`.out`/`.map`/`.hex` 文件变更，经 `symbols.hotReloadDebounceMs`（默认 `400 ms`）防抖并检测文件写入锁释放（最多重试 `5` 次，规避 Keil/GCC 正在链接写入期间读取半成品文件）后自动触发后台异步重解析。
  * 重解析完成后原子替换符号索引：
    1. 变量波形中所有仍在活跃监控的变量按符号路径（含结构体成员路径）自动迁移至新地址/新偏移，若某变量已被删除或改名则保留条目并灰显标注 `[已移除]`；
    2. 若 `_SEGGER_RTT` 地址发生偏移且 `symbols.autoLocateRttFromElf=true`，自动通知 `JLinkBusArbiter` 重定位 RTT 控制块；
    3. 通知前端弹出非阻塞轻提示 `编译产物已更新（新符号已同步）`，提供一键跳转烧录入口。

#### 6.4 变量符号检索引擎与复合路径批量添加管线 (`SymbolSearchIndex`)

为保障在包含 `> 50,000` 个全局/静态符号的大型固件（如 FreeRTOS + LVGL + LWIP）中实现打字即出结果的流畅体验，在 `BuildArtifactParserEngine` 内构建专用内存检索引擎：

1. **多维度低延迟索引**：
   * 在解析或加载 `.adidx` 缓存后，同步构建 **前缀/Trigram 模糊索引** 与 **地址区间二分表**，支持精确前缀、子串、驼峰首字母（`gmfr` → `g_motor_foc_ref`）、十六进制地址（`0x20001A`）与源文件/编译单元名过滤，单次检索耗时 **`< 15 ms`**，默认分页返回前 `100` 条高相关度结果。
2. **复合路径求值器 (`SymbolPathResolver`)**：
   * 支持将任意复合表达式（如 `g_motor.foc.id_ref`、`g_pid[2].kp`、`g_ctrl.status.ovp`）或数组切片（如 `adc_dma_buf[0..7]`）按 DWARF 类型树递归求值，精确计算每个叶节点的：
     * 运行时绝对地址 `address`；
     * 原始字节宽度 `byteSize` 与基础类型 `dataType`；
     * 位域掩码参数 `bitOffset` / `bitWidth`（非位域为 `0`）；
     * 所属段属性（用于判定是否位于可写 RAM）。
3. **原子批量添加与 SWD 读合并重算**：
   * 前端浮层或外部 API 提交批量添加列表后，后端执行幂等去重（跳过已存在的同名符号路径），自动分配高对比度波形曲线色板，并立即通知 `JLinkBusArbiter` 按 `symbols.coalesceGapBytes` 重新计算相邻变量地址的连续 SWD 批量读区间，实现“添加即刻出波形、不额外增加总线包数”。

---

### 7. 跨厂商 SVD 兼容性补丁与端侧保护 DSL 安全规范

#### 7.1 厂商芯片支持包 (`VendorDevicePack`)、外置 SVD 解析与时钟门控三态降级

**型号 → 器件族 / 外置 SVD → 外设/寄存器** 映射机制：
1. **优先加载外置 `.svd`**：当 `symbols.svdPath` 指向磁盘上存在的合法 CMSIS-SVD `.svd` 文件时，由 `SvdDynamicLoader` 解析全部外设与位域并缓存；
2. **回退内置器件族库（按需 JSON：`assets/data/catalog.json` + `assets/data/families/<family>.json`）**：首屏仅加载 `catalog.json`（**9 厂商 62 款**轻量目录）；`assets/js/deviceData.js` 的 `resolveDeviceProfile()` 先用型号正则 `SVD_FAMILY_RULES` 与选型库内核兜底确定器件族，再异步 `fetch` 对应族 JSON（**16 族 / 292 组外设 / 3746 个寄存器模板**，含真实位域与枚举）并缓存到 `Map`；STM32H7R/H7S 型号再经 `buildH7rsPeripherals()` 按 RM0477 地址表重建为 **70 外设 / 814 寄存器**。

| 器件族 (`family`) | 覆盖型号（示例） | 内置 SVD | 首屏星标外设 / 基地址 | 内置外设 / 寄存器数 |
| :--- | :--- | :--- | :--- | :--- |
| `stm32h7` | STM32H7R7L8 · H743VI · H750VB · H745XI | `STM32H743.svd`（H7R/S: `STM32H7R7.svd`） | H743: `TIM1` `0x40010000`；H7R/S: `TIM1` `0x42000000`（GPIOA `0x58020000` / RCC `0x58024400`） | H7R/S **`70 / 814`**（H743 基础模板 `47 / 669`）：由 `buildH7rsPeripherals()` 按 RM0477 地址表重映射 APB2 至 `0x4200_xxxx`、剔除 11 个已移除外设，并新增 23 个同构外设（USART2/3、UART4/5、SPI2/4/5/6、I2C2/3、TIM2-7/12-17、FDCAN2、SDMMC2、ADC2、SAI2、GPIOG/H/M/N/O/P、WWDG、IWDG） |
| `stm32h5` | STM32H563ZI · U575ZI · L562ZE · WB55RG · WL55JC | `STM32H563.svd` | `TIM1` `0x40012C00`（GPIOA `0x42020000` / RCC `0x44020C00`） | `41 / 608`：TIM1 · GPIOA~GPIOF · RCC · GPDMA1 · USART1 · I2C1 · SPI1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · TAMP · DAC · COMP · OPAMP · CRC · RNG · LPTIM1 · MDMA · FDCAN1 · USB_OTG_FS · ETH · SDMMC1 · SAI1 · LTDC · DMA2D · DCMI · PSSI · HASH · CORDIC · FMAC |
| `stm32g4` | STM32G431CB · G474RE | `STM32G431.svd` | `TIM1` `0x40012C00`（GPIOA `0x48000000` / RCC `0x40021000`） | `34 / 434`：TIM1 · GPIOA~GPIOF · RCC · DMA1(含 `CSELR`) · DMAMUX1 · USART1 · I2C1 · SPI1(CFG1/CFG2) · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · TAMP · DAC · COMP · OPAMP · CRC · RNG · LPTIM1 · FDCAN1 · USB_OTG_FS · SAI1 · CORDIC · FMAC |
| `stm32f0` | STM32F030F4 · G031K8 · L051K8 | `STM32F030.svd` | `TIM1` `0x40012C00`（GPIOA `0x48000000` / RCC `0x40021000`） | `27 / 309`：TIM1 · GPIOA~GPIOF · RCC · DMA1 · USART1(ISR/RDR/TDR) · I2C1(TIMINGR) · SPI1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · TAMP · DAC · COMP · CRC · LPTIM1 · USB |
| `stm32f4` | STM32F407VG · F429ZI · F746ZG · L476RG | `STM32F407.svd` | `TIM1` `0x40010000`（GPIOA `0x40020000` / RCC `0x40023800`） | `38 / 531`：TIM1 · GPIOA~GPIOF · RCC · DMA1 · DMA2 · USART1 · I2C1 · SPI1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · DAC · CRC · RNG · LPTIM1 · CAN1 · USB_OTG_FS · ETH · SDMMC1 · SAI1 · LTDC · DMA2D · DCMI · CRYP · HASH · DFSDM1 · CEC |
| `stm32f1` | STM32F103C8 · STM32F103VE | `STM32F103.svd` | `TIM1` `0x40012C00`（GPIOA `0x40010800` / RCC `0x40021000`） | `25 / 281`：TIM1 · GPIOA~GPIOF · RCC · DMA1 · USART1 · I2C1 · SPI1 · ADC1 · AFIO(含 `EVCR/MAPR2`) · EXTI · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · DAC · CRC · CAN1 · USB |
| `gd32` | GD32F470ZG · F450ZI · F303CC · E230C8 · H759IM | `GD32F470.svd` | `TIMER0` `0x40010000`（RCU `0x40023800` / GPIOA `0x40020000`） | `27 / 288`：TIMER0 · GPIOA~GPIOF · RCU · DMA0 · DMA1 · USART0 · USART1 · I2C0 · SPI0 · ADC0 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · DAC · CRC · CAN0 · USB |
| `nrf` | nRF52840 · 52832 · 52811 · 5340 · 54L15 | `nRF52840.svd` | `GPIO0` `0x50000000`（TIMER0 `0x40008000` / UARTE0 / CLOCK） | `2 / 5`：GPIO0 · TIMER0 |
| `lpc` | LPC55S69JBD100 · LPC1768 · LPC845M301 | `LPC55S69.svd` | `CTIMER0` `0x40008000`（GPIO `0x40100000` / SYSCON / FLEXCOMM0） | `2 / 5`：CTIMER0 · SYSCON |
| `kinetis` | MK64FN1M0VLL12 | `MK64FN1M0.svd` | `FTM0` `0x40038000`（GPIOA `0x400FF000` / SIM / LPUART0） | `1 / 4`：FTM0 |
| `imxrt` | MIMXRT1062 · 1176 · 1052 · 1011 · MCXN947 · MCXA153 | `MIMXRT1062.svd` | `GPT1` `0x401EC000`（GPIO1 `0x401B8000` / CCM / LPUART1） | `2 / 3`：GPT1 · CCM |
| `sam` | ATSAMD51J19A · SAMD21J18A · SAME70 · SAMV71 · PIC32MK/MZ | `ATSAMD51.svd` | `PORT` `0x41008000`（TC0 `0x42002000` / SERCOM0 / MCLK） | `2 / 4`：PORT · TC0 |
| `ti` | TM4C1294NCPDT · MSP432E401Y · MSPM0G3507 · CC2652R7 · CC1352P7 | `TM4C1294.svd` | `GPIOA` `0x40058000`（TIMER0 / UART0 / SYSCTL `0x400FE000`） | `2 / 3`：GPIOA · SYSCTL |
| `renesas` | R7FA4M1AB · R7FA6M5BH · R7FA8D1BH | `R7FA4M1.svd` | `PORT0` `0x40040000`（GPT0 / SCI0 / SYSTEM） | `2 / 3`：PORT0 · GPT0 |
| `infineon` | XMC4700-F144 · XMC1404-Q048 · CY8C624ABZI | `XMC4700.svd` | `PORT0` `0x48028000`（CCU40 / USIC0） | `2 / 2`：PORT0 · CCU40 |
| `silabs` | EFR32MG24B210F1536 · EFM32GG11B820F2048 | `EFR32MG24.svd` | `TIMER0` `0x40010000`（GPIO / USART0 / CMU） | `2 / 3`：TIMER0 · CMU |

* **ST / GD 资料补全（2026-12-13）**：按厂商命名体系分族建模——`stm32h7`（43 外设）、`stm32h5`（37，含 `GPDMA1`）、`stm32g4`（30，含 `DMAMUX1` 与 `DMA1.CSELR`）、`stm32f0(F0/G0/L0，23，M0+ 命名 MODER/OTYPER/USART ISR·RDR·TDR/I2C TIMINGR)`、`stm32f4`（33）、`stm32f1`（20，含 `AFIO`/`CRL`）、`gd32`（23，`CTL/ISTAT/OCTL` 与 `CH0CTL` 命名）。关键寄存器附带真实位域，例如 `DMA1.S0CR`（`EN/DIR/CIRC/PSIZE/MSIZE/TCIE`）、`DMAMUX1.CCR0`（`DMAREQ_ID/SOE/GE`）、`GD32 TIMER0.CTL0`（`CEN/UPDIS/DIR/ARSE/CAM`）、`GD32 DMA0.CH0CTL`（`CHEN/DIR/CIRC/PWIDTH/MWIDTH`）、`STM32F1 GPIOA.CRL`（`MODE0/CNF0`）、`STM32F4 DMA1.S0CR`（`CHSEL` 通道选择）、`STM32H5 GPDMA1.C0CR`（`EN/SUSP/RESET/DIR`）。

* **扩展硬件寄存器库（v4.13~v4.14，`292 组外设 / 3746 寄存器`）**：在原族库基础上补齐下列寄存器组，位域与枚举按 ARM/ST 文档建模（模板级，可用外部 `.svd` 覆盖）：
  * **ARM 内核调试组件（16 族通用）**：`CoreDebug`（`DHCSR/DCRSR/DCRDR/DEMCR`）、`DWT`（`CTRL/CYCCNT/CPICNT/EXCCNT/SLEEPCNT/LSUCNT/FOLDCNT/PCSR/COMP0-3/MASK0-3/FUNCTION0-3`）、`ITM`（`PORT0-31/TER/TPR/TCR/LAR/LSR`）、`FPU`（`FPCCR/FPCAR/FPDSCR/MVFR0/MVFR1`）；基址 `0xE0000000/0xE0001000/0xE000EF30/0xE000EDF0`。
  * **`SYSCFG` / `AFIO`**：`MEMRMP/PMC/PMCR/EXTICR1-4/CMPCR/CCCSR/CCVR/CCCR/CFGR1/CFGR2/CFGR3`；F1 的 `AFIO` 补 `EVCR/MAPR/MAPR2/EXTICR1-4`。
  * **`DBGMCU`**：`IDCODE/CR` + `APB1_FZ/APB2_FZ`（F0/F1/F4/G4/GD32）或 `APB1LFZ1/APB1HFZ1/APB2FZ1/APB3FZ1/APB4FZ1`（H7/H5）。
  * **`RTC` / `TAMP`**：`TR/DR/SSR/ISR|ICSR/PRER/WUTR/CR/ALRMAR/ALRMBR/WPR/SHIFTR/TSTR/TSDR/TSSSR/CALR/TAFCR|TAMPCR/ALRMASSR/ALRMBSSR/OR/BKP0R-BKP31R`；`TAMP` 提供 `CR1/CR2/FLTCR/IER/SR/MISR/SCR/BKP0R-BKP7R`。
  * **`DAC`**（`CR/SWTRIGR/DHR12Rx·Lx·8Rx/DHR12RD·LD·8RD/DOR1·2/SR/CCR/MCR/SHSRx/SHHR/SHRR`）、**`COMP`**（`CSR/CFGR1/CFGR2/SR/ICFR/OR`）、**`OPAMP`**（`CSR/OTR/HSOTR/LPOTR`）。
  * **`CRC`**（`DR/IDR/CR/INIT/POL`）、**`RNG`**（`CR/SR/DR/HTCR`）、**`LPTIM1`**（`ISR/ICR/IER/CFGR/CR/CMP/ARR/CNT/CFGR2`）。
  * **`DMAMUX` 扩展**（`CSR/CFR/RG0-1CR/RGSR/RGCFR`）、**`MDMA`**（`GISR0` + `C0-C3` 的 `ISR/IFCR/ESR/CR/TCR/BNDTR/SAR/DAR/BRUR/LAR/TBR/MAR/MDR`）、**`BDMA`**（`ISR0/IFCR0` + `C0-C1` 通道寄存器）。
  * **`bxCAN`**（`MCR/MSR/TSR/RF0R/RF1R/IER/ESR/BTR/TI0R/TDT0R/TDL0R/TDH0R/RI0R/RDT0R/RDL0R/RDH0R/FMR/FM1R/FS1R/FFA1R/FA1R/F0Rx`）与 **`FDCAN1`**（`CREL/ENDN/DBTP/TEST/RWD/CCCR/NBTP/TSCC/TSCV/TOCC/TOCV/ECR/PSR/TDCR/IR/IE/ILS/ILE/GFC/SIDFC/XIDFC/XIDAM/HPMS/NDAT1·2/RXF0C·S·A/RXBC/RXF1C·S·A/RXESC/TXBC/TXFQS/TXESC/TXBRP/TXBAR/TXBCR/TXBTO/TXBCF/TXBTIE/TXBCIE/TXEFC/TXEFS/TXEFA`）。
  * **`USB`**（FS：`EP0R-EP7R/CNTR/ISTR/FNR/DADDR/BTABLE/LPMCSR/BCDR`）与 **`USB_OTG_FS`**（`GOTGCTL…PCGCCTL` 共 32 项，含 `HCFG/HPRT/HCCHAR0…`、`DCFG/DSTS/DIEPCTL0…`）。
  * **`ETH`**（`MACCR/MACFFR/MACHTHR/MACHTLR/MACMIIAR/MACMIIDR/MACFCR/MACVLANTR/MACRWUFFR/MACPMTCSR/MACSR/MACIMR/MACA0HR-MACA3LR` + `DMABMR/DMATPDR/DMARPDR/DMARDLAR/DMATDLAR/DMASR/DMAOMR/DMAIER/DMAMFBOCR/DMACHTDR/DMACHRDR/DMACHTBAR/DMACHRBAR`）。
  * **`SDMMC1`**（`POWER/CLKCR/ARG/CMD/RESPCMD/RESP1-4/DTIMER/DLEN/DCTRL/DCOUNT/STA/ICR/MASK/IDMACTRL/IDMABSIZE/IDMABASE0·1/FIFO`）、**`SAI1`**（`GCR` + `A/B` 各组 `CR1/CR2/FRCR/SLOTR/IM/SR/CLRFR/DR`）、`SPI1` 追加 `I2SCFGR/I2SPR`。
  * **`LTDC`**（`SSCR/BPCR/AWCR/TWCR/GCR/SRCR/BCCR/IER/ISR/ICR/LIPCR/CPSR/CDSR/L1CR…L1CLUTWR`）、**`DMA2D`**（`CR/ISR/IFCR/FGMAR/FGOR/BGMAR/BGOR/FGPFCCR/FGCOLR/BGPFCCR/BGCOLR/FGCMAR/BGCMAR/OPFCCR/OCOLR/OMAR/OOR/NLR/LWR/AMTCR`）。
  * **`DCMI`**（`CR/SR/RIS/IER/MIS/ICR/ESCR/ESUR/CWSTRT/CWSIZE/DR`）、**`PSSI`**（`CR/SR/RIS/IER/MIS/ICR/DR`）、**`CRYP`**（`CR/SR/DIN/DOUT/IMSCR/RISR/MISR/K0LR-K3RR/IV0LR-IV1RR`）、**`HASH`**（`CR/DIN/STR/HR0-HR7/IMR/SR/CSR0`）。
  * **`DFSDM1`**（`CH0-1` 的 `CFGR1/CFGR2/AWSCDR/WDATR/DATINR` + `FLT0` 的 `CR1/CR2/ISR/ICR/JCHGR/FCR/JDATAR/RDATAR`）、**`CEC`**（`CR/CFGR/TXDR/RXDR/ISR/IER`）、**`CORDIC`**（`CSR/WDATA/RDATA`）、**`FMAC`**（`X1BUFCFG/X2BUFCFG/YBUFCFG/PARAM/CR/SR/WDATA/RDATA`）。

* **GPIO 全端口（v4.14，`GPIOA ~ GPIOF`）**：ST/GD 七个族（`stm32h7/h5/g4/f4/f1/f0/gd32`）统一补齐 **6 个 GPIO 端口**，基址按 `GPIOA + n×0x400` 推导（如 `stm32h7`：`GPIOA 0x58020000` → `GPIOF 0x58021400`；`stm32f1`：`0x40010800` → `0x40011C00`），寄存器组按厂商命名体系给全：
  * **通用（MODER 体系，H7/H5/G4/F4/F0）**：`MODER`（`MODER0-15`，2 bit，Input/Output/Alternate/Analog）、`OTYPER`（`OT0-15`）、`OSPEEDR`（`OSPEEDR0-15`，Low/Medium/High/Very high）、`PUPDR`（`PUPDR0-15`，No pull/Pull-up/Pull-down）、`IDR`（`IDR0-15`，只读）、`ODR`、`BSRR`（`BS0-15` + `BR0-15`）、`LCKR`（`LCK0-15` + `LCKK`）、`AFRL`（`AFRL0-7`）、`AFRH`（`AFRH0-7`）。
  * **STM32F1**：`CRL` / `CRH`（每引脚 `MODEx` + `CNFx`，Input / Output 10·2·50 MHz / AF push-pull·open-drain）、`IDR` / `ODR` / `BSRR` / `BRR` / `LCKR`。
  * **GD32**：`CTL`（`CTL0-15`）、`ISTAT`、`OCTL`、`BOP`（`BOP0-15` + `BC0-15`）、`BC`、`LOCK`。
  * 各端口 `clockState` 继承 `GPIOA`，仅 `GPIOA` 保持 `pinned`；寄存器模板同步重建（`GPIOA/GPIOB` 由原精简集补齐为完整集）。

* **命名按厂商原样**：GD32 为 `CTL0 / CHCTL0 / CAR / CH0CV`，nRF 为 `OUTSET / DIR / TASKS_*`，LPC 为 `MCR / MR0 / TCR`，Kinetis 为 `SC / MOD / C0SC`，避免"把 STM32 寄存器名套到别家芯片"的常见失真。
* **时钟门控三态安全策略 (`ClockGateState`)**：按当前芯片的门控外设自动识别 `RCC / RCU / SYSCON / SYSCTL / CMU / CCM / MCLK`；`Enabled` 正常轮询；`Disabled` 挂起轮询并显示浅琥珀横幅（附一键使能，优先写门控寄存器中命名以 `EN / ENR / MASK` 结尾的位）；`Unknown` 则**安全降级为"单次手动读取"**，并用禁用态颜色标注 `时钟定义缺失`，防止盲读未使能外设触发总线 HardFault。

#### 7.2 端侧毫秒级保护规则引擎 (`Edge Watchdog`) 防误触约束

在仲裁器层支持注册 `< 2ms` 响应的硬件条件反射规则，强制配备防毛刺与安全沙箱机制：

| 规则字段 | 类型与默认值 | 工程作用与防误触机制 |
| :--- | :--- | :--- |
| `debounceSamples` | `int`（默认 `3`，范围 `1..100`） | **连续越界去抖计数**：条件必须连续满足 `N` 个采样周期才触发动作，过滤单点通信或采样毛刺。 |
| `hysteresis` | `float`（默认 `0.0`） | **迟滞回差带宽**：触发后变量必须回落至 `threshold - hysteresis` 以下才允许重新武装（Re-arm）。 |
| `cooldownMs` | `int`（默认 `1000`） | **触发冷却时间**：触发后锁定冷却窗口，防止动作队列在故障态下重复风暴执行。 |
| `expressionAstLimit` | 静态白名单语法树 | **表达式安全沙箱**：注册时编译为强类型委托（仅允许四则运算、比较符、逻辑与或及 `abs/min/max`），单条规则求值耗时 `< 5 µs`。 |

---

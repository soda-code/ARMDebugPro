# ARMDebugPro — 交付、发布与修订记录 (V1.0.03.R)

> 拆分自原 `armdebugpro_v4_12.md` 第四部分与附录（2026-12-22 校准）。当前对外版本 **V1.0.03.R**（`Version=1.0.3`、`AssemblyVersion=1.0.3.0`、`FileVersion=1.0.3.0`、`InformationalVersion=V1.0.03.R`）。

## 第四部分：单一 `.exe` 可执行文件构建与发布规范

### 11. 运行时架构与工程目录

```text
ARMDebugPro.exe  (WinForms · net10.0-windows · win-x64 自包含单文件)
├─ MainForm              无边框单窗体外壳：顶部单行融合自定义标题栏 + WebView2 客户区四边贴边（无外层容器）
│                        · 冷启动优化：构造函数早期设置 #F1F5F9 底色并预绘主卡片占位，消除首次解压白屏/灰框闪烁
│                        · 四角圆角：Win11 优先 DwmSetWindowAttribute(33, DWMWCP_ROUND) 原生抗锯齿圆角；DWM 不可用（Win10）时用 CreateRoundRectRgn + SetWindowRgn 按 DPI 缩放裁切（半径 10 DIP），最大化自动恢复矩形区域
│                        · 原生文件/目录桥接：响应 WebView2 消息调用 FolderBrowserDialog（选择 DLL 目录）与 OpenFileDialog（选择 .elf/.axf/.out/.map/.hex/.srec/.bin/.svd/.flm）
│                        · 默认 min(1440, 工作区-80) × min(900, 工作区-80)，最小 1080×680，AutoScaleMode.None
├─ WebView2              Edge Chromium 内核
│  ├─ 启动释放：按构建哈希释放内嵌 Web 资源至 %LOCALAPPDATA%\ARMDebugPro\web\<BuildHash>\
│  ├─ 虚拟主机：SetVirtualHostNameToFolderMapping(KestrelGatewayHost.LocalUiHost = "armdebugpro.test") → 上述版本隔离目录
│  └─ 离线前端：https://armdebugpro.test/index.html（index.html + theme.css + assets/js/*.js 原生 ES Modules + assets/data/*.json 按需加载）
└─ ARMDebugPro.Core      内嵌无头核心引擎（127.0.0.1:5080 Kestrel 网关 + JLinkBusArbiter + IProbeBackend + BuildArtifactParserEngine + SvdDynamicLoader + FlashProgrammerEngine）
```

### 12. 工程文件配置 (`desktop/ArmDebugPro.Desktop.csproj`)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AssemblyName>ARMDebugPro</AssemblyName>
    <RootNamespace>ArmDebugPro.Desktop</RootNamespace>
    <ApplicationIcon>app.ico</ApplicationIcon>
    <!-- 版本号：CLR 版本必须数字形式（1.0.3），对外展示用 V1.0.03.R -->
    <Version>1.0.3</Version>
    <AssemblyVersion>1.0.3.0</AssemblyVersion>
    <FileVersion>1.0.3.0</FileVersion>
    <InformationalVersion>V1.0.03.R</InformationalVersion>
    <IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>
    <EnableSourceLink>false</EnableSourceLink>
    <Product>ARMDebugPro 上位机</Product>
    <Company>ARMDebugPro</Company>
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>

    <!-- 单文件自包含交付：拷贝即用，无需目标机安装 .NET 运行时 -->
    <SelfContained>true</SelfContained>
    <PublishSingleFile>true</PublishSingleFile>
    <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
    <EnableCompressionInSingleFile>true</EnableCompressionInSingleFile>
    <PublishReadyToRun>true</PublishReadyToRun>
    <DebugType>none</DebugType>
    <AllowedReferenceRelatedFileExtensions>none</AllowedReferenceRelatedFileExtensions>
    <NoWarn>$(NoWarn);MSB3277</NoWarn>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.Web.WebView2" Version="1.0.2903.40" />
  </ItemGroup>

  <!-- 界面资源直接内嵌进 exe，运行时释放到 %LOCALAPPDATA%\ARMDebugPro\web\<BuildHash> -->
  <ItemGroup>
    <EmbeddedResource Include="..\index.html" LogicalName="web/index.html" />
    <EmbeddedResource Include="..\assets\theme.css" LogicalName="web/assets/theme.css" />
    <EmbeddedResource Include="..\assets\js\**\*.js">
      <LogicalName>web/assets/js/%(RecursiveDir)%(Filename)%(Extension)</LogicalName>
    </EmbeddedResource>
    <EmbeddedResource Include="..\assets\data\**\*.json">
      <LogicalName>web/assets/data/%(RecursiveDir)%(Filename)%(Extension)</LogicalName>
    </EmbeddedResource>
  </ItemGroup>
</Project>
```

> 资源清单必须与 `desktop/WebAssets.cs` 中的 `Files` 表一一对应；新增前端文件时两处同步，否则运行期会抛出「缺少内嵌资源」。

### 13. 一键构建命令与产物规范

执行以下命令在 `dist/` 目录生成唯一独立可执行文件 **`ARMDebugPro.exe`**（自包含压缩单文件，基线体积约 `53~95 MB`，无需目标机安装 .NET 运行时，双击直接运行）：

```powershell
# SelfContained / PublishSingleFile / R2R / 压缩等开关已固化在 csproj 中，无需重复传参
dotnet publish desktop/ArmDebugPro.Desktop.csproj -c Release -o ./dist
```

* **增量重发布注意**：若目标 exe 正在运行会触发 `MSB3027 / MSB3026` 文件占用错误，重发布前先 `Stop-Process -Name ARMDebugPro`（或关闭窗口）。
* **多实例隔离与自动清理**：每次启动按程序集哈希写入 `%LOCALAPPDATA%\ARMDebugPro\web\<BuildHash>\`，避免多开锁文件冲突，并在后台自动清理 7 天前的旧版本缓存目录。
* **运行时兜底提示**：若老旧系统未预装 Edge WebView2 运行时，启动时弹出中文引导框并提供官方离线安装器链接，避免静默崩溃。

---

## 修订记录 (Change Log)

| 修订 | 日期 | 变更摘要 |
| :--- | :--- | :--- |
| 初版 v4.3 | 2026-12-02 | 极简单卡界面、外部接口（API v1.5）与单文件交付规范 |
| UI 修订 1 | 2026-12-03 | 移除主窗体「外层灰底圆角卡片 + 内层顶栏」的双重包裹；圆角改为 token 梯度 `4 / 7 / 10 / 12 / 9999` + 三级阴影；窗口圆角改为仅系统原生（Win11 DWM），移除 Win10 `SetWindowRgn` 硬裁 |
| UI 修订 2 | 2026-12-03 | 新增 §2.4 目标芯片选择弹框（仿 J-Flash：目标接口与速率 / 厂商列表 / 型号表 / `确定`·`取消`，支持双击确定与 `Esc` 关闭） |
| 功能修订 1 | 2026-12-03 | 器件选型库扩至 **9 厂商 61 款**，厂商与型号 A→Z 排序、打开自动定位当前型号、过滤支持厂商/型号/内核三字段 |
| 功能修订 2 | 2026-12-03 | 寄存器监控改为**随芯片驱动**：14 个器件族 / 48 组寄存器模板；切换芯片后重建外设表、刷新 `symbols.svdPath` 与设置页枚举、按需整页重建（详见 3.3 / 7.1） |
| 文档修订 | 2026-12-03 | 按实际代码校正运行时结构、`csproj` 资源清单、构建命令与产物体积 |
| 架构增强 v4.4 | 2026-12-03 | 1. 升级 WebSocket 二进制帧头至 24 字节，增补 `SequenceId` 与 `DroppedSamples` 背压流控及前端断流视觉标记；2. 增补 `SvdDynamicLoader` 外部 `.svd` XML 解析与哈希缓存管线（`POST /api/v1/svd/load`）；3. 完善 AMP 双核调试语义（`probe.coreIndex`、`probe.ampSyncHalt`、双 `.elf` 符号合并与顶栏核心徽标）；4. 明确接口在 `--mock` 与 `--hardware` 双模下的实现状态 |
| 功能增强 v4.5 | 2026-12-03 | 1. 新增片内/片外 Flash 程序下载（支持 CMSIS `.flm` 算法加载及 `.elf/.hex` 地址段自动拆分路由）与原始内存检视器；2. 扩展 `flash.*`、`mem.*` 参数域及对应 REST / MCP 接口 |
| 布局优化 v4.6 | 2026-12-03 | 将「内存查看」与「下载程序」拆分为两个独立单卡片子界面，并在左侧导航栏按「`🧠 内存查看` 在上、`📦 下载程序` 在下」排列 |
| 安全硬化 v4.7 | 2026-12-03 | 1. 新增 `MemoryRegionGuard` 外部 XIP 未映射守卫与 `FlashExclusive` 总线独占仲裁状态，杜绝片外烧录与内存读取冲突；2. 增加 `.flm` 算法 SRAM 边界校验及 `AllowList` 路径安全隔离；3. 优化下载页窄屏工具栏收纳并支持 AMP 多镜像合并烧录；4. 规范 `ParameterStore` 通配符 Schema 与 `last-session.armproj` 自动草稿恢复；5. 增加冷启动原生占位防灰框闪烁约束 |
| 交互优化 v4.8 | 2026-12-11 | 1. 优化左侧导航栏信息架构：按「实时观测 / 存储与烧录 / 底部诊断与配置」三段式分组，统一为四字短语（`终端日志`、`变量波形`、`外设寄存`、`内存查看`、`程序下载`、`故障诊断`、`全局设置`）；2. 规范 `56px` 折叠态矢量图标、Tooltip 与 `Alt+1..7` / `Ctrl+B` 快捷键映射，同步更新 `ui.sidebarGrouped` 与 `ui.navShortcutsEnabled` 参数配置并保持底层路由 ID 向后兼容 |
| 顶栏融合 v4.9 | 2026-12-11 | 1. 将原生系统标题栏与全局控制条合并为单行 `40px` 自定义融合顶栏（集成 `[≡] AD`、三胶囊、命令入口、时钟与系统窗口控制键 `[_][□][×]`），进一步释放垂直有效工作区至 `>92%`；2. 在 `[🔌 J-Link ▾]` 探针浮层中内置 `[↻ 硬件复位]` 快捷按钮；3. 将顶栏内核控制按钮「`⏸ 暂停`」统一调整为「`⏹ 停止`」（`[🟢 ⏹ 停止 ▾]`）并同步全局术语与接口别名 |
| 功能扩展 v4.10 | 2026-12-11 | 1. 在「全局设置 → 探针与总线仲裁」中新增 **J-Link DLL 文件目录选择**（`probe.dllDir`），支持调用原生目录选择器与一键自动探测，实时校验 `JLink_x64.dll` / `JLinkARM.dll` 存在性与版本；2. 全面支持 **`.elf` 与 `.map` 双源符号文件**（兼容 Keil MDK / IAR / GCC LD），在「全局设置 → 终端与变量参数」中新增 `.elf`/`.map` 文件选择、解析优先级（`symbols.symbolSourcePriority`）及热重载配置，同步更新变量波形、内存检索、故障诊断与外部 API 契约 |
| 编译解析 v4.11 | 2026-12-11 | 1. 新增第 6 章 **多格式编译产物与符号解析引擎 (`BuildArtifactParserEngine`)**，完整规范 `.elf`/`.axf`/`.out`（含 DWARF v2~v5 结构体/联合体/位域/数组/枚举/指针与 `.debug_line`/`.debug_frame` 源码行号及栈回溯、C++ Demangle、`PT_LOAD` VMA/LMA 烧录段提取与 `_SEGGER_RTT` 自动寻址）、`.map`、`.hex`、`.srec`、`.bin` 及 `.flm` 的统一纯托管解析管线；2. 新增 SHA-256 符号缓存（`<150ms` 二次加载）与防锁写入热重载守卫（`ArtifactWatchdog`）；3. 补全顶栏工程胶囊摘要与拖拽加载、变量波形结构树展开、内存查看段/符号偏移联动及程序下载自动段表路由；4. 扩展 `symbols.*` 解析策略参数、`/api/v1/artifacts/*` REST 接口与 `armdebug_inspect_artifact` / `armdebug_resolve_symbol` MCP 工具 |
| 符号检索 v4.12 | 2026-12-11 | 1. 在 §3.2 变量波形中细化 **`SymbolSearchPopover` 编译符号搜索与批量添加浮层**（支持模糊/驼峰/地址/源文件检索、DWARF 结构体/位域/数组切片展开、Stripped ELF/`.map` 行内定型与防误加守卫）及 `Ctrl+K` 快捷添加；2. 新增 §6.4 **变量符号检索引擎 (`SymbolSearchIndex`) 与复合路径求值器 (`SymbolPathResolver`)**，支持 5 万级符号 `<15ms` 检索与添加后自动重算 SWD 读合并；3. 补全 `POST /api/v1/watch/symbols/add`、`DELETE /api/v1/watch/symbols/{name}` REST 接口及 `armdebug_search_watch_symbols` / `armdebug_add_watch_symbols` MCP 工具 |
| 寄存器下拉 v4.12.1 | 2026-12-13 | 1. §3.3 将「外设下拉 + 寄存器下拉」合并为**硬件寄存器统一下拉 `#svdRegPicker`**：外设分组可折叠（`state.svdRegExpanded` 记忆）、组头显示 `★/基址/寄存器数`、选中后按钮回显 `外设.寄存器 + 地址` 并直达位域视图；2. 下拉内置**全库搜索框**（`外设名 / 寄存器名 / 外设.寄存器 / 0x 地址`，归一化忽略大小写与 `0x` 前缀，命中计数与空态提示、`Enter` 选首条 / `Esc` 先清空再关闭）；3. 修复重绘后事件冒泡触发「点空白关浮层」导致浮层误关的问题（组头/子项 `stopPropagation`） |
| 全局检索 v4.12.2 | 2026-12-13 | §2.2 `Ctrl+K` 命令面板接入**全部硬件寄存器检索**：结果分 `命令 / 页面` 与 `硬件寄存器` 两段、寄存器行显示 `外设.寄存器 + 访问属性 + 计算地址`、超过 `20` 条提示继续缩小范围；点击或 `Enter` 直达该寄存器位域视图（切页 + 展开分组 + `toast` 定位提示）；面板宽度按实际 `560px` 校正，输入回填做 HTML 转义 |
| 资料补全 v4.12.3 | 2026-12-13 | 内置族库（`assets/data.js`）按厂商命名体系补全 ST/GD 寄存器资料：`stm32h7` 4→**14 外设 / 75 寄存器**（新增 DMA1·DMA2·DMAMUX1·USART1·I2C1·SPI1·ADC1·EXTI·SYSCFG·GPIOB）、`stm32f4` 3→**11 / 59**、`stm32f1` 3→**10 / 58**（含 `AFIO`）、`gd32` 2→**13 / 73**（`TIMER0/RCU/GPIOA/GPIOB/DMA0/DMA1/USART0/USART1/I2C0/SPI0/ADC0/EXTI/SYSCFG`）；全库统计更新为 **9 厂商 62 款 / 14 族 / 68 组外设 / 302 寄存器**，并修正 GD32 `RCU` 基址为 `0x40023800` |
| 界面收敛 v4.12.4 | 2026-12-13 | 移除「变量波形」工具条中的 `[🧩 收集寄存器]` 按钮及其 `openRegisterCollector()` 浮层实现（约 100 行），硬件寄存器统一由 §3.3 下拉与 `Ctrl+K` 检索进入，同步更新全局「点空白关浮层」白名单 |
| 芯片联动 v4.12.5 | 2026-12-13 | 硬件寄存器改为**严格随当前芯片型号**：1. `data.js` 新增 `resolveDeviceProfile(device)`（型号正则 + 选型库内核兜底 + `matched` 标记），`applyDeviceProfile` 改用它，换芯片即重建外设/寄存器、选中项、折叠态与检索索引；2. 新增 `stm32f0`（F0/G0/L0，M0+ 命名：`GPIOA.MODER/OTYPER/OSPEEDR/PUPDR`、`USART1.ISR/RDR/TDR`、`I2C1.TIMINGR`、无 `AFIO`）与 `stm32g4`（`DMA1.CSELR`、`DMAMUX1.CCR0`、`SPI1.CFG1/CFG2`）两族，`stm32h5` 由 3 扩至 11 外设（新增 `GPDMA1/USART1/I2C1/SPI1/ADC1/EXTI/SYSCFG/GPIOB` 并把 `TIM1` 基址修正为 `0x40012C00`）；3. 族库统计更新为 **16 族 / 98 组外设 / 486 寄存器**；4. 「外设寄存」页脚与芯片切换 toast 展示 `SVD · 器件族 · 器件 · 外设数/寄存器数`，未匹配时提示导入厂商 `.svd` |
| 寄存器只读 v4.12.6 | 2026-12-13 | 删除「外设寄存」页全部寄存器编辑/写入入口，改为纯只读查看：1. 内核寄存器表去掉 `操作` 列与 `[✏️ 写]` 按钮、删除 `openRegWritePopover()` / `parseUint32()` / `coreRegWritable()` 及 `POST /api/v1/core/registers/write` 前端调用；2. SVD 寄存器表去掉 `[位域编辑]` 按钮列（保留整行点击进入位域视图）；3. 位域编辑器移除 `[⚡ 安全写入 (Read-Modify-Write)]` 与位图点击翻转（`data-bit` 绑定删除、`.bit-cell` 改为 `cursor: default` 并无 hover 高亮），当前值旁改为 `[只读]` 角标；4. 表头说明改为 `只读视图 · 不可写` |
| 下拉折叠 v4.12.7 | 2026-12-13 | 硬件寄存器下拉（`#svdRegPicker`）改为**打开时全部分组折叠**：`openRegisterPicker()` 进入即清空 `state.svdRegExpanded`，不再默认展开当前外设（原行为：首次打开自动展开 `svdSelectedPeriph`）；点组头才展开，选中寄存器不再回写展开态；浮层提示文案改为 `硬件寄存器 · 点分组展开，输入即搜索` |
| 下拉平铺 v4.12.8 | 2026-12-13 | 硬件寄存器下拉（`#svdRegPicker`）**取消折叠交互，改为全量平铺**：1. 外设组头由 `<button data-grp>` 改为不可点击的 `<div class="mi">`（无 `▸/▾`、`cursor: default`），其下直接列出该外设全部寄存器；2. 删除组头点击翻转与 `state.svdRegExpanded`（含 `applyDeviceProfile`/`gotoRegister` 回写），选择寄存器不再需要先展开；3. 列表高度 `300px → 340px`，头部计数改为 `N 外设 · M 寄存器`，提示文案改为 `硬件寄存器 · 全部展开，输入即搜索`；4. 搜索框、`Enter` 选首条 / `Esc` 清空关闭等行为不变（曾尝试整体移除该下拉，已按反馈回退，仅保留平铺化） |
| 隐藏寄存器子项 v4.12.9 | 2026-12-13 | 下拉改为**纯外设选择器**：1. 浮层只渲染外设行（`data-periph`），寄存器子项（`data-reg` / `regRow()`）全部移除，`14` 行一屏可见（`max-height: 430px`）；2. 点选外设 → `svdSelectedPeriph` 切换、寄存器回落到首个、`svdView = RegisterTable`；3. 搜索改为「命中其所属外设」（外设名 / 基址 / 寄存器名 / `外设.寄存器` / 计算地址），计数显示 `命中 N 个外设`，空态改为 `没有匹配「xxx」的外设`；4. 按钮回显改为 `★ TIM1 (0x40010000)`（不再显示寄存器名与寄存器地址），提示文案 `硬件寄存器 · 仅列外设，输入即搜索` |
| 扩展寄存器库 v4.13 | 2026-12-13 | 内置族库（`assets/data.js`）追加 **164 组外设 / 2931 个寄存器**，总量达 **16 族 / 262 组外设 / 3417 寄存器**：1. 新增 ARM 内核调试组件 `CoreDebug/DWT/ITM/FPU`（16 族通用，基址 `0xE0000000` 段）；2. ST/GD 侧补 `SYSCFG`（`MEMRMP/PMC/PMCR/EXTICR1-4/CMPCR/CCCSR/CCVR/CCCR/CFGR1-3`）、`AFIO`（`EVCR/MAPR/MAPR2`）、`DBGMCU`（`IDCODE/CR/APBxFZ*`）、`RTC`（含 32 个 `BKPxR`）/`TAMP`、`DAC/COMP/OPAMP/CRC/RNG/LPTIM1`、`DMAMUX` 扩展（`CSR/CFR/RGxCR`）、`MDMA`（`C0-C3` 全寄存器）、`BDMA`；3. 通信/外设域补 `bxCAN`、`FDCAN1`（60 项）、`USB`(FS)、`USB_OTG_FS`、`ETH`、`SDMMC1`、`SAI1` 与 `SPI1.I2SCFGR/I2SPR`、`LTDC/DMA2D`、`DCMI/PSSI`、`CRYP/HASH`、`DFSDM1/CEC/CORDIC/FMAC`；4. 已存在外设（`SYSCFG`/`AFIO`/`SPI1`/`DMAMUX1`）采用 `mergeRegs()` 按名去重合并，未命中族自动 `install()`；5. 文档 7.1 表格与页脚统计同步为 `43 / 615`（H7）等新数字 |
| GPIO 端口补全 v4.14 | 2026-12-13 | 内置族库新增 **GPIOB ~ GPIOF**（ST/GD 七族），并把 `GPIOA/GPIOB` 的精简寄存器集补齐为完整集：1. 基址按 `GPIOA + n×0x400` 生成（`stm32h7` `0x58020000` → `0x58021400`、`stm32f1` `0x40010800` → `0x40011C00`）；2. MODER 体系族提供 `MODER/OTYPER/OSPEEDR/PUPDR/IDR/ODR/BSRR/LCKR/AFRL/AFRH`（含 `MODER0-15` 等位域与枚举），F1 提供 `CRL/CRH/IDR/ODR/BSRR/BRR/LCKR`（`MODEx`+`CNFx`），GD32 提供 `CTL/ISTAT/OCTL/BOP/BC/LOCK`；3. 各端口 `clockState` 继承 `GPIOA`、仅 `GPIOA` 保持 `pinned`；4. 全库统计 **262 组外设 / 3417 → 292 组外设 / 3746 寄存器**，H7 `43/615 → 47/669`，并同步 §7.1 表格与 README |
| 外设字母排序 v4.15 | 2026-12-13 | 内置族库 `SVD_FAMILIES[*].peripherals` 统一按**外设名英文字母序（A→Z，`toUpperCase()` 归一化比较）**重排：`stm32h7` 变为 `ADC1 · BDMA · CEC · COMP · CORDIC · CoreDebug · CRC · CRYP · DAC · DBGMCU · DCMI · DFSDM1 · DMA1 · DMA2 · DMA2D · DMAMUX1 · DWT · ETH · EXTI · FDCAN1 · FMAC · FPU · GPIOA~GPIOF · HASH · I2C1 · ITM · LPTIM1 · LTDC · MDMA · OPAMP · PSSI · RCC · RNG · RTC · SAI1 · SDMMC1 · SPI1 · SPI3 · SYSCFG · TIM1 · USART1 · USB_OTG_FS`；外设下拉、寄存器表、`Ctrl+K` 检索结果与默认选中项（首项 `ADC1`）随之按字母呈现 |
| 寄存器读写接口 v4.16 | 2026-12-13 | 为「所有参数都有设置接口、所有数据都有读取接口」新增完整读写通道：1. 后端 `IProbeBackend` 增加 `WriteCoreRegister()` 并绑定 `JLINKARM_WriteReg`（halt 门禁 + 0-18 编号校验）；2. 网关新增 `GET /api/v1/registers/read`、`POST /api/v1/registers/write`（`mask` 读-改-写 + `verify` 回读，返回 `verified/warning`）、`POST /api/v1/registers/batch/read`、`POST /api/v1/core/registers/write`、`GET/POST /api/v1/svd/registers/read|write`（SVD 语义定位，未加载 `.svd` 时可用 `address`）；3. 写失败不再立即 `SafeClose()`（仅当 `IsConnected=0` 才降级断开），避免「写一次就断线」；4. 前端「外设寄存」页恢复写入能力：寄存器表新增 `写入 / 读取` 列（行内输入框 + `写` / `读`），位域视图头部新增 `写入值输入框 + [读取] + [⚡ 写入]`（`Enter` 提交），ARM 内核寄存器表新增 `写入` 列（需先 Halt），文案改为 `可读可写`；5. 新增错误码 `REGISTER_READ_FAILED / REGISTER_WRITE_FAILED / REGISTER_VERIFY_FAILED / TARGET_NOT_HALTED / ARM_REG_INDEX_OUT_OF_RANGE / ARM_REG_WRITE_UNSUPPORTED` |
| 死代码清理与发布打包 v4.17 | 2026-12-13 | 1. 删除从未被调用的 `KestrelGatewayHost.TryParseUInt()`；2. 删除 `BuildArtifactParserEngine.LoadArtifact()` 中无实际作用的 `forceReparse` 参数（解析路径从不读缓存，仅按内容 SHA-256 写缓存），`POST /api/v1/artifacts/load` 同步去掉该字段；3. 删除从未被调用的 `IProbeBackend.EnterFlashExclusive()/ExitFlashExclusive()`、`ProbeLifecycleState.FlashExclusive` 与 7 处不可达状态判断（烧录并发保护实际由 `FlashProgrammerEngine.IsBusy` + 错误码 `FLASH_EXCLUSIVE_BUSY` 承担，文档状态机与接口说明同步更正）；4. 删除空壳资源 `assets/tailwind.js`（仅设置无人读取的 `ArmDebugThemeReady`），同步移除 `index.html` 引用、`csproj` 嵌入项与 `WebAssets` 释放清单；5. 清理未使用 `using`（`System.Text` / `System.Globalization` / `System.Collections.Concurrent`），新增 `.editorconfig` 将 `IDE0051/IDE0052/IDE0060/IDE0005/CS0169/CS0414/CS0649` 提升为告警以守住死代码防线；6. `scripts/build.ps1` 发布前清空 `dist/` 并回显产物体积，产出单文件自包含 `dist/ARMDebugPro.exe`（67.44 MB） |
| 启动与首屏加速、状态栏精简 v4.18 | 2026-12-13 | 1. 内嵌页面虚拟主机名由 `armdebugpro.local` 改为 `armdebugpro.test`（常量 `KestrelGatewayHost.LocalUiHost/LocalUiOrigin`）：Chromium 对 `*.local` 先做 mDNS/LLMNR 解析，子资源请求需等约 2 s 超时才回落到虚拟主机映射，首屏被拖到 2.2 s；改名为 RFC 6761 保留域 `.test` 后页面 `DOMContentLoaded` 从 2215 ms 降至 240 ms；2. 启动期重活并行化：`Program` 把 `JLinkBusArbiter`（含 J-Link DLL 探测/加载）、`BuildArtifactParserEngine`、`KestrelGatewayHost` 构建移到后台线程（`AppServices`，窗口关闭时统一释放），`MainForm` 在 Load 中并行推进「资源写盘 + Chromium 环境创建 + 服务构建」，窗口可见由约 1 s 提前到约 80 ms、首屏由约 2.8 s 提前到约 0.65 s；3. `KestrelGatewayHost.StartAsync()` 不再同步执行 `AutoLoadSavedArtifacts()`（大 ELF 的 DWARF 解析移到后台），前端 `/api/v1/artifacts/summary` 未就绪时以 700 ms 间隔重试最多 4 次，避免界面停在「未加载」；4. `WebAssets.ExtractToVersionedFolder()` 幂等化：目标目录名已含资源内容摘要，文件存在且长度一致即跳过写盘；5. 新增 `desktop/StartupTrace.cs`，设置 `ARMDEBUG_TRACE=1` 时把各启动阶段耗时写入 `%LOCALAPPDATA%\ARMDebugPro\startup-trace.log`（默认零开销）；6. 状态栏简化：`footerHtml` 左栏只留采样/SWD 负载/内核状态 + 页面关键信息（外设寄存页「47 外设 / 669 寄存器」、内核寄存器页「内核寄存器 · R0-R12 / SP / LR / PC / xPSR」、变量页「已监控 N 个变量 · 「曲线」列可开关绘图」、下载页「下载算法 N 个」、设置页「自动保存 · last-session.armproj」），右栏「J-Link 已连接 · :5080 · ReadOnly」，CSS 固定单行 + 左侧省略号截断，消除状态栏换行堆叠；7. 四角圆角：`MainForm` 新增 `TryEnableNativeRounding()`（Win11 DWM `DWMWA_WINDOW_CORNER_PREFERENCE=DWMWCP_ROUND`，仅在返回 `S_OK` 时采用）与 `ApplyRoundedRegion()` 兜底（`CreateRoundRectRgn` + `SetWindowRgn`，半径 10 DIP 随 `DeviceDpi` 缩放，`OnResize`/`OnDpiChanged` 重算，最大化时清除区域），修复此前 Win10 上 `DwmSetWindowAttribute` 因系统不支持（`0x80070057`）而静默失败、窗口四角始终为直角的问题 |
| 版本号统一 V1.0.01.R | 2026-12-14 | 1. `csproj` 版本改为 CLR 合规的 `Version=1.0.1` / `AssemblyVersion=1.0.1.0` / `FileVersion=1.0.1.0`，对外展示统一取 `InformationalVersion=V1.0.01.R`（并关闭 `IncludeSourceRevisionInInformationalVersion`，避免附加提交号后缀）；2. `MainForm` 窗口标题、`index.html` 的 `<title>` 与品牌徽标 tooltip、`README` 与 `assets/app.js`·`data.js` 头注释、`scripts/build.ps1` 发布回显全部改为 `V1.0.01.R`；3. `GET /api/v1/system/status` 新增 `version` 字段（读取程序集 `InformationalVersion`，前端与外部调用可据此判定版本）；4. 仓库改为 GitHub SHA-256 对象格式后 `Microsoft.SourceLink.GitHub` 因只接受 40 位 SHA-1 提交号而报 `SourceRoot.RevisionId ... is not a valid commit hash`，两个工程关闭 `EnableSourceLink` 恢复构建 |
| 硬件寄存器说明中文化 V1.0.01.R | 2026-12-14 | 1. `assets/data.js` 内置族库 **13063 个位域说明 100% 中文**（此前 6316 处为英文，集中在 GPIO/AF 批量生成项）；2. 枚举显示值中文化：`Input/Output/Alternate/Analog`→输入/输出/复用/模拟、`Push-pull/Open-drain`→推挽/开漏、`Low/Medium/High/Very high`→低速/中速/高速/超高速、`No pull/Pull-up/Pull-down`→无上下拉/上拉/下拉、`Reserved`→保留、`Enabled/Disabled`→已使能/已关闭、`Present/Absent/Busy/Ready/Reset/Run/Power on/Power off/Power-down/Main Flash/System Flash` 等，技术标识（`HSE`/`HSI16`/`HSI48`/`PLL`/`SPI1_RX`/`SPI1_TX`/`TIM1_CH1`/`TIM1_CH2`/`ACK`/`NACK`/`x8`/`x16`/`AM`/`PM`/`SRAM1`/`SRAM2`/`PA`~`PD`/频率值）保留原文；3. GPIO 生成器标签中文化：`Port mode`→端口模式、`Output type/speed`→输出类型/输出速度、`Input data/Output data`→输入数据/输出数据、`Set/Reset/Lock/Clear`→置位/复位/锁定/清除、`Alternate function`→复用功能、`Pin mode`/`Input status`/`Output control`→引脚模式/输入状态/输出控制，F1 风格 `Mode n`/`Config n`→模式 n/配置 n；4. `clockState` 取值改为「已使能/已关闭」，前端 `isClockOff` 判定与时钟门控 banner 文案同步；5. 位域「当前值」列的 `Raw` 兜底改为「原始值」；6. 覆盖审计（node 遍历 `ARM_DATA.SVD_FAMILIES`）：非中文说明 0 处、非中文枚举仅 26 处技术标识 |
| H7R/H7S 地址映射修正 v4.19 | 2026-12-14 | 1. **根因**：内置 `stm32h7` 族按 STM32H743 编写，而 STM32H7R7L8（H7R/S 系列）的 APB2 外设区由 H743 的 `0x4001_0000` 整体搬到 `0x4200_0000`（APB1 `0x4000_xxxx`、AHB1 `0x4002_xxxx`、APB4 `0x5800_xxxx`、AHB5 `0x5200_xxxx` 与 H743 一致），导致 USART1/SPI1/TIM1/TIM15-17/SAI1 等按 H743 地址读取时全部落在未映射区间，J-Link 读回 `0xAAAAAAAA`（实测 USART1 原地址 `0x40011000` → `0xAAAAAAAA`，修正后 `0x42001000` → `0x0000002D`）；2. `data.js` 新增 `remapH7rsApb2()`：`resolveDeviceProfile()` 对 `^STM32H7[RS]` 的型号把 base 落在 `0x4001_0000~0x4001_FFFF` 的外设平移到 `0x4200_xxxx`，并逐个覆盖 H7R/S 与 H743 总线归属不同的外设（`SAI1` `0x42005800`、`SAI2` `0x42005C00`、`LPTIM1` `0x40002400`、`RNG` `0x48020000`、`HASH` `0x48020400`、`CORDIC` `0x48004400`）；返回浅拷贝外设数组，不污染被多个器件共享的族模板（H743 仍为 `0x40011000`）；地址表取自 ST 官方 CMSIS 头文件 `stm32h7r7xx.h`（`APB2PERIPH_BASE = PERIPH_BASE + 0x02000000`），21 个可比对外设重映射后 0 处不一致；3. 前端 `svdReadRegister()` 增加回读值诊断：读回 `0xAAAAAAAA` 提示「地址在当前芯片上未映射，请核对器件型号或导入厂商 .svd」，读回 `0x00000000` 提示「外设时钟未使能时读回 0 属正常」；4. 验证（实板 STM32H7R7L8 + J-Link V9.70，界面路径）：外设下拉显示 `USART1 (0x42001000)`，读 CR1 得 `0x0000002D`（UE/RE/TE 均置位，与串口初始化一致），位域表 UE/RE/TE 显示「使能」 |
| RM0477 外设地址表补全（H7R/S）v4.20 | 2026-12-15 | 1. 依据 `rm0477-stm32h7rx7sx-...pdf`（Rev 7）`2.3.2 Memory map and register boundary addresses`（Table 7，p153-159）与 CMSIS `stm32h7r7xx.h` 生成 H7R/S 权威外设地址表 `H7RS_MAP`（区域：APB1 `0x4000_0000`／AHB1 `0x4002_0000`／APB2 `0x4200_0000`／AHB2 `0x4800_0000`／AHB3 `0x4802_0000`／APB5 `0x5000_0000`／AHB5 `0x5200_0000`／APB4 `0x5800_0000`／AHB4 `0x5802_0000`／DEBUG `0x5C00_0000`）；2. `buildH7rsPeripherals()` 以该表重建 H7R/S 外设清单：**修正** PSSI `0x48020400→0x48000400`、CRYP `0x48021000→0x48020800`、CORDIC `0x48023000→0x48004400`、HASH `0x48021400→0x48020400`、RNG `0x48021800→0x48020000`、LPTIM1 `0x58002400→0x40002400`、SAI1 `0x58005400→0x42005800`、SPI1 `0x40013000→0x42003000`、TIM1 `0x40010000→0x42000000`、USART1 `0x40011000→0x42001000`；**剔除** 11 个 H7R/S 已移除的 H743 外设（BDMA/COMP/DAC/DCMI/DFSDM1/DMA1/DMA2/DMAMUX1/FMAC/MDMA/OPAMP，实板实测其 H743 地址均读回 `0xAAAAAAAA`）；**新增** 23 个族库缺失外设（USART2/3、UART4/5、SPI2/4/5/6、I2C2/3、TIM2-7/12-17、FDCAN2、SDMMC2、ADC2、SAI2、GPIOG/H/M/N/O/P、WWDG、IWDG），寄存器集由同构外设克隆（USART←USART1、SPI←SPI1、I2C←I2C1、TIM←TIM1、FDCAN2←FDCAN1、SDMMC2←SDMMC1、ADC2←ADC1、SAI2←SAI1、GPIO←GPIOA）并深拷贝，避免读写值污染族模板；3. 外设数 47 → **70**、寄存器 669 → **814**；4. 实板实测：`GPIOG (0x58021800).MODER = 0xFFFFFFFC`（GPIO 复位值，真实）、`USART2 (0x40004400).CR1 = 0x00000000`（时钟未使能，提示「外设时钟未使能时读回 0 属正常」）、WWDG `0x40002C00` 读得 `0x7F`（CR 复位值）；5. 未新增：PWR/DTS/VREFBUF/LPUART1 与 H7R/S 特有的 DCMIPP/ADF1/GPDMA1/HPDMA1/PKA/SAES/TAMP/LPTIM2-5/SBS（族库无同构模板，SBS 地址与 SYSCFG 相同故复用 SYSCFG） |
| 读取速率设置 v4.21 | 2026-12-15 | 1. 新增「读取速率」设置：控制「变量波形 / 监控变量」页的 PC 轮询（采样）周期，替代原先写死的 `setInterval(..., 120)`；2. `assets/app.js`：`state.readIntervalMs`（10–5000 ms，默认 120 ms ≈ 8.3 Hz）；`loadReadIntervalMs()` / `setReadIntervalMs()` 读写 `localStorage["armdebugpro.readIntervalMs"]`，修改时立即重排下一次轮询（`scheduleTelemetryTick()`）；轮询改由 `telemetryTick()` + `scheduleTelemetryTick()` 递归 `setTimeout` 驱动，按当前周期实时生效；3. 入口：全局设置 → 参数域「读取速率（轮询周期）」（预设 1/2/5/8.3/10/20/50 Hz 对应 1000/500/200/120/100/50/20 ms + 自定义 ms 输入 + 实测采样频率）；「变量波形」页工具栏新增速选下拉（含自定义值），两处同步；采样 pill 悬浮提示增加「设定周期 X ms」；4. 验证（实板界面）：预设 500 ms → toast「读取速率已设为 500 ms（≈ 2.0 Hz）」、localStorage=500、setTimeout 节拍由 120 变 500；自定义 35 ms → 节拍 35（~28 次/秒）；波形页改 100 ms → 节拍 100；刷新页面后仍为 100 ms（持久化生效），清除 localStorage 后回到默认 120 ms；5. 说明：仅影响变量轮询采样频率（SWD 负载随之变化），SWD 时钟速率仍在连接对话框设置，串口/探针状态巡检节拍不变 |
| 读取速率上限按当前 SWD 速率推算 v4.22 | 2026-12-15 | 1. 「读取速率」不再固定 10–5000 ms：新增 `watchReadEstimate()`，单次快照 = 每个变量一次 `JLINKARM_ReadMem`，耗时 = 变量数 ×（SWD 总线时间 + 主机往返）；SWD 单字读按 45 个时钟换算（8 bit 头 + 1 转向 + 3 bit ACK + 32 bit 数据 + 1 校验）→ 4 MHz ≈ 11.25 µs/字、50 MHz ≈ 0.9 µs/字；无实测时主机往返取经验值 400 µs/次，有后端 `watch/timing.avgMs` 时按实测反推 `(avgMs×1000 − busUs) / N`；2. 周期下限与「最大读取速率」随「当前设定速率 + 当前监控变量数」实时变化：`setReadIntervalMs()` 把输入 clamp 到 `minMs` 并 toast 说明；预设档位扩到 1/2/5/10/20/50/100/120/200/500/1000 ms（1 kHz–1 Hz），低于下限的档位 `disabled` 并标「超限」，ms 输入框 `min` 同步；3. 设置页新增「当前 SWD 速率 / 单次快照耗时 / 最大读取速率」三行读数，并在 `refreshWatchTiming()`（每 2 s）中同步刷新；4. 验证（实板界面）：4 MHz → 单次快照 411 µs（总线 11 µs）、最大 ≈ 2.43 kHz（下限 1 ms）；切 50 MHz → 401 µs（总线 0.9 µs）、≈ 2.49 kHz；50 MHz 下设 1 ms 被接受（toast 1000 Hz、localStorage=1、setTimeout 1 ms 调度生效）；恢复 4 MHz 后读数回 411 µs；清 localStorage 后回默认 120 ms；5. 说明：变量越少、SWD 越快 → 推算下限越低；变量多时总线占比上升（100 个变量：4 MHz 1.1 ms vs 50 MHz 90 µs），主机/USB 往返始终是 kHz 级以上的主要瓶颈 |
| 编译产物选择二合一 v4.23 | 2026-12-15 | 1. 前端编译产物弹层只保留一个浏览入口：「主核镜像 (.elf/.axf/.out)」行用「📄 选择…」按钮，移除 `#wkPickMap`；map 行改为自动匹配 + 可手改 + 「✕ 清除」；2. 新增 `GET /api/v1/artifacts/companion-map?path=`：先找同目录同名 `.map`，再退化为「同目录唯一 `.map`」，同目录多个 map 时返回 `found:false` 并说明「同目录有 N 个 .map，请手动指定」；3. 后端 `BuildArtifactParserEngine.LoadArtifact()` 兜底：`mapPath` 为空且镜像是 `.elf/.axf/.out` 时自动 `Path.ChangeExtension(x, ".map")`（CLI/REST 直连同样生效）；4. 选中镜像后自动填 map 并显示「✓ 自动匹配映射文件（同目录同名 .map / 同目录唯一 .map）」，未命中时提示「未找到同名 .map · 仅解析镜像符号」；5. 实测四场景：同名 → `motor_foc.map` 自动填充；改名唯一 → `project_link.map`；两个 .map → 不填充并提示手动指定；无 .map → 提示仅解析镜像 |
| 编译产物单输入框 v4.24 | 2026-12-15 | 1. 在 v4.23 基础上进一步合并：删除 `.map` 输入框，只保留一个「主核镜像」输入框 + 「📄 选择…」，map 完全自动匹配；2. 匹配成功时输入框下方显示「✓ 已自动匹配映射文件（原因）: 路径」；匹配不到（同目录多个或没有）时显示原因并出现「🔗 手动指定 .map…」按钮（走原生文件选择，不占输入框）；3. `state.mapPath` 成为 map 的唯一事实来源，`#wkMapPath` / `#wkPickMapClear` 移除，弹层重开时回显上次匹配结果；4. 实测：弹层内 `.input` 数量 = 1（`wkElfPath`）；同名 → 自动匹配、手动按钮隐藏；改名唯一 → 自动匹配；两个 .map → 提示手动指定、按钮出现；无 .map → 提示仅解析镜像、按钮出现 |
| 符号源优先级默认自动 v4.25 | 2026-12-15 | 1. 编译产物弹层「符号源优先级」默认改为「自动（ELF 优先 · map 补齐）」，选项顺序 Auto → ElfFirst → MapFirst → Merge；2. `state.symbolPriority` 默认 `"Auto"`；`ParameterStore` 中 `symbols.symbolSourcePriority` 默认值与 `AllowedValues` 均加入 `"Auto"`（非法值仍返回 `INVALID_PARAM_RANGE`）；3. `BuildArtifactParserEngine` 读取默认值同步为 Auto，`MergeSymbols` 中 Auto 与 ElfFirst 同路径（ELF 带 DWARF 类型/成员，map 只补缺失符号）；4. 下拉切换即时 `PATCH /api/v1/params`（`updates.symbols.symbolSourcePriority`），选择真正下发后端并持久化；5. 启动时 `GET /api/v1/params?keys=symbols.symbolSourcePriority` 回读（网关未就绪最多重试 4 次），避免界面显示 Auto 而后端仍是旧值；6. 实测：默认 Auto；改 MapFirst → 后端 `applied=MapFirst`；改回 Auto → 后端 Auto；重启后下拉回显后端 MapFirst（旧值），改回 Auto 后再次重启仍为 Auto；PATCH `"Bogus"` 返回 `INVALID_PARAM_RANGE` |
| 硬件寄存器自动读取 v4.26 | 2026-12-15 | 1. 「外设寄存器」页工具栏新增「自动读取」勾选框 + 周期（200/250/500/1000/2000 ms，默认 500 ms 且默认开启）与状态文本；2. 每周期用 `POST /api/v1/registers/batch/read` 一次 HTTP 往返读完当前外设整表（`items=[{address,width:4}]`），替代逐寄存器单独往返；3. 刷新走 `paintSvdValues()` 只改数值 DOM（表格 `[data-val]`、位域视图 `#svdRegVal` / `[data-bit]` / `[data-fv]`），不整页重渲染，避免打断行内输入与滚动位置；4. 自动暂停条件：探针未连接、外设时钟门控关闭（`clockState==="已关闭"`）、切到其他页或 ARM 通用寄存器组；Core 组不显示该控件（内核寄存器需 Halt）；5. `svdAutoBusy` 防重入，状态显示「HH:mm:ss · ok/total 寄存器 · 周期」，异常值 `0xAAAAAAAA` 单元格标红；6. 实测（J-Link 实板 / ADC1 8 个寄存器）：默认 500 ms 自动刷新、状态每周期更新为 `8/8`；取消勾选→「自动读取已关闭」；改 2000 ms 生效；切 Core 组控件隐藏、切回恢复；位域视图 2 秒内状态由 23:29:04 → 23:29:06 持续刷新，32 位格与字段值同步；工具栏无溢出/截断 |
| 底栏 MCU tick 排版修正 v4.28 | 2026-12-16 | 1. 底栏 `footerSample` 与刷新条 `watch` 明细里的 `@Hz` 与 tick 地址之间补分隔符（原来拼成 `@809 Hz0x240424D4`，现为 `@809 Hz · 0x240424D4`）；2. 实测容器：加载 `E:\stm32\Stm32H7R7\Projects\MDK-ARM\Output\STM32H7R7.axf`（ELF32 / ARM-ELF / DWARF v4 / 2580 符号 / 6 个 PT_LOAD，自动带出同名 `.map`），在符号搜索中添加 HAL 毫秒计数 `uwTick @ 0x240424D4 (u32)`；3. Halt 时值静止（205195 不变），Run 后 Δtick/Δt = 946~1060 tick/s（≈1 ms，HAL SysTick），UI 实时值与底栏 `MCU tick` 同步 |
| 刷新状态统一下沉底栏 v4.27 | 2026-12-16 | 1. 底栏新增 `#footerRefresh`：按固定顺序显示「探针 / 变量 / 寄存器 / 内核 / 内存 / 终端 / 符号」各数据源最后一次刷新时刻（MM:SS，失败标红），最多显示 4 项、其余折叠为 `+N`（悬停可看全部）；2. 新增 `markRefresh(key, text, detail, err)` 与 `refreshBarHtml()`，同一秒内内容无变化不重建 DOM，避免高频刷新闪动；3. 接入点：`syncProbeStatus`（探针）、`refreshWatchTiming`（变量采样，detail 含间隔/RTT/后端 avg、max/MCU tick/累计次数）、`paintSvdAutoStatus`（寄存器自动读取，原 `#svdAutoStatus` 改为转发）、`refreshCoreRegs`（内核寄存器）、`refreshMemoryData`（内存，detail 含地址/区域/字节）、`pollSerial`（终端）、`runLoad` + `fetchArtifactSummary`（符号，启动即拉一次摘要）；4. 删除页内重复刷新文本：外设寄存器工具栏 `#svdAutoStatus`、内核寄存器工具栏 `#coreRegNote`、变量波形 `#watchRate` 及其更新逻辑（`patchCoreRegsDom` 同步简化，空表提示仍保留在表格内）；5. 实测：底栏「探针 07:37 │ 寄存器 07:36」；寄存器自动读取 1.6 s 内时间戳 07:58:33→07:58:35；Halt 后点「刷新寄存器」出现「内核 08:01:05」（19 个寄存器，title 含 ConnectedHalted · STM32H7R7L8）；内存读取出现「内存 08:01:38」（title 含 0x20000000 · 256 B · Internal SRAM）；变量采样出现「变量 …」（含跳过次数/RTT）；三处页内元素确认已删除；1080 px 宽度下底栏不挤压 J-Link 段 |
| 版本号升至 V1.0.02.R v4.29 | 2026-12-16 | core/desktop csproj 的 Version / AssemblyVersion / FileVersion 改为 1.0.2 / 1.0.2.0，InformationalVersion 改为 V1.0.02.R；KestrelGatewayHost、MainForm 的注释与 fallback 同步；构建输出与运行时 `/api/v1/system/status.version` 均为 V1.0.02.R |
| 内存读取上限改为 16 KB v4.30 | 2026-12-16 | 1. 内存查看长度下拉扩为 64 B / 256 B / 1 KB / 4 KB / 8 KB / 16 KB；2. 前端新增 `MEM_MAX_READ_BYTES = 16384` 并在请求前 clamp；3. 后端 `/api/v1/memory/read` 的 length clamp 收紧为 1~16384；4. 任意超过 16384 B 的读取请求均被钳制为 16384 B |
| 新增网络 / lwIP 调试终端 v4.31 | 2026-12-16 | 1. 菜单新增「网络 lwIP」（`data-page=net`，快捷键 `Alt+6`，`diag`/`settings` 顺延 `Alt+7/8`），命令面板与 `navOrder` 同步；2. 新增 `NetTerminalService`：TCP 客户端 / TCP 服务端 / UDP 三种模式，hex + ASCII 双视图，RX/TX 字节计数，行缓冲上限 2000；3. 网关新增 `/api/v1/net/open|send|close|status`；4. 前端新增网络页与 500 ms 增量拉取；5. 底栏刷新源新增「网络」项 |
| 版本号升至 V1.0.03.R v4.32 | 2026-12-16 | core/desktop csproj 的 Version / AssemblyVersion / FileVersion 改为 1.0.3 / 1.0.3.0，InformationalVersion 改为 V1.0.03.R；KestrelGatewayHost、MainForm 的注释与 fallback 同步，README 标题同步；构建输出与运行时 `/api/v1/system/status.version` 均为 V1.0.03.R |
| 下载与界面优化 v4.33 | 2026-12-22 | 1. 程序下载改接 J-Link 原生 `JLINK_DownloadFile` / `JLINK_EraseChip`；2. 新增 `DwarfDebugInfoParser`，完善 DWARF 结构体/成员解析并在符号搜索中过滤函数类符号；3. 变量/符号表格改为紧凑布局，支持表头拖拽列宽、超长内容换行；4. 主窗口默认按 75% 框体尺寸启动（`MinimumSize=810×510`）；5. 下载接口新增 `filePath` 入参并回显下载文件、字节数与段信息 |
| 工程优化 v4.34 | 2026-12-22 | 1. 新增 `tests/ArmDebugPro.Core.Tests` xUnit 单元测试工程与 `.github/workflows/ci.yml`；2. `readIntervalMs` 从 `localStorage` 迁入 `ParameterStore.watch.pollIntervalMs`，兼容旧键一次性迁移；3. 网关启动支持端口占用时回退系统空闲端口，`session.json` 临时文件原子替换；4. 变量快照按内核与地址合并相邻读取区间（`WatchReadCoalescer`，`symbols.coalesceGapBytes`，默认 64 B），`watch/timing` 暴露 `rawVariableCount`/`coalescedBatchCount`/`savedReads`；5. 新增 `WatchReadCoalescer` 并配套测试 |
| 结构重组 v4.35 | 2026-12-22 | 1. `KestrelGatewayHost` 改为 partial 类，按领域拆为 ParamProbe/FlashArtifact/Terminal/Watch/PeripheralMemory/Realtime 六个 Endpoint 文件；2. `IProbeBackend.cs` 拆为接口与模型、`JLinkProbeBackend.cs`、`JLinkBusArbiter.cs`；3. `BuildArtifactParserEngine` 拆出 `ArtifactModels.cs`、`IBuildArtifactParser.cs` 及 ELF/MAP/HEX 三个 partial 解析文件；4. 前端迁移至原生 ES Modules（`assets/modules/*.js`） |
| 安全与文档规范化 v4.36 | 2026-12-22 | 1. `session.json` 写入前收紧 NTFS ACL（仅当前用户与 SYSTEM）；2. 新增 `GatewaySecurityTests`（ReadOnly 写接口 403、Bearer 401、跨站 Origin 403、session ACL）；3. `/api/v1/system/status` 暴露合并读取统计，`watchReadEstimate()` 改按合并批次数计算周期下限；4. 规格文档按 UI/设备/API/发布记录拆分为 4 份并校准 7 处口径冲突；5. 新增 `.github/workflows/release.yml`（`v*` 标签触发测试、单文件发布并上传 GitHub Release） |
| 前端按需器件库与资源通配 v4.37 | 2026-12-22 | 1. 前端迁至 `assets/js/`：`main.js`、`gatewayClient.js`、`deviceData.js`、`svd_reg_factory.js`；2. 器件库拆为 `assets/data/catalog.json`（9 厂商 62 款）与 16 个 `assets/data/families/<id>.json`，首屏只拉目录，选中器件族后异步加载并缓存，H7R/S 解析结果保持 70 外设/814 寄存器；3. 修复模块拆分后 `mkReg` 未注入导致前端启动失败的问题；4. `ArmDebugPro.Desktop.csproj` 改为 `assets/js/**/*.js` 与 `assets/data/**/*.json` 通配内嵌，`WebAssets` 统一归一化 `%(RecursiveDir)` 反斜杠、递归创建目录并校验 `index.html` / `assets/js/main.js` 存在；5. `release.yml` 生成并上传 `ARMDebugPro.exe.sha256`；6. 新增 `ParameterStoreTests` 验证 `.armproj` 草稿可还原 `watch.pollIntervalMs`；7. `KestrelGatewayHost` 继续拆出 `Session` / `Lifecycle` / `Helpers` 三个 partial 文件，主文件收缩至 6.6 KB；8. 修正 `index.html` 标题与品牌提示仍显示 `V1.0.01.R` 的漂移，并新增 `VersionConsistencyTests` 防回归 |
| 采样安全与回归加固 v4.38 | 2026-12-22 | 1. `WatchReadCoalescer` 增加 `maxChunkBytes=4096` 上限与 512MB 内存区域边界保护，禁止跨 SRAM/外设合并读取；2. 前端 `estimateWatchBatchCount()` 同步单块上限与区域规则；3. 新增合并边界、安全门禁 `.flm` 路径拦截及端口占用动态回退测试；4. 校准 `spec-api.md` 中 `watch.pollIntervalMs` 范围（`1..5000`）与合并参数说明、重构指南测试统计 |
| 内存占用优化与 headless v4.39 | 2026-12-22 | 1. 桌面工程启用 Workstation GC、关闭 RetainVM，`runtimeconfig.template.json` 增加 `System.GC.ConserveMemory=9` 与 `HeapHardLimitPercent=20`；2. WebView2 增加离线精简参数（关闭 SmartScreen/翻译/后台联网/扩展/GPU，限制渲染进程数）与最小化挂起/恢复；3. ELF 解析改为按需流式读取（SHA/CRC 流式计算、仅读 `.symtab`/`.debug_*` 节）、支持 `symbols.dwarfParseMode=SymtabOnly` 并在 >8 MB 镜像解析后压缩 LOH；4. 前端波形改为定长 `Float32Array/Float64Array` 环形缓冲，器件族仅保留当前族缓存；5. 默认缓冲参数收敛为 `rtt.maxBufferLines=15000`、`recorder.enabled=false`、`ringBufferMinutes=5`，旧草稿带版本迁移；6. 新增 `--headless [--open-browser]` 无窗口模式（Kestrel 托管前端静态资源）；7. 测试增至 38 项，含最小 ELF 节表解析、参数默认值与旧草稿迁移回归 |
| 探针低内存连接与 WebView2 精简 v4.40 | 2026-12-23 | 1. 探针日常连接改走通用 Cortex 内核（`JLinkLowMemoryDeviceMap` 覆盖 60 款 Cortex-M 器件），避免 J-Link V9.70 选择具体型号时加载约 150 MB 器件库；实测桌面进程 Private 从 ~211 MB 降至 ~72 MB、Working Set 从 ~276 MB 降至 ~123 MB（通用内核连接约 52 MB）；2. 烧录/擦除通过精确器件引用计数会话 `EnterExactDeviceMode/ExitExactDeviceMode` 临时切回真实型号并在结束后恢复低内存连接，保证 Flash 算法正确；3. 通过 `JLINKARM_SetErrorOutHandler/SetWarnOutHandler` 接管 J-Link 错误/警告输出，避免原生模态弹窗；4. WebView2 追加 `--js-flags=--max-old-space-size=64`、`--optimize-for-size`、`--disable-component-update/--disable-sync/--disable-domain-reliability` 等参数，Private 从 ~111 MB 降至 ~108 MB、Working Set 从 ~350 MB 降至 ~293 MB；5. 测试增至 51 项，新增器件映射覆盖回归 |
| 顶栏拖动修复 v4.41 | 2026-12-23 | 1. 移除 WebView2 不生效的 `-webkit-app-region` 声明；2. 顶栏空白区域 `mousedown` 发送 `win.drag`，由宿主 `ReleaseCapture + WM_NCLBUTTONDOWN(HT_CAPTION)` 进入原生拖动，实测窗口位移与鼠标位移一致；3. 顶栏空白区域双击改为发送 `win.toggleMaximize`，按钮、胶囊、下拉框与窗口控制键保持独立点击 |
| J-Link 原生弹窗彻底抑制 v4.42 | 2026-12-23 | 修复连接/烧录失败仍弹出 `J-Link V9.70 Error` 原生模态框（`InitTarget() returned with error code -1`、`CPU_REG_Set(): Register 0 is already marked as valid.`）导致界面卡死的问题：在 `JLinkProbeBackend.OpenConnectAttemptLocked` 中于 `JLINKARM_Open()` **之前**执行 SEGGER 官方 GUI 抑制命令 `SuppressGUI 1` 与 `SuppressControlPanel`（`SuppressGUI` 必须 Open 前设置，Close 后复位，故每次 Open 前重设），使 DLL 全程不再弹出任何原生对话框，错误仅经错误回调/返回文本反馈。实测：无抑制时精确器件连接会阻塞在原生弹窗（进程挂起），抑制后精确器件切换失败在约 0.7 s 内返回错误文本、无任何弹窗、界面不再卡死 |

## 当前已知边界与后续项

1. **内置器件库按器件族建模**：未指定外部 `.svd` XML 文件时，同族芯片共用一套内置外设与基地址；指定真实 `.svd` 文件后由 `SvdDynamicLoader` 动态接管精确模型，页面与接口契约不变。
2. **Win10 窗口圆角为区域裁切兜底**：Windows 11 使用 DWM 原生抗锯齿圆角；Windows 10 或 DWM 不可用时通过 `CreateRoundRectRgn + SetWindowRgn` 按 DPI 裁切，边缘为硬裁切（无抗锯齿），最大化时恢复矩形区域。
3. **高优化级别与 Stripped 固件的 DWARF 边界**：开启 `-O2`/`-O3`/`-flto` 编译的局部变量或无内存实体的常量可能被优化至寄存器，无法通过 SWD 后台无侵入实时观测；剥离 `.debug_*` 段的 `.elf` 将自动降级至 `.symtab`/`.map` 基础符号模式，需在搜索添加浮层或变量列表中手动指定数据类型。
4. **程序下载与 `.flm` 边界**：程序下载默认调用 J-Link 原生 `JLINK_DownloadFile`，片外 QSPI/OSPI/FMC Flash 的可写性取决于当前 J-Link 器件包；第三方 `.flm` 算法目前仅支持解析/载入，自定义算法执行链路尚未接入。若原生算法不支持某片外器件，需补充 J-Link 器件包或后续接入 `.flm` 执行。
5. **硬件桥接层真机实测**：当前 UI 与外部接口契约已完成定义与仿真闭环，`JLinkBusArbiter` 对真实 `JLinkARM.dll` 的高并发 USB/SWD 吞吐、AMP CoreSight AP 切换及片外 `.flm` 下载速率需在目标硬件上完成最终压测。
6. **扩展 SVD 未内置族时仍需手工导入**：内置库仅覆盖常见通用外设；若具体型号或第三方芯片需要精确寄存器，请导入厂商 CMSIS-SVD 覆盖。

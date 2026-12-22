# ARMDebugPro — 极简单卡界面、外部接口与单文件交付规范 (规范 v4.12 · 发布版本 V1.0.01.R · 2026-12-14 修订)

> 版本体系说明：文档沿用 v4.12 规格编号（历史章节与附录 A 的 v4.12~v4.18 均为规格迭代记录），对外发布版本统一为 **V1.0.01.R**；程序集 `Version=1.0.1`、`FileVersion=1.0.1.0`、`InformationalVersion=V1.0.01.R`，窗口标题、页面 `<title>`、`/api/v1/system/status` 的 `version` 字段与 exe 文件属性均取该值。

* **产品名称**：ARMDebugPro
* **支持探针与芯片**：SEGGER J-Link 全系列探针（支持自定义 J-Link DLL 目录）；内置 **9 家厂商 / 62 款**目标芯片选型库（STMicroelectronics、GigaDevice、NXP、Nordic、Microchip、Texas Instruments、Renesas、Infineon、Silicon Labs），**按当前芯片型号自动匹配器件族**（`16 个器件族 / 292 组外设 / 3746 个寄存器模板`）提供外设与寄存器描述，并支持 **多格式编译产物解析（`.elf`/`.axf`/`.out` 含 DWARF v2~v5、`.map`、`.hex`/`.srec`/`.bin`）**、**从编译产物毫秒级搜索并添加监控变量（含结构体/位域/数组切片展开）**、**硬件寄存器全库检索（外设折叠下拉 + `Ctrl+K`）**、**外部标准 CMSIS-SVD 动态解析**、**原始内存安全读写**、**片内/片外 Flash 编程算法（FLM）** 与 **AMP 双核 / 多探针会话扩展**
* **核心架构**：`ARMDebugPro.Core` 无头守护进程（含 `IProbeBackend` 硬件/仿真双模抽象、`BuildArtifactParserEngine` 多格式编译产物解析与符号检索引擎、`SvdDynamicLoader` 与 `FlashProgrammerEngine`）+ WinForms (`net10.0-windows`) 无边框轻量桌面外壳 + WebView2 离线 Web UI + 单通道 J-Link 时间片总线仲裁器 + 端侧 `<2ms` 硬件保护规则引擎
* **全量开放能力**：所有界面下拉控件与运行参数均映射至 `ParameterStore` 支持外部原子配置与自动会话恢复；所有硬件、编译产物符号与调试数据均通过 REST API / WebSocket（含带流控序号的高频二进制帧子协议）/ MCP 实时读取与订阅
* **视觉体系**：Light Modern（Tailwind `Slate + Blue` 浅色工程风、幽灵浅底胶囊、圆角梯度 token 化、等宽数字防抖）
* **界面核心约束**：
  1. **单行融合顶栏与三胶囊**：将系统标题栏与全局控制栏合并为同一条 **`40px`** 高的自定义标题栏，左侧集成 `[≡]`（侧栏折叠 `Ctrl+B`）与紧凑品牌徽标 `AD`，中部仅保留 `[STM32H743_Motor ▾]`、`[🔌 J-Link · SWD 4MHz ▾]`（内置硬件复位）、`[🟢 ⏹ 停止 ▾]`（AMP 双核模式下追加核心选择徽标），右侧集成 `[🔍 Ctrl K]`、时钟与系统窗口控制按钮 `[_][□][×]`（安全门禁与网关配置收纳至 `🛠️ 全局设置` 与 `Ctrl+K`）。
  2. **子界面严格单卡片**：工作区有且仅有**一张纯白圆角主卡片（`10px` 圆角）**，彻底取消变量波形的左右/上下分屏双卡片与外设寄存的左右双栏卡片。
  3. **功能全下拉化**：所有视图模式、子模块切换、过滤条件与批量操作均通过顶部统一工具条的圆角下拉框选择。
  4. **无外框主窗体**：WebView2 客户区四边贴边，不在外层再包一层灰底圆角卡片，杜绝"大框套小框"；窗口圆角只使用系统原生能力（详见 1.3）。
  5. **芯片、编译产物与寄存器/Flash 算法联动**：目标芯片在「选择目标芯片」弹框中切换或加载自定义 `.svd` 后，`probe.device`、`symbols.svdPath`、默认片内 Flash 分区及允许的算法 RAM 边界、外设寄存的外设/寄存器表、全局设置页「当前外设」枚举值同步重建；加载或热重载 `.elf`/`.axf`/`.out`/`.map`/`.hex` 编译产物后，变量波形符号搜索索引与已监控地址、`_SEGGER_RTT` 控制块地址、内存查看段/符号预设、程序下载 `PT_LOAD` 地址段路由与故障诊断源码行号索引自动联动更新（详见 2.4 / 3.2~3.6 / 6 / 7.1）。
* **最终交付产物**：Windows 单一独立可执行文件 **`ARMDebugPro.exe`**（`net10.0-windows` / `win-x64` 自包含单文件，双击即用、零外网依赖）。

---

## 第一部分：视觉设计与主窗体架构 (UI/UX Specification v4.12)

### 1. 视觉设计与全组件圆角规范 (Design System)

#### 1.1 色彩规范 (Color Palette)

采用“导航亮白常驻 + 工作区冷灰托底 + 唯一主卡片纯白聚焦”的三层空间深度体系：

| 语义角色 | 色值 (Hex) | Tailwind 参考 | 应用场景 |
| :--- | :--- | :--- | :--- |
| **侧边栏/顶栏底色** | `#FFFFFF` | `white` | 左侧导航栏、顶部单行融合控制条背景、冷启动窗体预渲染底色 |
| **工作区主画布底色** | `#F1F5F9` | `slate-100` | 右侧子界面底层背景、顶栏幽灵胶囊默认底色 |
| **子界面主卡片底色** | `#FFFFFF` | `white` | 每个子界面唯一的圆角主容器、配置抽屉浮层、符号搜索弹层与 `Ctrl+K` 命令面板背景 |
| **二级表头/工具条底色** | `#F8FAFC` | `slate-50` | 卡片内部工具条、表格表头、隔行斑马纹、下拉控件底色 |
| **分割线/卡片描边** | `#E2E8F0` | `slate-200` | `1px` 细边框、卡片与侧栏功能域分割线、幽灵胶囊悬停态底色 |
| **品牌主色 (Primary)** | `#2563EB` | `blue-600` | 主操作按钮、品牌徽标 `AD` 底色、聚焦边框、菜单左侧 `2px` 实线指示条、波形主曲线、烧录进度条 |
| **主色悬停态** | `#1D4ED8` | `blue-700` | 主按钮 Hover、选中菜单文字 |
| **选中高亮浅底** | `#EFF6FF` | `blue-50` | 左侧菜单当前激活项背景、寄存器/内存基准快照差异高亮底色 |
| **表格选中行底色** | `#DBEAFE` | `blue-100` | 表格选中行背景（搭配 `#1E3A8A` 深蓝文字） |
| **主文本 (Primary Text)** | `#0F172A` | `slate-900` | 卡片区块标题、核心数值、正文 |
| **次级文本 (Secondary Text)** | `#475569` | `slate-600` | 表单标签、列标题、次要说明 |
| **弱化/占位文本 (Muted)** | `#94A3B8` | `slate-400` | 输入框 Placeholder、禁用态、已移除/已优化符号灰显 |
| **成功 / 已连接 / 运行中** | `#059669` | `emerald-600` | 硬件已连接状态灯、内核运行状态点、Flash 烧录校验与产物解析就绪提示 |
| **警告 / 已停止 / 负载预警** | `#D97706` | `amber-600` | 内核已停止状态点、数值变化闪烁（配 `#FEF3C7` 浅底）、SWD 负载 `>75%` 预警、XIP 未映射守卫、无 DWARF 降级提示 |
| **错误 / 断开 / 安全拦截** | `#DC2626` | `red-600` | 断开连接状态点、窗口关闭按钮悬停底色、HardFault 触发、Flash 校验失败、端侧规则急停触发、产物解析失败与越界拦截 |

#### 1.2 字体与高频数值防抖排版 (Typography & Tabular Numerals)

* **界面常规字体**：`Microsoft YaHei UI`（英文及数字回退 `Segoe UI`）
  * **卡片内分区标题**：`11pt` / `SemiBold`（`#0F172A`）
  * **左侧导航菜单**：`10pt` / `Medium`（选中态 `SemiBold`）
  * **正文与表格内容**：`9.5pt` / `Regular`
  * **徽标与辅助提示**：`8.5pt` / `Regular`
* **工程等宽字体**：`JetBrains Mono`（备用 `Cascadia Code` / `Consolas`）
  * 适用于内存地址（`0x200001A4` / `0x90000000`）、ELF 段起止地址（VMA/LMA）、符号路径与位域偏移（`+0x14`, `[bit 3:3]`）、Hex 内存转储列、寄存器十六进制值（`0x00004800`）、RTT 终端日志、位域编号（`[31:0]`）、时间戳、J-Link 读取周期、实时采样率、SWD 负载率及参数路径键（如 `probe.dllDir`、`symbols.elfPath`、`symbols.mapPath`、`flash.external.algoFlmPath`）。
  * **高频刷新防抖硬约束**：所有动态刷新的数字指标（如 `[⚡ 496 Hz · 28% ▾]`、变量实时值、内存差分字节、烧录速率 `142 KB/s`）必须强制启用等宽数字对齐（`tabular-nums`）并锁定固定最小宽度与右对齐，严禁因位数变化引发布局横向抖动。

#### 1.3 圆角梯度、阴影梯度与无边框窗体降噪准则

* **圆角梯度 token（`assets/theme.css` `:root`，同一层级严禁出现两种半径）**：

| Token | 取值 | 应用对象 |
| :--- | :--- | :--- |
| `--r-1` | `4px` | 标签 `.tag`、键帽 `.kbd`、AMP 核心徽标、符号来源角标（`[DWARF]`/`[SYM]`/`[MAP]`）、Hex 字节高亮块 |
| `--r-2` | `7px` | 下拉框/按钮/输入框/搜索框 `.ctl` `.btn` `.input` `.ctl-search`、品牌徽标 `AD`、侧栏导航项 `.navi`、菜单项 `.mi`、折叠态 Tooltip |
| `--r-3` | `10px` | 子界面主卡片、下拉浮层 `.menu`、符号搜索添加浮层、`Toast` |
| `--r-4` | `12px` | 模态对话框 `.dlg`、`Ctrl+K` 命令面板 `#palette` |
| `--r-full` | `9999px` | 状态圆点、计数徽标、幽灵胶囊、图例胶囊 |

* **阴影梯度**：`--shadow-1`（卡片微投影 `0 1px 2px`）、`--shadow-2`（下拉浮层与 Tooltip）、`--shadow-3`（对话框/命令面板）；主按钮额外带 `0 1px 2px rgba(37,99,235,.28)` 提亮投影，形成"主按钮 > 次按钮 > 面板"的三级层级。
* **无边框窗体与系统圆角策略**：
  * `MainForm` 隐藏原生系统标题栏（通过 `WM_NCCALCSIZE` 去除顶部非客户区，保留 `WS_THICKFRAME` 支持四边鼠标拖拽缩放与 Windows 11 窗口贴靠布局 Snap Layouts）。
  * 窗口圆角仅使用系统原生能力：`DwmSetWindowAttribute(DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND)`（Windows 11 下 DWM 抗锯齿裁剪；Windows 10 保持系统默认直角，不做 `SetWindowRgn` 硬裁）。
  * `MainForm` 构造函数早期立即将原生窗体背景色设为 `#F1F5F9` 并预设主卡片纯白占位底色，消除 WebView2 首次初始化解压期间的默认系统灰框闪烁。
* **无外框主窗体**：WebView2 客户区四边贴边；页面根节点不再包裹 `p-2` 灰底与外层圆角卡片，层级只保留「工作区底色 `#F1F5F9`」→「主卡片 `#FFFFFF`」两级，从结构上消除"大框套小框"。
* **幽灵胶囊降噪**：顶栏控件默认不绘制 `1px` 实线边框，采用 `#F1F5F9` 浅灰圆角底色区分（Hover 态转为 `#E2E8F0`）；控件内部图标与文字间距固定 `6px`，禁用 `·`、`|`、`/` 等冗余文本分隔符。

---

### 2. 全局极简主窗体与单行融合顶栏架构 (Master Shell)

主窗体默认尺寸 **1440 × 900**（最小支持 `1080 × 680`），采用**「单行融合顶栏 + 无外框客户区」**结构：将系统标题栏与全局三胶囊控制栏合并为同一条 **`40px`** 高的自定义标题栏（左侧集成折叠按钮与紧凑品牌徽标，中部放置核心三胶囊，右侧集成命令入口、时钟与系统窗口控制按钮 `[_][□][×]`），下方由左侧三段式可折叠导航栏（展开 `200px` / 折叠 `56px`）与右侧**唯一纯白圆角主卡片**工作区构成，有效工作区面积提升至 **`> 92%`**：

```text
+------------------------------------------------------------------------------------------------------+
| [≡] AD │ [STM32H743_Motor ▾] [🔌 J-Link · SWD 4MHz ▾] [🟢 ⏹ 停止 ▾]  [🔍 Ctrl K] [08:32:47] [_][□][×] |
+---------+--------------------------------------------------------------------------------------------+
| 💻 终端 |  +---------------------------------------------------------------------------------------+  |
| 📈 变量 |  | [功能视图下拉 ▾]  [二级筛选/模式下拉 ▾]  [🔍 搜索/筛选...]            | [⚡ 496Hz·28% ▾] |  |
| ⚙️ 寄存 |  +---------------------------------------------------------------------------------------+  |
| --------|  |                                                                                       |  |
| 🧠 内存 |  |                  工作区唯一纯白圆角主卡片 (Single Card, 100% 完整展示)                |  |
| 📦 下载 |  |                  (无左右分屏、无上下分割卡片，所有子功能通过上方下拉框切换)              |  |
|         |  |                                                                                       |  |
| --------|  +---------------------------------------------------------------------------------------+  |
| 🩺 诊断 |  | 采样 496 Hz · SWD 负载 28% · 内核 运行中 · 最后更新 08:32:47.118   [演示数据] 127.0.0.1:5080 |  |
| 🛠️ 设置 |  +---------------------------------------------------------------------------------------+  |
+---------+--------------------------------------------------------------------------------------------+
```

> 说明：客户区内**没有**任何外层留白/描边/圆角卡片，卡片即工作区；页脚状态条位于主卡片内部最下方（`28px`），终端日志视图的发送条位于状态条之上。

#### 2.1 顶部单行融合控制栏 (`TopHeaderBar`, 高度 `40px`)

| 顶栏控件 | 职责定位 | 点击 / 展开下拉交互 | 绑定参数键 (`ParameterStore`) |
| :--- | :--- | :--- | :--- |
| **`[≡] AD`** | 侧栏折叠与紧凑品牌徽标 | `[≡]` 单击切换左侧导航展开（`200px`）/ 折叠（`56px`），悬停提示 `折叠/展开导航栏 (Ctrl+B)`；紧邻放置 `22×22px` 品牌主色圆角徽标 `AD`（悬停 Tooltip 显示 `ARMDebugPro V1.0.01.R · ARM 调试上位机`），右侧接 `1px` 分割线 | `ui.sidebarCollapsed` |
| **`[STM32H743_Motor ▾]`** | **工程与编译产物管理** | 展开圆角菜单：顶部紧凑展示当前编译产物摘要（工具链标识如 `GCC 13.2 · DWARF v4`、Flash/RAM 静态占用率与解析状态）；操作项包含：`📂 加载编译产物 (.elf/.axf/.out/.map/.hex/.srec/.bin)`、`🔄 重新解析符号与段表`、`📊 查看固件段分布与符号摘要`（弹出单层模态摘要框）、`📄 编辑 .elf/.map/.svd 路径`（跳转至设置页）、`📥 导入/导出 .armproj 工程`；支持直接将编译产物文件拖拽至顶栏胶囊快速加载 | `probe.projectPath`、`symbols.elfPath`、`symbols.mapPath`、`symbols.svdPath` |
| **`[🔌 J-Link · SWD 4MHz ▾]`** | **探针硬件配置与复位** | 展开 `280px` 圆角浮层：枚举多探针 SN、切换 `SWD`/`JTAG`、调整时钟速率（`1..50 MHz`）、复位方式（`Normal`/`ConnectUnderReset`/`CoreReset`）、目标板供电、AMP 目标内核索引（单核芯片默认隐藏）与 DLL 目录快捷入口（跳转至 `全局设置 → 探针与总线仲裁`）；「目标芯片」点击打开仿 J-Flash 的**选型弹框**（见 2.4）；浮层底部提供 **`[↻ 硬件复位]`** 快捷动作按钮，支持按当前复位方式一键复位目标芯片；未检测到探针时自动转为琥珀色 `[⚠️ 未检测到 J-Link ▾]` | `probe.serialNumber`、`probe.dllDir`、`probe.interface`、`probe.speedKhz`、`probe.device`、`probe.coreIndex`、`probe.resetMode`、`probe.targetPower` |
| **`[🟢 ⏹ 停止 ▾]`** | **内核动作裂变按钮**（锁定 `96px` 定宽；AMP 多核激活时自动延展为 `[🟢 C0 · ⏹ 停止 ▾]`） | **左侧主区单击**直接停止/运行内核（运行中 `🟢 ⏹ 停止` / 已停止时 `🟡 ▶ 运行` / 断开时 `🔴 🔌 连接`）；**右侧 `▾`** 收纳 `↻ 复位并运行`、`🔄 复位下重连`、`🔌 断开探针`；当 `probe.ampSyncHalt=true` 时停止与运行指令自动同步广播至所有已连接从核 | `probe.resetMode`、`probe.autoConnect`、`probe.ampSyncHalt` |
| **`[🔍 Ctrl K]` `[08:32:47]` `[_][□][×]`** | **全局命令、时钟与窗口控制** | 右侧保留精简 `[🔍 Ctrl K]` 快捷命令按钮与等宽时钟；最右侧紧贴 `36×40px` 无边框窗口控制按钮组 `[_]`（最小化）、`[□]`（最大化/还原切换）、`[×]`（关闭，悬停转为 `#DC2626` 红色背景配纯白图标） | — |

* **窗口拖拽与双击行为**：顶栏空白区域声明 CSS `-webkit-app-region: drag`，支持单指按住拖动窗体及双击最大化/还原；所有胶囊、下拉框、按钮及窗口控制键均声明 `-webkit-app-region: no-drag`，并通过 `window.chrome.webview.postMessage` 桥接 `MainForm` 窗体动作。
* **J-Link 展开浮层细节**：连接状态下调整 `SWD 时钟速率` 立即动态生效；点击浮层底部 **`[↻ 硬件复位]`** 立即执行目标板复位；若修改 `探针 SN`、`J-Link DLL 目录`、`SWD/JTAG 接口`、`目标芯片型号` 或 `目标内核索引`，浮层底部自动显示琥珀提示条 `[需重新连接探针以应用更改 ↻]`。
* **安全网关与门禁入口收纳**：原顶栏 `[🤖 只读 ▾]` 能力完整保留，收纳至左侧导航底部 `🛠️ 全局设置` 首屏“外部网关与安全门禁”表单及全局 `Ctrl + K` 命令面板中。

#### 2.2 全局快捷命令面板 (`Ctrl + K`)

按下 `Ctrl + K` 在窗体中上方弹出圆角命令面板（`560px` 宽），支持拼音首字母或关键字模糊检索所有主视图、下拉选项、编译产物符号、**全部硬件寄存器**与硬件动作（如输入 `+ g_motor` 直接在命令面板搜索 ELF/MAP 符号并一键加入变量波形监控、输入 `elf` / `axf` / `map` / `hex` 加载或重载编译产物、输入 `sections` 查看固件 Flash/RAM 段分布、输入 `mem` / `0x90000000` 跳转内存查看、输入 `flash` / `download` 跳转程序下载或执行烧录、输入 `dll` 跳转 J-Link DLL 目录设置、输入 `tim1` / `dma1.s0cr` / `0x40020000` 跳转外设或寄存器、输入 `stop` / `halt` 停止内核、输入 `reset` 硬件复位目标芯片、输入 `10m` 切换 SWD 速率为 `10MHz`、输入 `allowlist` 切换安全模式），兼顾界面极简与键盘流高频效率。

* **结果分组**：面板内结果分为 `命令 / 页面` 与 `硬件寄存器` 两段；寄存器段逐行列出 `外设.寄存器` + 访问属性角标 + 计算地址（如 `DMA1.S0CR  RW  0x40020010`），命中超过 `20` 条时仅列前 `20` 条并提示 `仅列前 20 个`，引导继续输入缩小范围。
* **寄存器直达**：点击结果或按 `Enter` 选中首条 → 关闭面板、切至「外设寄存」页、自动展开所属外设分组并直接进入该寄存器位域视图（`toast` 回显 `已定位 DMA1.S0CR · 0x40020010`）；匹配规则与 §3.3 下拉搜索一致（忽略大小写与 `0x` 前缀，`0x40020000` / `dma1.s0cr` / `usart1.tdr` 均可命中）。
* **键盘与安全**：`Esc` 关闭面板，`Enter` 立即执行首条结果；输入框内容经 HTML 转义后再回填，避免特殊字符破坏面板结构。

#### 2.3 左侧极简导航栏 (`LeftSidebar`, 展开 `200px` / 折叠 `56px`)

严格遵循“高频实时观测 → 静态存储与烧录 → 底部诊断与配置”的三段式信息架构，全量菜单采用统一四字短语命名，并通过 `1px` 细分割线划分功能域，兼顾展开态扫描效率与 `56px` 折叠态盲操辨识度：

1. **实时观测域（高频监控）**
   * `💻 终端日志` (`rtt`) — 右侧支持实时流量呼吸绿点或红色 `ERROR` 计数徽标（快捷键 `Alt+1`）
   * `📈 变量波形` (`watch`) — 右侧支持当前活跃监控变量数徽标（快捷键 `Alt+2`）
   * `⚙️ 外设寄存` (`svd`) — 右侧支持星标置顶外设数徽标（快捷键 `Alt+3`）
2. **存储与烧录域（低频干预，保持「内存查看在上、程序下载在下」顺序）**
   * `🧠 内存查看` (`memory`) — 独立单卡片原始内存 Hex/ASCII 检视与修改工作台（快捷键 `Alt+4`）
   * `📦 程序下载` (`flash`) — 独立单卡片片内 Flash 与片外 QSPI/OSPI/FMC Flash 烧录工作台（快捷键 `Alt+5`）
3. **底部固定域（诊断与全局配置，锚定侧栏底部分割线下方）**
   * `🩺 故障诊断` (`diag`) — 合并芯片故障诊断、端侧 `<2ms` 保护规则与系统/Skill 审计日志（快捷键 `Alt+6`）
   * `🛠️ 全局设置` (`settings`) — 集中管理外部网关与安全门禁、探针与 DLL 目录、编译产物与符号解析（`.elf`/`.axf`/`.out`/`.map`）及各模块默认参数（快捷键 `Alt+7`）

* **折叠态 (`56px`) 与交互增强规范**：
  * **矢量图标与原生 Tooltip**：折叠状态下菜单项居中渲染 `18px` 线性矢量图标（避免跨系统字体渲染尺寸漂移，确保 Win10/Win11 像素级锐利对齐）；鼠标悬停 `200ms` 弹出暗色圆角 Tooltip（显示完整四字名称 + 快捷键提示，如 `终端日志 · Alt+1`）。
  * **全局快捷跳转 (`Alt + 1..7` / `Ctrl + B`)**：按菜单自上而下顺序绑定 `Alt + 1` 至 `Alt + 7` 快捷键，支持单手脱离鼠标在七大主视图间瞬时切换；`Ctrl + B` 随时切换侧边栏展开/折叠状态。
  * **状态徽标优先级收敛**：左侧菜单单项同一时刻最多展示 `1` 个状态徽标（异常红点 `>` 活跃计数 `>` 流量呼吸灯），防止侧边栏产生视觉干扰。

#### 2.4 目标芯片选择弹框 (`DeviceSelectDialog`，仿 J-Flash)

**入口**：顶栏 `[🔌 J-Link ▾]` 浮层 →「目标芯片」按钮；或 `Ctrl + K` →「选择目标芯片（J-Flash 风格）」。

**结构**（`680px` 宽 / `12px` 圆角 / **分节式**布局，不再使用老式 groupbox 压线）：

| 区域 | 内容与规格 |
| :--- | :--- |
| 标题栏 `46px` | 芯片图标 + `选择目标芯片 · Select Target Device` + 关闭按钮（Hover 变主文本色） |
| 分节 1 · 目标接口与速率 | `目标接口 SWD/JTAG` 下拉 + `速率` 数字输入（`kHz`，写入时钳制 `1..50000`），右侧弱化提示 `J-Link: 1 kHz … 50 MHz` |
| 分节 2 · 器件 | 左：厂商列表（`176px`，`全部厂商` 置顶并显示总数，其余按名称 A→Z，每项右侧显示该厂商型号数）；右：过滤框（匹配 **厂商/型号/内核**，如 `nrf`、`M33`、`NXP`）+ 器件表（列：器件型号 / 内核 / Flash / SRAM），表头 `#F8FAFC` 吸附、行高 `32px`、选中行 `#DBEAFE` |
| 底栏 | 左：已选摘要 `已选 <型号> · <内核> · Flash … · SRAM …`；右：`确定`（主按钮）/ `取消` |

**交互与数据契约**：

* 打开时按当前 `probe.device` 预选厂商并把选中行滚动到视野中央（`scrollIntoView{block:'center'}`）。
* 单击行选中、**双击直接确定**、`Enter` 确定、`Esc` 或点击遮罩关闭。
* `确定` 后写回 `probe.device` / `probe.interface` / `probe.speedKhz`，并触发 `applyDeviceProfile()`：重建外设与寄存器表、同步默认片内 Flash 分区及 SRAM 算法安全边界、刷新 `symbols.svdPath`、若正停留在外设寄存或程序下载页则按需重建（见 3.3 / 3.5 / 7.1）。
* 器件库规模：**62 款 / 9 家厂商 / 16 器件族（292 组外设 / 3746 个寄存器模板）**；选定型号即按型号解析器件族（如 `STM32L051K8` → `stm32f0`、`STM32G431CB` → `stm32g4`），见 7.1 器件族映射表。

---

### 3. 七大子界面“严格单卡片 + 全下拉切换”规范

所有子界面禁止任何形式的左右双栏或上下分屏卡片；同一时刻主卡片内仅呈现**单一完整聚焦视图**，通过工具条首个主下拉框在各子功能间毫秒级切换（切页保持后台数据与状态不断流），所有工具条右侧均配备统一定宽遥测胶囊 **`[⚡ 496 Hz · 28% ▾]`**。

#### 3.1 子界面一：终端日志 (`PageRttView`)

* **主卡片唯一内容**：100% 面积全高度虚拟化日志主视口（默认 `100,000` 行环形缓冲、60fps 滚动与 `_SEGGER_RTT` 控制块自动重寻址）。当加载 `.elf`/`.axf`/`.out`/`.map` 且 `symbols.autoLocateRttFromElf=true` 时，优先直接从符号表提取 `_SEGGER_RTT` 精确地址，跳过全片 SRAM 盲扫。
* **顶部工具栏下拉框 (`40px`, `#F8FAFC`)**：
  1. **`[通道: Ch0 Terminal ▾]`**：切换 RTT 上行通道（有新数据的通道带呼吸绿点）。
  2. **`[级别: 全部 ▾]`**：多选勾选 `ALL` / `INFO` / `WARN` / `ERROR`。
  3. **`[视图与操作 ▾]`**：收纳 `[✓] 显示毫秒时间戳`、`[✓] 自动滚屏`、`[✓] 划词自动暂停`、`📥 导出 .log`、`⏹ 停止刷新`、`🗑️ 清空日志`。
  4. **`[🔍 过滤日志... 3/128]`**（内置正则 `.*` 与上下跳转）+ 右侧遥测胶囊 **`[⚡ 496 Hz · 28% ▾]`**。
* **底部单行指令发送条 (`40px`, `#F8FAFC`)**：
  * `[⚡ 快捷宏 ▾]`（内置常用指令与最多 `2` 个可钉选高频宏胶囊）+ `[ASCII ▾]`（`ASCII` / `ASCII+\r\n` / `HEX`）+ 命令输入框（支持 `↑/↓` 历史）+ `[发送 ↵]`。

#### 3.2 子界面二：变量波形 (`PageWatchView`)

彻底取消原有的左右/上下分屏双卡片，通过工具栏首个主下拉框切换全屏单视图，并在工具栏内嵌统一的**编译符号搜索与添加浮层 (`SymbolSearchPopover`)**：

* **顶部工具栏下拉框 (`40px`, `#F8FAFC`)**：
  1. **`[视图: 实时示波器波形 ▾]`**（核心模式切换下拉框）：
     * **`实时示波器波形`**：主卡片 100% 面积展示高清多通道波形画布（顶部嵌入紧凑通道图例胶囊，点击图例开关曲线显示；支持十字测量游标读取真实工程值与触发对齐；当二进制帧检测到 `DroppedSamples > 0` 时，在对应时间轴位置绘制琥珀色垂直虚线断流标记与悬浮提示）。
     * **`监控变量列表`**：主卡片 100% 面积展示变量表格（波形色块、可展开的 DWARF 符号树如 `g_motor.foc.id_ref` / `g_pid[0].kp`、来源角标 `[DWARF]`/`[SYM]`/`[MAP]`、AMP 所属内核角标 `[C0]`/`[C1]` 与 Skill 权限 `🔒/👁️/✏️`、等宽地址、精确类型与位域信息、枚举语义或实时数值双击写入及 `300ms` 琥珀变化闪烁、显示格式下拉 `Dec/Hex/Bin/Enum/ax+b`）。
     * **`.armrec 离线回放`**：主卡片加载离线黑匣子时间轴与历史多通道波形回放。
  2. **`[🔍 搜索并添加符号...]`（点击或按 `/` 展开 `580px` 圆角浮层 `SymbolSearchPopover`）**：
     * **多维实时检索栏**：支持按**变量名模糊匹配**（支持驼峰首字母如 `gmfr` 匹配 `g_motor_foc_ref`）、**精确成员路径**（如 `g_motor.foc.id_ref`）、**十六进制地址**（如 `0x200001`）及**源文件/模块名**（如 `foc_loop.c`）即时检索（`< 15 ms` 返回）；若尚未加载编译产物，浮层内直接提供 `[📂 浏览并加载 .elf/.axf/.out/.map]` 快捷按钮。
     * **顶部轻量过滤胶囊**：支持按来源筛选（`[全部]` / `[DWARF]` / `[SYM]` / `[MAP]`）、按作用域筛选（`[全局/静态变量]` / `[仅可写 RAM]`）及 AMP 多核切换（`[Core 0]` / `[Core 1]`）。
     * **DWARF 复合类型树状惰性展开**：
       * 结构体/联合体/类支持点击行首 `▸` 逐级展开内部成员，每行显示成员名、数据类型、相对偏移（如 `+0x0C`）与绝对运行地址；
       * 位域成员额外标注位偏移与位宽（如 `flags.ovp [bit 3:3]`），勾选后由后端自动按掩码位移提取实时值；
       * 数组变量支持点击展开前 `16` 项，或直接在行内输入切片范围（如 `[0..7]` / `[10,12,15]`）一键批量勾选子元素，避免大型 DMA 缓冲区刷屏。
     * **无 DWARF / `.map` 符号行内定型**：对于来自 Stripped ELF（`[SYM]`）或 `.map` 文件的符号，勾选后行内即时展开紧凑数据类型下拉（默认按字节大小自动推断：`1B→u8`、`2B→u16`、`4B→u32/f32`、`8B→u64/f64`，支持手动切换 `u8/i8/u16/i16/u32/i32/u64/i64/f32/f64`）。
     * **防误加守卫与批量确认**：自动灰显并禁用无法通过 SWD 后台实时读取的符号（如被 `-O2/-O3` 优化至寄存器的 `[已优化]` 符号）；已在监控表中的符号标注 `[已在监控]`；浮层底栏提供 `[✓] 添加后自动开启波形绘图` 与 **`[+ 添加已选 (N)]`** 主按钮（支持键盘 `↑/↓` 导航、`Space` 勾选、`Enter` 立即添加、`Esc` 关闭）。
  3. **`[触发与图表 ▾]`**（示波器模式下显示）：设置 `自由运行 / 上升沿 / 下降沿 / 阈值捕获`（选中触发时动态展开触发变量与阈值输入框，含 `20%` 预触发缓冲）、`自动缩放 Y 轴`、`十字游标`、`导出波形 CSV`。
  4. **`[批量与权限 ▾]`**（变量列表模式下显示）：`导出监控列表 (.json)`、`全部设为 Skill 只读`、`全部禁止 Skill 写入`、`清空全部变量`。
  5. 右侧遥测胶囊 **`[⚡ 200 Hz · 32% ▾]`**。

#### 3.3 子界面三：外设寄存 (`PageSvdView`)

彻底取消原有的左外设树、中寄存器表、右位域修改器多栏/双栏卡片，改为单卡片两级视图切换：

**外设与寄存器表由当前目标芯片或外置 `.svd` 文件决定**：
* **内建器件族解析（按当前芯片型号）**：页面创建与每次切换芯片时，由 `resolveDeviceProfile(probe.device)` 解析出 `{ family, svd, peripherals, matched }`，从内置族模板实例化外设清单（名称、基地址、时钟门控态、寄存器序列与 SVD 位域枚举）。器件族覆盖 `stm32h7` / `stm32h5` / `stm32g4` / `stm32f0(F0·G0·L0)` / `stm32f4(F4·F7·L4)` / `stm32f1` / `gd32` / `nrf` / `lpc` / `kinetis` / `imxrt` / `sam` / `ti` / `renesas` / `infineon` / `silabs`；解析顺序为「型号正则 → 选型库内核兜底（M0+ → F0 命名体系）→ 回退 H7 模板」，`matched=false` 时页脚显式提示可导入厂商 `.svd`。
* **换芯片即换寄存器表**：切换目标芯片会重建 `peripherals`、重置选中项与折叠态，并同步「外设寄存」页脚（`SVD · 器件族 · 器件 · 外设数/寄存器数`）、`Ctrl+K` 硬件寄存器检索索引与寄存器下拉；不同芯片族命名互不串味（如 `STM32L051K8` 搜不到 `CRL`/`DMAMUX1`，`STM32G431CB` 才有 `DMAMUX1`/`DMA1.CSELR`）。
* **外部 `.svd` 动态解析与缓存管线 (`SvdDynamicLoader`)**：当 `symbols.svdPath` 指向本地真实 CMSIS-SVD `.svd` XML 文件时，`ARMDebugPro.Core` 自动解析其 `<peripheral>`、`<register>`、`<field>` 与 `<enumeratedValues>` 节点，编译为轻量二进制/JSON 索引缓存（按文件 SHA-256 存入 `%LOCALAPPDATA%\ARMDebugPro\svd-cache\`），**无缝覆盖内置器件族模板**，彻底支持冷门芯片与封装级精确差异。
* **重建流水线**：切换芯片或加载新 `.svd` 后执行固定流水线：外设表原地重建 → 选中外设/寄存器、基准快照、对比模式归零 → 若本页正打开则整页重建（`reloadPage('svd')`）→ 全局设置页「当前外设」枚举值同步更新；后台仿真读数按寄存器名（`CNT/TC/COUNT/TAR`、`SR/INTF/IF/RIS`）自适应跳变，不依赖 STM32 专有命名。

* **顶部工具栏下拉框 (`40px`, `#F8FAFC`)**：
  1. **`[★ TIM1 (0x40010000) ▾]` 外设选择下拉 (`#svdRegPicker`)**：只作为**外设选择器**——浮层仅列出当前芯片的外设（`★ + 外设名 + (基址) + 寄存器数`），**寄存器子项全部隐藏**，选定外设后回到该外设的寄存器表再去选具体寄存器：
     * **仅列外设**：`14` 个外设一屏可见（`max-height: 430px`），选中项高亮；不再出现 `CR1/SR/CNT…` 等子行，也不再有 `▸/▾` 折叠与 `state.svdRegExpanded` 折叠状态。
     * **搜索定位外设**：浮层顶部常驻 `🔎 搜索 外设 / 寄存器 / 地址` 输入框（打开即聚焦），输入 `外设名`、`基址`、`寄存器名`、`外设.寄存器` 或 `计算地址 = 基址 + 偏移` 均可命中其所属外设（归一化忽略大小写与 `0x` 前缀），计数显示 `命中 N 个外设`，无命中显示 `没有匹配「xxx」的外设`。
     * **键盘流**：`Enter` 选中首个外设并关闭浮层、切到该外设寄存器表；`Esc` 有字先清空关键字、再按一次关闭；选中后按钮回显 `★ GPIOA (0x58020000)`。
     * **命名随族**：不同器件族命名与基地址随之不同（如 GD32 为 `TIMER0 / CTL0`、nRF 为 `GPIO0 / OUTSET`、LPC 为 `CTIMER0 / TCR`、Kinetis 为 `FTM0 / SC`）。
     * **注**：寄存器级直达请用 `Ctrl+K`（命中后进入位域视图）；原「变量波形」工具条中的 `[🧩 收集寄存器]` 浮层入口已移除。
  2. **`[寄存器组: 外设寄存器 (SVD) ▾]`**（`#svdGroupSel`）：在 `外设寄存器 (SVD)` 与 `ARM 通用寄存器` 两组间切换；切至内核组时工具条追加 `[🔄 刷新寄存器]` 与读写说明（`可读可写 · 写入需先 Halt`，内核运行中禁用读取并提示先 `Halt`）。
  3. 右侧遥测胶囊 **`[⚡ 目标读取]`**。
* **寄存器读写能力（v4.16）**：本页所有寄存器（内核 `R0-R15/xPSR/MSP/PSP` 与 SVD 外设寄存器）**均提供读取与写入两条通道**——「所有参数都有设置接口、所有数据都有读取接口」：
  * **读取**：`GET /api/v1/registers/read?address=0x58020000&width=4`（任意内存映射寄存器，`width` 支持 1/2/4 字节）、`GET /api/v1/svd/registers/read?peripheral=TIM1&register=CR1`（SVD 语义定位）、`POST /api/v1/registers/batch/read`（一次 HTTP 批量读多个寄存器）。
  * **写入**：`POST /api/v1/registers/write {address,value,width,mask?,verify?}`（`mask` 走读-改-写，只改目标位；默认 `verify=true` 回读校验）、`POST /api/v1/svd/registers/write {peripheral,register,value,mask?,verify?}`、`POST /api/v1/core/registers/write {index,value}`（内核寄存器，要求已 Halt）。
  * **安全边界**：写接口非本地 UI 调用需 `FullAutomation`；内核寄存器写入要求目标已 Halt（否则 `TARGET_NOT_HALTED`）；写失败不再直接关闭会话（仅当 J-Link 实时 `IsConnected=0` 才降级 `PROBE_DISCONNECTED`）；回读不一致（外设时钟未使能 / 只读位 / 硬件自清位）返回 `verified=false` + `warning`，不当作写入失败。
* **主卡片两级视图（同一外设内原位切换）**：
  * **`外设寄存器表`**：100% 面积展示当前外设全部寄存器（`寄存器 / 偏移 / 32-Bit Hex / 复位值 / 属性 / 写入·读取`），最后一列为行内 `[写入值输入框] + [写] + [读]`，整行点击进入位域视图。
  * **`位域编辑器`**：展示 `外设.寄存器 (Offset · Addr 0xXXXXXXXX)`、当前值、双排 32 格位图（`Bit 31..0`，置位高亮）、位域表（`位域 / 位置 [hi:lo] / 当前值 (枚举语义) / 说明`），头部提供 `[写入值输入框] + [读取] + [⚡ 写入]` 与 `[← 寄存器表]` 返回；`Enter` 直接提交写入。
* **时钟门控守卫 (`Clock-Gate Guard`)**：当前外设 `clockState=Disabled` 时卡片顶部显示浅琥珀横幅 `⚠️ 外设 xxx 时钟门控处于 Disabled 状态，已挂起轮询以防总线 HardFault`，并提供 `[⚡ 一键使能外设时钟]`。

#### 3.4 子界面四：内存查看 (`PageMemoryView`)

独立单卡片原始内存检视器，位于左侧导航栏「外设寄存」下方、「程序下载」上方，用于直接查看和修改片内 SRAM、片内 Flash 以及片外 QSPI/OSPI XIP 映射存储区。

* **主卡片唯一内容**：100% 面积全宽等宽十六进制 + ASCII 内存转储网格（无任何分屏卡片）。当悬停或选中落在已知 `.elf`/`.map` 全局符号范围内的字节时，页脚状态条即时提示所属符号名、结构体成员路径及类型偏移（如 `g_motor_ctrl.speed_rpm (+0x14, float32)`）。
* **顶部工具栏下拉框 (`40px`, `#F8FAFC`)**：
  1. **`[区域预设: 0x20000000 (片内 SRAM) ▾]`**：内置存储区快速跳转下拉（`0x08000000 片内 Flash`、`0x20000000 片内 SRAM`、`0x24000000 AXI SRAM`、`0x90000000 片外 QSPI Flash (XIP)`、`0xC0000000 片外 SDRAM`、**已加载 `.elf` 的主要段 `.text`/`.rodata`/`.data`/`.bss` 快捷入口**、以及当前 `.elf`/`.map` 全局变量地址模糊检索）+ 等宽起始地址输入框（支持输入十六进制地址或符号表达式如 `&g_rx_buf` 回车直达）+ `上一页 [◀]` / `下一页 [▶]` 翻页按钮。
  2. **`[长度: 256 B ▾]`**：切换单页读取跨度 `64 B` / `256 B` / `1 KB` / `4 KB` / `16 KB`。
  3. **`[格式: 8-Bit (Byte) ▾]`**：切换字宽分组 `8-Bit (Byte)` / `16-Bit (HalfWord)` / `32-Bit (Word)` 与大小端 `Little-Endian` / `Big-Endian`（加载 `.elf` 时自动对齐文件头大小端）。
  4. **`[读取与操作 ▾]`**：收纳 `单次手动读取` / `连续刷新 (500ms)`、`📸 锁定对比快照`（变化数据块以 `#EFF6FF` 浅蓝 / `#FEF3C7` 琥珀底色高亮）、`🔍 字节/字符串搜索`、`📥 导出内存 (.bin / .hex)` + 独立 `[↻ 读取]` 快捷按钮。
  5. 右侧遥测胶囊 **`[⚡ 10 Hz · 12% ▾]`**。
* **地址区间安全守卫 (`MemoryRegionGuard`) 与主视口交互**：
  * **片外 XIP 映射前置守卫**：当检视地址位于外部总线映射空间（如 `0x60000000..0x9FFFFFFF` QSPI/OSPI/FMC 区域）时，自动检测对应外部存储控制器时钟及 Memory-Mapped 模式使能位；若控制器尚未进入内存映射模式，自动拦截后台连续轮询并在网格顶部显示浅琥珀警告横幅 `[⚠️ 外部存储控制器未处于 XIP 内存映射模式，已挂起读取以防 HardFault]`。
  * **烧录独占挂起**：当「程序下载」处于 `Flashing` 阶段时，本视图自动停止读取并显示锁定遮罩提示，避免与片外 `.flm` 算法争夺 QSPI 总线控制权。
  * **原位写入**：在 `FullAutomation` 安全门禁下，双击任意可写 RAM 或外设地址单元格可直接编辑十六进制值并按 `Enter` 下发单次内存写入（只读 Flash 区域自动提示跳转「程序下载」页面擦写）。

#### 3.5 子界面五：程序下载 (`PageFlashView`)

独立单卡片程序下载工作台，位于左侧导航栏「内存查看」下方，支持片内 Flash（含 AMP 双核多镜像）与片外 QSPI/OSPI/SPI/FMC Flash 固件烧录、擦除与校验。

* **主卡片唯一内容**：100% 面积全宽纵向分段式固件下载配置与执行面板（无左右/上下双卡片，兼容 `1080 × 680` 最小窗口宽度零横向折行）。
* **顶部极简动作工具栏 (`40px`, `#F8FAFC`)**：
  1. **`[下载目标: 全部已启用 (片内 + 片外) ▾]`**：切换 `全部已启用 (片内 + 片外)`、`仅片内 Flash (Internal)`、`仅片外 Flash (External QSPI/OSPI/FMC)`。
  2. **`[选项与擦除 ▾]`**：收敛擦除策略（`按需扇区擦除 (Sector)` / `全片擦除 (Chip)` / `不擦除仅编程`）、`[✓] 跳过未变更扇区`、`[✓] 烧录后读回校验 (Verify)`、`[✓] 烧录后复位并运行`、`🧹 仅执行擦除`、`🔍 仅执行校验`。
  3. **主动作按钮**：`[⚡ 开始下载]`（下载执行期间动态转为进度胶囊 `[⏳ 68% · 145 KB/s · 取消]`）。
  4. 右侧遥测胶囊 **`[⚡ 就绪 · 0% ▾]`**。
* **主卡片内部分区规格（纵向单列分段）**：
  * **分区 1 · 片内 Flash 配置 (`Internal Flash`)**：
    * 自动匹配当前 `probe.device` 对应的内置 J-Link Flash 算法（展示芯片型号、片内 Flash 容量、扇区粒度及默认起始地址如 `0x08000000`）。
    * **多镜像槽位与自动段表预览（支持单核与 AMP 双核）**：默认展示主镜像槽位（原生解析 `.elf` / `.axf` / `.out` / `.hex` / `.s19` / `.srec` / `.bin`，默认联动 `symbols.elfPath`，支持拖拽文件至卡片加载）；加载 `.elf`/`.axf`/`.out`/`.hex`/`.srec` 后自动折叠展示解析出的可加载段摘要（LMA 烧录地址、VMA 运行地址、有效字节数、CRC32 及自动路由目标 `片内` / `片外`）；AMP 双核芯片可点击 `[+ 添加从核镜像 (Core 1)]` 同时烧录主/从核固件（如 CM7 + CM4 双 Bank 联合下载）。
  * **分区 2 · 片外 Flash 配置 (`External Flash · QSPI / OSPI / SPI / FMC`)**：
    * 启用开关：`[✓] 启用片外 Flash 下载`（未勾选时保持紧凑折叠态）。
    * **烧录算法选择 (`External Loader / FLM`)**：支持从内置常见外部存储算法库选择（如 `W25Q64JV / W25Q128JV QSPI`、`MX25L6433F OSPI`、`MT25QL128ABA`、`IS25LP064A`）或加载外部自定义 `.flm` / `.elf`（CMSIS-Pack / Keil / STM32CubeProgrammer 标准 Flash 算法文件），由 `BuildArtifactParserEngine` 自动解析其 ELF `FlashDevice` 描述结构体与入口符号，并配置算法运行 SRAM 工作区（`algoRamStart` / `algoRamSize`，默认与当前芯片有效 SRAM 范围自动对齐并执行越界校验）。
    * **片外镜像源模式**：支持 ① **自动从主 `.elf`/`.axf`/`.hex`/`.srec` 拆分地址段**（按 `PT_LOAD` LMA 或线性记录地址自动识别落在片外地址空间如 `0x90000000..0x9FFFFFFF` 的 `.rodata`/字库/UI 资源段并路由至片外算法）；② **指定独立外部镜像文件**（如 `assets_ui.bin` / `font.hex` + 烧录偏移地址）。
  * **分区 3 · 下载流水线状态与校验日志**：
    * 展示分阶段执行进度：`1. 锁定独占总线并停止内核` → `2. 初始化片内/片外 FlashLoader` → `3. 擦除目标扇区` → `4. 写入编程 (KB/s)` → `5. CRC32/逐字节校验` → `6. 恢复总线与复位运行`，校验失败时精确报告出错地址与期望/实际字节对比。

#### 3.6 子界面六与七：故障诊断与全局设置 (`PageDiagView` & `PageSettingsView`)

* **故障诊断 (`🩺 故障诊断`)**：
  * 顶部主下拉框 **`[视图: 芯片故障诊断 ▾]`** 切换：
    * **`芯片故障诊断`**：全宽展示内核故障寄存器解析（`CFSR/HFSR/MMFAR/BFAR`）、基于 `.elf` DWARF `.debug_frame` / `.debug_line` 与 `.map` 自动还原的**完整调用栈回溯（Call Stack Unwinding）**、精确函数名（支持 C++ Demangle）与源码文件:行号（如 `foc_loop.c:184`；AMP 多核下支持分别查看 Core 0 / Core 1 故障上下文），内置 `[芯片家族 ▾]`、`[故障域 ▾]`、`[🩺 一键体检]`、`[📋 复制 AI 诊断上下文]`。
    * **`端侧 <2ms 保护规则`**：全宽展示已注册保护规则列表、触发次数及新建/启停操作。
    * **`系统与 Skill 审计日志`**：全宽展示审计事件表，内置 `[日志来源 ▾]`、`[级别 ▾]`、`[导出日志 ▾]`。
* **全局设置 (`🛠️ 全局设置`)**：
  * 顶部主下拉框 **`[参数域: 外部网关与安全门禁 ▾]`** 切换四大参数域，主卡片全宽展示当前参数域配置表单与 `PATCH` 原子变更预览：
    1. **`外部网关与安全门禁`**：集中管理 `ReadOnly / AllowList / FullAutomation` 模式、本地监听端口、Bearer Token 与 MCP 配置一键复制。
    2. **`探针与总线仲裁`**：
       * **J-Link DLL 文件目录选择 (`probe.dllDir`)**：提供等宽路径输入框 + **`[📁 选择目录...]`** 按钮（通过 WebView2 桥接调用 WinForms 原生 `FolderBrowserDialog` 选择 SEGGER J-Link 安装目录）+ **`[↺ 自动探测]`** 按钮（自动扫描注册表及 `C:\Program Files\SEGGER\JLink`）。选定目录后实时校验 `JLink_x64.dll`（或 `JLinkARM.dll`）存在性并在下方展示绿色状态徽标（如 `✓ 已就绪 · JLink_x64.dll v7.96a`）或红色缺失提示；修改后若当前处于已连接状态，提示需重新连接探针生效。
       * 同时提供探针接口、默认速率、复位策略、低侵入模式与总线负载预警阈值配置。
    3. **`编译产物与符号解析`**：
       * **主核编译产物路径**：分别提供编译镜像/调试文件选择（`symbols.elfPath`，支持 `.elf` / `.axf` / `.out`，`[📄 浏览...]`）与链接映射文件选择（`symbols.mapPath`，支持 Keil MDK / IAR / GCC LD `.map`，`[📄 浏览...]`）；加载后在下方实时展示绿色解析摘要徽标（如 `✓ ARM-GCC 13.2 · ARM32-LE · DWARF v4 · 1,420 符号 / 318 类型 · Flash 184 KB / RAM 42 KB`）或琥珀色降级提示（如 `⚠️ 无 DWARF 调试段，已回退至 .symtab + .map 基础符号模式`）。
       * **AMP 从核编译产物**（多核芯片显示）：提供 `symbols.core1ElfPath` 与 `symbols.core1MapPath` 文件选择。
       * **解析引擎策略**：提供 `符号优先级` 下拉（`ELF 优先 (ElfFirst)` / `MAP 优先 (MapFirst)` / `合并互补 (Merge)`）、`DWARF 解析模式`（`完整类型与行号 (FullDwarf)` / `仅符号表极速模式 (SymtabOnly)`）、`[✓] 启用 C++ 符号反修饰 (Demangle)`、`[✓] 从 ELF 自动定位 _SEGGER_RTT 地址`、`[✓] 文件变更自动热重载`（含防抖毫秒设置与 `[🗑️ 清空符号缓存]` 按钮）。
       * 同时提供 RTT 轮询周期、最大缓冲行数、变量采样周期与地址合并跨度配置。
    4. **`外设、内存与烧录偏好`**：集中管理外部 `.svd` 路径选择、当前外设枚举（随芯片联动）、内存 XIP 守卫开关及默认烧录校验选项。

---

## 第二部分：底层硬件调度、编译产物解析与高可靠工程规范

### 4. 单通道总线仲裁器与真机/仿真双模抽象

#### 4.1 硬件抽象层 (`IProbeBackend`) 与双模启动

为保障前后端契约一致并支持脱机验证，在 `ARMDebugPro.Core` 内部建立 `IProbeBackend` 抽象层：
* **双模启动参数 (`--mock` / `--hardware`)**：默认以真机模式启动；当未连接物理探针或传入 `--mock` 时，无缝切换至与内置仿真总线行为一致的 Mock 后端（内置仿真片内/片外 Flash 存储区与虚拟内存映射，支持模拟烧录进度与内存读写回显；即使在 `--mock` 模式下，`BuildArtifactParserEngine` 依然执行真实的本地 `.elf`/`.axf`/`.out`/`.map`/`.hex` 文件解析与符号搜索添加），使自动化 UI 冒烟测试与脱机演示无需维护两套逻辑。
* **动态 DLL 目录加载**：真机模式下按 `probe.dllDir` 优先加载指定目录内的 `JLink_x64.dll`（64 位进程优先）或 `JLinkARM.dll`，目录为空时回退至系统 PATH 与 SEGGER 默认安装目录；加载前校验架构位数（x64）与导出符号完整性，失败时返回 `INVALID_DLL_DIR`。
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
  * **片内 Flash 引擎**：调用 J-Link 原生 Flash 下载接口（`JLINKARM_BeginDownload` / `JLINKARM_EndDownload`），接收 `BuildArtifactParserEngine` 提取的连续烧录块，支持多镜像合并（如 AMP 双核双 Bank 固件）及智能扇区对比跳过未变更块。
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
  * `ElfFirst`（默认）：优先采用 `.elf` DWARF/符号表定义，仅补充 `.map` 中存在但 `.elf` 缺失的链接器生成符号（如 `_estack`、`__bss_end__`）；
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
2. **回退内置器件族库 (`assets/data.js`)**：当未指定外部 `.svd` 或处于脱机仿真模式时，通过 `DEVICE_CATALOG`（选型库，**9 厂商 62 款**）→ `resolveDeviceProfile()`（型号正则 `SVD_FAMILY_RULES` + 选型库内核兜底）→ `SVD_FAMILIES`（族定义，**16 族 / 292 组外设 / 3746 个寄存器模板**，含真实位域与枚举）实例化外设清单。

| 器件族 (`family`) | 覆盖型号（示例） | 内置 SVD | 首屏星标外设 / 基地址 | 内置外设 / 寄存器数 |
| :--- | :--- | :--- | :--- | :--- |
| `stm32h7` | STM32H7R7L8 · H743VI · H750VB · H745XI | `STM32H743.svd` | `TIM1` `0x40010000`（GPIOA `0x58020000` / RCC `0x58024400`） | `47 / 669`：TIM1 · GPIOA~GPIOF · RCC · SPI1 · SPI3 · DMA1 · DMA2 · DMAMUX1 · USART1 · I2C1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · DAC · COMP · OPAMP · CRC · RNG · LPTIM1 · MDMA · BDMA · FDCAN1 · USB_OTG_FS · ETH · SDMMC1 · SAI1 · LTDC · DMA2D · DCMI · PSSI · CRYP · HASH · DFSDM1 · CEC · CORDIC · FMAC |
| `stm32h5` | STM32H563ZI · U575ZI · L562ZE · WB55RG · WL55JC | `STM32H563.svd` | `TIM1` `0x40012C00`（GPIOA `0x42020000` / RCC `0x44020C00`） | `41 / 608`：TIM1 · GPIOA~GPIOF · RCC · GPDMA1 · USART1 · I2C1 · SPI1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · TAMP · DAC · COMP · OPAMP · CRC · RNG · LPTIM1 · MDMA · FDCAN1 · USB_OTG_FS · ETH · SDMMC1 · SAI1 · LTDC · DMA2D · DCMI · PSSI · HASH · CORDIC · FMAC |
| `stm32g4` | STM32G431CB · G474RE | `STM32G431.svd` | `TIM1` `0x40012C00`（GPIOA `0x48000000` / RCC `0x40021000`） | `34 / 434`：TIM1 · GPIOA~GPIOF · RCC · DMA1(含 `CSELR`) · DMAMUX1 · USART1 · I2C1 · SPI1(CFG1/CFG2) · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · TAMP · DAC · COMP · OPAMP · CRC · RNG · LPTIM1 · FDCAN1 · USB_OTG_FS · SAI1 · CORDIC · FMAC |
| `stm32f0` | STM32F030F4 · G031K8 · L051K8 | `STM32F030.svd` | `TIM1` `0x40012C00`（GPIOA `0x48000000` / RCC `0x40021000`） | `27 / 309`：TIM1 · GPIOA~GPIOF · RCC · DMA1 · USART1(ISR/RDR/TDR) · I2C1(TIMINGR) · SPI1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · TAMP · DAC · COMP · CRC · LPTIM1 · USB |
| `stm32f4` | STM32F407VG · F429ZI · F746ZG · G431CB · L476RG | `STM32F407.svd` | `TIM1` `0x40010000`（GPIOA `0x40020000` / RCC `0x40023800`） | `38 / 531`：TIM1 · GPIOA~GPIOF · RCC · DMA1 · DMA2 · USART1 · I2C1 · SPI1 · ADC1 · EXTI · SYSCFG · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · DAC · CRC · RNG · LPTIM1 · CAN1 · USB_OTG_FS · ETH · SDMMC1 · SAI1 · LTDC · DMA2D · DCMI · CRYP · HASH · DFSDM1 · CEC |
| `stm32f1` | STM32F030F4 · F103C8 · F103VE · G031K8 · L051K8 | `STM32F103.svd` | `TIM1` `0x40012C00`（GPIOA `0x40010800` / RCC `0x40021000`） | `25 / 281`：TIM1 · GPIOA~GPIOF · RCC · DMA1 · USART1 · I2C1 · SPI1 · ADC1 · AFIO(含 `EVCR/MAPR2`) · EXTI · CoreDebug · DWT · ITM · FPU · DBGMCU · RTC · DAC · CRC · CAN1 · USB |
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
  * 解析策略：`symbols.symbolSourcePriority`（`ElfFirst` / `MapFirst` / `Merge`，默认 `ElfFirst`）、`symbols.dwarfParseMode`（`FullDwarf` / `SymtabOnly`，默认 `FullDwarf`）、`symbols.demangleCpp`（布尔，默认 `true`）、`symbols.autoLocateRttFromElf`（布尔，默认 `true`，从已加载 ELF 自动定位 `_SEGGER_RTT` 地址）、`symbols.autoReloadElf`（布尔，默认 `true`，同时监听 `.elf`/`.axf`/`.out`/`.map`/`.hex` 文件变更并热重载）、`symbols.hotReloadDebounceMs`（`100..5000`，默认 `400`）、`symbols.cacheEnabled`（布尔，默认 `true`，启用 SHA-256 符号缓存）、`symbols.coalesceGapBytes`（`0..1024`）。
* **内存查看 (`mem.*`)**：`mem.viewAddress`（当前检视起始地址，如 `"0x20000000"`）、`mem.viewLength`（单页读取字节数 `64..16384`，默认 `256`）、`mem.wordWidth`（`8` / `16` / `32`）、`mem.endianness`（`Little` / `Big`）、`mem.xipGuardEnabled`（布尔，默认 `true`，片外 XIP 映射未就绪时自动拦截读取）、`mem.autoPollEnabled`（布尔，默认 `false`）、`mem.pollIntervalMs`（`100..5000`）。
* **程序下载：片内与片外 Flash (`flash.*`)**：
  * 通用策略：`flash.targetScope`（`All` / `InternalOnly` / `ExternalOnly`）、`flash.eraseMode`（`Sector` / `Chip` / `None`）、`flash.skipUnchangedSectors`（布尔）、`flash.verifyAfterWrite`（布尔）、`flash.resetAndRunAfterFlash`（布尔）。
  * **片内 Flash (`flash.internal.*`)**：`flash.internal.enabled`（布尔，默认 `true`）、`flash.internal.images`（镜像数组 `[{path, baseAddress, coreIndex, enabled}]`，支持 `.elf`/`.axf`/`.out`/`.hex`/`.srec`/`.bin` 及 AMP 双核双 Bank 多镜像合并下载）。
  * **片外 Flash (`flash.external.*`)**：`flash.external.enabled`（布尔，默认 `false`）、`flash.external.algoSource`（`BuiltinPreset` / `CustomFlm`）、`flash.external.algoPresetId`（如 `"W25Q64JV_QSPI"`）、`flash.external.algoFlmPath`（自定义 `.flm` 路径，受 `FullAutomation` 门禁保护）、`flash.external.baseAddress`（如 `"0x90000000"`）、`flash.external.algoRamStart`（算法运行 SRAM 起始地址，默认 `"0x20000000"`）、`flash.external.algoRamSize`（算法运行 SRAM 字节大小，默认 `16384`）、`flash.external.imageSourceMode`（`SplitFromMainElf` / `StandaloneFile`）、`flash.external.firmwarePath`（独立外部镜像路径）、`flash.external.fileOffset`（如 `"0x00000000"`）。
* **终端日志 (`rtt.*`)**：`rtt.searchMode`、`rtt.controlBlockAddress`、`rtt.pollIntervalMs`（`1..100`）、`rtt.activeChannel`（`0..15`）、`rtt.logLevelFilter`、`rtt.regexFilter`、`rtt.autoScroll`、`rtt.maxBufferLines`、`rtt.macros`、`rtt.pinnedMacros`。
* **变量波形 (`watch.*`)**：`watch.pollIntervalMs`（`1..1000`）、`watch.bufferDepth`（`500..100000`）、`watch.viewMode`（`Waveform`/`Table`/`Replay`）、`watch.triggerMode`（`FreeRun`/`RisingEdge`/`FallingEdge`/`Threshold`）、`watch.triggerSymbol`、`watch.triggerThreshold`、`watch.preTriggerRatio`、`watch.symbols['<name>'].{coreIndex, sourceType, dataType, bitOffset, bitWidth, plotEnabled, radix, scaleExpr, exposeToSkill, minValue, maxValue}`。
* **外设寄存 (`svd.*`)**：`svd.selectedPeripheral`（**枚举值集合随当前芯片或外部 `.svd` 动态重建**）、`svd.pinnedPeripherals`、`svd.viewMode`（`RegisterTable`/`BitFieldEditor`）、`svd.selectedRegister`、`svd.autoPollEnabled`、`svd.pollIntervalMs`（`20..5000`）、`svd.skipReadToClear`、`svd.skipUnclockedPeripherals`、`svd.diffMode`（`None`/`Snapshot`/`ResetValue`）。
* **诊断、日志与界面 (`diag.*`, `logs.*`, `gateway.*`, `ui.*`)**：`diag.viewMode`（`Troubleshoot`/`EdgeRules`/`AuditLogs`）、`diag.autoPollEnabled`、`diag.pollIntervalMs`（`50..5000`）、`logs.pollIntervalMs`（`10..1000`）、`gateway.port`、`gateway.securityMode`、`ui.activePage`（`rtt`/`watch`/`svd`/`memory`/`flash`/`diag`/`settings`，底层路由 ID 保持向后兼容）、`ui.sidebarCollapsed`、`ui.sidebarGrouped`（布尔，默认 `true`，控制是否显示三段式功能域分割线）、`ui.navShortcutsEnabled`（布尔，默认 `true`，控制 `Alt+1..7` / `Ctrl+B` 快捷键）、`ui.inactivePageThrottleMs`。

---

### 10. 全量硬件数据读取、编译产物解析、控制与 MCP 接口规范

#### 10.1 系统、程序下载、端侧规则与黑匣子录制接口

| 方法与路径 | 功能说明 | 请求体 / 返回说明 |
| :--- | :--- | :--- |
| `GET /api/v1/system/status` | 获取全局硬件与仲裁器遥测 | 返回探针列表（含 SN 与当前加载的 J-Link DLL 版本）、连接态与烧录进度百分比、目标芯片、已加载编译产物摘要、各 AMP 内核状态（`Running`/`Halted`/`Held`/`HardFault`）、`swdLoadPct` 及各模块实测采样率（Hz） |
| `POST /api/v1/probe/connect` | 连接目标芯片 | `{"resetUnderConnect": false}` |
| `POST /api/v1/probe/disconnect` | 断开探针连接 | `{}` |
| `POST /api/v1/core/control` | 内核运行与硬件复位控制（支持指定 AMP 核心） | `{"action": "halt" \| "stop" \| "run" \| "step" \| "reset" \| "resetAndHalt", "coreIndex": 0, "syncAllCores": false}`（`stop` 与 `halt` 等价，均对应界面 `⏹ 停止` 动作；`reset` 对应 J-Link 浮层 `↻ 硬件复位`） |
| `GET /api/v1/flash/algorithms` | 查询片内 Flash 分区及可用片外 `.flm` 算法列表 | 返回当前芯片片内 Flash 几何参数（起止地址/扇区大小）、合法 SRAM 算法边界及内置/已加载片外 Flash Loader 信息 |
| `POST /api/v1/flash/program` | **执行片内/片外 Flash 程序下载与校验** | `{"targetScope": "All" \| "InternalOnly" \| "ExternalOnly", "eraseMode": "Sector", "verify": true, "resetAndRun": true}`（`IsBusy` 串行化，烧录期间并发读写返回 `FLASH_EXCLUSIVE_BUSY`） |
| `POST /api/v1/flash/erase` | 独立擦除片内或片外 Flash 区域 | `{"targetScope": "ExternalOnly", "eraseMode": "Chip"}` 或 `{"targetScope": "InternalOnly", "startAddress": "0x08000000", "length": 131072}` |
| `POST /api/v1/rules` | 注册端侧 `<2ms` 硬件保护规则 | `{"id": "ovp_guard", "condition": "watch.i_phase_a > 25.0", "debounceSamples": 3, "hysteresis": 1.0, "cooldownMs": 1000, "actions": ["core.halt", "svd.snapshot:TIM1", "diagnostics.run"]}` |
| `GET /api/v1/rules` | 查询已注册保护规则及触发历史 | 返回规则状态、触发次数及最近触发时间戳 |
| `POST /api/v1/recorder/export` | 导出 `.armrec` 离线录制包 | `{"lastMs": 5000, "outputPath": "D:/Logs/fault_capture.armrec"}` |
| `POST /api/v1/recorder/load` | 加载 `.armrec` 进入离线回放 | `{"filePath": "D:/Logs/fault_capture.armrec"}` |

#### 10.2 编译产物解析与符号检视接口 (`/api/v1/artifacts`)

| 方法与路径 | 功能说明 | 请求参数 / 响应说明 |
| :--- | :--- | :--- |
| `POST /api/v1/artifacts/load` | 加载并解析编译产物（`.elf`/`.axf`/`.out`/`.map`/`.hex`/`.srec`/`.bin`） | Body: `{"filePath": "D:/Build/motor.elf", "coreIndex": 0, "baseAddress": null, "mapPath": null}`；返回工具链、架构/大小端、DWARF 版本、SHA-256、`_SEGGER_RTT` 地址与符号统计 |
| `GET /api/v1/artifacts/summary` | 获取当前已加载编译产物的元信息与内存占用摘要 | Query: `coreIndex=0`；返回 Flash/RAM 静态占用字节与百分比、工具链、DWARF 状态、缓存命中态与文件更新时间 |
| `GET /api/v1/artifacts/sections` | 查询编译产物的段表与 `PT_LOAD` 烧录路由表 | Query: `coreIndex=0`、`type=all\|loadable\|sections`；返回每段的 `name`、`vma`、`lma`、`size`、`flags`、`crc32` 及建议路由目标（`InternalFlash` / `ExternalFlash` / `Sram`） |
| `GET /api/v1/artifacts/symbols/type` | **惰性展开复合符号（结构体/联合体/数组/位域/枚举）定义** | Query: `symbol=g_motor_ctrl`、`coreIndex=0`、`maxDepth=2`；返回各成员名称、相对偏移、绝对地址、基础类型、位域偏移/位宽及枚举键值表 |
| `GET /api/v1/artifacts/addr2line` | **按指令/数据地址反查函数名、符号与源码行号** | Query: `address=0x08004A2C`、`coreIndex=0`；返回所属函数（含 Demangled 名）、源文件路径、行号、列号或所属全局变量及成员偏移 |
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
    * **Query 参数**：`address=0x90000000`、`length=256`（单次上限 `65536` 字节）、`encoding=hex`（`hex` / `base64` / `u8_array` / `u16_array` / `u32_array`）、`coreIndex=0`、`bypassXipGuard=false`。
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
│  └─ 离线前端：https://armdebugpro.test/index.html（index.html + theme.css + app.js + data.js）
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
    <!-- 版本号：CLR 版本必须数字形式（1.0.1），对外展示用 V1.0.01.R -->
    <Version>1.0.1</Version>
    <AssemblyVersion>1.0.1.0</AssemblyVersion>
    <FileVersion>1.0.1.0</FileVersion>
    <InformationalVersion>V1.0.01.R</InformationalVersion>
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
    <EmbeddedResource Include="..\assets\app.js" LogicalName="web/assets/app.js" />
    <EmbeddedResource Include="..\assets\data.js" LogicalName="web/assets/data.js" />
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

## 附录 A：修订记录 (Change Log)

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

## 附录 B：当前已知边界与后续项

1. **内置器件库按器件族建模**：未指定外部 `.svd` XML 文件时，同族芯片共用一套内置外设与基地址；指定真实 `.svd` 文件后由 `SvdDynamicLoader` 动态接管精确模型，页面与接口契约不变。
2. **Win10 无窗口圆角**：受系统能力限制，仅 Windows 11 具备抗锯齿原生圆角。
3. **高优化级别与 Stripped 固件的 DWARF 边界**：开启 `-O2`/`-O3`/`-flto` 编译的局部变量或无内存实体的常量可能被优化至寄存器，无法通过 SWD 后台无侵入实时观测；剥离 `.debug_*` 段的 `.elf` 将自动降级至 `.symtab`/`.map` 基础符号模式，需在搜索添加浮层或变量列表中手动指定数据类型。
4. **程序下载与 `.flm` 边界**：程序下载默认调用 J-Link 原生 `JLINK_DownloadFile`，片外 QSPI/OSPI/FMC Flash 的可写性取决于当前 J-Link 器件包；第三方 `.flm` 算法目前仅支持解析/载入，自定义算法执行链路尚未接入。若原生算法不支持某片外器件，需补充 J-Link 器件包或后续接入 `.flm` 执行。
5. **硬件桥接层真机实测**：当前 UI 与外部接口契约已完成定义与仿真闭环，`JLinkBusArbiter` 对真实 `JLinkARM.dll` 的高并发 USB/SWD 吞吐、AMP CoreSight AP 切换及片外 `.flm` 下载速率需在目标硬件上完成最终压测。
6. **内置族库覆盖度不均**：ST（`stm32h7` / `stm32f4` / `stm32f1`）与 GD32（`gd32`，按 F4 系列命名）已补全 DMA / USART / I2C / SPI / ADC / EXTI / SYSCFG 等常用外设；`stm32h5` 与 `nrf` / `lpc` / `kinetis` / `imxrt` / `sam` / `ti` / `renesas` / `infineon` / `silabs` 仍为 1~3 组外设的精简模板，需要全量寄存器时请导入厂商 CMSIS-SVD 覆盖。| 版本号升至 V1.0.02.R v4.29 | 2026-12-16 | core/desktop csproj 的 Version / AssemblyVersion / FileVersion 改为 1.0.2 / 1.0.2.0，InformationalVersion 改为 V1.0.02.R；KestrelGatewayHost、MainForm 的注释与 fallback 同步；构建输出与运行时 /api/v1/system/status.version 均为 V1.0.02.R |
| 内存读取上限改为 16 KB v4.30 | 2026-12-16 | 1. 内存查看长度下拉扩为 64 B / 256 B / 1 KB / 4 KB / 8 KB / 16 KB；2. 前端新增 `MEM_MAX_READ_BYTES = 16384` 并在请求前 clamp，实时回写 `state.memLength`；3. 后端 `/api/v1/memory/read` 的 length clamp 由 1~65536 收紧为 1~16384；4. 实测：请求 16384 → 返回 16384 B（103 ms），请求 65536 / 262144 → 均被 clamp 为 16384 B；5. 16 KB 表格 1024 行，底栏显示 `0x20000000 · 16384 B · Internal SRAM · 16384 字节` |
| 新增网络 / lwIP 调试终端 v4.31 | 2026-12-16 | 1. 菜单新增「网络 lwIP」（data-page=net，Alt+6，后续 diag/settings 顺延 Alt+7/8），命令面板与 
avOrder 同步；2. 新增 core/Services/NetTerminalService.cs：TCP 客户端 / TCP 服务端（accept 循环，只服务一个 peer）/ UDP 三种模式，后台线程按包切分，hex + ASCII 双视图，RX/TX 字节计数，行缓冲上限 2000；3. 网关新增 /api/v1/net/open、/api/v1/net/send、/api/v1/net/close、/api/v1/net/status?since=&lines=，DisposeAsync 释放连接；4. 前端 enderNet：模式/目标 IP/端口/连接断开/清空工具栏 + 日志视口 + 发送栏（ASCII+CRLF / ASCII / HEX），pushNetLines() 每 500 ms 增量拉取并局部 append（不重建 DOM，不丢输入焦点）；5. 底栏 REFRESH_SOURCES 增「网络」项；6. 实测：TCP 服务端监听 6000 → 外部客户端连入发 22 B → UI 显示 hex/ascii 双行 → UI 发 PONG-OK → 客户端收到 7 B，统计 RX 22 B / TX 7 B，底栏「网络 08:42 · 127.0.0.1:60486 · tcp-server · RX 22 B · TX 7 B」 |
| 版本号升至 V1.0.03.R v4.32 | 2026-12-16 | core/desktop csproj 的 Version / AssemblyVersion / FileVersion 改为 1.0.3 / 1.0.3.0，InformationalVersion 改为 V1.0.03.R；KestrelGatewayHost、MainForm 的注释与 fallback 同步，README 标题同步；构建输出与运行时 `/api/v1/system/status.version` 均为 V1.0.03.R |
| 下载与界面优化 v4.33 | 2026-12-22 | 1. 程序下载改接 J-Link 原生 `JLINK_DownloadFile` / `JLINK_EraseChip`：`.elf`/`.axf`/`.out` 按 `PT_LOAD` Flash 段转换 Intel HEX，HEX 按片内/片外范围过滤，BIN 按基地址下载；不再强制加载 `.flm`，但自定义 `.flm` 执行链路仍未接入；2. 新增 `DwarfDebugInfoParser`，完善 DWARF 结构体/成员解析；在解析、符号搜索和监控添加链路统一过滤 `code`/`code *` 等函数类符号；3. 变量/符号表格改为紧凑布局，支持表头拖拽列宽、超长内容自动换行；卡片工具栏在窄屏自动折行，列宽拖拽手柄不再产生横向滚动条；4. 主窗口默认按 75% 框体尺寸启动（`MinimumSize=810×510`），字体保持不变；5. 下载接口新增 `filePath` 入参并回显下载文件、字节数与段信息 |
| 工程优化 v4.34 | 2026-12-22 | 1. 新增 `tests/ArmDebugPro.Core.Tests` xUnit 单元测试工程（`WatchReadCoalescer`、内存值解码、ELF/HEX 解析、SVD 加载、端侧规则引擎等 23 项测试）及 `.github/workflows/ci.yml` 自动构建/测试；2. `readIntervalMs` 从 `localStorage` 迁入 `ParameterStore.watch.pollIntervalMs`，兼容旧键一次性迁移，默认 120 ms；3. 网关启动支持 `gateway.port` 占用时回退系统空闲端口，`session.json` 改为临时文件原子替换；4. 变量快照按内核与地址合并相邻读取区间（`symbols.coalesceGapBytes`，默认 64 B），`watch/timing` 暴露 `rawVariableCount`/`coalescedBatchCount`/`savedReads`；5. 新增 `WatchReadCoalescer` 纯函数并配套测试 |
| 结构重组 v4.35 | 2026-12-22 | 1. `KestrelGatewayHost` 改为 partial 类，按领域拆为 ParamProbe/FlashArtifact/Terminal/Watch/PeripheralMemory/Realtime 六个 Endpoint 文件，共享本地辅助函数提升为成员方法；2. `IProbeBackend.cs` 拆为接口与模型、`JLinkProbeBackend.cs`、`JLinkBusArbiter.cs`；3. `BuildArtifactParserEngine` 拆出 `ArtifactModels.cs` 与 `IBuildArtifactParser.cs` 接口；4. 前端迁移至原生 ES Modules：`assets/modules/app.js`、`api.js`、`data.js`、`mcu_presets.js`、`svd_families.js`、`svd_extensions.js`，`index.html` 改用 `type="module"`，内嵌资源清单与 `WebAssets` 同步更新 |

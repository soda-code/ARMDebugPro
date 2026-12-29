# ARMDebugPro

面向 ARM Cortex-M 微控制器的 Windows 调试上位机：无边框 WinForms 外壳 + WebView2 离线 Web UI + 内嵌 Kestrel 本地网关，最终以单一自包含可执行文件 `ARMDebugPro.exe` 交付。

- **当前版本**：`V1.0.03.R`（见 `core/ArmDebugPro.Core.csproj` / `desktop/ArmDebugPro.Desktop.csproj`）
- **运行平台**：Windows 10/11 x64
- **交付形态**：单文件自包含（`win-x64`，目标机无需安装 .NET 运行时）
- **硬件依赖**：SEGGER J-Link 探针与 J-Link DLL

---

## 功能概览

| 模块 | 能力 |
| :--- | :--- |
| 探针与芯片 | 支持 J-Link 全系列探针与自定义 DLL 目录；内置 9 家厂商 / 62 款芯片选型库，按当前芯片型号自动匹配器件族（16 族外设与寄存器模板），并支持外部 CMSIS-SVD XML 动态加载 |
| 终端日志 | RTT 日志通道查看、发送、过滤与自动滚动 |
| 变量波形 | 从 `.elf`/`.axf`/`.out`（DWARF v2~v5，含结构体/位域/数组）与 `.map` 中检索符号并添加监控；自动过滤 `code`/函数类符号，支持相邻地址合并批量读取、触发模式、实时采样与降采样波形 |
| 外设寄存 | 按当前芯片/外部 SVD 生成外设与寄存器表，支持外设下拉、位域视图、全库检索与自动读取，以及寄存器读写 |
| 内存查看 | 原始内存 Hex/ASCII 检视与修改，单次读取上限 16 KB，内置 XIP 未映射保护 |
| 程序下载 | 片内 Flash 与片外 QSPI/OSPI/FMC Flash 烧录；基于 J-Link 原生 `JLINK_DownloadFile` / `JLINK_EraseChip`，支持 `.elf`/`.axf`/`.out`/`.hex`/`.srec`/`.bin`，ELF/AXF 按 Flash 段转 Intel HEX 下载；`.flm` 支持解析/载入，自定义算法执行链路暂未接入 |
| 网络 lwIP | 网络调试终端，支持 TCP 客户端 / TCP 服务端 / UDP 模式，Hex 与 ASCII 双视图 |
| 故障诊断 | 芯片故障诊断、端侧 `<2ms` 保护规则引擎与系统/审计日志 |
| 全局设置 | 全量参数经 `ParameterStore`（点分路径键）统一管理，支持外部配置、草稿自动恢复与 `.armproj` 工程导入导出 |

> 说明：所有监控变量、寄存器与日志数据均来自真实目标芯片，程序不生成演示数据。
>
> 默认目标芯片为 `STM32F103C8`（器件族 `stm32f1`），可在全局设置中切换为选型库或自定义型号。

---

## 界面与快捷键

界面采用「单行融合顶栏 + 三段式可折叠侧边栏 + 唯一纯白主卡片」布局：

- 主窗口默认按 `75%` 框体尺寸启动，可拖动缩放；窄屏时卡片工具栏自动换行，变量/符号表格支持列宽拖动与内容自动换行。
- `Alt + 1..8`：依次切换 终端日志 / 变量波形 / 外设寄存 / 内存查看 / 程序下载 / 网络 lwIP / 故障诊断 / 全局设置
- `Ctrl + B`：折叠或展开左侧导航栏
- `Ctrl + K`：打开全局命令面板（页面跳转、寄存器全库检索、编译产物符号搜索与添加）

---

## 技术架构

- **运行时**：.NET 10（`net10.0` / `net10.0-windows`）
- **桌面宿主**：WinForms + Microsoft.WebView2，前端资源内嵌进程序集，运行时按构建/资源哈希释放到 `%LOCALAPPDATA%\ARMDebugPro\web\<BuildHash>\` 并以虚拟主机 `https://armdebugpro.test` 加载
- **核心服务**：ASP.NET Core Kestrel 本地网关（默认仅监听 `127.0.0.1:5080`）、`JLinkBusArbiter` 单通道时间片总线仲裁、`BuildArtifactParserEngine` 多格式编译产物解析、`SvdDynamicLoader`、`FlashProgrammerEngine`、`EdgeRuleEngine`、`ParameterStore`、RTT/串口/网络终端服务；探针日常调试采用通用 Cortex 内核低内存连接，执行烧录/擦除时自动切回所选芯片精确型号并在完成后恢复
- **外部接口**：REST `/api/v1/*`、WebSocket `/ws/stream`、MCP `/mcp`

### 运行模式

- **桌面模式（默认）**：直接运行 `ARMDebugPro.exe`，WinForms 无边框宿主 + WebView2 本地界面。
- **无窗口模式**：`ARMDebugPro.exe --headless` 不启动 WinForms/WebView2，由本地 Kestrel 网关直接托管内嵌前端并提供 API；加 `--open-browser` 时自动用系统默认浏览器打开界面。适合 CI、无桌面环境或需要进一步降低常驻内存的场景。

### 目录结构

```text
ARMDebugPro/
├── ARMDebugPro.sln
├── index.html                          # Web UI 入口（单卡片前端）
├── assets/
│   ├── theme.css                       # 主题样式
│   ├── js/                             # 原生 ES Modules（零构建）
│   │   ├── main.js                     # 前端主逻辑入口
│   │   ├── gatewayClient.js            # 网关 HTTP 通信封装
│   │   ├── deviceData.js               # 器件目录/器件族 JSON 按需加载与型号解析
│   │   └── svd_reg_factory.js          # H7R/S 补充寄存器模板工厂
│   └── data/                           # 按需加载的静态器件库
│       ├── catalog.json                # 9 厂商 62 款芯片轻量目录
│       └── families/<family>.json      # 16 族外设寄存器模板（选中后异步 fetch 并缓存）
├── core/                               # ArmDebugPro.Core（net10.0 类库）
│   ├── Gateway/                        # 本地网关宿主 + 按领域拆分的 Endpoint partial 类
│   ├── Models/ApiEnvelope.cs           # 统一响应信封
│   └── Services/                       # IProbeBackend/JLinkProbeBackend/JLinkBusArbiter、IBuildArtifactParser 等
├── desktop/                            # ArmDebugPro.Desktop（WinForms 桌面宿主）
│   ├── MainForm.cs                     # 无边框主窗体与 WebView2 宿主
│   ├── WebAssets.cs                    # 内嵌 Web 资源释放与缓存清理
│   ├── StartupTrace.cs                 # 启动耗时追踪（ARMDEBUG_TRACE=1 开启）
│   └── Program.cs
├── tests/                              # ArmDebugPro.Core.Tests（xUnit 核心单测）
├── .github/workflows/                  # ci.yml（push/PR 构建单测）+ release.yml（v* 标签发布 exe + SHA-256）
├── docs/
│   ├── armdebugpro_v4_12.md            # 规范文档索引与统一口径
│   ├── spec-ui.md                      # 界面与交互规范
│   ├── devices.md                      # 硬件访问、解析与器件库规范
│   ├── spec-api.md                     # 参数、外部 API 与 MCP 规范
│   ├── CHANGELOG.md                    # 交付、发布与修订记录
│   └── armdebugpro-refactor-guide.md   # 架构重构与工程改进指南
└── scripts/
    └── build.ps1                       # 清理并发布单文件可执行程序
```

---

## 环境要求

**运行**

- Windows 10 / 11 x64
- Microsoft Edge WebView2 Runtime（Windows 11 通常已内置）
- 调试真实芯片时需 SEGGER J-Link 驱动 / `JLink_x64.dll`（可在全局设置中指定 DLL 目录）

**构建**

- .NET 10 SDK

---

## 构建与运行

```powershell
# 开发运行
dotnet run --project desktop/ArmDebugPro.Desktop.csproj -c Debug

# 单元测试
dotnet test tests/ArmDebugPro.Core.Tests/ArmDebugPro.Core.Tests.csproj -c Debug

# 单文件发布（产物：dist/ARMDebugPro.exe）
dotnet publish desktop/ArmDebugPro.Desktop.csproj -c Release -o ./dist

# 一键清理并发布脚本（发布前会自动停止已运行的 ARMDebugPro 进程）
powershell -ExecutionPolicy Bypass -File scripts/build.ps1
```

`SelfContained` / `PublishSingleFile` / `PublishReadyToRun` / 压缩等发布开关已固化在 `desktop/ArmDebugPro.Desktop.csproj` 中，无需额外传参。

---

## 外部接口与本地数据

- **本地网关**：`http://127.0.0.1:5080`（仅绑定回环地址；端口占用时自动回退系统空闲端口），启动时生成 Bearer Token 并原子写入 `%USERPROFILE%\.armdebugpro\session.json`（含 REST / WebSocket / MCP 端点与 Token；Windows 下 ACL 仅允许当前用户与 SYSTEM 读取）
- **硬件写入安全门禁**：`ReadOnly`（默认，仅读取与只读监控）/ `AllowList` / `FullAutomation`，通过 `gateway.securityMode` 配置
- **本地运行数据**：`%LOCALAPPDATA%\ARMDebugPro\`
  - `web\<BuildHash>\`：内嵌前端资源释放目录
  - `last-session.armproj`：参数变更防抖自动快照（异常退出后可恢复现场）
  - `startup-trace.log`：设置环境变量 `ARMDEBUG_TRACE=1` 后写入各启动阶段耗时（默认不产生）
- 完整参数域、接口契约与错误码见 `docs/spec-api.md`

---

## 文档

- [规范文档索引](docs/armdebugpro_v4_12.md)
- [界面与交互规范](docs/spec-ui.md)
- [硬件访问、解析与器件库规范](docs/devices.md)
- [参数、外部 API 与 MCP 规范](docs/spec-api.md)
- [交付、发布与修订记录](docs/CHANGELOG.md)
- [架构重构与工程改进指南](docs/armdebugpro-refactor-guide.md)
- STM32H7R7/S 参考手册 RM0477 体积较大，不随仓库分发，请从 ST 官网（<https://www.st.com>）下载

---

## 已知边界

- 内置器件库按器件族建模，同族芯片共用一套外设与基地址模板；需要精确寄存器模型时请导入厂商 CMSIS-SVD 文件。
- 高优化级别（`-O2`/`-O3`/`-flto`）或已剥离调试信息的固件，部分局部变量可能无法通过后台观测，需降级到 `.symtab`/`.map` 模式并手动指定数据类型。
- 程序下载默认走 J-Link 原生算法；片外 QSPI/OSPI/FMC Flash 是否可写取决于当前 J-Link 器件包。第三方 `.flm` 算法目前仅支持解析/载入，自定义算法执行链路尚未接入；后续接入时需注意不同厂商 `.flm` 对时钟初始化假设不同，可能需调整算法 SRAM 区间或先运行用户初始化代码。
- Windows 11 使用 DWM 原生窗口圆角；Windows 10 下由 `SetWindowRgn` 裁切兜底。

---

## 许可证

本项目基于 [MIT License](LICENSE) 开源。

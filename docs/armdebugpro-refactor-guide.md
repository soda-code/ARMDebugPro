# ARMDebugPro 架构重构与工程改进指南

> **文档说明**：本方案基于当前工程（`ARMDebugPro.sln`）的目录结构、文件体量分布与工程基建现状制定，旨在解决**仓库体积膨胀、核心模块高耦合（God File）、缺乏自动化测试**及**平台扩展性受限**四大核心问题。

---

## 零、 现状核实（2026-12-22）

| 指南条目 | 实际状态 | 处理结论 |
| :--- | :--- | :--- |
| 根目录 72 MB PDF 需 `git rm --cached` / `filter-repo` | **从未进入版本库**：`.gitignore` 早已含 `*.pdf`，`git ls-files` 查无此文件 | 无需清理历史；README 已补 ST 官网下载链接 |
| 归档内含 `core/obj/`、`desktop/obj/` | 两者均在 `.gitignore` 中，未跟踪 | 无需 `git rm`；`scripts/build.ps1` 已加 `dotnet clean` |
| `KestrelGatewayHost.cs` 75.3 KB / `IProbeBackend.cs` 28.9 KB / `BuildArtifactParserEngine.cs` 28.1 KB | `KestrelGatewayHost.cs` 已缩至 6.6 KB（Domain Endpoints + Session/Lifecycle/Helpers partial）；探针拆为接口模型 + `JLinkProbeBackend` + `JLinkBusArbiter`；解析器拆为模型/接口 + ELF/MAP/HEX partial | P1 后端拆分完成（v4.35 / v4.37） |
| `app.js` 156.8 KB / `data.js` 159.6 KB 全局脚本 | 已迁移为 `assets/js/` 原生 ES Modules；器件库拆为 `assets/data/catalog.json` + `assets/data/families/*.json`，选中器件族后异步加载并缓存；`WebAssets` 通配资源归一化释放 | P1 前端模块化与 JSON 按需加载完成（v4.37）；轮询迁至 `/ws/stream` 留待后续 |
| 无测试工程 | 已建 `tests/ArmDebugPro.Core.Tests`（xUnit，51 项测试，含 `GatewaySecurityTests`、动态端口回退、合并读取边界、最小 ELF 节表解析、参数迁移与探针低内存器件映射测试）与 GitHub Actions CI | P2 单元测试/安全回归完成（v4.34 / v4.36 / v4.38 / v4.39 / v4.40） |
| 桌面常驻内存偏高 | Workstation GC + `runtimeconfig.template.json` 低内存 GC 配置；WebView2 精简参数 + 最小化挂起；ELF 按需流式解析 + `SymtabOnly` + LOH 压缩；前端波形 TypedArray 环形缓冲与器件族单族缓存；探针日常连接使用通用 Cortex 内核、烧录时再切精确器件；新增 `--headless` | 内存优化完成（v4.39 / v4.40）；桌面进程 Private ~72 MB（Working Set ~123 MB），WebView2 Private ~108 MB |
| 打包 `*.zip` 未忽略 | 属实（工作区有 `ARMDebugPro.zip`） | `.gitignore` 已补 `*.zip` / `*.7z` / `*.tar.gz` |
| 规格文档单文件 137 KB 且口径冲突 | 已拆分为 `spec-ui.md` / `devices.md` / `spec-api.md` / `CHANGELOG.md`，原文件保留为索引；7 处冲突已校准 | P0 文档规范化完成（v4.36） |

---

## 一、 问题总览与改进优先级

| 优先级 | 问题域 | 现状特征 | 目标状态 |
| :--- | :--- | :--- | :--- |
| **P0（立即执行）** | 仓库资产与构建卫生 | 根目录存放 75.9 MB 芯片手册 PDF；归档内含 `core/obj/`、`desktop/obj/` 编译缓存 | 源码仓瘦身至 2 MB 以内，构建产物完全隔离，文档目录规范化 |
| **P1（核心重构）** | 后端大文件与接口解耦 | `KestrelGatewayHost.cs`（75.3 KB）、`IProbeBackend.cs`（28.9 KB）、`BuildArtifactParserEngine.cs`（28.1 KB）高度耦合 | 按业务域拆分 HTTP 路由，分离抽象接口与具体探针/解析器实现 |
| **P1（核心重构）** | 前端模块化治理 | `app.js`（160.6 KB）与 `data.js`（163.4 KB）混写，无模块边界 | 迁移至原生 ES Modules（或轻量构建），分离数据字典、通信层与视图层 |
| **P2（质量基建）** | 自动化测试与仿真 | 解决方案无测试工程，二进制解析与烧录逻辑缺乏回归保护 | 建立 `ArmDebugPro.Core.Tests` 与 Mock 探针后端，覆盖核心解析与状态机 |
| **P3（体验升级）** | 跨平台宿主支持 | `desktop/` 绑定 `net10.0-windows` | 保留 Windows 桌面壳的同时，提供跨平台 Web/CLI 启动入口 |

---

## 二、 阶段一（P0）：仓库瘦身与目录规范化

### 1. 清理大体积二进制文档与构建缓存
* **移出芯片参考手册**：将 `rm0477-stm32h7rx7sx-armbased-32bit-mcus-stmicroelectronics.pdf`（75.9 MB）从 Git 仓库中移除，改为在 `README.md` 中提供 STMicroelectronics 官方下载链接或内部文档库地址。
* **清理历史体积**（如已提交至 Git 历史）：
  ```bash
  git rm --cached rm0477-stm32h7rx7sx-armbased-32bit-mcus-stmicroelectronics.pdf
  # 若需彻底抹除历史记录，可使用 git filter-repo：
  # git filter-repo --path rm0477-stm32h7rx7sx-armbased-32bit-mcus-stmicroelectronics.pdf --invert-paths
  ```
* **清理编译产物与打包脚本**：
  * 删除仓库中残留的 `core/obj/` 与 `desktop/obj/` 目录。
  * 完善 `.gitignore`，确保忽略 `bin/`、`obj/`、`*.user`、`.vs/` 及打包生成的 `*.zip`。
  * 更新 `scripts/build.ps1`，在执行发布打包前强制运行 `dotnet clean` 并仅打包干净源码或 `dotnet publish` 输出目录。

### 2. 重整目录结构
将散落在根目录的设计规格文档归档至 `docs/`，规划后的标准目录结构如下：

```text
ARMDebugPro/
├── docs/
│   └── armdebugpro_v4_12.md          # 从根目录迁入设计规格文档
├── src/
│   ├── ArmDebugPro.Core/             # 核心库 (net10.0)
│   ├── ArmDebugPro.Desktop/          # Windows 桌面宿主 (net10.0-windows)
│   └── ArmDebugPro.Web/              # 前端静态资源与模块
├── tests/
│   └── ArmDebugPro.Core.Tests/       # xUnit / NUnit 单元测试工程
├── scripts/
│   └── build.ps1                     # 规范化清理、测试与打包脚本
├── ARMDebugPro.sln
├── README.md
└── .gitignore
```

---

## 三、 阶段二（P1）：后端核心服务与网关拆分

### 1. 拆分 `KestrelGatewayHost.cs`（75.3 KB $\rightarrow$ 多域 Endpoint）
避免在单一主机类中集中编写路由注册、参数校验、异常捕获与业务编排。建议将其拆分为：

* **`Gateway/KestrelGatewayHost.cs`（< 5 KB）**：仅负责 Kestrel 服务器配置、CORS 策略（严格限制 `localhost` / `127.0.0.1`）、全局异常处理中间件与路由映射入口。
* **`Gateway/Endpoints/ProbeEndpoints.cs`**：探针扫描、连接、断开、目标芯片复位与内核状态查询接口。
* **`Gateway/Endpoints/MemoryEndpoints.cs`**：内存读写、监控变量（`ParameterStore`）增删改查与实时采样流（SSE / WebSocket）推送。
* **`Gateway/Endpoints/FlashEndpoints.cs`**：固件加载、擦除、烧录进度查询与校验接口。
* **`Gateway/Endpoints/SymbolEndpoints.cs`**：ELF/AXF/MAP 文件解析与 SVD 外设寄存器树查询接口。
* **`Gateway/Endpoints/SerialEndpoints.cs`**：串口列表枚举、开关与数据收发接口。

### 2. 解耦 `IProbeBackend.cs`（28.9 KB）
严格遵循“接口与实现分离”原则：
* **`Services/Abstractions/IProbeBackend.cs`（< 4 KB）**：仅保留纯粹的探针操作契约（连接、SWD/JTAG 读写、内存块读写、内核停机/单步/运行）。
* **`Services/Backends/`**：按具体驱动拆分为独立实现类：
  * `CmsisDapBackend.cs`
  * `StLinkBackend.cs`
  * `JLinkBackend.cs`
  * `MockProbeBackend.cs`（用于无硬件联调与自动化测试）

### 3. 解耦 `BuildArtifactParserEngine.cs`（28.1 KB）
按二进制/文本格式拆分解析策略，引入策略模式（`IArtifactParser`）：
* `ElfSymbolParser.cs`（解析 ELF/AXF DWARF 与符号表）
* `MapFileParser.cs`（解析 GCC / Keil / IAR 链接器 `.map` 文件）
* `HexBinLoader.cs`（解析 Intel HEX 与裸 BIN 镜像）

---

## 四、 阶段三（P1）：前端零构建模块化重构

在不引入复杂 Node.js 打包工具链的前提下，利用现代 WebView2 / 浏览器原生支持的 **ES Modules (`<script type="module">`)** 拆分 `app.js` 与 `data.js`。目前已完成入口/通信/器件库拆分与 JSON 按需加载；页面组件后续可在不改变资源清单的前提下继续从 `main.js` 外移：

```text
assets/
├── theme.css
├── data/
│   ├── catalog.json          # 9 厂商 62 款芯片轻量目录（首屏加载）
│   └── families/*.json       # 16 族外设/寄存器模板（按需 fetch 并缓存）
└── js/
    ├── main.js               # 应用初始化与事件入口（后续可继续拆 pages/components）
    ├── gatewayClient.js      # 统一封装 fetch 与 ApiEnvelope<T> 解包
    ├── deviceData.js         # 目录/器件族按需加载、型号解析与 H7R/S 重建
    └── svd_reg_factory.js    # 补充寄存器模板工厂
```

**关键性能修复点**：
* **渲染节流**：高频内存采样数据写入环形缓冲区（Ring Buffer），UI 刷新绑定至 `requestAnimationFrame`（上限 30–60 FPS），避免每次轮询直接操作 DOM。
* **静态数据按需加载**：将 `data.js` 中的芯片预设拆分为按系列加载的 JSON 文件，减少首屏解析阻塞。

---

## 五、 阶段四（P2）：自动化测试与质量保障

### 1. 建立 `ArmDebugPro.Core.Tests` 测试工程
针对无硬件依赖的纯计算与解析模块优先补齐单元测试（目标覆盖率 $\ge 80\%$）：

1. **`MemoryValueDecoderTests`**：覆盖 `int8`/`uint32`/`float`/`double`、小端/大端字节序、位域掩码提取及越界字节数组防护。
2. **`BuildArtifactParserTests`**：使用精简的测试夹具（样本 `.map`、微型 `.elf`、`.hex`），验证全局变量地址、结构体成员偏移与数组长度解析准确性。
3. **`SvdDynamicLoaderTests`**：验证标准 CMSIS-SVD XML 的外设基地址、寄存器偏移、读写权限（`read-only` / `write-only`）与枚举字段解析。
4. **`EdgeRuleEngineTests`**：验证上升沿、下降沿、阈值越界触发条件及防抖边界。

### 2. 引入无硬件仿真模式（`MockProbeBackend`）
* 在网关启动参数中增加 `--mock` 开关。
* 仿真探针在内存中维护一段虚拟 SRAM（如 `0x20000000` 起 128 KB），内置正弦波、锯齿波与计数器模拟寄存器变化，支持无开发板状态下的全链路 UI 联调与压测。

---

## 六、 阶段五（P3）：跨平台与安全加固

1. **安全基线加固**：
   * 确认 `KestrelGatewayHost` 默认仅绑定 `http://127.0.0.1:{dynamic_port}`，禁止监听 `0.0.0.0`，防止局域网内其他主机未授权读写目标板内存或擦除 Flash。
   * 为本地 API 增加一次性启动 Token（由 `Desktop` 宿主生成并通过注入脚本或 Query 传递给 WebView2），防止恶意网页通过本地回环接口发起 CSRF 攻击。
2. **跨平台 Web 启动模式**：
   * 在 `ArmDebugPro.Core` 或独立控制台入口中支持 `dotnet run -- --open-browser`，使 Linux / macOS 开发者无需依赖 `net10.0-windows` 的 WinForms 宿主即可通过本地浏览器使用完整调试功能。

---

## 七、 执行检查清单（Checklist）

- [x] 移除根目录 `rm0477-*.pdf` 并清理 Git 历史大文件（核实：PDF 从未入库，无需 `filter-repo`）
- [x] 清理 `obj/`、`bin/` 目录，更新 `.gitignore` 与 `scripts/build.ps1`（已补 `*.zip`，`build.ps1` 已前置 `dotnet clean`）
- [x] 将 `armdebugpro_v4_12.md` 移动至 `docs/`
- [x] 拆分 `KestrelGatewayHost.cs` 为按领域划分的 Endpoint 类
- [x] 拆分 `IProbeBackend.cs` 与 `BuildArtifactParserEngine.cs` 的接口与具体实现
- [x] 将 `assets/app.js` 与 `assets/data.js` 重构为 ES Modules 目录结构
- [x] 创建 `ArmDebugPro.Core.Tests` 并完成核心解析器与解码器单元测试
- [x] 为 Kestrel 网关增加 `127.0.0.1` 绑定限制与会话 Token 鉴权
- [x] 增加网关动态空闲端口回退与 `session.json` 原子写入
- [x] 将读取速率迁入 `ParameterStore.watch.pollIntervalMs`（兼容旧 localStorage 一次性迁移）
- [x] 在变量快照中落地相邻地址合并批量读取（`WatchReadCoalescer`，单块上限 `4096 B`、不跨 512MB 内存区，前端周期估算同步同规则）
- [x] `session.json` 临时文件原子替换并收紧 Windows ACL（仅当前用户与 SYSTEM）
- [x] 新增 `GatewaySecurityTests`（ReadOnly 写接口 403（含 `.flm` 路径修改）/ 无 Token 401 / 跨站 Origin 403 / session ACL / 端口占用动态回退）
- [x] `/api/v1/system/status` 暴露合并读取统计，`watchReadEstimate()` 改按合并批次数计算周期下限
- [x] 规格文档拆分为 `spec-ui.md` / `devices.md` / `spec-api.md` / `CHANGELOG.md` 并校准 7 处口径冲突
- [x] 新增 `.github/workflows/release.yml`（`v*` 标签自动发布 `ARMDebugPro.exe` 与 `ARMDebugPro.exe.sha256`）
- [x] 前端迁至 `assets/js/` 并将器件库拆为 `assets/data/catalog.json` + 16 个 `families/*.json` 按需加载
- [x] `WebAssets` 改通配发现内嵌资源并归一化 Windows 递归目录反斜杠，缺失入口时显式失败
- [x] 增加 `ParameterStore` 草稿持久化/恢复测试，验证 `.armproj` 可完整还原 `watch.pollIntervalMs`
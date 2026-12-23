# ARMDebugPro 规范文档索引 (V1.0.03.R)

> 原 `armdebugpro_v4_12.md` 单文件规格（137 KB / 800+ 行）已于 2026-12-22 按领域拆分为 4 份文档，并统一校准版本号、导航页数、内存上限、圆角策略、符号优先级、器件族表与重构指南状态 7 处口径冲突。

## 文档导航

| 文档 | 内容 |
| :--- | :--- |
| [spec-ui.md](spec-ui.md) | 视觉体系、单行融合顶栏、侧栏 8 页导航与各子界面交互规范 |
| [devices.md](devices.md) | 总线仲裁、高频波形、ELF/DWARF/MAP/HEX 解析、SVD 器件族与端侧规则引擎 |
| [spec-api.md](spec-api.md) | 鉴权与三级安全门禁、ParameterStore API、REST / WebSocket / MCP 接口契约 |
| [CHANGELOG.md](CHANGELOG.md) | 单文件交付架构、csproj 配置、发布流程、修订记录与已知边界 |
| [armdebugpro-refactor-guide.md](armdebugpro-refactor-guide.md) | 架构重构与工程改进指南（含完成状态清单） |

## 统一口径

| 项目 | 统一值 |
| :--- | :--- |
| 对外版本号 | `V1.0.03.R`（CLR `Version=1.0.3`） |
| 导航页面 | 8 页：`rtt / watch / svd / memory / flash / net / diag / settings`，快捷键 `Alt+1..8` |
| 内存单次读取上限 | `16384 B`（16 KB） |
| 窗口圆角 | Windows 11 使用 DWM 原生圆角；Windows 10 使用 `CreateRoundRectRgn + SetWindowRgn` 按 DPI 兜底 |
| 默认符号源优先级 | `Auto`（ELF 优先、MAP 补齐） |
| H7R/S 内置外设模型 | `70 外设 / 814 寄存器`（H743 基础模板 `47 / 669`） |
| 前端入口 | 原生 ES Modules：`assets/js/main.js`（由 `index.html` 以 `type="module"` 加载），器件库为 `assets/data/catalog.json` + `assets/data/families/<family>.json` 按需加载 |
| 探针连接与低内存策略 | 日常调试使用通用 Cortex 内核连接（覆盖 60 款 Cortex-M 映射），烧录/擦除临时切换 `probe.device` 精确型号；J-Link 错误/警告回调接管，无原生模态弹窗 |

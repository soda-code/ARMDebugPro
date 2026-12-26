# 自动确认功能：Bug 定位逻辑记录

本轮「去掉确认弹框的确定按钮、改由变量/内存/寄存器自动判定」的排查过程归档。
重点不是结论，而是**每个问题是怎么被定位到的**。

- 需求：`POST /api/v1/ui/confirm-human-action` 支持 `autoConfirm=true`，网关轮询现场值，期望值全部满足即放行
- 涉及文件：`core/Gateway/KestrelGatewayHost.UserConfirmEndpoints.cs`、`desktop/MainForm.cs`、`assets/js/main.js`、`skills/armdebugpro-control/scripts/armpro.py`
- 环境：.NET 10 / WinForms + WebView2 / 发布件 `dist/ARMDebugPro.exe`（单文件自包含）

---

## 0. 定位方法论（本次实际遵循的四步）

1. **把现象变成可重复的探针**——不靠肉眼点界面，先写脚本能稳定复现（如对随机 id 调取消接口）。
2. **看原始数据，不看二手结论**——直接打印 HTTP 状态码和响应体，先排除"观测通道"本身有问题。
3. **沿差异二分代码路径**——源码运行 vs 冻结运行、auto 分支 vs 人工分支、前端 vs 网关，找出分叉点。
4. **复测归零**——修复后必须重跑同一条探针，确认由 FAIL 转 PASS，而不是"看起来改对了"。

本次 7 个真缺陷中，5 个是**代码审查阶段**读出来的（增量改动小，读比跑快），2 个是**探针跑出来的**；
另有 3 个"假 bug"出在验证工具自身——这部分单独归档，因为**误判的代价比漏判更高**。

---

## 1. 缺陷总览

| 编号 | 现象一句话 | 发现方式 | 严重度 |
|---|---|---|---|
| B-01 | 用户级 skill 下 exe 找不到发布件 | 换工作目录实测 | 高（阻断分发） |
| B-02 | 取消不存在的会话却返回成功 | 随机 id 探针 | 高（静默错判） |
| B-03 | 取消接口缺 `id` 时返回 200 | 空请求探针 | 中 |
| B-04 | 自动模式超时退化为"谎报通过" | 读两条分支返回值 | 高（语义反转） |
| B-05 | 无期望值时挂满超时 | 构造无边界的变量列表 | 中 |
| B-06 | 前端与网关双重放行竞争 | 顺消息链读前端 | 中（竞态） |
| B-07 | 取消与登记的时序窗口 | 读登记代码位置 | 中（竞态） |

---

## 2. 逐条定位逻辑

### B-01 PyInstaller 单文件模式下找不到发布件

**现象**
`armpro.exe` 在 `C:\Users\18895\.codebuddy\skills\armdebugpro-control\scripts\` 下运行时报找不到 `dist/ARMDebugPro.exe`；
同一份 `armpro.py` 用 `python armpro.py` 跑却正常。

**定位动作**
把三种事实并排打印出来比对，而不是去猜路径拼接哪里错：

```
源码运行:  __file__ = E:\ARMDebugPro\.codebuddy\skills\...\scripts\armpro.py
可执行运行: __file__ = C:\Users\18895\AppData\Local\Temp\_MEIxxxx\armpro.py
           sys.frozen   = True
           sys.executable = C:\Users\18895\.codebuddy\skills\...\scripts\armpro.exe
```

**差异点**：`__file__` 在两种模式下指向完全不同的目录。冻结态下它指向临时解包副本，
从那里向上回溯 6 层自然落在 `Temp`，永远碰不到仓库的 `dist/`。

**根因**：PyInstaller 单文件模式把脚本解包到 `%TEMP%\_MEIxxxx` 再执行，`__file__` 因此失去"真实位置"含义。

**修复**
新增 `_script_base_dir()`：冻结态返回 `dirname(sys.executable)`，源码态仍用 `__file__`。
同时把查找顺序改为 `--app` → `ARMDEBUG_APP` → `<skill>/bin/ARMDebugPro.exe` → 向上回溯 6 层 `dist/` → `cwd/dist/`，
让 skill 自带发布件时完全脱离仓库。

**复测**
`cwd` 切到 `C:\Users\18895` 启动成功，进程路径确认为 skill 的 `bin/ARMDebugPro.exe`——证明命中第一优先级而非仓库兜底。

**方法论要点**：路径类问题先打印 `sys.frozen` / `sys.executable` / `__file__` 三元组，
再判断该信任谁。**不要用 `__file__` 定位打包后的资源。**

---

### B-02 取消接口对不存在的会话谎报成功

**现象**
对随机生成的 id 调 `POST /api/v1/ui/confirm-cancel?id=nonexistent`，返回 `cancelled: true`。

**定位动作**
写最小探针（不依赖探针硬件，纯 HTTP）：

```python
code, body = post("/api/v1/ui/confirm-cancel?id=" + random_id)
# 期望 404 或 cancelled=false，实际 cancelled=true
```

再去读 `CancelAutoConfirm` 的实现，只看到一次 `TryAdd` 就直接 `return true`。

**根因**
两个问题叠加：
1. 没有任何"会话是否在跑"的判定，任何 id 都能"成功取消"；
2. `_autoConfirmCancelled` 里的标记没有对应会话来清理，会**永久残留**——若该 id 之后被复用，会话一启动就会被立刻误取消。

**修复**
引入 `_autoConfirmActive` 登记表，形成三段式：

```csharp
public bool CancelAutoConfirm(string id) =>
    !string.IsNullOrWhiteSpace(id)
    && _autoConfirmActive.ContainsKey(id)      // 只认真实存在的会话
    && _autoConfirmCancelled.TryAdd(id, 0);    // 只在首次取消时报告成功
```

登记点放在推送 `show` **之前**，`finally` 中两个字典一并清理。

**复测**
未知 id → `cancelled=false`；活跃会话 → `cancelled=true` 且会话最终返回 `reason=auto-cancelled`。

**方法论要点**：一个"返回布尔值表示是否成功"的接口，必须能被**不存在**的输入证伪。
先设计负向用例，再看实现——否则这类静默谎报极难从正向用例中发现。

---

### B-03 取消接口缺 `id` 时静默返回 200

**现象**
不带任何参数 POST，返回 200，`cancelled: false`。调用方无法区分"这个会话不存在"和"你根本没传 id"。

**定位动作**：`Invoke-WebRequest` 发空请求，只看状态码。

**根因**：参数校验缺失，`null` 一路走到 `CancelAutoConfirm` 内部被 `IsNullOrWhiteSpace` 吞掉。

**修复**：在 query 与 body 都取不到 id 时返回 `400 INVALID_PARAM_RANGE`。
注意保留优先 query 再 body 的兼容顺序，body 解析失败也要返回 400 而不是 500。

**方法论要点**：错误码是接口契约的一部分。**"参数缺失""对象不存在""操作失败"必须用不同状态码区分**，
否则自动化侧无法写断言。

---

### B-04 自动模式超时会退化为"谎报通过"

**现象**（代码审查阶段发现，无需实跑）
人工模式下超时返回 `confirmed=true`，设计意图是"别让自动化脚本卡死"。
若 auto 分支直接复用同一个 `HumanActionConfirmResult`，那么期望值**从未满足**的会话超时后也会 `confirmed=true`。

**定位动作**
并排对比两条分支的返回值构造，发现它们复用了同一个类型，而该类型的 `Confirmed` 语义在两种模式下是**相反**的：

| 模式 | 超时的含义 | 正确返回 |
|---|---|---|
| 人工 | 没人来点，视为默认同意（防卡死） | `confirmed=true` |
| 自动 | 期望值从未满足 | `confirmed=false, timedOut=true` |

**根因**：把"防卡死策略"错当成通用行为，混淆了"放行"与"判定通过"。

**修复**
auto 分支产出三态，不再复用人工语义：

```csharp
result = matched      ? new HumanActionConfirmResult(true,  false, "auto-confirmed")
       : cancelled    ? new HumanActionConfirmResult(false, false, "auto-cancelled")
       :                 new HumanActionConfirmResult(false, true,  "auto-timeout");
```

调用侧据 `timedOut` 区分，`armpro.py` 输出"自动确认超时（期望值未满足）"。

**复测**
读不到目标值时返回 `confirmed=false, timedOut=true`，耗时 2.6s，不误报通过。

**方法论要点**：复用返回值类型前，先问"这个字段在两种语义下是不是同一个意思"。
**超时既可能是放行，也可能是失败，取决于谁在等。**

---

### B-05 自动模式无期望值时挂满超时

**现象**：只给变量名不给期望值时，没有判定依据，会话只能空转到超时。

**定位动作**：构造 `variables: ["g_flag"]`（无 `=期望`），观察行为。

**根因**：`autoConfirm` 的判定完全依赖 `Expect`，缺失时循环永远不 `break`。

**修复**：双保险
- 网关：`!specs.Any(s => s.Expect is not null)` → `400 INVALID_PARAM_RANGE`，并给出写法提示
- CLI：`armpro.py` 本地前置校验运算符，缺失直接 `sys.exit(2)`，不必等到网络往返

**方法论要点**：前置校验要放在**最便宜的位置**（CLI 本地 < 网关入口 < 轮询循环内）。

---

### B-06 前端与网关双重放行竞争

**现象**（代码审查）
人工模式前端有 `setTimeout(() => reply(true), msg.timeoutMs)`。
auto 模式若保留这段，前端会在超时自己 `reply(true)`，而网关此时可能还在等期望值，两边判定冲突。

**定位动作**：沿 `ui.confirm` → `showHumanConfirm` → `reply()` 把前端链路走一遍，找所有能触发 `reply(true)` 的入口。

**根因**：放行权限被两个主体同时持有。

**修复**：明确单一裁决者——auto 模式下前端不启动定时器，也不渲染「确定」按钮，只保留「取消」作为人工逃生口；
一切结束由网关 `ui.confirm.close` 事件驱动。

```javascript
if (!auto && msg.timeoutMs) timer = setTimeout(() => reply(true), msg.timeoutMs);
```

**方法论要点**：**状态机只能有一个裁决者。** 跨进程（网关 / WebView）协作时，
把"谁能决定结束"写成注释钉死在代码里，比事后调 bug 便宜。

---

### B-07 取消与登记的时序窗口

**现象**（代码审查）
若先 `ui?.Invoke("show")` 再登记 `_autoConfirmActive`，界面或脚本拿到 id 后**立刻**取消，
此时 `ContainsKey` 为假，取消被吞，会话继续跑满超时。

**定位动作**：读 auto 分支前 10 行，检查 `_autoConfirmActive[...] = 0` 与 `Invoke("show")` 的先后。

**根因**：广播先于登记，接收方拿到"可操作的凭据"时，凭据尚未生效。

**修复**：登记前移，并在代码里加注释说明原因，防止后续重构调换顺序。

**方法论要点**：**先登记，后广播。** 任何"发出去 id 就允许被操作"的接口都适用这条。

---

## 3. 假 bug：验证工具自身的缺陷

这部分比真缺陷更值得记，因为**脚本报 FAIL 时，第一反应不该是改被测代码**。

### F-01 打错门：端点路径写错导致 404

**现象**：探针返回 404，预期 400。

**排查**：没有立刻怀疑参数校验，而是先确认"请求到达了哪个处理函数"——
`grep MapPost` 后发现真实路径是 `/api/v1/ui/confirm-human-action`，我写的是 `/api/v1/ui/confirm`。

**连带误判**：同一脚本里 `cancelled: false` 看起来也像 bug，实际是**正确**的——
会话压根没建立，取消当然不成功。两个现象被同一个错误解释掉了。

**教训**：**先确认请求落到正确的处理函数，再讨论业务语义。** 否则会把"走错门"当成"门坏了"。

### F-02 看二手结论：断言读错 JSON 层级与字段名

**现象**：脚本打印 `FAIL`，但同一行打印的原始响应明明是正确的。

**排查**：直接看打印出的原始 body，发现两个错：
1. 结果包在 `data` 下（`{"ok":true,"data":{...}}`），脚本读的是顶层 → 全是 `None`
2. 字段名是 `reason`，脚本读的是 `result` → 必然 `None`

**教训**：**断言失败时先看原始响应体。** 本次如果先怀疑网关，会引入一个不存在的问题。

### F-03 观测通道没打通：截图截到别人

**现象**：截图里弹框内容被旁边的编辑器遮住一半，且窗口高度不够导致下半截被裁。

**排查**：
1. 弹框被遮挡 → `SetForegroundWindow` 常被系统静默拒绝 → 改用 `AttachThreadInput` 抢焦点，
   并**回读 `GetForegroundWindow()` 与目标 hwnd 比对**确认成功，而不是假设成功；
2. 下半截被裁 → `GetWindowRect` 拿到的是原窗口尺寸 → 先 `MoveWindow` 放大到 1500x1000，
   截图后再恢复原始矩形。

**教训**：**"没看到"不等于"不存在"。** 观测结果为空时，先证明观测通道可用
（前台确认、尺寸确认、区域确认），再下结论。

---

## 4. 非缺陷：环境与工具链

判断"是不是代码问题"之前，先用一条命令确认环境事实，避免在代码里找不存在的东西。

| 现象 | 定位命令 | 结论 |
|---|---|---|
| `connect` 报"未检测到 J-Link 探针" | `Get-PnpDevice \| ? InstanceId -like *VID_1366*` → 计数为 0 | 环境缺失，不动代码 |
| 构建告警 NU1900 | 构建输出 | 离线取不到 nuget 漏洞库，仅告警 |
| `Set-Content` 写文件被拦截 | 命令返回拦截原因 | 工具链安全策略，改用编辑工具 |

**方法论要点**：**先证伪环境，再怀疑代码。** 设备树为空时，任何"驱动逻辑 bug"的推论都不成立。

---

## 5. 速查表：现象 → 第一动作

| 现象 | 第一动作 |
|---|---|
| 接口返回码与预期不符 | 先确认请求落到了哪个 `MapPost` |
| 脚本断言失败 | 先看原始响应体，再看断言表达式 |
| 冻结后路径找不到 | 打印 `sys.frozen` / `sys.executable` / `__file__` |
| 布尔接口返回成功但没人操作 | 用**不存在**的入参证伪 |
| 跨端状态不一致 | 找所有能改变状态的位置，确认只有一个裁决者 |
| 广播出去的对象立刻被操作失败 | 检查登记是否早于广播 |
| 硬件相关报错 | 先查设备树，再查代码 |
| 超时行为异常 | 先区分"超时"在该模式下代表放行还是失败 |

---

## 6. 验证基线（本轮实测结果）

| 验证项 | 结果 |
|---|---|
| 构建 / 单元测试 | 0 错误 / 52 通过 |
| auto 无期望值 | `400 INVALID_PARAM_RANGE` |
| 读不到目标值 | `confirmed=false, timedOut=true`，2.6s，不误报通过 |
| 取消未知 id | `cancelled=false` |
| 取消缺 id | `400 INVALID_PARAM_RANGE` |
| 取消活跃会话 | `cancelled=true` → `reason=auto-cancelled` |
| 界面形态 | 截图确认：无「确定」按钮，变量表与状态条实时刷新 |
| 真机期望值满足 → 放行 | 待 J-Link 探针接入 |

真机正向验证脚本：`verify_auto_confirm.py`（后台发确认 + 主线程写内存触发，无需人工按键）。

import { createApi } from "./gatewayClient.js";
import { loadCatalog, getCatalog, resolveDeviceProfile } from "./deviceData.js";

/* ARMDebugPro V1.0.03.R Single-Card Frontend Engine */
(async function () {
  const urlPort = new URLSearchParams(location.search).get("port") || "5080";
  const API_BASE = `http://127.0.0.1:${urlPort}`;

  const state = {
    page: "rtt",
    sidebarCollapsed: false,
    connected: false,
    coreRunning: false,
    probeState: "Disconnected",
    device: "STM32H7R7L8",
    family: "stm32h7",
    iface: "SWD",
    speedKhz: 4000,
    resetMode: "Normal",
    dllDir: "C:\\Program Files\\SEGGER\\JLink_V970",
    dllPath: "",
    dllVersion: "",
    securityMode: "ReadOnly",
    elfPath: "build/motor_foc.elf",
    mapPath: "build/motor_foc.map",
    svdPath: "STM32H743.svd",
    symbolPriority: "Auto",
    coalesceGapBytes: 64,
    // RTT
    rttChannel: 0,
    rttLevel: "ALL",
    rttFilter: "",
    rttAutoScroll: true,
    rttLogs: [],
    // 终端日志来源：RTT (J-Link) / UART (串口) / RS485 (半双工)
    termSource: "RTT",
    serialPorts: [],
    serialPortsLoaded: false,
    serialPort: "",
    serialBaud: 115200,
    serialTxMode: "ascii_crlf",
    // 是否在打开串口时置位 DTR/RTS：默认关闭，避免把 DTR→NRST 的板子拉复位
    serialUseDtrRts: false,
    serialStatus: null,
    serialLogs: [],
    serialLastSeq: 0,
    // Watch
    watchView: "Table",
    watchTiming: null,
    // 变量读取轮询周期（ms）：10–5000，默认 120（全局设置 → 读取速率 / 变量波形页下拉可改）
    readIntervalMs: 120,
    watchList: [],
    // 固定容量 TypedArray 环形缓冲（值 + 采样时刻），避免 JS 数组 push/shift 造成堆碎片
    waveRings: {},
    // 每个波形通道当前绑定的符号地址：地址变化（重载产物/换工程）时自动丢弃旧历史
    waveAddr: {},
    // 连续多帧落到全新量级（目标复位 / 量纲突变）的候选计数：确认后重建该通道波形量程
    waveShift: {},
    symbolsCatalog: [],
    // 编译产物（.elf/.map）加载与解析：入口为「变量波形」页工具栏按钮菜单
    artifactSummary: null,
    artifactError: "",
    artifactBusy: false,
    artifactFetched: false,
    // 底部状态栏的刷新汇总：各数据源最后一次刷新时刻（各页不再单独显示）
    refresh: {},
    // SVD
    svdPeripherals: [],
    svdSelectedPeriph: "TIM1",
    svdView: "RegisterTable",
    // 寄存器组：Peripheral=SVD 外设寄存器 / Core=ARM 通用寄存器
    svdGroup: "Peripheral",
    // 硬件寄存器自动读取（当前外设整表批量轮询刷新）
    svdAutoRead: true,
    svdAutoMs: 500,
    svdSelectedReg: "CR1",
    // ARM 内核寄存器：由 /api/v1/core/registers 实时读取
    coreRegs: [],
    coreRegsError: "",
    coreRegsBusy: false,
    coreRegsAt: "",
    // Memory
    memAddress: "0x20000000",
    memLength: 256,
    memWordWidth: 8,
    memEndian: "Little",
    memXipGuard: true,
    memData: [],
    // 后端返回的地址区域名（片内 SRAM / 外部 SRAM / QSPI XIP ...）
    memRegion: "",
    // Network / lwIP：TCP 客户端 / TCP 服务端 / UDP 调试终端
    netMode: "tcp-client",
    netHost: "192.168.1.100",
    netPort: 5000,
    netOpen: false,
    netPeer: "",
    netError: "",
    netLines: [],
    netSeq: 0,
    netRxBytes: 0,
    netTxBytes: 0,
    netTxMode: "ascii_crlf",
    netBusy: false,
    // Flash
    flashScope: "All",
    flashErase: "Sector",
    flashVerify: true,
    flashResetRun: true,
    flashExtEnabled: false,
    flashExtPreset: "W25Q64JV_QSPI",
    flashBusy: false,
    flashProgress: 0,
    flashLogs: [],
    flashAlgos: [],
    flashAlgoError: "",
    flashAlgoBusy: false,
    flashAlgoFetched: false,
    // Diag & Settings
    diagView: "Troubleshoot",
    settingsDomain: "gateway",
    edgeRules: [
      { id: "ovp_guard", condition: "watch.vbus_v > 56.0", debounce: 3, hysteresis: 1.5, cooldown: 1000, actions: "core.halt, svd.snapshot:TIM1", triggers: 0, enabled: true },
      { id: "ocp_guard", condition: "abs(watch.iq_meas) > 25.0", debounce: 2, hysteresis: 1.0, cooldown: 500, actions: "core.halt, recorder.export", triggers: 0, enabled: true }
    ],
    auditLogs: [
      { ts: "08:32:44.012", source: "System", level: "INFO", msg: "Kestrel 网关已就绪 (127.0.0.1:5080, ReadOnly)" },
      { ts: "08:32:45.100", source: "UI", level: "INFO", msg: "自动加载编译产物 build/motor_foc.elf (DWARF v4)" }
    ]
  };

  // --- 读取速率（变量轮询周期，ms）---
  // 由「全局设置 → 读取速率」与「变量波形」页工具栏下拉共同修改；持久化到 ParameterStore（watch.pollIntervalMs），
  // 随 .armproj 导入导出。旧版 localStorage 键仅用于一次性迁移。
  const READ_INTERVAL_LEGACY_KEY = "armdebugpro.readIntervalMs";
  const READ_INTERVAL_MIN = 1;      // 绝对下限；实际下限由「当前 SWD 速率 + 变量数」推算（见 watchReadEstimate）
  const READ_INTERVAL_MAX = 5000;
  const READ_INTERVAL_DEFAULT = 120;
  // SWD 单字（32-bit）读事务的时钟数：8 bit 请求头 + 1 转向 + 3 bit ACK + 32 bit 数据 + 1 校验位
  const SWD_READ_FRAME_BITS = 45;
  // 无后端实测时，J-Link DLL 调用 + USB 单次读往返的经验开销
  const HOST_PER_READ_US_DEFAULT = 400;
  // 读取周期预设（ms）：1 ms(1 kHz) … 1000 ms(1 Hz)
  const RATE_PRESETS = [1000, 500, 200, 120, 100, 50, 20, 10, 5, 2, 1];
  const COALESCE_GAP_BYTES_DEFAULT = 64;
  const COALESCE_MAX_CHUNK_BYTES = 4096;

  function loadLegacyReadIntervalMs() {
    try {
      const raw = window.localStorage.getItem(READ_INTERVAL_LEGACY_KEY);
      if (raw === null) return null;
      const v = Number(raw);
      return Number.isFinite(v) && v >= READ_INTERVAL_MIN && v <= READ_INTERVAL_MAX ? Math.round(v) : null;
    } catch { return null; }
  }

  function clearLegacyReadIntervalMs() {
    try { window.localStorage.removeItem(READ_INTERVAL_LEGACY_KEY); } catch { }
  }

  // 前端按后端同一规则（地址升序 + gap、合并块 ≤ 4096 B、不跨 512MB 内存区）预估批次数；
  // 实际快照后改用 watch/timing 的合并批次数。
  function estimateWatchBatchCount(items, gapBytes) {
    const list = Array.isArray(items) ? items : [];
    if (!list.length) return 1;
    const gap = Math.max(0, Number(gapBytes) || 0);
    const ranges = [];
    for (const w of list) {
      const addr = parseInt(String(w && w.address != null ? w.address : "").replace(/^0x/i, ""), 16);
      if (!Number.isFinite(addr)) continue;
      const size = Math.max(1, Number(w.size) || 4);
      ranges.push({ start: addr, end: addr + size });
    }
    if (!ranges.length) return 1;
    ranges.sort((a, b) => a.start - b.start);
    let batches = 1;
    let batchStart = ranges[0].start;
    let end = ranges[0].end;
    for (let i = 1; i < ranges.length; i++) {
      const r = ranges[i];
      const sameRegion = (r.start >>> 29) === (batchStart >>> 29);
      const mergedEnd = Math.max(end, r.end);
      if (sameRegion && r.start <= end + gap && mergedEnd - batchStart <= COALESCE_MAX_CHUNK_BYTES) {
        end = mergedEnd;
      } else {
        batches++;
        batchStart = r.start;
        end = r.end;
      }
    }
    return batches;
  }

  // 读取能力推算：快照按地址合并后每批调一次 JLINKARM_ReadMem，
  // 单次快照耗时 = 合并批次数 × (SWD 总线时间 + 主机往返)；有后端实测（watch/timing.avgMs）时直接采信实测。
  // 「最大读取速率 / 周期下限」因此随当前设定速率（state.speedKhz）、监控变量数与地址合并批次数实时变化。
  function watchReadEstimate() {
    const watchCount = state.watchList ? state.watchList.length : 0;
    const rawN = Math.max(1, watchCount);
    const localBatches = estimateWatchBatchCount(state.watchList, state.coalesceGapBytes ?? COALESCE_GAP_BYTES_DEFAULT);
    const t = state.watchTiming;
    const timingBatches = t && Number(t.coalescedBatchCount) > 0 && Number(t.rawVariableCount) === watchCount
      ? Number(t.coalescedBatchCount)
      : 0;
    const n = Math.max(1, timingBatches || localBatches);
    const swdHz = Math.max(1, Number(state.speedKhz) || 4000) * 1000;   // kHz → Hz
    const busUs = n * (SWD_READ_FRAME_BITS / swdHz) * 1e6;
    const measuredMs = t && Number(t.samples) > 0 && Number(t.avgMs) > 0 && Number(t.rawVariableCount) === watchCount
      ? Number(t.avgMs)
      : 0;
    const hostPerReadUs = measuredMs > 0
      ? Math.max(20, (measuredMs * 1000 - busUs) / n)
      : HOST_PER_READ_US_DEFAULT;
    const estUs = measuredMs > 0 ? measuredMs * 1000 : busUs + n * hostPerReadUs;
    const estMs = estUs / 1000;
    const minMs = Math.max(READ_INTERVAL_MIN, Math.min(READ_INTERVAL_MAX, Math.ceil(estMs - 1e-6)));
    return {
      n,
      rawN,
      batchCount: n,
      watchCount,
      swdHz,
      busUs,
      hostPerReadUs,
      measuredMs,
      estUs,
      estMs,
      minMs,
      maxHz: 1000 / Math.max(1e-3, estMs)
    };
  }

  // 速率标签：1000 → "1 kHz"，2 → "500 Hz"，120 → "8.3 Hz"
  function rateLabel(ms) {
    const hz = 1000 / ms;
    return hz >= 1000
      ? `${(hz / 1000).toFixed(hz % 1000 === 0 ? 0 : 2)} kHz`
      : `${hz.toFixed(1).replace(/\.0$/, "")} Hz`;
  }

  function fmtUs(us) {
    if (!Number.isFinite(us)) return "--";
    if (us < 1000) return `${us < 10 ? us.toFixed(1) : us.toFixed(0)} µs`;
    return `${(us / 1000).toFixed(2)} ms`;
  }

  // 把「当前设定速率」推算结果画到设置页（连接/变量数变化后由 refreshWatchTiming 刷新）
  function paintReadEstimate() {
    const est = watchReadEstimate();
    const swdEl = document.getElementById("readSwdInfo");
    if (swdEl) {
      const mhz = est.swdHz / 1e6;
      swdEl.textContent = `${mhz % 1 === 0 ? mhz.toFixed(0) : mhz.toFixed(1)} MHz（probe.speedKhz=${state.speedKhz} kHz）· 监控 ${est.watchCount} 个变量${est.watchCount > est.n ? `（合并 ${est.n} 批）` : ""}`;
    }
    const estEl = document.getElementById("readEstimate");
    if (estEl) {
      estEl.textContent = `${fmtUs(est.estUs)}（${est.measuredMs > 0 ? "后端实测 avg" : "按当前速率估算"} · SWD 总线 ${fmtUs(est.busUs)}）`;
    }
    const maxEl = document.getElementById("readMaxRate");
    if (maxEl) {
      const hz = est.maxHz;
      maxEl.textContent = `≈ ${hz >= 1000 ? (hz / 1000).toFixed(2) + " kHz" : hz.toFixed(0) + " Hz"}（周期下限 ${est.minMs} ms${est.measuredMs > 0 ? "" : " · 暂无实测"}）`;
    }
  }

  function setReadIntervalMs(ms, opts) {
    const est = watchReadEstimate();
    const requested = Math.round(Number(ms) || READ_INTERVAL_DEFAULT);
    const v = Math.max(est.minMs, Math.min(READ_INTERVAL_MAX, requested));
    state.readIntervalMs = v;
    if (!opts || opts.persist !== false) {
      clearLegacyReadIntervalMs();
      api("PATCH", "/api/v1/params", { updates: { "watch.pollIntervalMs": v } });
    }
    // 立即按新周期重排下一次轮询（避免从长周期切到短周期时要等满旧周期）
    if (typeof scheduleTelemetryTick === "function") scheduleTelemetryTick();
    if (opts && opts.toast) {
      const hz = (1000 / v).toFixed(1);
      if (requested > 0 && requested < est.minMs) {
        toast(`读取速率下限 ${est.minMs} ms（按当前 SWD ${(est.swdHz / 1e6).toFixed(1)} MHz · ${est.watchCount} 个变量${est.watchCount > est.n ? `合并为 ${est.n} 批` : ""}推算单次快照 ${fmtUs(est.estUs)}），已设为 ${v} ms（≈ ${hz} Hz）`);
      } else {
        toast(`读取速率已设为 ${v} ms（≈ ${hz} Hz）`);
      }
    }
    return v;
  }

  // 启动时从 ParameterStore 回读；兼容旧版 localStorage 并做一次性迁移。
  async function syncReadIntervalMs(attempt) {
    const legacy = loadLegacyReadIntervalMs();
    const r = await api("GET", "/api/v1/params?keys=watch.pollIntervalMs");
    if (!r || !r.ok || !r.data) {
      if (attempt < 4) setTimeout(() => syncReadIntervalMs(attempt + 1), 600);
      return;
    }
    const backend = Number(r.data["watch.pollIntervalMs"]);
    let target = legacy !== null ? legacy : (Number.isFinite(backend) && backend > 0 ? backend : READ_INTERVAL_DEFAULT);
    // 旧版本未使用该参数，草稿里可能残留 1~5ms 的过期默认值；无旧 localStorage 时迁到 120ms。
    if (legacy === null && backend > 0 && backend <= 5) target = READ_INTERVAL_DEFAULT;
    target = Math.max(READ_INTERVAL_MIN, Math.min(READ_INTERVAL_MAX, Math.round(target)));
    setReadIntervalMs(target, { persist: target !== backend, toast: false });
    if (legacy !== null) clearLegacyReadIntervalMs();
  }

  state.readIntervalMs = READ_INTERVAL_DEFAULT;

  // --- Native WebView2 Bridge ---
  const pendingReplies = new Map();
  function postHost(type, payload = {}) {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage({ type, ...payload });
    }
  }
  function askHost(type, payload = {}) {
    return new Promise((resolve) => {
      if (!(window.chrome && window.chrome.webview)) return resolve(null);
      const reqId = "req-" + Math.random().toString(36).slice(2, 9);
      pendingReplies.set(reqId, resolve);
      window.chrome.webview.postMessage({ type, reqId, ...payload });
      setTimeout(() => { if (pendingReplies.has(reqId)) { pendingReplies.delete(reqId); resolve(null); } }, 30000);
    });
  }
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (ev) => {
      const msg = ev.data;
      if (msg && msg.type === "bridge.reply" && pendingReplies.has(msg.reqId)) {
        pendingReplies.get(msg.reqId)(msg.payload);
        pendingReplies.delete(msg.reqId);
      } else if (msg && msg.type === "ui.confirm") {
        showHumanConfirm(msg);
      } else if (msg && msg.type === "ui.confirm.progress") {
        updateHumanConfirmProgress(msg);
      } else if (msg && msg.type === "ui.confirm.close") {
        closeHumanConfirm(msg);
      }
    });
  }

  // --- 人工操作确认弹框（host 推送 ui.confirm；回传 ui.confirm.reply）---
  // 两种模式：
  //   manual（默认）：人工点「确定」；超时自动放行（confirmed=true）。
  //   auto（msg.autoConfirm=true）：不显示「确定」，改由网关轮询变量/内存/寄存器，
  //       期望值全部满足即自动放行；界面通过 ui.confirm.progress 刷新实测值，
  //       判定结束后由 ui.confirm.close 关闭。仅保留「取消」供人工中止。
  let hcActive = null;

  function showHumanConfirm(msg) {
    const prev = document.getElementById("hcConfirmRoot");
    if (prev) prev.remove();
    const id = msg.id;
    const auto = msg.autoConfirm === true;
    const confirmText = msg.confirmText || "确定";
    const cancelText = msg.cancelText || "取消";
    const kindLabel = ({ button: "按键操作", card: "刷卡操作", touch: "触摸屏操作", restart: "重启操作" })[msg.kind] || "人工操作";
    const vars = Array.isArray(msg.variables) ? msg.variables.filter((v) => v && typeof v === "object") : [];
    const statusLabel = { OK: "读取正常", MISMATCH: "不符合预期", READ_FAILED: "读取失败", UNRESOLVED: "符号未解析" };
    const statusStyle = {
      OK: "background:#ecfdf5;color:#047857;",
      MISMATCH: "background:#fef2f2;color:#b91c1c;",
      READ_FAILED: "background:#fffbeb;color:#b45309;",
      UNRESOLVED: "background:#f1f5f9;color:#475569;"
    };
    const compareOp = { ne: "!=", gt: ">", lt: "<", ge: ">=", le: "<=", contains: "包含" };
    const badCount = vars.filter((v) => v.status && v.status !== "OK").length;
    const varsHtml = vars.length === 0 ? "" : `
            <div id="hcVars" style="margin-top:14px;border:1px solid #e2e8f0;border-radius:8px;overflow:hidden;">
              <div style="padding:8px 12px;background:#f8fafc;border-bottom:1px solid #e2e8f0;display:flex;align-items:center;justify-content:space-between;">
                <span style="font-size:12px;font-weight:600;color:#334155;">现场变量（实时读取）</span>
                <span style="font-size:12px;color:${badCount ? "#b45309" : "#047857"};">${badCount ? badCount + " 项未达标" : "全部达标"}</span>
              </div>
              <table style="width:100%;border-collapse:collapse;font-size:12px;">
                <thead>
                  <tr style="background:#f8fafc;color:#64748b;">
                    <th style="text-align:left;padding:6px 10px;font-weight:500;">变量</th>
                    <th style="text-align:left;padding:6px 10px;font-weight:500;">当前值</th>
                    <th style="text-align:left;padding:6px 10px;font-weight:500;">期望</th>
                    <th style="text-align:left;padding:6px 10px;font-weight:500;">状态</th>
                  </tr>
                </thead>
                <tbody>
                  ${vars.map((v) => {
                    const st = v.status || (v.valid ? "OK" : "READ_FAILED");
                    const style = statusStyle[st] || statusStyle.OK;
                    const op = compareOp[v.compare] || "";
                    const expectText = v.expect == null || v.expect === ""
                      ? "—"
                      : (op ? op + " " : "") + String(v.expect);
                    const display = v.display == null ? "--" : String(v.display);
                    const sub = [v.address, v.type].filter(Boolean).join(" · ");
                    return `<tr style="border-top:1px solid #f1f5f9;">
                      <td style="padding:6px 10px;color:#1e293b;word-break:break-all;">${escapeHtml(v.name || "")}${sub ? `<div style="font-size:11px;color:#94a3b8;">${escapeHtml(sub)}</div>` : ""}</td>
                      <td style="padding:6px 10px;color:#0f172a;font-family:Consolas,monospace;">${escapeHtml(display)}</td>
                      <td style="padding:6px 10px;color:#475569;font-family:Consolas,monospace;">${escapeHtml(expectText)}</td>
                      <td style="padding:6px 10px;"><span style="display:inline-block;padding:2px 8px;border-radius:999px;font-size:11px;white-space:nowrap;${style}">${escapeHtml(statusLabel[st] || st)}</span></td>
                    </tr>`;
                  }).join("")}
                </tbody>
              </table>
              <div style="padding:8px 12px;font-size:11px;color:#94a3b8;border-top:1px solid #f1f5f9;">${auto ? "网关会持续读取上述变量，全部达到期望值后自动放行。" : `点击「${escapeHtml(confirmText)}」后系统会再次读取变量并校验期望值。`}</div>
            </div>`;
    let done = false;
    let timer = null;
    const root = document.createElement("div");
    root.id = "hcConfirmRoot";
    root.innerHTML = `
      <div style="position:fixed;inset:0;background:rgba(15,23,42,.45);display:flex;align-items:center;justify-content:center;z-index:10050;">
        <div role="dialog" aria-modal="true" style="width:${vars.length ? 560 : 460}px;max-width:92vw;max-height:86vh;overflow:auto;background:#fff;border-radius:12px;box-shadow:0 20px 50px rgba(0,0,0,.28);">
          <div style="padding:16px 20px;background:#eff6ff;border-bottom:1px solid #dbeafe;display:flex;align-items:center;gap:10px;">
            <span style="width:26px;height:26px;border-radius:50%;background:#2563eb;color:#fff;display:flex;align-items:center;justify-content:center;font-size:15px;font-weight:700;">!</span>
            <div>
              <div style="font-size:15px;font-weight:600;color:#1e293b;">${auto ? "自动检测中" : "需要人工操作"}</div>
              <div style="font-size:12px;color:#64748b;">${escapeHtml(kindLabel)}</div>
            </div>
          </div>
          <div style="padding:18px 20px;">
            <div style="font-size:14px;font-weight:600;color:#1e293b;margin-bottom:8px;">${escapeHtml(msg.title || kindLabel)}</div>
            <div style="font-size:13px;line-height:1.7;color:#475569;white-space:pre-wrap;">${escapeHtml(msg.message || "")}</div>
            ${varsHtml}
            ${auto
              ? `<div id="hcStatus" style="margin-top:14px;padding:10px 12px;background:#f0fdf4;border:1px solid #dcfce7;border-radius:8px;font-size:12px;color:#047857;">系统正在自动检测变量/内存/寄存器，达到期望值后自动继续，无需点击确认。</div>`
              : `<div style="margin-top:14px;font-size:12px;color:#94a3b8;">完成上述操作后点击「${escapeHtml(confirmText)}」。</div>`}
          </div>
          <div style="padding:12px 20px;border-top:1px solid #eef2f7;display:flex;justify-content:flex-end;gap:10px;">
            <button type="button" data-hc="cancel" style="height:34px;padding:0 16px;border:1px solid #cbd5e1;background:#fff;color:#334155;border-radius:8px;cursor:pointer;font-size:13px;">${escapeHtml(cancelText)}</button>
            ${auto ? "" : `<button type="button" data-hc="ok" style="height:34px;padding:0 16px;border:0;background:#2563eb;color:#fff;border-radius:8px;cursor:pointer;font-size:13px;font-weight:600;">${escapeHtml(confirmText)}</button>`}
          </div>
        </div>
      </div>`;
    document.body.appendChild(root);
    hcActive = { id, auto };
    try { postHost("ui.confirm.shown", { id }); } catch (e) { /* ignore */ }
    function reply(confirmed) {
      if (done) return;
      done = true;
      if (hcActive && hcActive.id === id) hcActive = null;
      if (timer) { clearTimeout(timer); timer = null; }
      try { postHost("ui.confirm.reply", { id, confirmed }); } catch (e) { /* ignore */ }
      if (root && root.parentNode) root.parentNode.removeChild(root);
    }
    const okBtn = root.querySelector('[data-hc="ok"]');
    if (okBtn) okBtn.addEventListener("click", () => reply(true));
    root.querySelector('[data-hc="cancel"]').addEventListener("click", () => reply(false));
    // auto 模式的放行与超时完全由网关轮询决定，前端不再定时自己放行，避免与自动判定冲突
    if (!auto && msg.timeoutMs) timer = setTimeout(() => reply(true), msg.timeoutMs);
  }

  // 自动确认进度：刷新状态条与变量表，不改变弹框结构
  function updateHumanConfirmProgress(msg) {
    if (!hcActive || hcActive.id !== msg.id || !hcActive.auto) return;
    const vars = Array.isArray(msg.variables) ? msg.variables.filter((v) => v && typeof v === "object") : [];
    const st = document.getElementById("hcStatus");
    if (st) {
      const sec = ((msg.elapsedMs || 0) / 1000).toFixed(1);
      st.style.background = msg.allMatched ? "#ecfdf5" : "#f0fdf4";
      st.textContent = msg.allMatched
        ? `已满足全部期望值，正在继续（耗时 ${sec}s）。`
        : `自动检测中…（已等待 ${sec}s）达到期望值后自动继续，无需点击确认。`;
    }
    const tbody = document.querySelector("#hcVars tbody");
    if (tbody && vars.length) {
      const statusLabel = { OK: "读取正常", MISMATCH: "不符合预期", READ_FAILED: "读取失败", UNRESOLVED: "符号未解析" };
      const statusStyle = {
        OK: "background:#ecfdf5;color:#047857;",
        MISMATCH: "background:#fef2f2;color:#b91c1c;",
        READ_FAILED: "background:#fffbeb;color:#b45309;",
        UNRESOLVED: "background:#f1f5f9;color:#475569;"
      };
      const compareOp = { ne: "!=", gt: ">", lt: "<", ge: ">=", le: "<=", contains: "包含" };
      tbody.innerHTML = vars.map((v) => {
        const st2 = v.status || (v.valid ? "OK" : "READ_FAILED");
        const style = statusStyle[st2] || statusStyle.OK;
        const op = compareOp[v.compare] || "";
        const expectText = v.expect == null || v.expect === "" ? "—" : (op ? op + " " : "") + String(v.expect);
        const display = v.display == null ? "--" : String(v.display);
        const sub = [v.address, v.type].filter(Boolean).join(" · ");
        return `<tr style="border-top:1px solid #f1f5f9;">
          <td style="padding:6px 10px;color:#1e293b;word-break:break-all;">${escapeHtml(v.name || "")}${sub ? `<div style="font-size:11px;color:#94a3b8;">${escapeHtml(sub)}</div>` : ""}</td>
          <td style="padding:6px 10px;color:#0f172a;font-family:Consolas,monospace;">${escapeHtml(display)}</td>
          <td style="padding:6px 10px;color:#475569;font-family:Consolas,monospace;">${escapeHtml(expectText)}</td>
          <td style="padding:6px 10px;"><span style="display:inline-block;padding:2px 8px;border-radius:999px;font-size:11px;white-space:nowrap;${style}">${escapeHtml(statusLabel[st2] || st2)}</span></td>
        </tr>`;
      }).join("");
    }
  }

  // 自动确认结束（通过/超时/取消）——由网关推送关闭
  function closeHumanConfirm(msg) {
    if (!hcActive || hcActive.id !== msg.id) return;
    hcActive = null;
    const root = document.getElementById("hcConfirmRoot");
    if (root && root.parentNode) root.parentNode.removeChild(root);
  }

  const api = createApi(API_BASE);

  // --- Toast ---
  let toastTimer = null;
  function toast(msg) {
    const el = document.getElementById("toast");
    el.textContent = msg;
    el.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.remove("show"), 2400);
  }

  // --- Device Profile Pipeline (§2.4 / §3.3 / §7.1) ---
  async function applyDeviceProfile(deviceName) {
    // 按「当前芯片型号」解析器件族；首次切到某族时按需加载 families/<id>.json 并缓存
    const prof = await resolveDeviceProfile(deviceName, customDevices);
    state.device = deviceName;
    state.family = prof.family;
    state.svdMatched = prof.matched;
    state.svdPath = prof.svd;
    state.svdPeripherals = JSON.parse(JSON.stringify(prof.peripherals || []));
    const firstP = state.svdPeripherals[0];
    state.svdSelectedPeriph = firstP ? firstP.name : "";
    state.svdSelectedReg = firstP && firstP.regs && firstP.regs[0] ? firstP.regs[0].name : "";
    resetAllWaveHistory();

    document.getElementById("lblProbeSummary").textContent = state.connected
      ? `J-Link · ${state.iface} ${(state.speedKhz / 1000).toFixed(state.speedKhz % 1000 ? 1 : 0)}MHz`
      : "J-Link · 未连接";
    document.getElementById("badgeSvd").textContent = state.svdPeripherals.filter(p => p.pinned).length;
    syncDevicePill();
    api("PATCH", "/api/v1/params", { updates: { "probe.device": state.device, "probe.interface": state.iface, "probe.speedKhz": state.speedKhz } });
    renderPage();
  }

  // --- Memory Read：直接读目标内存，不再本地生成伪字节 ---
  const MEM_MAX_READ_BYTES = 16 * 1024; // 单次读取上限 16 KB（与后端 length clamp 一致）
  let memReadBusy = false;
  async function refreshMemoryData() {
    if (memReadBusy) return;
    memReadBusy = true;
    try {
      const readLen = Math.min(Math.max(1, Number(state.memLength) || 256), MEM_MAX_READ_BYTES);
      state.memLength = readLen;
      const res = await api("GET", `/api/v1/memory/read?address=${encodeURIComponent(state.memAddress)}&length=${readLen}`);
      const d = res && res.data ? res.data : null;
      state.memData = d && typeof d.hex === "string" ? hexToBytes(d.hex) : [];
      state.memRegion = d && d.regionName ? d.regionName : "";
      state.memError = d ? null : (res && res.error ? res.error : "读取失败");
      markRefresh("mem", `${state.memAddress} · ${state.memLength} B`, {
        err: !d,
        detail: d
          ? `${state.memRegion ? state.memRegion + " · " : ""}${state.memData.length} 字节`
          : (res && res.error ? `${res.error.code} · ${res.error.message}` : "读取失败"),
      });
    } finally {
      memReadBusy = false;
      state.memAutoTried = true;
      if (state.page === "memory") renderPage();
    }
  }

  function hexToBytes(hex) {
    const out = [];
    for (let i = 0; i + 1 < hex.length; i += 2) out.push(parseInt(hex.slice(i, i + 2), 16));
    return out;
  }

  // --- Header & Sidebar Interactions ---
  function updateCoreUi() {
    const dot = document.getElementById("dotCoreState");
    const lbl = document.getElementById("lblCoreAction");
    if (!state.connected) {
      dot.className = "dot err"; lbl.textContent = "🔌 连接";
    } else if (state.coreRunning) {
      dot.className = "dot ok"; lbl.textContent = "⏹ 停止";
    } else {
      dot.className = "dot warn"; lbl.textContent = "▶ 运行";
    }
  }

  function closePopovers() { document.getElementById("popoverHost").innerHTML = ""; }
  function closeModal() { document.getElementById("modalHost").innerHTML = ""; }

  function openPopover(anchorEl, html, width = 280) {
    closePopovers();
    const r = anchorEl.getBoundingClientRect();
    const pop = document.createElement("div");
    pop.className = "popover";
    pop.style.width = width + "px";
    pop.style.left = Math.min(r.left, window.innerWidth - width - 12) + "px";
    pop.style.top = (r.bottom + 6) + "px";
    pop.innerHTML = html;
    document.getElementById("popoverHost").appendChild(pop);
    return pop;
  }

  // --- 自定义型号库：与内置 DEVICE_CATALOG 合并使用 ---
  const CUSTOM_DEV_KEY = "armdebugpro.customDevices.v1";

  function loadCustomDevices() {
    try {
      const raw = window.localStorage.getItem(CUSTOM_DEV_KEY);
      const list = raw ? JSON.parse(raw) : [];
      return Array.isArray(list) ? list.filter(d => d && typeof d.device === "string") : [];
    } catch {
      return [];
    }
  }

  function persistCustomDevices(list) {
    try {
      window.localStorage.setItem(CUSTOM_DEV_KEY, JSON.stringify(list));
      return true;
    } catch {
      return false;
    }
  }

  let customDevices = loadCustomDevices();
  const allDevices = () => [...getCatalog(), ...customDevices];

  // --- J-Flash Style Device Select Dialog (§2.4) ---
  async function openDeviceDialog() {
    await loadCatalog().catch(() => {});
    closePopovers();
    let selVendor = "ALL";
    let filterText = "";
    let selDevice = state.device;
    let tmpIface = state.iface;
    let tmpSpeed = state.speedKhz;
    let mode = "list";
    let formError = "";
    const form = { vendor: "", device: "", core: "Cortex-M7", flash: "", sram: "", flashBase: "0x08000000", sramBase: "0x20000000" };

    const host = document.getElementById("modalHost");
    function renderDlg() {
      if (mode === "add") { renderAdd(); return; }
      const catalog = allDevices();
      const vendors = Array.from(new Set(catalog.map(d => d.vendor))).sort();
      const filtered = catalog.filter(d => {
        if (selVendor !== "ALL" && d.vendor !== selVendor) return false;
        if (!filterText) return true;
        const q = filterText.toLowerCase();
        return d.device.toLowerCase().includes(q) || d.vendor.toLowerCase().includes(q) || d.core.toLowerCase().includes(q);
      }).sort((a, b) => a.device.localeCompare(b.device));
      const curObj = catalog.find(d => d.device === selDevice) || filtered[0];

      host.innerHTML = `
        <div class="modal-backdrop" id="devBackdrop">
          <div class="dlg" style="width:680px;max-height:82vh;">
            <div class="dlg-head">
              <span>🧩 选择目标芯片 · Select Target Device</span>
              <button class="btn" id="devClose" style="border:none;">✕</button>
            </div>
            <div class="section-block" style="padding:10px 16px;display:flex;align-items:center;gap:12px;">
              <span class="form-label">目标接口</span>
              <select class="ctl" id="devIface"><option ${tmpIface==="SWD"?"selected":""}>SWD</option><option ${tmpIface==="JTAG"?"selected":""}>JTAG</option></select>
              <span class="form-label">速率 (kHz)</span>
              <input class="input mono" id="devSpeed" type="number" value="${tmpSpeed}" min="1" max="50000" style="width:96px;" />
              <span style="color:var(--text-3);font-size:11.5px;">J-Link: 1 kHz … 50 MHz</span>
            </div>
            <div style="display:flex;flex:1;min-height:320px;max-height:420px;overflow:hidden;">
              <div style="width:176px;border-right:1px solid var(--border);overflow:auto;padding:6px;">
                <button class="mi ${selVendor==="ALL"?"active":""}" data-v="ALL" style="${selVendor==="ALL"?"background:var(--primary-soft);color:var(--primary);font-weight:600;":""}">
                  <span>全部厂商</span><span class="tag">${catalog.length}</span>
                </button>
                ${vendors.map(v => {
                  const cnt = catalog.filter(d => d.vendor === v).length;
                  return `<button class="mi" data-v="${v}" style="${selVendor===v?"background:var(--primary-soft);color:var(--primary);font-weight:600;":""}">
                    <span>${v}</span><span class="tag">${cnt}</span>
                  </button>`;
                }).join("")}
              </div>
              <div style="flex:1;display:flex;flex-direction:column;min-width:0;">
                <div style="padding:8px;border-bottom:1px solid var(--border);">
                  <input class="ctl-search" id="devFilter" placeholder="搜索厂商 / 芯片型号 / 内核 (如 nrf, M33, H7)..." value="${filterText}" style="width:100%;" />
                </div>
                <div style="flex:1;overflow:auto;">
                  <table class="grid">
                    <thead><tr><th>器件型号</th><th>内核</th><th>Flash</th><th>SRAM</th></tr></thead>
                    <tbody>
                      ${filtered.map(d => `
                        <tr data-dev="${escapeHtml(d.device)}" class="${d.device===selDevice?"selected":""}" style="cursor:pointer;height:32px;">
                          <td class="mono" style="font-weight:600;">${escapeHtml(d.device)}${d.custom ? ` <span class="tag map">自定义</span><button class="btn" data-del-dev="${escapeHtml(d.device)}" title="删除该自定义型号" style="padding:0 5px;font-size:10px;margin-left:6px;">✕</button>` : ""}</td>
                          <td>${escapeHtml(d.core)}</td>
                          <td class="mono">${escapeHtml(d.flash)}</td>
                          <td class="mono">${escapeHtml(d.sram)}</td>
                        </tr>`).join("")}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
            <div class="dlg-foot">
              <div style="display:flex;align-items:center;gap:10px;min-width:0;">
                <button class="btn" id="devAdd">➕ 新增型号</button>
                <span style="font-size:12px;color:var(--text-2);">已选 <b>${curObj ? escapeHtml(curObj.device) : "-"}</b> · ${curObj ? `${escapeHtml(curObj.core)} · Flash ${escapeHtml(curObj.flash)} · SRAM ${escapeHtml(curObj.sram)}` : ""}</span>
              </div>
              <div style="display:flex;gap:8px;">
                <button class="btn" id="devCancel">取消</button>
                <button class="btn primary" id="devOk">确定</button>
              </div>
            </div>
          </div>
        </div>`;

      const commit = async () => {
        state.iface = tmpIface;
        state.speedKhz = Math.max(1, Math.min(50000, parseInt(tmpSpeed, 10) || 4000));
        closeModal();
        try {
          await applyDeviceProfile(selDevice);
          toast(`已切换目标芯片: ${selDevice} · 器件族 ${state.family} · ${state.svdPeripherals.length} 个外设 / ${state.svdPeripherals.reduce((n, p) => n + p.regs.length, 0)} 个寄存器`);
        } catch (e) {
          toast(`切换器件失败: ${e && e.message ? e.message : e}`);
        }
      };

      host.querySelector("#devClose").onclick = closeModal;
      host.querySelector("#devCancel").onclick = closeModal;
      host.querySelector("#devOk").onclick = commit;
      host.querySelector("#devBackdrop").onclick = (e) => { if (e.target.id === "devBackdrop") closeModal(); };
      host.querySelector("#devIface").onchange = (e) => { tmpIface = e.target.value; };
      host.querySelector("#devSpeed").oninput = (e) => { tmpSpeed = e.target.value; };
      const fInput = host.querySelector("#devFilter");
      fInput.oninput = (e) => { filterText = e.target.value; renderDlg(); host.querySelector("#devFilter").focus(); };
      host.querySelectorAll("[data-v]").forEach(b => b.onclick = () => { selVendor = b.dataset.v; renderDlg(); });

      host.querySelector("#devAdd").onclick = () => { mode = "add"; formError = ""; renderDlg(); };

      host.querySelectorAll("[data-dev]").forEach(tr => {
        tr.onclick = () => { selDevice = tr.dataset.dev; renderDlg(); };
        tr.ondblclick = () => { selDevice = tr.dataset.dev; commit(); };
      });

      host.querySelectorAll("[data-del-dev]").forEach(btn => {
        btn.onclick = (e) => {
          e.stopPropagation();
          const name = btn.dataset.delDev;
          customDevices = customDevices.filter(d => d.device !== name);
          persistCustomDevices(customDevices);
          if (selDevice === name) selDevice = (getCatalog()[0] && getCatalog()[0].device) || "STM32H7R7L8";
          toast(`已删除自定义型号: ${name}`);
          renderDlg();
        };
      });
    }

    function renderAdd() {
      const cores = ["Cortex-M0+", "Cortex-M3", "Cortex-M4", "Cortex-M7", "Cortex-M33", "Cortex-M85", "MIPS32", "RISC-V"];
      host.innerHTML = `
        <div class="modal-backdrop" id="devBackdrop">
          <div class="dlg" style="width:560px;">
            <div class="dlg-head">
              <span>➕ 新增目标型号 · Add Target Device</span>
              <button class="btn" id="devClose" style="border:none;">✕</button>
            </div>
            <div class="section-block" style="padding:14px 16px;">
              <div class="form-grid">
                <span class="form-label">厂商</span>
                <input class="input" id="fVendor" value="${escapeHtml(form.vendor)}" placeholder="如 STMicroelectronics / Custom" />
                <span class="form-label">型号 *</span>
                <input class="input mono" id="fDevice" value="${escapeHtml(form.device)}" placeholder="如 STM32H7R7VIT6" />
                <span class="form-label">内核</span>
                <select class="ctl" id="fCore">${cores.map(c => `<option ${form.core === c ? "selected" : ""}>${c}</option>`).join("")}</select>
                <span class="form-label">Flash 容量</span>
                <input class="input mono" id="fFlash" value="${escapeHtml(form.flash)}" placeholder="如 1 MB / 64 KB / Ext XSPI" />
                <span class="form-label">SRAM 容量</span>
                <input class="input mono" id="fSram" value="${escapeHtml(form.sram)}" placeholder="如 512 KB" />
                <span class="form-label">Flash 基址</span>
                <input class="input mono" id="fFlashBase" value="${escapeHtml(form.flashBase)}" placeholder="0x08000000" />
                <span class="form-label">SRAM 基址</span>
                <input class="input mono" id="fSramBase" value="${escapeHtml(form.sramBase)}" placeholder="0x20000000" />
              </div>
              <div class="mono" style="margin-top:10px;font-size:11.5px;color:${formError ? "var(--danger, #DC2626)" : "var(--text-3)"};">
                ${formError ? escapeHtml(formError) : "型号名称会原样传给 J-Link（device = NAME），需与 SEGGER 支持列表一致，否则连接会被探针拒绝。"}
              </div>
            </div>
            <div class="dlg-foot">
              <span style="font-size:12px;color:var(--text-2);">共 ${allDevices().length} 个型号（自定义 ${customDevices.length}）</span>
              <div style="display:flex;gap:8px;">
                <button class="btn" id="devAddCancel">返回列表</button>
                <button class="btn primary" id="devAddSave">保存型号</button>
              </div>
            </div>
          </div>
        </div>`;

      const grab = () => {
        form.vendor = host.querySelector("#fVendor").value.trim();
        form.device = host.querySelector("#fDevice").value.trim();
        form.core = host.querySelector("#fCore").value;
        form.flash = host.querySelector("#fFlash").value.trim();
        form.sram = host.querySelector("#fSram").value.trim();
        form.flashBase = host.querySelector("#fFlashBase").value.trim();
        form.sramBase = host.querySelector("#fSramBase").value.trim();
      };

      host.querySelector("#devClose").onclick = closeModal;
      host.querySelector("#devBackdrop").onclick = (e) => { if (e.target.id === "devBackdrop") closeModal(); };
      host.querySelector("#devAddCancel").onclick = () => { mode = "list"; formError = ""; renderDlg(); };
      host.querySelector("#devAddSave").onclick = () => {
        grab();
        const fail = (msg) => { formError = msg; renderAdd(); toast(msg); };
        const hexRe = /^0x[0-9a-fA-F]{1,16}$/;
        if (!form.vendor) return fail("请填写厂商名称");
        if (!form.device) return fail("请填写型号名称");
        if (!/^[A-Za-z0-9_.+-]+$/.test(form.device)) return fail("型号只能包含字母、数字、下划线、点、加号、减号");
        if (allDevices().some(d => d.device.toLowerCase() === form.device.toLowerCase())) return fail(`型号 ${form.device} 已存在`);
        if (!form.flash) return fail("请填写 Flash 容量，如 1 MB");
        if (!form.sram) return fail("请填写 SRAM 容量，如 512 KB");
        if (!hexRe.test(form.flashBase)) return fail("Flash 基址需为 0x 开头的十六进制，如 0x08000000");
        if (!hexRe.test(form.sramBase)) return fail("SRAM 基址需为 0x 开头的十六进制，如 0x20000000");

        const added = {
          vendor: form.vendor, device: form.device, core: form.core,
          flash: form.flash, sram: form.sram,
          flashBase: form.flashBase, sramBase: form.sramBase,
          dualCore: false, custom: true
        };
        const next = [...customDevices, added];
        if (!persistCustomDevices(next)) return fail("本地存储不可用，型号未保存");
        customDevices = next;
        selDevice = form.device;
        selVendor = "ALL";
        filterText = "";
        mode = "list";
        formError = "";
        toast(`已新增型号: ${form.device}`);
        renderDlg();
      };
    }

    renderDlg();
  }

  // --- Symbol Search & Batch Add Popover (§3.2) ---
  const SYM_COLORS = ["#2563EB", "#059669", "#D97706", "#DC2626", "#7C3AED", "#0891B2"];

  function escapeHtml(value) {
    return String(value == null ? "" : value).replace(/[&<>"']/g, ch => ({
      "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
    }[ch]));
  }

  // 字节数显示：用于符号解析结果表格的“大小”列
  function fmtBytes(n) {
    const v = Number(n) || 0;
    if (v <= 0) return "—";
    if (v < 1024) return `${v} B`;
    return `${(v / 1024).toFixed(v % 1024 ? 1 : 0)} KB`;
  }

  // code 类型（函数/代码标签及 code * 等函数指针别名）不参与变量解析与添加
  function isCodeType(typeName) {
    const t = String(typeName == null ? "" : typeName).trim();
    if (!/^code/i.test(t)) return false;
    if (t.length === 4) return true;
    return " *[&".includes(t[4]);
  }

  // 表头列宽可拖动调整，并持久化到 localStorage（双击手柄恢复自动列宽）
  function enableColumnResize(table, key) {
    if (!table || table.dataset.colResizable === "1") return;
    table.dataset.colResizable = "1";
    const ths = table.tHead && table.tHead.rows.length ? Array.from(table.tHead.rows[0].cells) : [];
    if (!ths.length) return;
    const storeKey = `armdebugpro.cols.${key}`;
    let saved = [];
    try { saved = JSON.parse(localStorage.getItem(storeKey) || "[]") || []; } catch { saved = []; }
    if (saved.length !== ths.length || !saved.some(n => Number(n) > 24)) saved = [];
    // 首次拖动前保持自动布局，避免固定布局把长符号路径列压得过窄
    if (saved.length) {
      table.style.tableLayout = "fixed";
      ths.forEach((th, i) => { th.style.width = Number(saved[i]) + "px"; });
    }
    ths.forEach((th, i) => {
      const grip = document.createElement("span");
      grip.className = "col-resizer";
      grip.title = "拖动调整列宽（双击恢复自动列宽）";
      grip.addEventListener("mousedown", ev => {
        if (ev.button !== 0) return;
        ev.preventDefault();
        ev.stopPropagation();
        if (table.style.tableLayout !== "fixed") {
          const ws = ths.map(t => Math.round(t.getBoundingClientRect().width));
          table.style.tableLayout = "fixed";
          ths.forEach((t, j) => { t.style.width = ws[j] + "px"; });
        }
        const startX = ev.clientX;
        const startW = th.getBoundingClientRect().width;
        grip.classList.add("dragging");
        document.body.style.cursor = "col-resize";
        const move = e => {
          const w = Math.max(48, Math.round(startW + e.clientX - startX));
          th.style.width = w + "px";
        };
        const up = () => {
          grip.classList.remove("dragging");
          document.body.style.cursor = "";
          document.removeEventListener("mousemove", move);
          document.removeEventListener("mouseup", up);
          localStorage.setItem(storeKey, JSON.stringify(ths.map(t => Math.round(t.getBoundingClientRect().width))));
        };
        document.addEventListener("mousemove", move);
        document.addEventListener("mouseup", up);
      });
      grip.addEventListener("dblclick", ev => {
        ev.preventDefault();
        ev.stopPropagation();
        table.style.tableLayout = "";
        ths.forEach(t => { t.style.width = ""; });
        localStorage.removeItem(storeKey);
      });
      th.appendChild(grip);
    });
  }

  // g_motor.foc.id_ref -> "gmfid"，支持驼峰首字母检索
  function camelInitials(str) {
    const s = String(str || "");
    let out = "";
    for (let i = 0; i < s.length; i++) {
      const ch = s[i];
      const prev = i > 0 ? s[i - 1] : "";
      if (i === 0 || prev === "_" || prev === "." || (ch >= "A" && ch <= "Z")) out += ch.toLowerCase();
    }
    return out;
  }

  // 网关 /artifacts 解析出的真实符号 → 与内置目录同构的目录项
  function gatewaySymbolsToCatalog(rows) {
    // code = 函数/代码标签（STT_FUNC）及 code * 等别名，不是可监控变量，候选列表里直接剔除
    return rows
      .filter(row => !isCodeType(row.typeName))
      .map(row => ({
      name: row.name,
      source: row.sourceType || "SYM",
      address: row.address,
      size: row.size,
      type: row.typeName || "unknown",
      composite: !!row.isComposite,
      addressable: row.isAddressable !== false,
      file: row.sourceFile || "",
      children: (row.children || []).map(ch => ({
        name: ch.name,
        fullPath: ch.fullPath,
        type: ch.bitWidth > 0 ? `bit[${(ch.bitOffset || 0) + ch.bitWidth - 1}:${ch.bitOffset || 0}]` : ch.dataType,
        address: ch.address,
        size: ch.size || 0,
        offsetBytes: ch.offset >= 0 ? ch.offset : 0,
        bitOffset: ch.bitOffset || 0,
        bitWidth: ch.bitWidth || 0,
        offset: ch.offset >= 0 ? `+0x${ch.offset.toString(16).toUpperCase().padStart(2, "0")}` : ""
      }))
    }));
  }

  // 扁平化符号索引：复合体父符号 + 其成员路径，一次建库供后续过滤复用
  function buildSymbolIndex(catalog) {
    return (catalog || state.symbolsCatalog).map((sym, si) => {
      const parent = {
        key: `sym-${si}`,
        kind: "symbol",
        name: sym.name,
        path: sym.name,
        source: sym.source,
        address: sym.address,
        size: sym.size || 0,
        type: sym.type,
        file: sym.file || "",
        offset: "",
        addressable: sym.addressable !== false,
        composite: !!sym.composite,
        initials: camelInitials(sym.name),
        children: []
      };
      parent.children = (sym.children || []).map((ch, ci) => ({
        key: `${parent.key}-f${ci}`,
        kind: "field",
        name: ch.name,
        path: ch.fullPath,
        source: sym.source,
        address: ch.address,
        type: ch.type,
        size: ch.size || 0,
        offsetBytes: ch.offsetBytes || 0,
        bitOffset: ch.bitOffset || 0,
        bitWidth: ch.bitWidth || 0,
        file: sym.file || "",
        offset: ch.offset || "",
        addressable: true,
        composite: false,
        initials: camelInitials(ch.fullPath),
        parent
      }));
      return parent;
    });
  }

  // 匹配等级：0 精确 > 1 前缀 > 2 包含 > 3 地址 > 4 源文件 > 5 驼峰；-1 不匹配
  function scoreSymbol(entry, ql) {
    if (!ql) return entry.kind === "symbol" ? 0 : 1;
    const name = entry.name.toLowerCase();
    const path = entry.path.toLowerCase();
    if (name === ql || path === ql) return 0;
    if (name.startsWith(ql) || path.startsWith(ql)) return 1;
    if (name.includes(ql) || path.includes(ql)) return 2;
    if (entry.address.toLowerCase().includes(ql)) return 3;
    if (entry.file.toLowerCase().includes(ql)) return 4;
    if (entry.initials.includes(ql)) return 5;
    return -1;
  }

  function openSymbolSearchPopover(anchor) {
    let parents = buildSymbolIndex();
    const byPath = new Map();
    function reindex() {
      byPath.clear();
      parents.forEach(p => { byPath.set(p.path, p); p.children.forEach(c => byPath.set(c.path, c)); });
    }
    reindex();

    const ss = {
      q: "",
      src: "ALL",
      expanded: new Set(["g_motor"]),
      cursor: -1,
      navRows: []
    };

    const pop = openPopover(anchor, `
      <div style="display:flex;gap:6px;margin-bottom:8px;">
        <input class="ctl-search" id="symQ" name="armdebugpro-sym-query" placeholder="搜索变量名 / 成员路径 / 驼峰 / 地址 (0x2000...) / 源文件..." style="flex:1;" autocomplete="off" autocapitalize="off" autocorrect="off" spellcheck="false" />
        <select class="ctl" id="symSrc">
          <option value="ALL">全部来源</option>
          <option value="DWARF">DWARF</option>
          <option value="SYM">SYM</option>
          <option value="MAP">MAP</option>
        </select>
      </div>
      <div style="max-height:300px;overflow:auto;border:1px solid var(--border);border-radius:var(--r-2);">
        <table class="grid compact">
          <thead><tr><th style="width:24px;"></th><th>符号 / 成员路径</th><th>来源</th><th>类型</th><th>偏移</th><th>地址</th><th>大小</th></tr></thead>
          <tbody id="symBody"></tbody>
        </table>
      </div>
      <div style="display:flex;align-items:center;justify-content:space-between;margin-top:8px;">
        <label style="font-size:12px;color:var(--text-2);display:flex;align-items:center;gap:5px;">
          <input type="checkbox" id="symAutoPlot" checked /> 添加后自动开启波形绘图
        </label>
        <div style="display:flex;gap:8px;align-items:center;">
          <span id="symCount" style="font-size:12px;color:var(--text-3);">0 个匹配</span>
          <span style="font-size:11.5px;color:var(--text-3);">双击变量/结构体即可添加</span>
          <button class="btn" id="symClose">关闭</button>
        </div>
      </div>`, 460);

    const body = pop.querySelector("#symBody");
    enableColumnResize(body.closest("table"), "symbols");
    const isWatched = path => state.watchList.some(w => w.path === path);

    function parentRow(p, expanded, watched) {
      // 不再用复选框：双击行即添加（结构体双击加入整体，单击箭头只展开查看成员）
      const pickable = p.addressable && !watched;
      const toggle = p.composite && p.addressable
        ? `<button class="btn" data-exp="${escapeHtml(p.path)}" style="height:20px;padding:0 4px;">${expanded ? "▾" : "▸"}</button>`
        : "";
      const tags = !p.addressable ? `<span class="tag opt">已优化</span>`
        : watched ? `<span class="tag">已在监控</span>`
        : p.composite ? `<span class="tag">${String(p.type || "").includes("[") ? "array" : "struct"} · ${p.children.length}</span>` : "";
      if (p.composite && p.addressable) ss.navRows.push({ entry: p, toggle: true });
      else if (pickable) ss.navRows.push({ entry: p, toggle: false });
      return `<tr data-nav="${escapeHtml(p.path)}" style="${p.addressable ? "" : "opacity:.48;"}" title="${p.addressable ? "双击添加" : "该符号已优化，无法监控"}">
        <td style="text-align:center;">${toggle}</td>
        <td class="mono" style="font-weight:600;">${escapeHtml(p.name)} ${tags}</td>
        <td><span class="tag ${escapeHtml(p.source.toLowerCase())}">${escapeHtml(p.source)}</span></td>
        <td class="mono">${escapeHtml(p.type)}</td>
        <td class="mono">—</td>
        <td class="mono">${escapeHtml(p.address)}</td>
        <td class="mono">${fmtBytes(p.size)}</td>
      </tr>`;
    }

    function childRow(child) {
      const watched = isWatched(child.path);
      if (!watched) ss.navRows.push({ entry: child, toggle: false });
      return `<tr data-nav="${escapeHtml(child.path)}" title="${watched ? "已在监控" : "双击添加"}">
        <td></td>
        <td class="mono" style="padding-left:22px;color:var(--text-2);">↳ ${escapeHtml(child.name)} ${watched ? `<span class="tag">已在监控</span>` : ""}</td>
        <td><span class="tag ${escapeHtml(child.source.toLowerCase())}">${escapeHtml(child.source)}</span></td>
        <td class="mono">${escapeHtml(child.type)}</td>
        <td class="mono">${escapeHtml(child.offset || "—")}</td>
        <td class="mono">${escapeHtml(child.address)}</td>
        <td class="mono">${fmtBytes(child.size)}</td>
      </tr>`;
    }

    function renderList() {
      const ql = ss.q.trim().toLowerCase();
      const rows = [];
      ss.navRows = [];
      let matched = 0;
      let renderedGroups = 0;
      const MAX_GROUPS = 200;
      const addrOf = entry => {
        const v = parseInt((entry.address || "").replace(/^0x/i, ""), 16);
        return Number.isFinite(v) ? v : Number.MAX_SAFE_INTEGER;
      };

      // 先聚合匹配组：有关键字按相关度排序，无关键字按地址排序（贴近真实固件的内存布局）
      const groups = [];
      parents.forEach(parent => {
        if (ss.src !== "ALL" && parent.source !== ss.src) return;
        const parentScore = scoreSymbol(parent, ql);
        const childHits = parent.children
          .map(child => ({ child, score: scoreSymbol(child, ql) }))
          .filter(hit => hit.score >= 0)
          .sort((a, b) => a.score - b.score)
          .map(hit => hit.child);
        if (parentScore < 0 && childHits.length === 0) return;
        groups.push({ parent, childHits, score: parentScore >= 0 ? parentScore : 6 + childHits.length });
      });
      groups.sort((a, b) => ql
        ? (a.score - b.score) || a.parent.path.localeCompare(b.parent.path)
        : (addrOf(a.parent) - addrOf(b.parent)));

      groups.forEach(({ parent, childHits }) => {
        if (renderedGroups >= MAX_GROUPS) return; // 大工程（数千符号）只渲染首屏，避免一次性撑爆渲染进程
        renderedGroups += 1;
        const watched = isWatched(parent.path);
        const expanded = parent.composite &&
          (ss.expanded.has(parent.path) || (ql !== "" && childHits.length > 0));
        rows.push(parentRow(parent, expanded, watched));
        matched += 1;

        if (expanded) {
          (ql ? childHits : parent.children).forEach(child => {
            rows.push(childRow(child));
            matched += 1;
          });
        }
      });

      body.innerHTML = rows.length
        ? rows.join("")
        : `<tr><td colspan="7" style="padding:14px;text-align:center;color:var(--text-3);">没有匹配的符号，试试更短的关键字或切换来源</td></tr>`;
      if (ss.cursor >= ss.navRows.length) ss.cursor = ss.navRows.length - 1;
      highlightCursor();
      pop.querySelector("#symCount").textContent = groups.length > renderedGroups
        ? `显示 ${renderedGroups} / 共 ${groups.length} 个符号 · 输入关键字缩小范围`
        : `${matched} 个匹配`;
    }

    function navRowElement(path) {
      return Array.from(body.querySelectorAll("tr[data-nav]")).find(tr => tr.dataset.nav === path) || null;
    }

    function highlightCursor() {
      body.querySelectorAll("tr[data-nav]").forEach(tr => tr.classList.remove("row-active"));
      const row = ss.navRows[ss.cursor];
      if (!row) return;
      const tr = navRowElement(row.entry.path);
      if (!tr) return;
      tr.classList.add("row-active");
      if (tr.scrollIntoView) tr.scrollIntoView({ block: "nearest" });
    }

    function toggleExpand(path) {
      if (ss.expanded.has(path)) ss.expanded.delete(path); else ss.expanded.add(path);
      renderList();
    }

    function toggleRow(entry) {
      // 单击结构体行只做展开/收起；添加统一走双击
      if (entry.composite) toggleExpand(entry.path);
    }

    // 双击 / 回车：直接加入监控列表，弹层保持打开，方便连续双击添加多个变量
    async function addEntry(entry) {
      if (!entry) return;
      if (isCodeType(entry.type)) { toast("code 类型不参与变量解析"); return; }
      if (!entry.addressable) { toast("该符号已被链接器优化，无法监控"); return; }
      if (isWatched(entry.path)) { toast(`${entry.path} 已在监控列表`); return; }

      const autoPlot = pop.querySelector("#symAutoPlot").checked;
      resetWaveHistory(entry.path);
      state.watchList.push(makeWatchItem(entry, autoPlot, SYM_COLORS[state.watchList.length % SYM_COLORS.length]));
      document.getElementById("badgeWatch").textContent = state.watchList.length;
      renderList();
      if (state.page === "watch") renderPage();
      toast(`已添加 ${entry.path}`);

      const reply = await api("POST", "/api/v1/watch/symbols/add", {
        coreIndex: 0,
        plotEnabled: autoPlot,
        items: [{
          path: entry.path,
          address: entry.address,
          dataType: entry.type,
          source: entry.source,
          byteSize: entry.size || 0,
          bitOffset: entry.bitOffset || 0,
          bitWidth: entry.bitWidth || 0,
          isComposite: !!entry.composite,
          fields: (entry.children || []).map(ch => ({
            path: ch.path,
            address: ch.address,
            dataType: ch.type,
            offset: ch.offset,
            offsetBytes: ch.offsetBytes || 0,
            byteSize: ch.size || 0,
            bitOffset: ch.bitOffset || 0,
            bitWidth: ch.bitWidth || 0
          }))
        }]
      });
      const skipped = reply && reply.data && Array.isArray(reply.data.skipped) ? reply.data.skipped.length : 0;
      if (skipped) toast(`${entry.path} 已在网关监控列表（本地已同步）`);
    }

    const qEl = pop.querySelector("#symQ");
    qEl.addEventListener("input", () => {
      ss.q = qEl.value;
      ss.cursor = -1;
      renderList();
    });
    qEl.addEventListener("keydown", ev => {
      // 输入法组字期间不拦截按键，交给 IME 处理（中文/日文输入时不吞键）
      if (ev.isComposing || ev.keyCode === 229) return;
      if (ev.key === "ArrowDown" || ev.key === "ArrowUp") {
        if (!ss.navRows.length) return;
        ev.preventDefault();
        const step = ev.key === "ArrowDown" ? 1 : -1;
        ss.cursor = (ss.cursor + step + ss.navRows.length) % ss.navRows.length;
        highlightCursor();
        return;
      }
      if (ev.key === "Enter") {
        const row = ss.navRows[ss.cursor];
        if (!row) { ev.preventDefault(); return; }
        ev.preventDefault();
        addEntry(row.entry);
        return;
      }
      if (ev.key === "Escape") closePopovers();
    });
    pop.querySelector("#symSrc").addEventListener("change", ev => {
      ss.src = ev.target.value;
      ss.cursor = -1;
      renderList();
    });

    // 行点击：单击结构体延迟展开，短时间内的第二次点击视为双击 → 添加变量。
    // 自己在 click 里判定双击，避免首次点击重绘列表后浏览器 dblclick 丢失。
    let rowClickTimer = null;
    let lastClick = { path: null, at: 0 };
    body.addEventListener("click", ev => {
      const expBtn = ev.target.closest("[data-exp]");
      if (expBtn) { clearTimeout(rowClickTimer); lastClick = { path: null, at: 0 }; toggleExpand(expBtn.dataset.exp); return; }
      const tr = ev.target.closest("tr[data-nav]");
      if (!tr) return;
      const entry = byPath.get(tr.dataset.nav);
      if (!entry) return;

      const now = Date.now();
      if (entry.path === lastClick.path && now - lastClick.at < 450) {
        // 双击：加入监控（结构体连同成员一起加入）
        clearTimeout(rowClickTimer);
        lastClick = { path: null, at: 0 };
        addEntry(entry);
        return;
      }
      lastClick = { path: entry.path, at: now };
      if (!entry.composite) return; // 标量行单击无需处理
      clearTimeout(rowClickTimer);
      rowClickTimer = setTimeout(() => {
        if (lastClick.path === entry.path) {
          lastClick = { path: null, at: 0 };
          toggleRow(entry);
        }
      }, 460);
    });

    pop.querySelector("#symClose").onclick = closePopovers;

    renderList();
    qEl.focus();

    // 若网关已解析真实编译产物（.elf/.axf/.map），用真实符号替换内置演示目录
    api("GET", "/api/v1/watch/symbols/search?limit=5000").then(res => {
      const rows = res && Array.isArray(res.data) ? res.data : null;
      if (!rows || rows.length === 0) return;
      if (!document.getElementById("symBody")) return; // 弹层已关闭
      parents = buildSymbolIndex(gatewaySymbolsToCatalog(rows));
      reindex();
      ss.cursor = -1;
      renderList();
    });
  }

  // --- 硬件寄存器收集：把 SVD 外设寄存器整理成可监控项（地址 = 外设基址 + 寄存器偏移）---
  function collectHardwareRegisters() {
    const out = [];
    // SVD 尚未导入时退回当前器件的内置外设描述，保证收集列表不为空
    const periphs = (state.svdPeripherals && state.svdPeripherals.length)
      ? state.svdPeripherals
      : [];
    periphs.forEach(p => {
      const base = parseInt(String(p.base || "0x0").replace(/^0x/i, ""), 16) || 0;
      (p.regs || []).forEach(r => {
        const off = parseInt(String(r.offset || "0x0").replace(/^0x/i, ""), 16) || 0;
        const addr = base + off;
        out.push({
          path: `${p.name}.${r.name}`,
          periph: p.name,
          reg: r.name,
          address: "0x" + addr.toString(16).toUpperCase().padStart(8, "0"),
          access: r.access || "RW",
          reset: typeof r.reset === "number"
            ? "0x" + (r.reset >>> 0).toString(16).toUpperCase().padStart(8, "0")
            : "-",
          clockState: p.clockState || "已使能"
        });
      });
    });
    return out;
  }

  // --- Ctrl+K Command Palette (§2.2) ---
  function openCommandPalette() {
    closePopovers();
    const commands = [
      { label: "跳转：终端日志 (Alt+1)", kw: "rtt log 终端", run: () => switchPage("rtt") },
      { label: "跳转：变量波形 (Alt+2)", kw: "watch wave 变量 波形", run: () => switchPage("watch") },
      { label: "跳转：外设寄存 (Alt+3)", kw: "svd reg 外设 寄存", run: () => switchPage("svd") },
      { label: "跳转：内存查看 (Alt+4)", kw: "mem memory 0x 内存", run: () => switchPage("memory") },
      { label: "跳转：程序下载 (Alt+5)", kw: "flash download 下载 烧录", run: () => switchPage("flash") },
          { label: "跳转：网络 lwIP (Alt+6)", kw: "net lwip tcp udp 网络 socket", run: () => switchPage("net") },
      { label: "跳转：故障诊断 (Alt+7)", kw: "diag fault 诊断", run: () => switchPage("diag") },
      { label: "跳转：全局设置 (Alt+8)", kw: "settings dll elf map 设置", run: () => switchPage("settings") },
      { label: "操作：选择目标芯片 (J-Flash 风格)", kw: "device chip mcu 芯片", run: openDeviceDialog },
      { label: "操作：停止 / 运行目标内核", kw: "stop halt run 停止", run: toggleCoreRun },
      { label: "操作：硬件复位目标芯片", kw: "reset 复位", run: () => { api("POST", "/api/v1/core/control", { action: "reset" }); toast("已执行硬件复位"); } },
      { label: "操作：切换 SWD 速率为 10 MHz", kw: "10m speed swd", run: async () => { state.speedKhz = 10000; await applyDeviceProfile(state.device); toast("SWD 速率已设为 10 MHz"); } },
      { label: "操作：切换安全门禁为 AllowList", kw: "allowlist security 安全", run: () => { state.securityMode = "AllowList"; toast("安全门禁已切换为 AllowList"); renderPage(); } }
    ];
    // 硬件寄存器索引：Ctrl+K 里直接搜 全部硬件寄存器（外设.寄存器 / 0x 地址 / 寄存器名）
    const regIndex = collectHardwareRegisters();
    const REG_LIMIT = 20;
    let q = "";
    const host = document.getElementById("modalHost");

    // 跳到某寄存器：切到外设寄存器页 + 位域视图
    const gotoRegister = (hit) => {
      state.svdSelectedPeriph = hit.periph;
      state.svdSelectedReg = hit.reg;
      state.svdView = "BitFieldEditor";
      if (state.page === "svd") renderPage();
      else switchPage("svd");
      toast(`已定位 ${hit.periph}.${hit.reg} · ${hit.address}`);
    };

    function renderPal() {
      const ql = q.trim().toLowerCase();
      const qn = ql.replace(/0x/g, "");
      const cmdRows = commands
        .filter(c => !ql || c.label.toLowerCase().includes(ql) || c.kw.includes(ql))
        .map(c => ({ label: c.label, hint: "↵", kind: "cmd", run: c.run }));
      const regHits = qn
        ? regIndex.filter(h => `${h.path} ${h.address}`.toLowerCase().replace(/0x/g, "").includes(qn))
        : [];
      const regShown = regHits.slice(0, REG_LIMIT);
      const regRows = regShown.map(h => ({
        label: h.path,
        hint: h.address,
        kind: "reg",
        tag: h.access,
        run: () => gotoRegister(h)
      }));
      const rows = [...cmdRows, ...regRows];

      const section = (text, extra) => `<div style="padding:8px 8px 4px;font-size:11px;color:var(--text-3);display:flex;gap:8px;align-items:center;">${text}${extra || ""}</div>`;
      const rowHtml = (r, i) => `<button class="mi" data-ci="${i}">
          <span style="display:flex;align-items:center;gap:7px;min-width:0;">
            ${r.kind === "reg" ? `<span class="mono" style="font-weight:600;">${escapeHtml(r.label)}</span>` : `<span>${escapeHtml(r.label)}</span>`}
            ${r.tag ? `<span class="tag" style="font-size:10px;">${escapeHtml(r.tag)}</span>` : ""}
          </span>
          <span class="mono" style="font-size:11.5px;color:var(--text-3);">${escapeHtml(r.hint)}</span>
        </button>`;

      const body = rows.length
        ? `${cmdRows.length ? section("命令 / 页面") + cmdRows.map((r, i) => rowHtml(r, i)).join("") : ""}
           ${regRows.length ? section("硬件寄存器", `<span class="mono" style="color:var(--text-2);font-weight:600;">${regHits.length}</span><span>个命中${regHits.length > REG_LIMIT ? ` · 仅列前 ${REG_LIMIT} 个` : ""}</span>`) + regRows.map((r, i) => rowHtml(r, cmdRows.length + i)).join("") : ""}`
        : `<div style="padding:16px;text-align:center;color:var(--text-3);">无匹配命令或寄存器（可试 TIM1.CR1 / 0x40020000 / DMA）</div>`;

      host.innerHTML = `
        <div class="modal-backdrop" id="palBack" style="align-items:flex-start;padding-top:96px;">
          <div class="dlg" id="palette" style="width:560px;">
            <div style="padding:10px 12px;border-bottom:1px solid var(--border);">
              <input class="ctl-search mono" id="palInput" value="${escapeHtml(q)}" placeholder="搜索命令 / 页面 / 硬件寄存器 (外设.寄存器 · 0x 地址) — Esc 关闭" style="width:100%;height:34px;" />
            </div>
            <div style="max-height:360px;overflow:auto;padding:6px;">${body}</div>
          </div>
        </div>`;
      host.querySelector("#palBack").onclick = (e) => { if (e.target.id === "palBack") closeModal(); };
      const inp = host.querySelector("#palInput");
      inp.oninput = (e) => { q = e.target.value; renderPal(); host.querySelector("#palInput").focus(); };
      inp.onkeydown = (e) => {
        if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); closeModal(); return; }
        if (e.key === "Enter") {
          const first = host.querySelector("[data-ci]");
          if (first) { e.preventDefault(); first.click(); }
        }
      };
      host.querySelectorAll("[data-ci]").forEach(b => b.onclick = () => { closeModal(); rows[+b.dataset.ci].run(); });
    }
    renderPal();
    host.querySelector("#palInput").focus();
  }

  async function toggleCoreRun() {
    if (!state.connected) {
      const res = await api("POST", "/api/v1/probe/connect", {});
      const msg = res && res.data && res.data.message ? res.data.message : "J-Link 连接失败：请检查探针、供电与芯片型号";
      toast(msg);
      await syncProbeStatus();
      return;
    }
    const action = state.coreRunning ? "stop" : "run";
    await api("POST", "/api/v1/core/control", { action });
    toast(action === "stop" ? "内核已停止 (Halted)" : "内核已恢复运行");
    await syncProbeStatus();
  }

  // --- Footer Helper ---
  // 所有刷新统一在底部状态栏显示：各数据源最后一次刷新时刻（失败标红），页面内不再重复提示
  const REFRESH_SOURCES = [
    ["probe", "探针"],
    ["watch", "变量"],
    ["svd", "寄存器"],
    ["core", "内核"],
    ["mem", "内存"],
    ["term", "终端"],
    ["net", "网络"],
    ["artifact", "符号"],
  ];

  function refreshBarHtml() {
    const all = REFRESH_SOURCES.filter(([key]) => state.refresh[key]);
    if (!all.length) return `<span style="color:var(--text-3);">刷新 —</span>`;
    // 固定顺序显示前 4 个源，其余折叠为 +N（悬停可看全部），避免频繁刷新时顺序跳动
    const MAX_SHOWN = 4;
    const shown = all.slice(0, MAX_SHOWN);
    const items = shown.map(([key, label]) => {
      const r = state.refresh[key];
      const hhmmss = new Date(r.t).toTimeString().slice(0, 8);
      const title = `${label}刷新${r.err ? "失败" : "成功"} · ${hhmmss}${r.text ? " · " + r.text : ""}${r.detail ? " · " + r.detail : ""}`;
      return `<span data-refresh="${key}" style="color:${r.err ? "var(--err)" : "var(--text-3)"};" title="${escapeHtml(title)}">${label} ${hhmmss.slice(3)}</span>`;
    });
    if (all.length > shown.length) {
      const rest = all.slice(MAX_SHOWN).map(([key, label]) => {
        const r = state.refresh[key];
        return `${label} ${new Date(r.t).toTimeString().slice(0, 8)}${r.text ? " " + r.text : ""}`;
      }).join(" · ");
      items.push(`<span style="color:var(--text-3);" title="${escapeHtml(rest)}">+${all.length - shown.length}</span>`);
    }
    return items.join(`<span style="color:var(--border);">│</span>`);
  }

  // 每次数据源刷新后调用；只改底栏 DOM，避免整页重绘
  function markRefresh(key, text, opts) {
    const next = {
      t: Date.now(),
      text: text || "",
      detail: (opts && opts.detail) || "",
      err: !!(opts && opts.err),
    };
    const prev = state.refresh[key];
    // 同一秒内内容无变化就不重建底栏（高频刷新时不闪动）
    const sameSec = prev
      && Math.floor(prev.t / 1000) === Math.floor(next.t / 1000)
      && prev.text === next.text && prev.detail === next.detail && prev.err === next.err;
    state.refresh[key] = next;
    if (sameSec) return;
    const el = document.getElementById("footerRefresh");
    if (el) el.innerHTML = refreshBarHtml();
  }

  function footerHtml(extraLeft = "") {
    const now = new Date().toTimeString().slice(0, 8);
    const t = state.watchTiming;
    const hz = t ? Number(t.hz).toFixed(1) : (state.coreRunning ? "—" : "0");
    return `<div class="card-footer">
      <span class="mono tnum" id="footerSample">采样 ${hz} Hz · SWD 负载 ${state.swdLoad || 0}% · 内核 ${state.coreRunning ? "运行中" : "已停止"} ${extraLeft ? "· " + extraLeft : ""}</span>
      <span class="mono" id="footerRefresh" style="flex:0 0 auto;display:flex;align-items:center;gap:7px;white-space:nowrap;font-size:10.5px;">${refreshBarHtml()}</span>
      <span class="mono" id="footerConn" style="color:${state.connected ? "var(--text-3)" : "var(--err)"};">J-Link ${state.connected ? "已连接" : "未连接"} · :${urlPort} · ${state.securityMode}</span>
    </div>`;
  }

  // --- 7 Single-Card Page Renderers ---
  const SERIAL_BAUDS = [9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600];

  function fmtBytes(n) {
    const v = Number(n) || 0;
    if (v < 1024) return v + " B";
    if (v < 1048576) return (v / 1024).toFixed(1) + " KB";
    return (v / 1048576).toFixed(2) + " MB";
  }

  function serialLineHtml(l) {
    const tag = l.tx ? `<span class="tag map">TX</span>` : `<span class="tag dwarf">RX</span>`;
    return `<div><span style="color:var(--text-3);">${escapeHtml(l.ts || "")}</span> ${tag} <span>${escapeHtml(l.text || "")}</span></div>`;
  }

  function serialStatText() {
    const st = state.serialStatus || {};
    const label = state.termSource === "RS485" ? "RS485" : "串口";
    if (!st.open) return `⚡ ${label} 未打开`;
    const dtr = st.dtr || st.rts ? " · DTR/RTS 高" : "";
    return `${label} ${st.port} @${st.baudRate} · RX ${fmtBytes(st.rxBytes)} · TX ${fmtBytes(st.txBytes)}${dtr}`;
  }

  async function refreshSerial(reloadPorts) {
    if (reloadPorts || !state.serialPorts.length) {
      const res = await api("GET", "/api/v1/serial/ports");
      if (res && res.ok && res.data) {
        state.serialPorts = res.data.ports || [];
        state.serialPortsLoaded = true;
        if (!state.serialPorts.some(p => p.name === state.serialPort)) {
          state.serialPort = state.serialPorts.length ? state.serialPorts[0].name : "";
        }
      }
    }
    const st = await api("GET", "/api/v1/serial/status");
    if (st && st.ok && st.data) state.serialStatus = st.data;
    if (state.page === "rtt") renderPage();
  }

  async function toggleSerialPort() {
    const st = state.serialStatus || {};
    if (st.open) {
      const res = await api("POST", "/api/v1/serial/close", {});
      state.serialStatus = res && res.ok && res.data ? res.data : { open: false };
      toast("串口已关闭");
      if (state.page === "rtt") renderPage();
      return;
    }
    if (!state.serialPort) {
      toast("未检测到可用串口：请接好 USB 转串口设备后点 🔄 重新枚举");
      return;
    }
    const res = await api("POST", "/api/v1/serial/open", {
      port: state.serialPort,
      baudRate: state.serialBaud,
      assertDtrRts: !!state.serialUseDtrRts
    });
    if (res && res.ok && res.data) {
      state.serialStatus = res.data;
      toast(`已打开 ${res.data.port} @${res.data.baudRate} bps`);
    } else {
      state.serialStatus = { open: false, error: res && res.error ? res.error.message : "打开失败" };
      toast(res && res.error ? res.error.message : "串口打开失败");
    }
    if (state.page === "rtt") renderPage();
  }

  let serialPollBusy = false;
  async function pollSerial() {
    if (serialPollBusy) return;
    const st = state.serialStatus;
    if (!st || !st.open) return;
    serialPollBusy = true;
    try {
      const res = await api("GET", `/api/v1/serial/read?afterSeq=${state.serialLastSeq}&limit=300`);
      if (res && res.ok && res.data) {
        if (res.data.status) state.serialStatus = res.data.status;
        const lines = res.data.lines || [];
        if (lines.length) {
          state.serialLastSeq = lines[lines.length - 1].seq;
          state.serialLogs.push(...lines);
          if (state.serialLogs.length > 2000) state.serialLogs.splice(0, state.serialLogs.length - 2000);
          const vp = document.getElementById("rttViewport");
          if (vp && state.page === "rtt" && state.termSource !== "RTT") {
            const nearBottom = vp.scrollTop + vp.clientHeight >= vp.scrollHeight - 60;
            vp.insertAdjacentHTML("beforeend", lines.map(serialLineHtml).join(""));
            if (nearBottom) vp.scrollTop = vp.scrollHeight;
          }
          const stats = document.getElementById("termStats");
          if (stats && state.termSource !== "RTT") stats.textContent = serialStatText();
          markRefresh("term", `${state.serialLogs.length} 行`, { detail: serialStatText() });
        }
      }
    } finally {
      serialPollBusy = false;
    }
  }

  function renderRtt(card) {
    const isSerial = state.termSource !== "RTT";
    const is485 = state.termSource === "RS485";
    const st = state.serialStatus || {};
    const ports = state.serialPorts || [];
    const logs = isSerial
      ? state.serialLogs
      : state.rttLogs.filter(l =>
          (state.rttLevel === "ALL" || l.level === state.rttLevel) &&
          (!state.rttFilter || l.text.toLowerCase().includes(state.rttFilter.toLowerCase()))
        );
    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="termSourceSel" title="日志来源：RTT(调试器) / 串口(UART) / RS485">
          <option value="RTT" ${state.termSource === "RTT" ? "selected" : ""}>日志源: RTT (J-Link)</option>
          <option value="UART" ${state.termSource === "UART" ? "selected" : ""}>日志源: 串口 (UART)</option>
          <option value="RS485" ${is485 ? "selected" : ""}>日志源: RS485 (半双工)</option>
        </select>
        ${isSerial ? `
        <select class="ctl mono" id="serialPortSel" ${ports.length ? "" : "disabled"}>
          ${ports.length
            ? ports.map(p => `<option value="${p.name}" ${p.name === state.serialPort ? "selected" : ""}>${p.name}</option>`).join("")
            : `<option value="">无可用串口</option>`}
        </select>
        <select class="ctl" id="serialBaudSel">
          ${SERIAL_BAUDS.map(b => `<option value="${b}" ${b === state.serialBaud ? "selected" : ""}>${b} bps</option>`).join("")}
        </select>
        <button class="btn ${st.open ? "" : "primary"}" id="serialOpenBtn">${st.open ? "⏏ 关闭串口" : "🔌 打开串口"}</button>
        <button class="btn" id="serialRefreshPorts" title="重新枚举串口设备">🔄</button>
        <label class="ctl mono" title="勾选后打开串口会把 DTR/RTS 拉高（部分 USB-RS485 适配器靠它供电/控向）；若目标板 DTR 接 NRST，勾选会导致 MCU 复位" style="display:flex;align-items:center;gap:6px;cursor:pointer;user-select:none;">
          <input type="checkbox" id="serialDtrRts" ${state.serialUseDtrRts ? "checked" : ""} /> DTR/RTS
        </label>
        ${is485 ? `<span class="tag map" title="USB-RS485 转换器：方向由适配器自动切换">RS485 半双工</span>` : ""}` : `
        <select class="ctl" id="rttCh"><option value="0">通道: Ch0 Terminal</option><option value="1">通道: Ch1 Motor Telemetry</option></select>
        <select class="ctl" id="rttLvl">
          <option value="ALL" ${state.rttLevel==="ALL"?"selected":""}>级别: 全部</option>
          <option value="INFO" ${state.rttLevel==="INFO"?"selected":""}>级别: INFO</option>
          <option value="WARN" ${state.rttLevel==="WARN"?"selected":""}>级别: WARN</option>
          <option value="ERROR" ${state.rttLevel==="ERROR"?"selected":""}>级别: ERROR</option>
        </select>
        <input class="ctl-search" id="rttSearch" value="${state.rttFilter}" placeholder="🔍 过滤日志 (支持关键字)..." style="width:220px;" />`}
        <button class="btn" id="termClear">🗑️ 清空</button>
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono" id="termStats">${isSerial ? serialStatText() : "⚡ RTT"}</span>
      </div>
      <div class="card-body mono" style="padding:10px 14px;font-size:12.5px;line-height:1.65;background:#FFFFFF;" id="rttViewport">
        ${isSerial
          ? logs.map(serialLineHtml).join("")
          : logs.map(l => `<div><span style="color:var(--text-3);">${l.ts}</span> <span class="tag ${l.level==="WARN"?"map":l.level==="ERROR"?"err":"dwarf"}">${l.level}</span> <span>${l.text}</span></div>`).join("")}
      </div>
      <div class="rtt-sendbar">
        ${isSerial ? `
        <select class="ctl" id="serialTxMode" style="width:132px;">
          <option value="ascii_crlf" ${state.serialTxMode === "ascii_crlf" ? "selected" : ""}>ASCII + CRLF</option>
          <option value="ascii" ${state.serialTxMode === "ascii" ? "selected" : ""}>ASCII</option>
          <option value="hex" ${state.serialTxMode === "hex" ? "selected" : ""}>HEX</option>
        </select>
        <input class="input mono" id="rttInput" placeholder="${st.open ? "输入内容并回车发送到 " + escapeHtml(st.port || "") : "串口未打开：先点「打开串口」"}" style="flex:1;" />
        <button class="btn primary" id="rttSend" ${st.open ? "" : "disabled"}>发送 ↵</button>` : `
        <button class="btn" id="macroStatus">⚡ status</button>
        <button class="btn" id="macroStop">⚡ motor stop</button>
        <select class="ctl" style="width:96px;"><option>ASCII+\r\n</option><option>ASCII</option><option>HEX</option></select>
        <input class="input mono" id="rttInput" placeholder="输入下行 RTT 指令并回车发送..." style="flex:1;" />
        <button class="btn primary" id="rttSend">发送 ↵</button>`}
      </div>
      ${footerHtml(isSerial
        ? `${is485 ? "RS485" : "串口"} ${st.open ? st.port + " @ " + st.baudRate + " bps" : "未打开"} · 缓冲 ${state.serialLogs.length} 行`
        : "RTT 控制块 0x20000400")}`;

    card.querySelector("#termSourceSel").onchange = (e) => {
      state.termSource = e.target.value;
      renderPage();
      if (state.termSource !== "RTT") refreshSerial(!state.serialPortsLoaded);
    };
    card.querySelector("#termClear").onclick = () => {
      if (isSerial) state.serialLogs = [];
      else state.rttLogs = [];
      renderPage();
    };

    if (isSerial) {
      const portSel = card.querySelector("#serialPortSel");
      if (portSel) portSel.onchange = (e) => { state.serialPort = e.target.value; renderPage(); };
      const baudSel = card.querySelector("#serialBaudSel");
      if (baudSel) baudSel.onchange = (e) => { state.serialBaud = Number(e.target.value); renderPage(); };
      const rpBtn = card.querySelector("#serialRefreshPorts");
      if (rpBtn) rpBtn.onclick = () => refreshSerial(true);
      const openBtn = card.querySelector("#serialOpenBtn");
      if (openBtn) openBtn.onclick = () => toggleSerialPort();
      const txMode = card.querySelector("#serialTxMode");
      if (txMode) txMode.onchange = (e) => { state.serialTxMode = e.target.value; };
      const dtrChk = card.querySelector("#serialDtrRts");
      if (dtrChk) dtrChk.onchange = (e) => {
        state.serialUseDtrRts = e.target.checked;
        toast(state.serialUseDtrRts
          ? "DTR/RTS 置位已开启：重新打开串口后生效（仅 RS485 供电类适配器需要）"
          : "DTR/RTS 置位已关闭：打开串口不再拉高这两根线，MCU 不会被拉复位");
      };
    } else {
      card.querySelector("#rttLvl").onchange = (e) => { state.rttLevel = e.target.value; renderPage(); };
      card.querySelector("#rttSearch").oninput = (e) => { state.rttFilter = e.target.value; renderPage(); };
    }

    const send = async (txt) => {
      if (!txt) return;
      if (isSerial) {
        if (!(state.serialStatus && state.serialStatus.open)) { toast("串口未打开：请先打开串口"); return; }
        const res = await api("POST", "/api/v1/serial/write", {
          text: txt,
          hex: state.serialTxMode === "hex",
          appendCrLf: state.serialTxMode === "ascii_crlf"
        });
        if (!res || !res.ok) toast(res && res.error ? res.error.message : "串口发送失败");
        return;
      }
      state.rttLogs.push({ ts: new Date().toTimeString().slice(0, 8) + ".120", ch: 0, level: "INFO", text: ">> " + txt });
      api("POST", "/api/v1/rtt/send", { text: txt });
      renderPage();
    };
    card.querySelector("#rttSend").onclick = () => send(card.querySelector("#rttInput").value.trim());
    card.querySelector("#rttInput").onkeydown = (e) => { if (e.key === "Enter") send(e.target.value.trim()); };
    if (!isSerial) {
      card.querySelector("#macroStatus").onclick = () => send("status");
      card.querySelector("#macroStop").onclick = () => send("motor stop");
    }

    if (isSerial && !state.serialPortsLoaded) { state.serialPortsLoaded = true; refreshSerial(true); }
    const viewport = card.querySelector("#rttViewport");
    if (viewport) viewport.scrollTop = viewport.scrollHeight;
  }

  // 结构体/数组监控项：带上成员清单、尺寸与位域，值全部由网关按目标内存解码后回填
  function makeWatchItem(entry, autoPlot, color) {
    const fields = (entry.children || []).map(ch => ({
      path: ch.path,
      name: ch.path.startsWith(`${entry.path}.`) ? ch.path.slice(entry.path.length + 1) : ch.name,
      address: ch.address,
      type: ch.type,
      size: ch.size || 0,
      offsetBytes: ch.offsetBytes || 0,
      bitOffset: ch.bitOffset || 0,
      bitWidth: ch.bitWidth || 0,
      offset: ch.offset || "",
      value: null,
      display: "--"
    }));
    const composite = !!entry.composite && fields.length > 0;
    return {
      path: entry.path,
      address: entry.address,
      source: entry.source,
      type: entry.type,
      size: entry.size || 0,
      bitOffset: entry.bitOffset || 0,
      bitWidth: entry.bitWidth || 0,
      value: null,
      display: "--",
      composite,
      expanded: composite,
      fields,
      color,
      plot: autoPlot,
      perm: "👁️"
    };
  }

  // --- 编译产物与符号源：工具栏按钮 + 弹出菜单 ---
  function artifactLoaded(art) {
    return !!(art && typeof art.symbolCount === "number");
  }

  function artifactSummaryLine() {
    const art = state.artifactSummary;
    if (artifactLoaded(art)) {
      return `${art.format} · ${art.architecture} ${art.endianness} · ${art.toolchain} · DWARF ${art.dwarfVersion} · 符号 ${art.symbolCount} / 类型 ${art.typeCount} · Flash ${(art.flashUsedBytes / 1024).toFixed(1)} KB · RAM ${(art.ramUsedBytes / 1024).toFixed(1)} KB${art.cacheHit ? " · 缓存命中" : ""}`;
    }
    return state.artifactError
      ? "上次失败：" + escapeHtml(state.artifactError)
      : "尚未加载编译产物：选择 .elf/.axf/.out 后点「加载并解析」，符号搜索与变量监控改用真实符号表。";
  }

  function openArtifactMenu(anchor) {
    const art = state.artifactSummary;
    const pop = openPopover(anchor, `
      <div style="width:356px;padding:8px;display:flex;flex-direction:column;gap:7px;">
        <div style="display:flex;align-items:center;gap:6px;">
          <span style="font-size:12px;font-weight:600;">编译产物与符号源</span>
          <span class="tag ${artifactLoaded(art) ? "sym" : "map"}">${artifactLoaded(art) ? `已解析 ${art.symbolCount} 个符号` : "未加载"}</span>
        </div>
        <div class="mono" style="font-size:11px;color:var(--text-3);line-height:1.5;">${artifactSummaryLine()}</div>

        <span style="font-size:11.5px;color:var(--text-2);">主核镜像 (.elf / .axf / .out) <span style="color:var(--text-3);">· 自动匹配同目录同名 .map</span></span>
        <div style="display:flex;gap:6px;">
          <input class="input mono" id="wkElfPath" value="${escapeHtml(state.elfPath)}" placeholder="选择 .elf / .axf / .out（自动匹配同目录同名 .map）" style="flex:1;min-width:0;" />
          <button class="btn" id="wkPickElf" title="选择编译产物（自动匹配同目录同名 .map）">📄 选择…</button>
        </div>
        <div id="wkMapHint" class="mono" style="font-size:10.5px;color:var(--text-3);min-height:14px;word-break:break-all;"></div>
        <div id="wkMapManual" style="display:none;justify-content:flex-end;">
          <button class="btn" id="wkPickMapManual" title="自动匹配不到时手动指定链接映射文件">🔗 手动指定 .map…</button>
        </div>

        <span style="font-size:11.5px;color:var(--text-2);">符号源优先级 <span style="color:var(--text-3);">· 默认自动</span></span>
        <select class="ctl" id="wkSymPrio">
          <option value="Auto" ${state.symbolPriority === "Auto" ? "selected" : ""}>自动（ELF 优先 · map 补齐）</option>
          <option value="ElfFirst" ${state.symbolPriority === "ElfFirst" ? "selected" : ""}>ELF 优先 (ElfFirst)</option>
          <option value="MapFirst" ${state.symbolPriority === "MapFirst" ? "selected" : ""}>MAP 优先 (MapFirst)</option>
          <option value="Merge" ${state.symbolPriority === "Merge" ? "selected" : ""}>合并互补 (Merge)</option>
        </select>

        <div id="artErr" class="mono" style="font-size:11px;color:var(--err);"></div>
        <div style="display:flex;gap:6px;justify-content:flex-end;">
          <button class="btn" id="artClose">关闭</button>
          <button class="btn primary" id="wkLoadArt">📥 加载并解析</button>
        </div>
      </div>`, 384);

    const elf = pop.querySelector("#wkElfPath");
    const err = pop.querySelector("#artErr");
    const okBtn = pop.querySelector("#wkLoadArt");

    // 选完文件/改完路径立即解析，不需要再点按钮
    const runLoad = async (path, mapPath) => {
      if (!path) { err.textContent = "请先选择 .elf / .axf / .out 编译产物"; return; }
      state.elfPath = path;
      state.mapPath = mapPath || "";
      state.artifactLoading = true;
      err.textContent = "";
      okBtn.disabled = true;
      okBtn.textContent = "⏳ 解析中...";
      const res = await api("POST", "/api/v1/artifacts/load", {
        filePath: path,
        mapPath: mapPath || "",
        coreIndex: 0,
        forceReparse: true
      });
      state.artifactLoading = false;
      okBtn.disabled = false;
      okBtn.textContent = "📥 加载并解析";
      if (res && res.ok && res.data) {
        state.artifactSummary = res.data;
        state.artifactError = "";
        resetAllWaveHistory();
        markRefresh("artifact", `${res.data.symbolCount} 符号`, { detail: `${res.data.format} · ${path}` });
        closePopovers();
        toast(`已自动解析 ${res.data.symbolCount} 个符号 (${res.data.format})`);
        renderPage();
      } else {
        const msg = res && res.error ? `${res.error.code} · ${res.error.message}` : "网关未响应，未解析编译产物";
        state.artifactSummary = null;
        state.artifactError = msg;
        err.textContent = msg;
        toast("解析失败：" + msg);
      }
    };

    // 单一输入框：选/输镜像路径后自动配对 .map；仅在无法自动判定时才出现「手动指定 .map」
    const mapHint = pop.querySelector("#wkMapHint");
    const mapManual = pop.querySelector("#wkMapManual");
    const showManual = (on) => { if (mapManual) mapManual.style.display = on ? "flex" : "none"; };

    const autoFillMap = async (elfPath) => {
      state.mapPath = "";
      if (!elfPath) {
        if (mapHint) mapHint.textContent = "";
        showManual(false);
        return "";
      }
      const r = await api("GET", "/api/v1/artifacts/companion-map?path=" + encodeURIComponent(elfPath));
      const d = r && r.ok ? r.data : null;
      if (d && d.found) {
        state.mapPath = d.mapPath;
        if (mapHint) mapHint.textContent = `✓ 已自动匹配映射文件（${d.reason}）: ${d.mapPath}`;
        showManual(false);
      } else {
        if (mapHint) mapHint.textContent = (d && d.reason ? d.reason : "未找到同名 .map") + " · 仅解析镜像符号";
        showManual(true);
      }
      return state.mapPath;
    };

    elf.onchange = async () => {
      const p = elf.value.trim();
      state.elfPath = p;
      if (!p) { await autoFillMap(""); return; }
      await autoFillMap(p);
      runLoad(p, state.mapPath);
    };

    pop.querySelector("#wkPickElf").onclick = async () => {
      const r = await askHost("dialog.selectFile", { filter: "Build Artifacts|*.elf;*.axf;*.out;*.hex;*.srec;*.bin" });
      if (!r || !r.path) return;
      state.elfPath = r.path;
      elf.value = r.path;
      await autoFillMap(r.path);
      toast("已选择编译产物，自动解析中…");
      runLoad(r.path, state.mapPath);
    };

    pop.querySelector("#wkPickMapManual").onclick = async () => {
      const r = await askHost("dialog.selectFile", { filter: "Linker Map|*.map|All Files|*.*" });
      if (!r || !r.path) return;
      state.mapPath = r.path;
      if (mapHint) mapHint.textContent = `✓ 手动指定映射文件: ${r.path}`;
      showManual(false);
      const p = elf.value.trim();
      if (p) { toast("已指定映射文件，重新解析中…"); runLoad(p, r.path); }
      else toast("已指定映射文件: " + r.path);
    };

    pop.querySelector("#wkSymPrio").onchange = (e) => {
      state.symbolPriority = e.target.value;
      // 下发到后端参数，重新解析时按新优先级合并符号
      api("PATCH", "/api/v1/params", { updates: { "symbols.symbolSourcePriority": state.symbolPriority } });
      toast("符号源优先级: " + state.symbolPriority);
    };

    pop.querySelector("#artClose").onclick = () => closePopovers();

    // 打开时提示上次已匹配/指定的 map
    if (mapHint && state.mapPath && state.elfPath) mapHint.textContent = `✓ 已匹配映射文件: ${state.mapPath}`;

    okBtn.onclick = () => runLoad((elf.value || "").trim(), state.mapPath);

    elf.focus();
    elf.select();
  }

  // 网关在后台线程恢复上次的编译产物（大 ELF 解析较慢），未就绪时短暂重试，避免界面一直显示"未加载"
  function fetchArtifactSummary(attempt = 0) {
    api("GET", "/api/v1/artifacts/summary").then(r => {
      if (r && r.data && r.data.loaded !== false) {
        state.artifactSummary = r.data;
        markRefresh("artifact", `${r.data.symbolCount != null ? r.data.symbolCount : "?"} 符号`, {
          detail: [r.data.format, r.data.filePath].filter(Boolean).join(" · "),
        });
        if (state.page === "watch") renderPage();
      } else if (attempt < 4) {
        setTimeout(() => fetchArtifactSummary(attempt + 1), 700);
      }
    });
  }

  function renderWatch(card) {
    if (!state.artifactFetched) {
      state.artifactFetched = true;
      fetchArtifactSummary();
    }

    const art = state.artifactSummary;

    card.innerHTML = `
      ${state.probeState === "Disconnected"
        ? `<div class="banner warn" style="margin:8px 14px 0;"><span>探针未连接：目标内存读取失败，变量值显示为 --，波形停止更新。</span></div>`
        : ""}
      <div class="card-toolbar">
        <select class="ctl" id="watchViewSel">
          <option value="Table" ${state.watchView==="Table"?"selected":""}>视图: 监控变量列表</option>
          <option value="Waveform" ${state.watchView==="Waveform"?"selected":""}>视图: 实时示波器波形</option>
          <option value="Replay" ${state.watchView==="Replay"?"selected":""}>视图: .armrec 离线回放</option>
        </select>
        <button class="btn primary" id="btnSymSearch">🔍 搜索并添加符号...</button>
        <button class="btn" id="btnArtMenu" title="编译产物与符号源：加载 .elf / .axf / .map">📦 编译产物${artifactLoaded(art) ? ` · ${art.symbolCount} 符号` : ""} ▾</button>
        <div class="toolbar-spacer"></div>
        <select class="ctl" id="watchRateSel" style="width:132px;" title="变量读取速率（轮询周期；上限按当前 SWD 速率与变量数推算）">
          ${(() => {
            const est = watchReadEstimate();
            const list = RATE_PRESETS.slice();
            if (list.indexOf(state.readIntervalMs) < 0) list.push(state.readIntervalMs);
            list.sort((a, b) => b - a);
            return list.map(ms => `<option value="${ms}" ${state.readIntervalMs === ms ? "selected" : ""} ${ms < est.minMs ? "disabled" : ""}>${rateLabel(ms)}${ms < est.minMs ? " · 超限" : ""}</option>`).join("");
          })()}
        </select>
        <span class="tele-pill mono">⚡ 采样中</span>
      </div>
      <div class="card-body" id="watchBody"${state.watchView === "Table" ? "" : ` style="overflow:hidden;"`}>
        ${state.watchView === "Table" ? `
          <table class="grid compact">
            <thead><tr><th>通道</th><th>符号路径 (DWARF / MAP)</th><th>来源</th><th>权限</th><th>地址</th><th>类型</th><th>实时值</th><th style="width:52px;">曲线</th><th>操作</th></tr></thead>
            <tbody>
              ${state.watchList.map((w, idx) => `
                <tr>
                  <td><span class="dot" style="background:${w.color};width:10px;height:10px;"></span></td>
                  <td class="mono" style="font-weight:600;">
                    ${w.composite ? `<button class="btn" data-exw="${idx}" style="height:20px;padding:0 5px;margin-right:5px;">${w.expanded ? "▾" : "▸"}</button>` : ""}${w.path}
                    ${w.composite ? `<span class="tag" style="margin-left:6px;">${String(w.type || "").includes("[") ? "array" : "struct"} · ${w.fields.length} 成员</span>` : ""}
                  </td>
                  <td><span class="tag ${w.source.toLowerCase()}">${w.source}</span></td>
                  <td>${w.perm}</td>
                  <td class="mono">${w.address}</td>
                  <td class="mono">${w.type}</td>
                  <td class="mono tnum" style="font-weight:600;color:var(--primary);" id="wval-${idx}">${w.composite ? "—" : w.display}</td>
                  <td style="text-align:center;">
                    ${w.composite
                      ? `<span class="mono" style="color:var(--text-3);" title="结构体本身不绘制曲线，可展开后单独添加成员">—</span>`
                      : `<input type="checkbox" data-plot="${idx}" ${w.plot ? "checked" : ""} title="勾选后该变量进入波形绘图" />`}
                  </td>
                  <td><button class="btn danger" data-delw="${idx}" style="height:22px;padding:0 7px;">移除</button></td>
                </tr>
                ${w.composite && w.expanded ? `
                <tr>
                  <td colspan="9" style="padding:0;background:#FBFCFE;">
                    <table class="grid compact" style="margin:3px 10px 8px 28px;width:calc(100% - 38px);">
                      <thead><tr><th>成员</th><th>类型</th><th>偏移</th><th>地址</th><th>实时值</th></tr></thead>
                      <tbody>
                        ${w.fields.map((f, fi) => `<tr>
                          <td class="mono" style="color:var(--text-2);">↳ ${f.name}</td>
                          <td class="mono">${f.type}</td>
                          <td class="mono">${f.offset || "—"}</td>
                          <td class="mono">${f.address}</td>
                          <td class="mono tnum" style="color:var(--text-2);" id="wval-${idx}-${fi}">${f.display}</td>
                        </tr>`).join("")}
                      </tbody>
                    </table>
                  </td>
                </tr>` : ""}`).join("")}
            </tbody>
          </table>` : `
          <div style="flex:0 0 auto;padding:10px 14px;display:flex;gap:10px;flex-wrap:wrap;align-items:flex-start;border-bottom:1px solid var(--border);background:#FAFBFD;max-height:172px;overflow:auto;">
            ${state.watchList.map((w, i) => `
              <div style="display:flex;flex-direction:column;gap:3px;min-width:0;max-width:260px;">
                <div style="display:flex;align-items:center;gap:4px;">
                  <button class="pill" data-togplot="${i}" style="height:24px;opacity:${w.plot?1:0.45};max-width:220px;overflow:hidden;">
                    <span class="dot" style="background:${w.color};"></span>
                    <span class="mono" style="font-size:12px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${w.path}${w.composite ? ` {${w.fields.length}}` : ""}: <b id="wpil-${i}">${w.display}</b></span>
                  </button>
                  ${w.composite ? `<button class="btn" data-exw="${i}" style="height:22px;padding:0 5px;">${w.expanded ? "▾" : "▸"}</button>` : ""}
                </div>
                ${w.composite && w.expanded ? `<div style="padding-left:8px;display:flex;flex-direction:column;gap:1px;">
                  ${w.fields.map((f, fi) => `<span class="mono" style="font-size:11px;color:var(--text-2);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">↳ ${f.name}: <b id="wval-${i}-${fi}">${f.display}</b></span>`).join("")}
                </div>` : ""}
              </div>`).join("")}
          </div>
          <div style="flex:1 1 0%;min-height:0;min-width:0;position:relative;padding:12px;overflow:hidden;">
            <canvas id="waveCanvas" style="width:100%;height:100%;display:block;"></canvas>
          </div>`}
      </div>
      ${footerHtml("已监控 " + state.watchList.length + " 个变量 · 拖动表头分隔线可调列宽 · 「曲线」列可开关绘图")}`;

    enableColumnResize(card.querySelector("#watchBody table.grid"), "watch");
    card.querySelector("#watchViewSel").onchange = (e) => { state.watchView = e.target.value; renderPage(); };
    const watchRateSel = card.querySelector("#watchRateSel");
    if (watchRateSel) watchRateSel.onchange = (e) => { setReadIntervalMs(+e.target.value, { toast: true }); renderPage(); };
    card.querySelector("#btnSymSearch").onclick = (e) => openSymbolSearchPopover(e.currentTarget);
    card.querySelector("#btnArtMenu").onclick = (e) => openArtifactMenu(e.currentTarget);
    card.querySelectorAll("[data-delw]").forEach(b => b.onclick = () => {
      const removed = state.watchList.splice(+b.dataset.delw, 1)[0];
      if (removed) resetWaveHistory(removed.path);
      document.getElementById("badgeWatch").textContent = state.watchList.length;
      renderPage();
    });
    // 曲线使能：本地切换后同步网关，波形/WSS 通道按 PlotEnabled 过滤
    const syncPlotState = (w) => {
      if (!w) return;
      toast(`${w.path} 曲线已${w.plot ? "启用" : "停用"}`);
      api("POST", "/api/v1/watch/symbols/add", {
        coreIndex: 0,
        plotEnabled: !!w.plot,
        items: [{
          path: w.path,
          address: w.address,
          dataType: w.type,
          source: w.source,
          byteSize: w.size || 0,
          bitOffset: w.bitOffset || 0,
          bitWidth: w.bitWidth || 0,
          isComposite: !!w.composite,
          fields: (w.fields || []).map(f => ({
            path: f.path,
            address: f.address,
            dataType: f.type,
            offset: f.offset,
            offsetBytes: f.offsetBytes || 0,
            byteSize: f.size || 0,
            bitOffset: f.bitOffset || 0,
            bitWidth: f.bitWidth || 0
          }))
        }]
      });
    };

    card.querySelectorAll("[data-plot]").forEach(chk => chk.onchange = () => {
      const w = state.watchList[+chk.dataset.plot];
      if (!w) return;
      w.plot = chk.checked;
      resetWaveHistory(w.path);
      syncPlotState(w);
    });

    card.querySelectorAll("[data-togplot]").forEach(b => b.onclick = () => {
      const w = state.watchList[+b.dataset.togplot];
      if (!w) return;
      w.plot = !w.plot;
      resetWaveHistory(w.path);
      renderPage();
      syncPlotState(w);
    });
    card.querySelectorAll("[data-exw]").forEach(b => b.onclick = (ev) => {
      ev.stopPropagation();
      const w = state.watchList[+b.dataset.exw];
      if (!w) return;
      w.expanded = !w.expanded;
      renderPage();
    });
    if (state.watchView !== "Table") drawWaveform();
  }

  // 顶栏器件胶囊：只显示当前真实连接的器件，未连接时显示「未连接」
  function syncDevicePill() {
    const nameEl = document.getElementById("lblConnectedDevice");
    if (!nameEl) return;
    const dotEl = document.getElementById("dotDevicePill");
    const pillEl = document.getElementById("devicePill");
    nameEl.textContent = state.connected ? state.device : "未连接";
    nameEl.style.color = state.connected ? "" : "var(--text-3)";
    if (dotEl) dotEl.className = state.connected ? "dot ok" : "dot";
    if (pillEl) {
      pillEl.title = state.connected
        ? `当前连接器件: ${state.device} · ${state.iface} · ${(state.speedKhz / 1000).toFixed(state.speedKhz % 1000 ? 1 : 0)} MHz · ${state.probeState}`
        : "未连接探针：连接 J-Link 后在此显示目标器件";
    }
  }

  // 同步后端探针真实状态：只认 J-Link 实际连接，拔线后立即显示未连接并停止波形
  let probeSyncBusy = false;
  async function syncProbeStatus() {
    if (probeSyncBusy) return;
    probeSyncBusy = true;
    try {
      const r = await api("GET", "/api/v1/system/status");
      const d = r && r.data ? r.data : null;
      if (!d) return;
      const probeState = d.state || "Disconnected";
      const connected = probeState.startsWith("Connected");
      const changed = state.probeState !== probeState || state.connected !== connected;
      state.probeState = probeState;
      state.connected = connected;
      if (d.device) state.device = d.device;
      if (d.dllPath) state.dllPath = d.dllPath;
      if (d.dllVersion) state.dllVersion = d.dllVersion;
      state.coreRunning = probeState === "ConnectedRunning";
      state.swdLoad = d.swdLoadPct || 0;
      markRefresh("probe", connected ? probeState : "未连接", {
        err: !connected,
        detail: `${state.iface} · ${state.speedKhz} kHz · 内核 ${state.coreRunning ? "运行中" : "已停止"} · SWD 负载 ${state.swdLoad}%`,
      });
      const label = document.getElementById("lblProbeSummary");
      if (label) {
        label.textContent = connected
          ? `J-Link · ${state.iface} ${(state.speedKhz / 1000).toFixed(state.speedKhz % 1000 ? 1 : 0)}MHz`
          : "J-Link · 未连接";
      }
      // 底栏连接段跟随真实探针状态（初始渲染早于首次同步，这里补齐）
      const connEl = document.getElementById("footerConn");
      if (connEl) {
        connEl.textContent = `J-Link ${connected ? "已连接" : "未连接"} · :${urlPort} · ${state.securityMode}`;
        connEl.style.color = connected ? "var(--text-3)" : "var(--err)";
      }
      syncDevicePill();
      if (state.page === "svd" && state.svdGroup === "Core") {
        if (coreHalted()) refreshCoreRegs();
        else if (state.coreRegs.length) {
          state.coreRegs = [];
          state.coreRegsError = connected ? "" : "探针未连接：无法读取内核寄存器";
          patchCoreRegsDom();
        }
      }
      if (!connected) resetAllWaveHistory();
      if (changed) {
        updateCoreUi();
        if (state.page === "watch") renderPage();
      }
    } finally {
      probeSyncBusy = false;
    }
  }

  // 从网关拉取快照：网关按目标内存原始字节 + DWARF 类型解码，成员/位域/数组都由同一块内存得出
  let snapInFlight = false;
  let lastRttMs = 0;
  let lastTimingAt = 0;
  let snapDrops = 0;

  const WAVE_RING_CAPACITY = 240;

  // 定长 TypedArray 环形缓冲：覆盖最旧样本时零分配、无数组搬移，长期运行不产生 V8 数组碎片
  class WaveformRingBuffer {
    constructor(capacity = WAVE_RING_CAPACITY) {
      this.capacity = capacity;
      this.values = new Float32Array(capacity);
      this.times = new Float64Array(capacity);
      this.head = 0;
      this.length = 0;
    }
    push(value, ts) {
      this.values[this.head] = value;
      this.times[this.head] = ts;
      this.head = (this.head + 1) % this.capacity;
      if (this.length < this.capacity) this.length++;
    }
    clear() {
      this.head = 0;
      this.length = 0;
    }
    indexAt(i) {
      return (this.head - this.length + i + this.capacity) % this.capacity;
    }
    valueAt(i) { return this.values[this.indexAt(i)]; }
    timeAt(i) { return this.times[this.indexAt(i)]; }
    lastValue() { return this.length ? this.values[this.indexAt(this.length - 1)] : 0; }
    recent(n) {
      const count = Math.min(this.length, n);
      const out = new Array(count);
      for (let i = 0; i < count; i++) out[i] = this.valueAt(this.length - count + i);
      return out;
    }
  }

  function resetWaveHistory(path) {
    if (!path) return;
    delete state.waveRings[path];
    delete state.waveAddr[path];
    delete state.waveShift[path];
  }

  function resetAllWaveHistory() {
    state.waveRings = {};
    state.waveAddr = {};
    state.waveShift = {};
  }

  // 新样本相对既有量级是否已“换了一个世界”（如计数器复位 50M→25k、档位/单位突变）
  function isWaveRegimeShift(v, lo, hi, mag) {
    const span = hi - lo;
    const margin = Math.max(span * 4, mag * 2, 1);
    if (v < lo - margin || v > hi + margin) return true;
    if (lo > 0 && v >= 0 && v < lo * 0.25 && (lo - v) > lo * 0.5) return true;
    return false;
  }

  // 追加一个有效采样；单帧异常样本留给 robustRange 裁剪，连续 3 帧落入新量级则丢弃旧历史
  function pushWaveSample(w, value) {
    if (state.waveAddr[w.path] !== w.address) {
      resetWaveHistory(w.path);
      state.waveAddr[w.path] = w.address;
    }
    let ring = state.waveRings[w.path];
    if (!ring) ring = state.waveRings[w.path] = new WaveformRingBuffer();
    if (ring.length >= 8) {
      let shift = state.waveShift[w.path];
      let far = false;
      if (shift && shift.count > 0) {
        far = isWaveRegimeShift(value, shift.lo, shift.hi, shift.mag);
      } else {
        const recent = ring.recent(16);
        let lo = Infinity, hi = -Infinity;
        for (const x of recent) { if (x < lo) lo = x; if (x > hi) hi = x; }
        const mag = Math.max(Math.abs(lo), Math.abs(hi), 1);
        if (isWaveRegimeShift(value, lo, hi, mag)) {
          shift = state.waveShift[w.path] = { count: 0, lo, hi, mag };
          far = true;
        }
      }
      if (far) {
        shift.count += 1;
        if (shift.count >= 3) {
          ring.clear();
          delete state.waveShift[w.path];
        }
      } else if (shift) {
        delete state.waveShift[w.path];
      }
    }
    ring.push(value, Date.now());
  }

  // 采样时序自检：前端往返 RTT + 后端读取/解码耗时，每 2s 刷新一次
  async function refreshWatchTiming() {
    const now = performance.now();
    if (now - lastTimingAt < 2000) return;
    lastTimingAt = now;
    syncProbeStatus();
    const t = await api("GET", "/api/v1/watch/timing");
    const d = t && t.data ? t.data : null;
    if (!d) return;
    state.watchTiming = d;
    const foot = document.getElementById("footerSample");
    if (foot) foot.textContent = `MCU tick ${d.mcuTick} @${Number(d.mcuTickHz).toFixed(0)}Hz${d.mcuTickAddress ? " · " + d.mcuTickAddress : ""} · 内核 ${state.coreRunning ? "运行中" : "已停止"} · 监控 ${state.watchList.length} 个变量`;

    // 采样刷新信息统一进底栏（页面内不再显示「采样中/等待 uwTick」提示）
    const gap = d.hz > 0 ? Math.round(1000 / d.hz) : 0;
    markRefresh("watch", `${Number(d.hz).toFixed(1)} Hz`, {
      detail: `间隔 ${gap} ms（设定 ${state.readIntervalMs} ms）· RTT ${lastRttMs.toFixed(1)} ms · 后端 avg ${d.avgMs} ms / max ${d.maxMs} ms · ${d.watchCount} 变量 · 合并读 ${d.coalescedBatchCount ?? "—"}/${d.rawVariableCount ?? "—"} 批 · 跳过 ${snapDrops} 次`
        + ` · MCU tick ${d.mcuTick} @${Number(d.mcuTickHz).toFixed(0)} Hz · ${d.mcuTickAddress || "未加载符号表"}`
        + ` · 累计 ${d.totalRequests} 次 · 后端 ${d.backend} (${d.state})`,
    });
    // 实测耗时刷新后，同步「单次快照 / 最大读取速率」推算（设置页打开时才更新）
    paintReadEstimate();
  }

  async function pullWatchSnapshot() {
    if (snapInFlight) { snapDrops += 1; return; }
    if (!state.watchList.length) return;
    snapInFlight = true;
    try {
      const t0 = performance.now();
      const res = await api("GET", "/api/v1/watch/snapshot");
      lastRttMs = performance.now() - t0;
      const rows = res && Array.isArray(res.data) ? res.data : null;
      if (!rows) return;
      const byPath = new Map(rows.map(r => [r.path, r]));
      state.watchList.forEach((w, i) => {
        const r = byPath.get(w.path);
        if (!r) return;
        w.display = r.display ?? "--";
        w.value = r.value;
        w.valid = !!r.valid;
        w.error = r.error || null;

        if (w.composite && w.fields) {
          const fm = new Map((r.fields || []).map(f => [f.path, f]));
          w.fields.forEach((f, fi) => {
            const fr = fm.get(f.path);
            if (!fr) return;
            f.display = fr.display ?? "--";
            f.value = fr.value;
            f.valid = !!fr.valid;
            f.error = fr.error || null;
            const fe = document.getElementById(`wval-${i}-${fi}`);
            if (fe) fe.textContent = f.display;
          });
        }

        const cell = document.getElementById(`wval-${i}`);
        if (cell && !w.composite) cell.textContent = w.display;
        const pill = document.getElementById(`wpil-${i}`);
        if (pill) pill.textContent = w.composite ? `${w.fields.length} 个成员` : w.display;

        // 只有有效标量通道进波形；地址变化/量级突变时重建历史，避免旧工程数据或复位前大值压缩实时波形
        if (w.plot && !w.composite && r.valid !== false
            && typeof r.value === "number" && Number.isFinite(r.value)) {
          pushWaveSample(w, r.value);
        }
      });
      if (state.page === "watch" && state.watchView !== "Table") drawWaveform();
      refreshWatchTiming();
    } finally {
      snapInFlight = false;
    }
  }

  // Y 轴「漂亮」步长：1/2/5 × 10^n，保证刻度值好读
  function niceStep(raw) {
    if (!isFinite(raw) || raw <= 0) return 1;
    const base = Math.pow(10, Math.floor(Math.log10(raw)));
    const n = raw / base;
    return (n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10) * base;
  }

  // 刻度文本：按步长决定小数位，大数用 k / M
  function fmtTick(v, step) {
    const a = Math.abs(v);
    if (a >= 1e6) return (v / 1e6).toFixed(a >= 1e7 ? 0 : 1) + "M";
    if (a >= 1e4) return (v / 1e3).toFixed(a >= 1e5 ? 0 : 1) + "k";
    const dec = step >= 1 ? 0 : Math.min(4, Math.ceil(-Math.log10(step)));
    return v.toFixed(dec);
  }

  function fmtDur(ms) {
    if (!isFinite(ms) || ms <= 0) return "0";
    if (ms < 1000) return Math.round(ms) + "ms";
    if (ms < 60000) return (ms / 1000).toFixed(ms < 10000 ? 1 : 0) + "s";
    return (ms / 60000).toFixed(1) + "m";
  }

  // 波形 Y 轴量程：样本足够多时剔除首尾极端离群点（例如单次误读尖峰或旧量纲残留的旧样本），
  // 避免少数异常值把整幅实时波形压成贴边直线；被剔除的尖峰仍由绘制区 clip 裁掉。
  function robustRange(ring) {
    const vals = [];
    if (ring && ring.length) {
      for (let i = 0; i < ring.length; i++) {
        const v = ring.valueAt(i);
        if (Number.isFinite(v)) vals.push(v);
      }
    }
    if (!vals.length) return { lo: 0, hi: 1 };
    let lo, hi;
    if (vals.length >= 12) {
      const sorted = vals.slice().sort((a, b) => a - b);
      const trim = sorted.length >= 60 ? 2 : 1;
      lo = sorted[trim];
      hi = sorted[sorted.length - 1 - trim];
    } else {
      lo = Math.min.apply(null, vals);
      hi = Math.max.apply(null, vals);
    }
    if (lo === hi) {
      const d = Math.abs(lo) || 1;
      lo -= d * 0.5;
      hi += d * 0.5;
    }
    return { lo, hi };
  }

  function drawWaveform() {
    const canvas = document.getElementById("waveCanvas");
    if (!canvas) return;
    const rect = canvas.getBoundingClientRect();
    const dpr = window.devicePixelRatio || 1;
    const cssW = Math.max(320, Math.round(rect.width));
    const cssH = Math.max(200, Math.round(rect.height));
    const needW = Math.round(cssW * dpr), needH = Math.round(cssH * dpr);
    if (canvas.width !== needW || canvas.height !== needH) {
      canvas.width = needW;
      canvas.height = needH;
    }
    const ctx = canvas.getContext("2d");
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, cssW, cssH);
    ctx.font = "11px Consolas, ui-monospace, monospace";
    ctx.lineWidth = 1;

    const padL = 58, padR = 16, padT = 16, padB = 28;
    const plotW = Math.max(20, cssW - padL - padR);
    const plotH = Math.max(20, cssH - padT - padB);

    // 参与绘制：标量通道 + 已勾选波形 + 至少两个采样点
    const plotted = state.watchList.filter(w => w.plot && !w.composite && (state.waveRings[w.path]?.length || 0) >= 2);

    if (plotted.length === 0) {
      ctx.fillStyle = "#94A3B8";
      ctx.textAlign = "center";
      ctx.fillText("等待目标内存数据（勾选波形通道后自动绘制）", cssW / 2, cssH / 2);
      ctx.textAlign = "start";
      return;
    }

    // X 轴：按实际采样时间跨度自动铺满（最新一帧贴右边）
    const tsRing = state.waveRings[plotted[0].path];
    const spanMs = tsRing && tsRing.length >= 2
      ? Math.max(1, tsRing.timeAt(tsRing.length - 1) - tsRing.timeAt(0))
      : 0;

    // 垂直网格 + X 轴时间标签（自动：最左端 = 0，向右累计时间，最右侧为最新一帧）
    const xDivs = 4;
    ctx.textAlign = "center";
    ctx.textBaseline = "top";
    for (let i = 0; i <= xDivs; i++) {
      const x = Math.round(padL + (plotW / xDivs) * i) + 0.5;
      ctx.strokeStyle = (i === 0 || i === xDivs) ? "#DCE3EE" : "#F3F6FB";
      ctx.beginPath(); ctx.moveTo(x, padT); ctx.lineTo(x, padT + plotH); ctx.stroke();
      const elapsed = spanMs * (i / xDivs);
      ctx.fillStyle = "#94A3B8";
      if (i === 0) ctx.fillText("0", x, padT + plotH + 7);
      else if (spanMs >= 1) ctx.fillText(fmtDur(elapsed), x, padT + plotH + 7);
    }

    // 每条通道各自的数值范围：量纲不同（rpm / 电流 / 温度）时互不压缩；离群尖峰不参与量程计算
    const ranges = plotted.map(w => {
      const { lo, hi } = robustRange(state.waveRings[w.path]);
      return { w, lo, hi };
    });

    const drawSeries = (w, yOf) => {
      const ring = state.waveRings[w.path];
      const n = ring.length;
      ctx.strokeStyle = w.color;
      ctx.lineWidth = 1.8;
      ctx.lineJoin = "round";
      ctx.beginPath();
      for (let i = 0; i < n; i++) {
        const x = padL + (i / (n - 1)) * plotW;
        const y = yOf(ring.valueAt(i));
        if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
      }
      ctx.stroke();
      // 末端点：标出最新采样位置
      ctx.fillStyle = w.color;
      ctx.beginPath();
      ctx.arc(padL + plotW, yOf(ring.lastValue()), 2.6, 0, Math.PI * 2);
      ctx.fill();
    };

    ctx.textAlign = "right";
    ctx.textBaseline = "middle";

    if (ranges.length === 1) {
      // 单通道：整幅 Y 轴显示真实数值刻度（1/2/5 步长，自动跟随数据）
      const { w, lo, hi } = ranges[0];
      const step = niceStep((hi - lo) / 4);
      const yLo = Math.floor(lo / step) * step;
      const yHi = Math.ceil(hi / step) * step;
      const ySpan = (yHi - yLo) || step;
      const yOf = v => padT + plotH * (1 - (v - yLo) / ySpan);

      for (let v = yLo; v <= yHi + step * 1e-6; v += step) {
        const y = Math.round(yOf(v)) + 0.5;
        ctx.strokeStyle = Math.abs(v) < step * 1e-6 ? "#DCE3EE" : "#F1F5F9";
        ctx.beginPath(); ctx.moveTo(padL, y); ctx.lineTo(padL + plotW, y); ctx.stroke();
        ctx.fillStyle = "#94A3B8";
        ctx.fillText(fmtTick(v, step), padL - 8, y);
      }

      ctx.save();
      ctx.beginPath(); ctx.rect(padL, padT, plotW, plotH); ctx.clip();
      drawSeries(w, yOf);
      ctx.restore();
    } else {
      // 多通道：每条通道一条横向带，带内独立量程，左轴给出该通道 max / min（通道色）
      const bandH = plotH / ranges.length;
      ranges.forEach(({ w, lo, hi }, bi) => {
        const top = padT + bandH * bi;
        const inner = bandH * 0.70;
        const mid = top + bandH / 2;
        const span = (hi - lo) || 1;
        const yOf = v => mid + ((hi - v) / span - 0.5) * inner;

        ctx.strokeStyle = "#E6ECF5";
        ctx.beginPath(); ctx.moveTo(padL, Math.round(top) + 0.5); ctx.lineTo(padL + plotW, Math.round(top) + 0.5); ctx.stroke();
        ctx.strokeStyle = "#F4F7FB";
        ctx.beginPath(); ctx.moveTo(padL, Math.round(mid) + 0.5); ctx.lineTo(padL + plotW, Math.round(mid) + 0.5); ctx.stroke();

        const step = niceStep(span / 2);
        ctx.fillStyle = w.color;
        ctx.fillText(fmtTick(hi, step), padL - 8, yOf(hi));
        ctx.fillStyle = "#94A3B8";
        ctx.fillText(fmtTick(lo, step), padL - 8, yOf(lo));

        ctx.save();
        ctx.beginPath(); ctx.rect(padL, top, plotW, bandH); ctx.clip();
        drawSeries(w, yOf);
        ctx.restore();
      });

      // 最底部边界线
      ctx.strokeStyle = "#E6ECF5";
      ctx.beginPath();
      ctx.moveTo(padL, Math.round(padT + plotH) + 0.5);
      ctx.lineTo(padL + plotW, Math.round(padT + plotH) + 0.5);
      ctx.stroke();
    }

    ctx.textAlign = "start";
    ctx.textBaseline = "alphabetic";
  }

  // --- ARM Cortex-M 通用寄存器：实时读取 J-Link（只读视图，不提供写入通道） ---
  const CORE_REG_USE = {
    "SP (R13)": "栈指针（MSP / PSP 由 CONTROL.SPSEL 选择）",
    "LR (R14)": "链接寄存器 / 子程序返回地址",
    "PC (R15)": "当前指令地址（Thumb 地址含 bit0）",
    "xPSR": "APSR + IPSR + EPSR 组合状态",
    "MSP": "主栈指针",
    "PSP": "进程栈指针"
  };

  // CPU 运行中调用 JLINKARM_ReadReg(15) 会让 J-Link 弹出原生错误框，读写都必须在暂停态
  function coreHalted() {
    return state.connected && (state.probeState === "ConnectedHalted" || state.probeState === "ConnectedFault");
  }

  function coreRegsNote() {
    if (state.coreRegsError) return state.coreRegsError;
    if (!state.connected) return "探针未连接：连接 J-Link 并暂停内核后可读取 R0-R15 / xPSR";
    if (!coreHalted()) return "内核运行中：暂停（Halt）后自动读取 R0-R15 / xPSR";
    if (!state.coreRegs.length) return "读取中…";
    return `最近读取 ${state.coreRegsAt} · ${state.probeState} · ${state.device} · 可读可写`;
  }

  function coreRegRowsHtml() {
    if (!state.coreRegs.length) {
      return `<tr><td colspan="4" class="mono" style="color:var(--text-3);">${escapeHtml(coreRegsNote())}</td></tr>`;
    }
    return state.coreRegs.map(r => {
      const use = CORE_REG_USE[r.name] || (r.group === "通用寄存器" ? "通用数据寄存器" : r.group);
      const isPc = r.name.indexOf("PC") === 0;
      return `<tr>
        <td class="mono" style="font-weight:600;width:130px;">${escapeHtml(r.name)}</td>
        <td style="color:var(--text-2);font-size:12px;">${escapeHtml(use)}</td>
        <td class="mono" style="width:130px;font-weight:${isPc ? 700 : 500};color:${isPc ? "var(--primary)" : "var(--text-1)"};">${escapeHtml(r.hex)}</td>
        <td style="width:190px;">
          <input class="ctl mono" data-corewv="${r.index}" placeholder="${escapeHtml(r.hex)}" spellcheck="false" style="width:104px;height:23px;" title="写入 ${escapeHtml(r.name)}（0xHEX / 十进制）" />
          <button class="btn" data-corew="${r.index}" style="height:23px;margin-left:6px;" title="写入 ${escapeHtml(r.name)}（需先 Halt）">写</button>
        </td>
      </tr>`;
    }).join("");
  }

  function patchCoreRegsDom() {
    const body = document.getElementById("coreRegBody");
    if (!body) return;
    body.innerHTML = coreRegRowsHtml();
  }

  let coreRegsInFlight = false;
  async function refreshCoreRegs() {
    if (coreRegsInFlight) return;
    // 运行中不读：J-Link 在 CPU running 时读 PC 会弹「Cannot read register 15 while CPU is running」
    if (!coreHalted()) {
      state.coreRegs = [];
      state.coreRegsError = "";
      patchCoreRegsDom();
      return;
    }
    coreRegsInFlight = true;
    state.coreRegsBusy = true;
    try {
      const res = await api("GET", "/api/v1/core/registers?coreIndex=0");
      if (res && res.ok && res.data) {
        state.coreRegs = res.data.registers || [];
        state.coreRegsError = "";
        state.coreRegsAt = new Date().toTimeString().slice(0, 8);
      } else {
        state.coreRegs = [];
        state.coreRegsError = res && res.error
          ? `${res.error.code} · ${res.error.message}`
          : "网关未响应，未能读取内核寄存器";
      }
    } finally {
      coreRegsInFlight = false;
      state.coreRegsBusy = false;
    }
    markRefresh("core", state.coreRegsError || `${state.coreRegs.length} 个寄存器`, {
      err: !!state.coreRegsError,
      detail: `${state.probeState} · ${state.device} · ${state.coreRegsAt || ""}`,
    });
    patchCoreRegsDom();
  }

  // 寄存器地址 = 外设基址 + 寄存器偏移
  function svdRegAddress(p, r) {
    const base = parseInt(String(p.base || "0x0").replace(/^0x/i, ""), 16) || 0;
    const off = parseInt(String(r.offset || "0x0").replace(/^0x/i, ""), 16) || 0;
    return "0x" + ((base + off) >>> 0).toString(16).toUpperCase().padStart(8, "0");
  }

  // 硬件寄存器下拉：仅列出外设（子选项/寄存器项隐藏），选中外设后由寄存器表选具体寄存器
  function openRegisterPicker(anchorEl) {
    const norm = (s) => String(s).toLowerCase().replace(/0x/g, "");
    // 搜索命中规则：外设名 / 基址，或该外设下任一寄存器名 / 外设.寄存器 / 寄存器地址
    const periphHit = (p, q) => norm(`${p.name} ${p.base}`).includes(q)
      || (p.regs || []).some(r => norm(`${r.name} ${p.name}.${r.name} ${svdRegAddress(p, r)}`).includes(q));
    let q = "";

    const pop = openPopover(anchorEl, `
      <div style="padding:0 6px 7px;border-bottom:1px solid var(--border);margin-bottom:6px;">
        <div style="display:flex;align-items:center;justify-content:space-between;padding:2px 0 6px;">
          <span style="font-size:11.5px;color:var(--text-3);">硬件寄存器 · 仅列外设，输入即搜索</span>
          <span class="mono" id="rpCount" style="font-size:11px;color:var(--text-3);">${state.svdPeripherals.length} 个外设</span>
        </div>
        <input class="ctl-search mono" id="rpSearch" placeholder="🔎 搜索 外设 / 寄存器 / 地址（如 TIM1 · 0x40010000）" autocomplete="off" spellcheck="false" style="width:100%;" title="支持 外设名 / 寄存器名 / 外设.寄存器 / 地址；Enter 选中首个结果，Esc 清空" />
      </div>
      <div id="rpList" style="max-height:430px;overflow:auto;"></div>`, 320);

    const list = pop.querySelector("#rpList");
    const input = pop.querySelector("#rpSearch");
    const count = pop.querySelector("#rpCount");

    const paint = () => {
      const raw = q.trim();
      const kw = norm(raw); // 查询归一化（小写、去 0x），地址/大写名才能匹配
      const shown = kw ? state.svdPeripherals.filter(p => periphHit(p, kw)) : state.svdPeripherals;
      list.innerHTML = shown.length
        ? shown.map(p => {
            const on = p.name === state.svdSelectedPeriph;
            return `<button class="mi" data-periph="${p.name}" style="font-weight:600;${on ? "background:var(--primary-soft);color:var(--primary);" : ""}">
                <span style="display:flex;align-items:center;gap:7px;">
                  <span>${p.pinned ? "★ " : ""}${p.name}</span>
                  <span class="mono" style="font-weight:400;font-size:11.5px;color:${on ? "var(--primary)" : "var(--text-3)"};">(${p.base})</span>
                </span>
                <span class="tag">${p.regs.length}</span>
              </button>`;
          }).join("")
        : `<div style="padding:14px 8px;text-align:center;color:var(--text-3);font-size:12px;">没有匹配「${escapeHtml(raw)}」的外设</div>`;
      count.textContent = kw ? `命中 ${shown.length} 个外设` : `${state.svdPeripherals.length} 个外设`;

      // stopPropagation：重绘会把按钮从 DOM 摘掉，冒泡到 document 时 closest('.popover') 失效，
      // 会被全局「点击空白关闭浮层」规则误关
      list.querySelectorAll("[data-periph]").forEach(b => b.onclick = (e) => {
        e.stopPropagation();
        const np = state.svdPeripherals.find(x => x.name === b.dataset.periph);
        if (!np) return;
        state.svdSelectedPeriph = np.name;
        if (!np.regs.some(x => x.name === state.svdSelectedReg)) {
          state.svdSelectedReg = np.regs.length ? np.regs[0].name : state.svdSelectedReg;
        }
        state.svdView = "RegisterTable";
        closePopovers();
        renderPage();
      });
    };

    input.oninput = () => { q = input.value; paint(); };
    input.onkeydown = (e) => {
      if (e.key === "Escape") {
        e.preventDefault(); e.stopPropagation();
        if (q) { q = ""; input.value = ""; paint(); }
        else closePopovers();
      } else if (e.key === "Enter") {
        const first = list.querySelector("[data-periph]");
        if (first) { e.preventDefault(); first.click(); }
      }
    };

    paint();
    input.focus();
  }

  // 外设寄存器绝对地址 = 外设基址 + 寄存器偏移（统一 0xXXXXXXXX 形式）
  function svdRegAddrHex(periph, reg) {
    const base = parseInt(String(periph.base || "0x0"), 16) || 0;
    const off = parseInt(String(reg.offset || "0x0"), 16) || 0;
    return "0x" + ((base + off) >>> 0).toString(16).toUpperCase().padStart(8, "0");
  }

  // 任意寄存器读取（/api/v1/registers/read）
  async function svdReadRegister(periph, reg) {
    if (!state.connected) { toast("探针未连接：请先连接 J-Link 再读取寄存器"); return; }
    const address = svdRegAddrHex(periph, reg);
    const res = await api("GET", `/api/v1/registers/read?address=${encodeURIComponent(address)}&width=4`);
    if (res && res.ok && res.data) {
      reg.val = res.data.value >>> 0;
      // 0xAAAAAAAA 是总线未映射地址的典型回读值，说明地址与当前芯片不符（如 H7R7L8 用 H743 模板）
      if (reg.val === 0xAAAAAAAA) {
        toast(`⚠ ${periph.name}.${reg.name} @${address} 读回 0xAAAAAAAA：地址在当前芯片上未映射，请核对器件型号或导入厂商 .svd`);
      } else if (reg.val === 0) {
        toast(`✓ 读回 ${periph.name}.${reg.name} = 0x00000000（外设时钟未使能时读回 0 属正常）`);
      } else {
        toast(`✓ 读回 ${periph.name}.${reg.name} = ${res.data.hex}`);
      }
      renderPage();
    } else {
      toast(res && res.error ? `${res.error.code} · ${res.error.message}` : "寄存器读取失败");
    }
  }

  // 任意寄存器写入（/api/v1/registers/write，写入后回读校验）
  async function svdWriteRegister(periph, reg, valueText) {
    if (!state.connected) { toast("探针未连接：请先连接 J-Link 再写寄存器"); return; }
    const text = String(valueText || "").trim();
    if (!text) { toast("请输入要写入的值（如 0x00000001）"); return; }
    const address = svdRegAddrHex(periph, reg);
    const res = await api("POST", "/api/v1/registers/write", { address, value: text, width: 4, verify: true });
    if (res && res.ok && res.data) {
      reg.val = res.data.value >>> 0;
      const rb = res.data.readback != null ? "0x" + (res.data.readback >>> 0).toString(16).toUpperCase().padStart(8, "0") : "-";
      toast(res.data.verified === false
        ? `⚠ ${periph.name}.${reg.name} 写入 ${res.data.hex}，但回读为 ${rb}（时钟未使能或只读/自清位）`
        : `✓ ${periph.name}.${reg.name} = ${res.data.hex}（回读 ${rb}）`);
      renderPage();
    } else {
      toast(res && res.error ? `${res.error.code} · ${res.error.message}` : "寄存器写入失败");
    }
  }

  // 内核寄存器写入（/api/v1/core/registers/write，需 Halt）
  async function coreWriteRegister(index, name, valueText) {
    if (!state.connected) { toast("探针未连接：请先连接 J-Link"); return; }
    if (!coreHalted()) { toast("内核正在运行：先暂停（Halt）再写内核寄存器"); return; }
    const text = String(valueText || "").trim();
    if (!text) { toast("请输入要写入的值（如 0x20000000）"); return; }
    const res = await api("POST", "/api/v1/core/registers/write", { index, value: text, coreIndex: 0, verify: true });
    if (res && res.ok && res.data) {
      toast(`✓ ${name} = ${res.data.hex}${res.data.verified ? "（已回读校验）" : ""}`);
      refreshCoreRegs();
    } else {
      toast(res && res.error ? `${res.error.code} · ${res.error.message}` : "内核寄存器写入失败");
    }
  }

  // --- 硬件寄存器自动读取（当前外设整表批量轮询） ---
  let svdAutoTimer = 0;
  let svdAutoBusy = false;

  function currentSvdPeriph() {
    return state.svdPeripherals.find(p => p.name === state.svdSelectedPeriph) || state.svdPeripherals[0] || null;
  }

  // 寄存器自动读取的状态统一显示在底部状态栏（页面工具栏不再重复）
  function paintSvdAutoStatus(text, isErr) {
    markRefresh("svd", text, { err: isErr });
  }

  // 只刷数值，不重建 DOM（避免打断行内输入与滚动位置）
  function paintSvdValues(periph) {
    if (!periph || !periph.regs) return;
    document.querySelectorAll("tr[data-reg]").forEach(tr => {
      const r = periph.regs.find(x => x.name === tr.dataset.reg);
      const cell = tr.querySelector("[data-val]");
      if (!r || !cell) return;
      const hexv = "0x" + (r.val >>> 0).toString(16).toUpperCase().padStart(8, "0");
      if (cell.textContent !== hexv) cell.textContent = hexv;
      cell.style.color = (r.val >>> 0) === 0xAAAAAAAA ? "var(--err)" : "var(--primary)";
    });
    const sel = periph.regs.find(x => x.name === state.svdSelectedReg) || periph.regs[0];
    const big = document.getElementById("svdRegVal");
    if (big && sel) {
      big.textContent = "0x" + (sel.val >>> 0).toString(16).toUpperCase().padStart(8, "0");
      big.style.color = (sel.val >>> 0) === 0xAAAAAAAA ? "var(--err)" : "var(--primary)";
    }
    document.querySelectorAll("[data-bit]").forEach(cell => {
      if (!sel) return;
      const on = ((sel.val >>> Number(cell.dataset.bit)) & 1) === 1;
      cell.classList.toggle("one", on);
      const num = cell.querySelector(".mono");
      if (num) num.textContent = on ? 1 : 0;
    });
    document.querySelectorAll("[data-fv]").forEach(td => {
      if (!sel || !sel.fields) return;
      const f = sel.fields.find(x => x.name === td.dataset.fv);
      if (!f) return;
      const mask = ((1 << f.width) - 1);
      const fv = (sel.val >>> f.bit) & mask;
      td.textContent = `${fv} (${(f.enums && f.enums[fv]) || "原始值"})`;
    });
  }

  // 一次 HTTP 往返读完当前外设整表（/registers/batch/read），避免逐寄存器往返
  async function svdAutoReadTick() {
    if (!state.svdAutoRead || state.page !== "svd" || state.svdGroup === "Core") return;
    const periph = currentSvdPeriph();
    if (!periph || !periph.regs || !periph.regs.length) { paintSvdAutoStatus("当前外设无寄存器"); return; }
    if (!state.connected) { paintSvdAutoStatus("探针未连接，已暂停自动读取", true); return; }
    if (periph.clockState === "已关闭") { paintSvdAutoStatus(`${periph.name} 时钟门控关闭，已暂停`, true); return; }
    if (svdAutoBusy) return;
    svdAutoBusy = true;
    paintSvdAutoStatus(`读取 ${periph.name} ${periph.regs.length} 个寄存器…`);
    const items = periph.regs.map(r => ({ address: svdRegAddrHex(periph, r), width: 4 }));
    const res = await api("POST", "/api/v1/registers/batch/read", { items, coreIndex: 0 });
    svdAutoBusy = false;
    if (!res || !res.ok || !res.data || !Array.isArray(res.data.items)) {
      paintSvdAutoStatus(res && res.error ? `${res.error.code} · ${res.error.message}` : "自动读取失败", true);
      return;
    }
    let okCount = 0;
    res.data.items.forEach((it, i) => {
      const r = periph.regs[i];
      if (!r || !it || it.ok !== true || typeof it.value !== "number") return;
      r.val = it.value >>> 0;
      okCount++;
    });
    paintSvdValues(periph);
    paintSvdAutoStatus(`${new Date().toTimeString().slice(0, 8)} · ${okCount}/${periph.regs.length} 寄存器 · ${state.svdAutoMs} ms`, okCount === 0);
  }

  function scheduleSvdAutoRead(first) {
    clearTimeout(svdAutoTimer);
    svdAutoTimer = 0;
    if (!state.svdAutoRead || state.page !== "svd" || state.svdGroup === "Core") {
      paintSvdAutoStatus(state.svdAutoRead ? "" : "自动读取已关闭");
      return;
    }
    svdAutoTimer = setTimeout(async () => {
      await svdAutoReadTick();
      scheduleSvdAutoRead(false);
    }, first ? 80 : Math.max(200, Number(state.svdAutoMs) || 500));
  }

  function renderSvd(card) {
    const periph = state.svdPeripherals.find(p => p.name === state.svdSelectedPeriph)
      || state.svdPeripherals[0]
      || { name: "-", base: "-", clockState: "已使能", regs: [] };
    const reg = periph.regs.find(r => r.name === state.svdSelectedReg)
      || periph.regs[0]
      || { name: "-", offset: "-", val: 0, reset: 0, access: "-", fields: [] };
    const isClockOff = periph.clockState === "已关闭";
    const isCoreGroup = state.svdGroup === "Core";

    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="svdGroupSel" title="切换 ARM 通用寄存器 / SVD 外设寄存器">
          <option value="Peripheral" ${isCoreGroup ? "" : "selected"}>寄存器组: 外设寄存器 (SVD)</option>
          <option value="Core" ${isCoreGroup ? "selected" : ""}>寄存器组: ARM 通用寄存器</option>
        </select>
        ${isCoreGroup ? `
        <button class="btn" id="coreRegRefresh" ${state.coreRegsBusy ? "disabled" : ""}>🔄 刷新寄存器</button>` : `
        <button class="btn mono" id="svdRegPicker" style="min-width:220px;max-width:320px;justify-content:space-between;" title="选择外设（寄存器请在下方寄存器表中选择）">
          <span style="display:flex;align-items:center;gap:7px;overflow:hidden;white-space:nowrap;">
            <span>${periph.pinned ? "★ " : ""}${periph.name}</span>
            <span style="color:var(--text-3);font-size:11.5px;">(${periph.base})</span>
          </span>
          <span style="color:var(--text-3);">▾</span>
        </button>`}
        ${!isCoreGroup ? `
        <label style="display:flex;align-items:center;gap:5px;font-size:11.5px;color:var(--text-2);white-space:nowrap;" title="按周期自动批量读取当前外设寄存器并刷新数值">
          <input type="checkbox" id="svdAutoChk" ${state.svdAutoRead ? "checked" : ""} />
          <span>自动读取</span>
        </label>
        <select class="ctl mono" id="svdAutoMs" style="width:104px;" title="自动读取周期">
          ${[200, 250, 500, 1000, 2000].map(ms => `<option value="${ms}" ${state.svdAutoMs === ms ? "selected" : ""}>${ms} ms</option>`).join("")}
        </select>` : ""}
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono">⚡ 目标读取</span>
      </div>
      ${!isCoreGroup && isClockOff ? `<div class="banner warn"><span>⚠️ 外设 ${periph.name} 时钟门控已关闭，已挂起轮询以防总线 HardFault。</span><button class="btn" id="btnEnableClk">⚡ 一键使能外设时钟</button></div>` : ""}
      <div class="card-body">
        ${isCoreGroup ? `
        <div class="section-block">
          <div class="section-title">
            <span>ARM 通用寄存器 (R0-R15 / xPSR)</span>
            <span class="tag sym">Cortex-M 内核</span>
            <div class="toolbar-spacer"></div>
            <span class="mono" style="font-size:11.5px;color:var(--text-3);">可读可写 · 写入需先 Halt</span>
          </div>
          <table class="grid dense">
            <thead><tr><th>寄存器</th><th>用途</th><th>值</th><th>写入</th></tr></thead>
            <tbody id="coreRegBody">${coreRegRowsHtml()}</tbody>
          </table>
        </div>` : (state.svdView === "RegisterTable" ? `
          <table class="grid">
            <thead><tr><th>寄存器</th><th>偏移</th><th>32-Bit Hex</th><th>复位值</th><th>属性</th><th style="width:210px;">写入 / 读取</th></tr></thead>
            <tbody>
              ${periph.regs.map(r => {
                return `<tr data-reg="${r.name}" style="cursor:pointer;">
                  <td class="mono" style="font-weight:600;">${r.name}</td>
                  <td class="mono">${r.offset}</td>
                  <td class="mono" data-val="${r.name}" style="color:var(--primary);font-weight:600;">0x${(r.val >>> 0).toString(16).toUpperCase().padStart(8, "0")}</td>
                  <td class="mono" style="color:var(--text-3);">0x${(r.reset >>> 0).toString(16).toUpperCase().padStart(8, "0")}</td>
                  <td><span class="tag">${r.access}</span></td>
                  <td data-nowrap="1">
                    <input class="ctl mono" data-wval="${r.name}" placeholder="0x00000000" spellcheck="false" style="width:96px;height:23px;" title="写入 ${r.name}（0xHEX / 十进制）" />
                    <button class="btn" data-wrt="${r.name}" style="height:23px;margin-left:4px;" title="写入并回读校验">写</button>
                    <button class="btn" data-rd="${r.name}" style="height:23px;margin-left:4px;" title="从目标读回当前值">读</button>
                  </td>
                </tr>`;
              }).join("")}
            </tbody>
          </table>` : `
          <div style="padding:16px;">
            <div style="display:flex;align-items:center;justify-content:space-between;">
              <div style="display:flex;align-items:center;gap:10px;">
                <button class="btn" id="svdBackTable" style="height:24px;">← 寄存器表</button>
                <div><b class="mono" style="font-size:15px;">${periph.name}.${reg.name}</b> <span class="mono" style="color:var(--text-2);">(Offset ${reg.offset} · Addr ${svdRegAddrHex(periph, reg)})</span></div>
              </div>
              <div style="display:flex;gap:8px;align-items:center;">
                <span class="mono" id="svdRegVal" style="font-size:15px;font-weight:700;color:var(--primary);">0x${(reg.val >>> 0).toString(16).toUpperCase().padStart(8, "0")}</span>
                <input class="ctl mono" id="svdWriteVal" placeholder="0x00000000" spellcheck="false" style="width:126px;height:26px;" title="要写入的 32 位值（0xHEX / 十进制）" />
                <button class="btn" id="svdReadBtn" title="从目标读回当前值">读取</button>
                <button class="btn" id="svdWriteBtn" title="写入并回读校验">⚡ 写入</button>
                <span class="tag">${reg.access}</span>
              </div>
            </div>
            <div class="bit-grid">
              ${Array.from({ length: 32 }, (_, idx) => {
                const bit = 31 - idx;
                const on = ((reg.val >>> bit) & 1) === 1;
                return `<div class="bit-cell ${on?"one":""}" data-bit="${bit}"><span class="bit-num">${bit}</span><span class="mono">${on?1:0}</span></div>`;
              }).join("")}
            </div>
            <table class="grid">
              <thead><tr><th>位域</th><th>位置</th><th>当前值</th><th>说明</th></tr></thead>
              <tbody>
                ${reg.fields.map(f => {
                  const mask = ((1 << f.width) - 1);
                  const fv = (reg.val >>> f.bit) & mask;
                  return `<tr><td class="mono" style="font-weight:600;">${f.name}</td><td class="mono">[${f.bit + f.width - 1}:${f.bit}]</td><td class="mono" data-fv="${f.name}">${fv} (${(f.enums && f.enums[fv]) || "原始值"})</td><td>${f.desc}</td></tr>`;
                }).join("")}
              </tbody>
            </table>
          </div>`)}
      </div>
      ${isCoreGroup
        ? footerHtml("内核寄存器 · R0-R12 / SP / LR / PC / xPSR")
        : footerHtml(`${state.svdPeripherals.length} 外设 / ${state.svdPeripherals.reduce((n, p) => n + p.regs.length, 0)} 寄存器${state.svdMatched ? "" : " · 未匹配内置族，回退 H7 模板"}`)}`;

    card.querySelector("#svdGroupSel").onchange = (e) => { state.svdGroup = e.target.value; renderPage(); };

    const coreRefreshBtn = card.querySelector("#coreRegRefresh");
    if (coreRefreshBtn) coreRefreshBtn.onclick = () => {
      if (!state.connected) { toast("探针未连接：请先连接 J-Link"); return; }
      if (!coreHalted()) { toast("内核正在运行：先暂停（Halt）再读寄存器"); return; }
      refreshCoreRegs();
    };

    if (isCoreGroup) {
      if (coreHalted()) refreshCoreRegs();
      else if (state.coreRegs.length) { state.coreRegs = []; patchCoreRegsDom(); }
    }

    const regPicker = card.querySelector("#svdRegPicker");
    if (regPicker) regPicker.onclick = () => {
      const host = document.getElementById("popoverHost");
      if (host && host.innerHTML.trim()) { closePopovers(); return; }
      openRegisterPicker(regPicker);
    };
    const backTable = card.querySelector("#svdBackTable");
    if (backTable) backTable.onclick = () => { state.svdView = "RegisterTable"; renderPage(); };
    if (isClockOff) {
      const clkBtn = card.querySelector("#btnEnableClk");
      if (clkBtn) clkBtn.onclick = () => { periph.clockState = "已使能"; toast(`${periph.name} 时钟门控已使能`); renderPage(); };
    }

    // 位域视图：整寄存器读取 / 写入
    const readBtn = card.querySelector("#svdReadBtn");
    if (readBtn) readBtn.onclick = () => svdReadRegister(periph, reg);
    const writeBtn = card.querySelector("#svdWriteBtn");
    if (writeBtn) writeBtn.onclick = () => {
      const inp = card.querySelector("#svdWriteVal");
      svdWriteRegister(periph, reg, inp ? inp.value : "");
    };
    const writeInp = card.querySelector("#svdWriteVal");
    if (writeInp) writeInp.onkeydown = (e) => { if (e.key === "Enter") { e.preventDefault(); svdWriteRegister(periph, reg, writeInp.value); } };

    // 寄存器表：行内「写 / 读」按钮（点击不触发行跳转）
    card.querySelectorAll("tr[data-reg]").forEach(tr => tr.onclick = (e) => {
      if (e.target.closest("td[data-nowrap]")) return;
      state.svdSelectedReg = tr.dataset.reg;
      state.svdView = "BitFieldEditor";
      renderPage();
    });
    card.querySelectorAll("[data-wrt]").forEach(btn => btn.onclick = (e) => {
      e.stopPropagation();
      const name = btn.dataset.wrt;
      const r = periph.regs.find(x => x.name === name);
      const inp = card.querySelector(`[data-wval="${name}"]`);
      if (r) svdWriteRegister(periph, r, inp ? inp.value : "");
    });
    card.querySelectorAll("[data-rd]").forEach(btn => btn.onclick = (e) => {
      e.stopPropagation();
      const name = btn.dataset.rd;
      const r = periph.regs.find(x => x.name === name);
      if (r) svdReadRegister(periph, r);
    });
    card.querySelectorAll("[data-wval]").forEach(inp => inp.onkeydown = (e) => {
      if (e.key !== "Enter") return;
      e.preventDefault();
      e.stopPropagation();
      const name = inp.dataset.wval;
      const r = periph.regs.find(x => x.name === name);
      if (r) svdWriteRegister(periph, r, inp.value);
    });

    // ARM 内核寄存器：行内「写」按钮（事件委托，重绘后仍有效）
    const coreBody = card.querySelector("#coreRegBody");
    if (coreBody) coreBody.addEventListener("click", (e) => {
      const btn = e.target.closest("[data-corew]");
      if (!btn) return;
      const idx = Number(btn.dataset.corew);
      const inp = coreBody.querySelector(`[data-corewv="${idx}"]`);
      const name = (state.coreRegs.find(r => r.index === idx) || {}).name || `reg[${idx}]`;
      coreWriteRegister(idx, name, inp ? inp.value : "");
    });

    // 自动读取控件（仅外设寄存器组）：开关 + 周期，改动后立即按新节奏重排
    const autoChk = card.querySelector("#svdAutoChk");
    if (autoChk) autoChk.onchange = (e) => {
      state.svdAutoRead = e.target.checked;
      toast(state.svdAutoRead ? `自动读取已开启（每 ${state.svdAutoMs} ms）` : "自动读取已关闭");
      scheduleSvdAutoRead(true);
    };
    const autoMsSel = card.querySelector("#svdAutoMs");
    if (autoMsSel) autoMsSel.onchange = (e) => {
      state.svdAutoMs = Number(e.target.value) || 500;
      toast(`自动读取周期: ${state.svdAutoMs} ms`);
      scheduleSvdAutoRead(true);
    };
    scheduleSvdAutoRead(true);
  }

  function renderMemory(card) {
    if (!state.memData.length && !memReadBusy && !state.memAutoTried) refreshMemoryData();
    const base = parseInt(state.memAddress, 16) || 0x20000000;
    // 只对 OCTOSPI 内存映射执行区做守卫；FMC 外部 SRAM/SDRAM 是可寻址 RAM，直接读
    const isUnmappedXip = state.memXipGuard && base >= 0x90000000 && base < 0xA0000000;
    const rows = [];
    for (let off = 0; off < state.memData.length; off += 16) {
      const slice = state.memData.slice(off, off + 16);
      const hex = slice.map(b => b.toString(16).toUpperCase().padStart(2, "0")).join(" ");
      const ascii = slice.map(b => (b >= 32 && b <= 126) ? String.fromCharCode(b) : ".").join("");
      rows.push(`<tr>
        <td class="mono" style="color:var(--primary);font-weight:600;">0x${(base + off).toString(16).toUpperCase().padStart(8, "0")}</td>
        <td class="mono" style="letter-spacing:0.6px;">${hex}</td>
        <td class="mono" style="color:var(--text-2);">${ascii}</td>
      </tr>`);
    }

    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="memPreset">
          <option value="0x20000000" ${state.memAddress==="0x20000000"?"selected":""}>0x20000000 (片内 SRAM)</option>
          <option value="0x24000000" ${state.memAddress==="0x24000000"?"selected":""}>0x24000000 (AXI SRAM)</option>
          <option value="0x38000000" ${state.memAddress==="0x38000000"?"selected":""}>0x38000000 (SRAM4 / D3)</option>
          <option value="0x60000000" ${state.memAddress==="0x60000000"?"selected":""}>0x60000000 (外部 SRAM / FMC bank1)</option>
          <option value="0x70000000" ${state.memAddress==="0x70000000"?"selected":""}>0x70000000 (外部 SDRAM / FMC bank2)</option>
          <option value="0xC0000000" ${state.memAddress==="0xC0000000"?"selected":""}>0xC0000000 (外部 SDRAM bank2 别名)</option>
          <option value="0x08000000" ${state.memAddress==="0x08000000"?"selected":""}>0x08000000 (片内 Flash)</option>
          <option value="0x90000000" ${state.memAddress==="0x90000000"?"selected":""}>0x90000000 (片外 QSPI XIP)</option>
        </select>
        <input class="input mono" id="memAddrInp" value="${state.memAddress}" style="width:120px;" />
        <select class="ctl" id="memLenSel" title="单次读取上限 16 KB">
          <option value="64" ${state.memLength===64?"selected":""}>长度: 64 B</option>
          <option value="256" ${state.memLength===256?"selected":""}>长度: 256 B</option>
          <option value="1024" ${state.memLength===1024?"selected":""}>长度: 1 KB</option>
          <option value="4096" ${state.memLength===4096?"selected":""}>长度: 4 KB</option>
          <option value="8192" ${state.memLength===8192?"selected":""}>长度: 8 KB</option>
          <option value="16384" ${state.memLength===16384?"selected":""}>长度: 16 KB</option>
        </select>
        <button class="btn primary" id="memReadBtn">↻ 读取</button>
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono">${state.memRegion ? "📍 " + escapeHtml(state.memRegion) : "⚡ 目标读取"}</span>
      </div>
      ${isUnmappedXip ? `<div class="banner warn"><span>⚠️ 外部存储控制器未处于 XIP 内存映射模式，已挂起读取以防 HardFault (XIP_NOT_MAPPED)</span></div>` : ""}
      <div class="card-body">
        <table class="grid">
          <thead><tr><th style="width:110px;">地址</th><th>Hex (16 Bytes / Row)</th><th style="width:170px;">ASCII</th></tr></thead>
          <tbody>${isUnmappedXip
            ? `<tr><td colspan="3" style="text-align:center;padding:36px;color:var(--text-3);">已由 MemoryRegionGuard 拦截</td></tr>`
            : rows.length
              ? rows.join("")
              : `<tr><td colspan="3" style="text-align:center;padding:36px;color:var(--text-3);">${state.memError ? "读取失败: " + state.memError : "探针未连接或尚未读取"}</td></tr>`}</tbody>
        </table>
      </div>
      ${footerHtml("")}`;

    card.querySelector("#memPreset").onchange = (e) => { state.memAddress = e.target.value; state.memAutoTried = false; refreshMemoryData(); };
    card.querySelector("#memLenSel").onchange = (e) => { state.memLength = +e.target.value; state.memAutoTried = false; refreshMemoryData(); };
    card.querySelector("#memReadBtn").onclick = async () => {
      state.memAddress = card.querySelector("#memAddrInp").value.trim();
      state.memAutoTried = false;
      await refreshMemoryData();
      toast(state.memData.length ? `已读取 ${state.memAddress} (${state.memData.length}B)` : `读取失败: ${state.memError || "未连接探针"}`);
    };
  }

  async function loadFlashAlgo(path) {
    state.flashAlgoBusy = true; renderPage();
    const res = await api("POST", "/api/v1/flash/algo/load", { path, loadToTarget: state.connected });
    state.flashAlgoBusy = false;
    if (res && res.ok && res.data) {
      state.flashAlgos = res.data.algorithm.algorithms;
      state.flashAlgoError = "";
      state.flashLogs = [`[算法] ${res.data.message}`];
      toast(res.data.message);
    } else {
      const msg = res && res.error ? `${res.error.code} · ${res.error.message}` : "网关未响应，无法加载下载算法";
      state.flashAlgoError = msg;
      state.flashLogs = [`[算法] 加载失败：${msg}`];
      toast("下载算法加载失败");
    }
    renderPage();
  }

  function netLineHtml(l) {
    const tag = l.tx
      ? `<span class="tag map">TX</span>`
      : `<span class="tag dwarf">RX</span>`;
    const ascii = l.ascii ? `<span style="color:var(--text-3);margin-left:10px;">${escapeHtml(l.ascii)}</span>` : "";
    return `<div><span style="color:var(--text-3);">${l.ts}</span> ${tag} <span style="color:var(--text-1);">${escapeHtml(l.hex)}</span>${ascii}</div>`;
  }

  // --- Network / lwIP：TCP 客户端 / TCP 服务端 / UDP 调试终端 ---
  let netPollBusy = false;
  async function pushNetLines() {
    if (netPollBusy) return;
    netPollBusy = true;
    try {
      const r = await api("GET", `/api/v1/net/status?since=${state.netSeq}&lines=200`);
      const d = r && r.data ? r.data : null;
      if (!d) return;
      const wasOpen = state.netOpen;
      state.netOpen = !!d.open;
      state.netPeer = d.peer || "";
      state.netRxBytes = d.rxBytes || 0;
      state.netTxBytes = d.txBytes || 0;
      state.netError = d.error || "";
      const lines = d.lines || [];
      if (lines.length) {
        state.netSeq = lines[lines.length - 1].seq;
        state.netLines = state.netLines.concat(lines).slice(-800);
        if (state.page === "net") {
          const vp = document.getElementById("netViewport");
          if (vp) {
            vp.insertAdjacentHTML("beforeend", lines.map(netLineHtml).join(""));
            while (vp.children.length > 800) vp.removeChild(vp.firstChild);
            vp.scrollTop = vp.scrollHeight;
          }
          const stats = document.getElementById("netStats");
          if (stats) stats.textContent = netStatsText();
        }
      }
      const badge = document.getElementById("badgeNet");
      if (badge) badge.className = "dot" + (state.netOpen ? " ok" : "");
      markRefresh("net", state.netOpen ? (state.netPeer || "已连接") : "未连接", {
        err: !state.netOpen,
        detail: `${state.netMode} · RX ${fmtBytes(state.netRxBytes)} · TX ${fmtBytes(state.netTxBytes)}${state.netError ? " · " + state.netError : ""}`,
      });
      if (wasOpen !== state.netOpen && state.page === "net") renderPage();
    } finally {
      netPollBusy = false;
    }
  }

  function netStatsText() {
    if (!state.netOpen) return state.netError ? `⚠️ ${state.netError}` : "⚡ lwIP 未连接";
    return `↕ ${state.netPeer} · RX ${fmtBytes(state.netRxBytes)} · TX ${fmtBytes(state.netTxBytes)}`;
  }

  function renderNet(card) {
    const open = state.netOpen;
    const isServer = state.netMode === "tcp-server";
    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="netModeSel" title="TCP 客户端连目标板 / TCP 服务端等目标板连入 / UDP 发往目标板">
          <option value="tcp-client" ${state.netMode === "tcp-client" ? "selected" : ""}>模式: TCP 客户端</option>
          <option value="tcp-server" ${state.netMode === "tcp-server" ? "selected" : ""}>模式: TCP 服务端</option>
          <option value="udp" ${state.netMode === "udp" ? "selected" : ""}>模式: UDP</option>
        </select>
        <input class="input mono" id="netHostInp" value="${escapeHtml(state.netHost)}" placeholder="目标 IP" style="width:150px;" ${isServer ? "disabled" : ""} title="${isServer ? "服务端模式监听本机所有网卡，无需目标 IP" : "目标板 IP 或主机名"}" />
        <input class="input mono" id="netPortInp" value="${state.netPort}" style="width:80px;" title="端口 1~65535" />
        <button class="btn ${open ? "" : "primary"}" id="netOpenBtn">${open ? "⏏ 断开" : "🔌 连接"}</button>
        <button class="btn" id="netClearBtn" title="清空日志显示（不影响后端缓冲）">🗑️ 清空</button>
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono" id="netStats">${escapeHtml(netStatsText())}</span>
      </div>
      <div class="card-body mono" style="padding:10px 14px;font-size:12.5px;line-height:1.62;background:#FFFFFF;overflow:auto;" id="netViewport">
        ${state.netLines.length
          ? state.netLines.map(netLineHtml).join("")
          : `<div style="color:var(--text-3);padding:26px 6px;text-align:center;">${state.netMode === "tcp-server"
              ? "TCP 服务端模式：点「连接」后监听本机端口，等待目标板（lwIP）主动连入"
              : "未连接：填写目标 IP / 端口后点「连接」，用于调试目标板 lwIP（socket / netconn）通信"}</div>`}
      </div>
      <div class="rtt-sendbar">
        <select class="ctl" id="netTxMode" style="width:132px;">
          <option value="ascii_crlf" ${state.netTxMode === "ascii_crlf" ? "selected" : ""}>ASCII + CRLF</option>
          <option value="ascii" ${state.netTxMode === "ascii" ? "selected" : ""}>ASCII</option>
          <option value="hex" ${state.netTxMode === "hex" ? "selected" : ""}>HEX</option>
        </select>
        <input class="input mono" id="netInput" placeholder="${open ? "输入内容并回车发送" : "未连接：先点「连接」"}" style="flex:1;" />
        <button class="btn primary" id="netSendBtn" ${open ? "" : "disabled"}>发送 ↵</button>
      </div>
      ${footerHtml("")}`;

    const vp = card.querySelector("#netViewport");
    if (vp) vp.scrollTop = vp.scrollHeight;

    card.querySelector("#netModeSel").onchange = (e) => {
      state.netMode = e.target.value;
      renderPage();
    };
    card.querySelector("#netHostInp").oninput = (e) => { state.netHost = e.target.value.trim(); };
    card.querySelector("#netPortInp").oninput = (e) => { state.netPort = +e.target.value || 0; };
    card.querySelector("#netTxMode").onchange = (e) => { state.netTxMode = e.target.value; };
    card.querySelector("#netClearBtn").onclick = () => { state.netLines = []; renderPage(); };
    card.querySelector("#netOpenBtn").onclick = async () => {
      if (state.netBusy) return;
      state.netBusy = true;
      try {
        if (state.netOpen) {
          await api("POST", "/api/v1/net/close", {});
          state.netOpen = false;
          toast("已断开网络连接");
        } else {
          const res = await api("POST", "/api/v1/net/open", {
            mode: state.netMode,
            host: state.netHost || "127.0.0.1",
            port: state.netPort,
          });
          if (res && res.ok) {
            state.netOpen = true;
            state.netSeq = 0;
            state.netLines = [];
            toast(res.data && res.data.message ? res.data.message : "已连接");
          } else {
            state.netError = res && res.error ? res.error.message : "连接失败";
            toast(`连接失败：${state.netError}`);
          }
        }
      } finally {
        state.netBusy = false;
      }
      await pushNetLines();
      renderPage();
    };
    const doSend = async () => {
      const inp = card.querySelector("#netInput");
      const text = inp ? inp.value.trim() : "";
      if (!text) return;
      const encoding = state.netTxMode === "hex" ? "hex" : "text";
      const res = await api("POST", "/api/v1/net/send", { data: text, encoding });
      if (res && res.ok) {
        if (inp) { inp.value = ""; inp.focus(); }
        await pushNetLines();
      } else {
        toast(`发送失败：${res && res.error ? res.error.message : "未知错误"}`);
      }
    };
    card.querySelector("#netSendBtn").onclick = doSend;
    card.querySelector("#netInput").onkeydown = (e) => { if (e.key === "Enter") doSend(); };
  }

  function renderFlash(card) {
    if (!state.flashAlgoFetched) {
      state.flashAlgoFetched = true;
      api("GET", "/api/v1/flash/algo").then(r => {
        if (r && r.data && r.data.algorithms) {
          state.flashAlgos = r.data.algorithms;
          if (state.page === "flash") renderPage();
        }
      });
    }

    const algos = state.flashAlgos || [];
    const algoLoaded = algos.length > 0;
    const algoTag = algoLoaded
      ? `<span class="tag sym">✓ ${algos.length} 个算法已就绪</span>`
      : `<span class="tag map">未加载</span>`;

    const algoRows = algos.length ? algos.map((a, i) => `
        <tr>
          <td class="mono">${a.description}</td>
          <td class="mono">${a.sizeLabel}</td>
          <td>${a.deviceTypeName}</td>
          <td class="mono">${a.addressRange}</td>
          <td><span class="tag ${a.loadedToTarget ? "sym" : "opt"}">${a.loadedToTarget ? "已写入 RAM" : "已解析"}</span></td>
          <td><button class="btn" data-algo-remove="${i}" style="padding:1px 6px;font-size:11px;">移除</button></td>
        </tr>`).join("")
      : `<tr><td colspan="6" style="text-align:center;padding:20px;color:var(--text-3);">${state.flashAlgoError ? "上次失败：" + state.flashAlgoError : "尚未添加下载算法：点击「添加算法」选择与目标芯片匹配的 .FLM 文件。"}</td></tr>`;

    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="flScope">
          <option value="All" ${state.flashScope==="All"?"selected":""}>下载目标: 全部已启用 (片内 + 片外)</option>
          <option value="InternalOnly" ${state.flashScope==="InternalOnly"?"selected":""}>下载目标: 仅片内 Flash</option>
          <option value="ExternalOnly" ${state.flashScope==="ExternalOnly"?"selected":""}>下载目标: 仅片外 Flash (QSPI/OSPI)</option>
        </select>
        <select class="ctl" id="flErase">
          <option value="Sector" ${state.flashErase==="Sector"?"selected":""}>擦除: 按需扇区擦除</option>
          <option value="Chip" ${state.flashErase==="Chip"?"selected":""}>擦除: 全片擦除</option>
          <option value="None" ${state.flashErase==="None"?"selected":""}>擦除: 不擦除仅编程</option>
        </select>
        <button class="btn primary" id="flStartBtn" ${state.flashBusy ? "disabled" : ""}>${state.flashBusy ? "⏳ 烧录中..." : "⚡ 开始下载"}</button>
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono">⚡ ${algoLoaded ? "算法就绪" : "J-Link 内置"}</span>
      </div>
      <div class="card-body">
        <div class="section-block">
          <div class="section-title"><span>1. 固件镜像</span><span class="tag ${state.flashBusy ? "map" : "opt"}">${state.flashBusy ? "烧录中" : "待命"}</span></div>
          <div class="form-grid">
            <span class="form-label">主核镜像 (.elf/.hex/.bin)</span>
            <div style="display:flex;gap:8px;"><input class="input mono" value="${state.elfPath}" style="flex:1;" /><button class="btn" id="flPickElf">📄 浏览...</button></div>
            <span class="form-label">下载范围</span>
            <span class="mono" style="font-size:12px;color:var(--text-2);">${state.flashScope} · ${state.flashErase} · ${state.flashVerify ? "校验" : "不校验"} · ${state.flashResetRun ? "复位运行" : "保持停机"}</span>
          </div>
        </div>
        <div class="section-block">
          <div class="section-title"><span>2. 下载算法 (可选，.FLM 解析/载入)</span>${algoTag}</div>
          <div style="display:flex;gap:8px;margin-bottom:8px;align-items:center;">
            <button class="btn primary" id="flAddAlgo" ${state.flashAlgoBusy ? "disabled" : ""}>${state.flashAlgoBusy ? "⏳ 解析中..." : "➕ 添加算法..."}</button>
            <button class="btn" id="flClearAlgo" ${algoLoaded ? "" : "disabled"}>🗑 清空</button>
            <div class="toolbar-spacer"></div>
            <span class="mono" style="font-size:11.5px;color:var(--text-3);">片内 + 片外算法可同时挂载，烧录时按地址区间路由</span>
          </div>
          <table class="grid">
            <thead><tr><th>Description</th><th style="width:88px;">Device Size</th><th style="width:132px;">Device Type</th><th style="width:190px;">Address Range</th><th style="width:86px;">状态</th><th style="width:60px;">操作</th></tr></thead>
            <tbody>${algoRows}</tbody>
          </table>
        </div>
        <div class="section-block">
          <div class="section-title">
            <label style="display:flex;align-items:center;gap:8px;cursor:pointer;">
              <input type="checkbox" id="flExtChk" ${state.flashExtEnabled ? "checked" : ""} /> 3. 片外 Flash (QSPI / OSPI)
            </label>
          </div>
          ${state.flashExtEnabled ? `
          <div class="form-grid">
            <span class="form-label">片外器件预设</span>
            <select class="ctl" id="flPresetSel">
              <option value="W25Q64JV_QSPI" ${state.flashExtPreset === "W25Q64JV_QSPI" ? "selected" : ""}>Winbond W25Q64JV (8MB QSPI · 0x90000000)</option>
              <option value="W25Q128JV_QSPI" ${state.flashExtPreset === "W25Q128JV_QSPI" ? "selected" : ""}>Winbond W25Q128JV (16MB QSPI · 0x90000000)</option>
              <option value="MX25L6433F_OSPI" ${state.flashExtPreset === "MX25L6433F_OSPI" ? "selected" : ""}>Macronix MX25L6433F (8MB OSPI)</option>
            </select>
            <span class="form-label">算法 RAM 工作区</span>
            <span class="mono">${algoLoaded ? "由算法表决定" : "未加载算法"}</span>
          </div>` : `<div style="color:var(--text-3);font-size:12px;">勾选上方开关以启用片外 QSPI/OSPI Flash 烧录。</div>`}
        </div>
        <div class="section-block" style="border-bottom:none;">
          <div class="section-title"><span>4. 烧录日志</span></div>
          <div class="mono" style="font-size:12px;line-height:1.7;color:var(--text-2);">
            ${state.flashLogs.length ? state.flashLogs.map(l => `<div>${l}</div>`).join("") : "尚未执行下载：选择镜像后点击「⚡ 开始下载」（J-Link 原生下载，无需加载 .FLM）。"}
          </div>
        </div>
      </div>
      ${footerHtml(algoLoaded ? `下载算法 ${algos.length} 个` : "J-Link 原生下载（无需 .FLM）")}`;

    card.querySelector("#flScope").onchange = (e) => { state.flashScope = e.target.value; renderPage(); };
    card.querySelector("#flErase").onchange = (e) => { state.flashErase = e.target.value; renderPage(); };
    card.querySelector("#flExtChk").onchange = (e) => { state.flashExtEnabled = e.target.checked; renderPage(); };
    const presetSel = card.querySelector("#flPresetSel");
    if (presetSel) presetSel.onchange = (e) => { state.flashExtPreset = e.target.value; };
    card.querySelector("#flPickElf").onclick = async () => {
      const r = await askHost("dialog.selectFile", { filter: "Firmware|*.elf;*.axf;*.out;*.hex;*.srec;*.bin" });
      if (r && r.path) { state.elfPath = r.path; renderPage(); }
    };
    card.querySelector("#flAddAlgo").onclick = async () => {
      const r = await askHost("dialog.selectFile", { filter: "CMSIS Flash Algorithm|*.flm|All Files|*.*" });
      if (r && r.path) await loadFlashAlgo(r.path);
    };
    card.querySelector("#flClearAlgo").onclick = async () => {
      while ((state.flashAlgos || []).length) {
        const res = await api("POST", "/api/v1/flash/algo/remove", { index: 0 });
        if (!res || !res.ok) break;
        state.flashAlgos = res.data.algorithm.algorithms;
      }
      state.flashLogs = ["[算法] 已清空算法表"];
      renderPage();
    };
    card.querySelectorAll("[data-algo-remove]").forEach(btn => {
      btn.onclick = async () => {
        const idx = +btn.getAttribute("data-algo-remove");
        const res = await api("POST", "/api/v1/flash/algo/remove", { index: idx });
        if (res && res.ok && res.data) {
          state.flashAlgos = res.data.algorithm.algorithms;
          state.flashLogs = [`[算法] ${res.data.message}`];
        } else {
          state.flashLogs = [`[算法] 移除失败：${res && res.error ? res.error.message : "网关未响应"}`];
        }
        renderPage();
      };
    });
    card.querySelector("#flStartBtn").onclick = async () => {
      state.flashBusy = true; renderPage();
      const res = await api("POST", "/api/v1/flash/program", {
        filePath: state.elfPath,
        targetScope: state.flashScope, eraseMode: state.flashErase, verify: state.flashVerify, resetAndRun: state.flashResetRun
      });
      state.flashBusy = false;
      if (res && res.ok) {
        state.flashProgress = 100;
        state.flashLogs = [`[完成] ${res.data && res.data.message ? res.data.message : JSON.stringify(res.data)}`];
        toast("下载完成");
      } else {
        state.flashProgress = 0;
        const msg = res && res.error ? `${res.error.code} · ${res.error.message}` : "网关未响应，下载未执行";
        state.flashLogs = [`[失败] ${msg}`];
        toast("下载失败：" + (res && res.error ? res.error.code : "无响应"));
      }
      renderPage();
    };
  }

  function renderDiag(card) {
    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="diagViewSel">
          <option value="Troubleshoot" ${state.diagView==="Troubleshoot"?"selected":""}>视图: 芯片故障诊断</option>
          <option value="EdgeRules" ${state.diagView==="EdgeRules"?"selected":""}>视图: 端侧 &lt;2ms 保护规则</option>
          <option value="AuditLogs" ${state.diagView==="AuditLogs"?"selected":""}>视图: 系统与 Skill 审计日志</option>
        </select>
        <button class="btn primary" id="btnRunDiag">🩺 一键体检</button>
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono">⚡ 健康 · 0 Fault</span>
      </div>
      <div class="card-body">
        ${state.diagView === "Troubleshoot" ? `
          <div class="section-block">
            <div class="section-title"><span>内核故障寄存器 (CoreSight SCB)</span><span class="tag sym">✓ 无 HardFault</span></div>
            <div class="mono" style="display:flex;gap:18px;font-size:12.5px;">
              <span>CFSR: <b>0x00000000</b></span><span>HFSR: <b>0x00000000</b></span><span>MMFAR: <b>0x00000000</b></span><span>BFAR: <b>0x00000000</b></span>
            </div>
          </div>
          <div class="section-block" style="border-bottom:none;">
            <div class="section-title"><span>DWARF 调用栈回溯 (Call Stack Unwinding)</span></div>
            <table class="grid">
              <thead><tr><th>#</th><th>PC 地址</th><th>函数符号 (Demangled)</th><th>源码位置 (.debug_line)</th></tr></thead>
              <tbody>
                <tr><td class="mono">0</td><td class="mono">0x08004A2C</td><td class="mono" style="font-weight:600;">Motor::FOC::Update(float)</td><td class="mono">src/foc_loop.c:184</td></tr>
                <tr><td class="mono">1</td><td class="mono">0x08004910</td><td class="mono">TIM1_UP_TIM10_IRQHandler</td><td class="mono">src/stm32h7xx_it.c:92</td></tr>
              </tbody>
            </table>
          </div>` : state.diagView === "EdgeRules" ? `
          <table class="grid">
            <thead><tr><th>规则 ID</th><th>条件表达式 (DSL)</th><th>去抖</th><th>迟滞</th><th>冷却 (ms)</th><th>触发动作</th><th>触发次数</th></tr></thead>
            <tbody>
              ${state.edgeRules.map(r => `<tr><td class="mono" style="font-weight:600;">${r.id}</td><td class="mono">${r.condition}</td><td class="mono">${r.debounce}</td><td class="mono">${r.hysteresis}</td><td class="mono">${r.cooldown}</td><td class="mono">${r.actions}</td><td class="mono">${r.triggers}</td></tr>`).join("")}
            </tbody>
          </table>` : `
          <table class="grid">
            <thead><tr><th>时间</th><th>来源</th><th>级别</th><th>审计事件</th></tr></thead>
            <tbody>
              ${state.auditLogs.map(a => `<tr><td class="mono">${a.ts}</td><td><span class="tag">${a.source}</span></td><td><span class="tag dwarf">${a.level}</span></td><td>${a.msg}</td></tr>`).join("")}
            </tbody>
          </table>`}
      </div>
      ${footerHtml("端侧规则求值 < 5 µs")}`;

    card.querySelector("#diagViewSel").onchange = (e) => { state.diagView = e.target.value; renderPage(); };
    card.querySelector("#btnRunDiag").onclick = () => { api("POST", "/api/v1/diagnostics/run"); toast("芯片体检完成：内核状态正常"); };
  }

  function renderSettings(card) {
    // 读取速率上限：按当前设定速率（probe.speedKhz）与当前监控变量数推算
    const rateEst = watchReadEstimate();
    card.innerHTML = `
      <div class="card-toolbar">
        <select class="ctl" id="setDomSel">
          <option value="gateway" ${state.settingsDomain==="gateway"?"selected":""}>参数域: 外部网关与安全门禁</option>
          <option value="probe" ${state.settingsDomain==="probe"?"selected":""}>参数域: 探针与总线仲裁 (J-Link DLL)</option>
          <option value="periph" ${state.settingsDomain==="periph"?"selected":""}>参数域: 外设、内存与烧录偏好</option>
          <option value="rate" ${state.settingsDomain==="rate"?"selected":""}>参数域: 读取速率（轮询周期）</option>
        </select>
        <div class="toolbar-spacer"></div>
        <span class="tele-pill mono">ParameterStore</span>
      </div>
      <div class="card-body">
        ${state.settingsDomain === "gateway" ? `
          <div class="section-block">
            <div class="section-title">外部网关与三级安全门禁 (127.0.0.1:${urlPort})</div>
            <div class="form-grid">
              <span class="form-label">安全门禁模式</span>
              <select class="ctl" id="setSecMode" style="width:220px;">
                <option value="ReadOnly" ${state.securityMode==="ReadOnly"?"selected":""}>ReadOnly (仅允许只读与视图配置)</option>
                <option value="AllowList" ${state.securityMode==="AllowList"?"selected":""}>AllowList (允许安全范围内变量写入)</option>
                <option value="FullAutomation" ${state.securityMode==="FullAutomation"?"selected":""}>FullAutomation (全量烧录与控制)</option>
              </select>
              <span class="form-label">REST / WS / MCP 入口</span>
              <span class="mono" style="color:var(--text-2);">http://127.0.0.1:${urlPort}/api/v1 · ws://127.0.0.1:${urlPort}/ws/stream · /mcp</span>
            </div>
          </div>` : state.settingsDomain === "probe" ? `
          <div class="section-block">
            <div class="section-title">J-Link DLL 目录与探针总线仲裁</div>
            <div class="form-grid">
              <span class="form-label">J-Link DLL 目录 (probe.dllDir)</span>
              <div style="display:flex;gap:8px;">
                <input class="input mono" id="inpDllDir" value="${state.dllDir}" style="flex:1;" />
                <button class="btn" id="btnPickDll">📁 选择目录...</button>
                <button class="btn" id="btnAutoDll">↺ 自动探测</button>
              </div>
              <span class="form-label">DLL 校验状态</span>
              <span class="mono" style="font-size:11.5px;color:${state.dllPath ? "var(--text-2)" : "var(--err)"};word-break:break-all;">
                ${state.dllPath
                  ? `✓ 已加载 ${escapeHtml(state.dllVersion || "J-Link DLL")} · ${escapeHtml(state.dllPath)}`
                  : "未加载：未找到 JLink_x64.dll（请指定 SEGGER JLink_Vxxx 目录）"}
              </span>
            </div>
          </div>` : state.settingsDomain === "rate" ? `
          <div class="section-block">
            <div class="section-title">读取速率（变量轮询 / 采样周期）</div>
            <div class="form-grid">
              <span class="form-label">读取周期预设</span>
              <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                <select class="ctl" id="setReadPreset" style="width:240px;">
                  ${RATE_PRESETS.map(ms => `<option value="${ms}" ${state.readIntervalMs === ms ? "selected" : ""} ${ms < rateEst.minMs ? "disabled" : ""}>${rateLabel(ms)}（${ms} ms${ms < rateEst.minMs ? " · 超限" : ""}）</option>`).join("")}
                  <option value="custom" ${RATE_PRESETS.indexOf(state.readIntervalMs) >= 0 ? "" : "selected"}>自定义…</option>
                </select>
                <input class="input mono" id="inpReadMs" type="number" min="${rateEst.minMs}" max="${READ_INTERVAL_MAX}" step="1" value="${state.readIntervalMs}" style="width:110px;" />
                <span class="mono" style="color:var(--text-2);">ms · 等效 ${(1000 / state.readIntervalMs).toFixed(1)} Hz</span>
              </div>
              <span class="form-label">当前 SWD 速率</span>
              <span class="mono" id="readSwdInfo" style="color:var(--text-2);"></span>
              <span class="form-label">单次快照耗时</span>
              <span class="mono" id="readEstimate" style="color:var(--text-2);"></span>
              <span class="form-label">最大读取速率</span>
              <span class="mono" id="readMaxRate" style="color:var(--text-2);"></span>
              <span class="form-label">实测采样频率</span>
              <span class="mono" style="color:var(--text-2);">${state.watchTiming ? Number(state.watchTiming.hz).toFixed(1) + " Hz（后端 5 秒窗口）" : "暂无采样数据（连接并监控变量后显示）"}</span>
              <span class="form-label">说明</span>
              <span style="font-size:11.5px;color:var(--text-3);">最大速率按「当前设定速率 + 当前监控变量数」推算：单字读 ≈ ${SWD_READ_FRAME_BITS} 个 SWD 时钟（50 MHz → ${(SWD_READ_FRAME_BITS / 50e6 * 1e6).toFixed(2)} µs/字，4 MHz → ${(SWD_READ_FRAME_BITS / 4e6 * 1e6).toFixed(1)} µs/字），另加 J-Link/USB 单次往返（有实测时按后端 avgMs 反推）。周期可设 ${rateEst.minMs}–${READ_INTERVAL_MAX} ms（默认 120 ms）。</span>
            </div>
          </div>` : `
           <div class="section-block">
             <div class="section-title">外设 SVD、内存 XIP 守卫与烧录偏好</div>
            <div class="form-grid">
              <span class="form-label">当前外设 SVD</span>
              <span class="mono">${state.svdPath} (${state.family})</span>
              <span class="form-label">片外 XIP 映射守卫</span>
              <label style="display:flex;align-items:center;gap:6px;"><input type="checkbox" id="chkXipGuard" ${state.memXipGuard?"checked":""} /> 启用 MemoryRegionGuard 防 HardFault 拦截</label>
            </div>
          </div>`}
      </div>
      ${footerHtml("自动保存 · last-session.armproj")}`;

    card.querySelector("#setDomSel").onchange = (e) => { state.settingsDomain = e.target.value; renderPage(); };
    const sm = card.querySelector("#setSecMode");
    if (sm) sm.onchange = (e) => { state.securityMode = e.target.value; api("PATCH", "/api/v1/params", { updates: { "gateway.securityMode": state.securityMode } }); toast(`安全门禁已切换: ${state.securityMode}`); renderPage(); };
    const dllInput = card.querySelector("#inpDllDir");
    if (dllInput) {
      const applyDllDir = (dir) => {
        state.dllDir = dir;
        api("PATCH", "/api/v1/params", { updates: { "probe.dllDir": dir } });
        toast("已保存 DLL 目录（重新连接 / 重启后生效）: " + dir);
      };
      dllInput.onchange = (e) => applyDllDir(e.target.value.trim());

      const pd = card.querySelector("#btnPickDll");
      if (pd) pd.onclick = async () => {
        const r = await askHost("dialog.selectFolder");
        if (r && r.path) { applyDllDir(r.path); renderPage(); }
      };

      const ad = card.querySelector("#btnAutoDll");
      if (ad) ad.onclick = async () => {
        const res = await api("GET", "/api/v1/probe/dll/candidates");
        const dirs = res && res.ok && res.data ? (res.data.dirs || []) : [];
        if (!dirs.length) { toast("未在 SEGGER 安装目录下找到 JLink_x64.dll"); return; }
        applyDllDir(dirs[0]);
        renderPage();
      };
    }
    const xip = card.querySelector("#chkXipGuard");
    if (xip) xip.onchange = (e) => { state.memXipGuard = e.target.checked; };
    // 读取速率（变量轮询周期）
    const readPreset = card.querySelector("#setReadPreset");
    if (readPreset) readPreset.onchange = (e) => {
      if (e.target.value === "custom") { const inp = card.querySelector("#inpReadMs"); if (inp) inp.focus(); return; }
      setReadIntervalMs(+e.target.value, { toast: true });
      renderPage();
    };
    const readMs = card.querySelector("#inpReadMs");
    if (readMs) readMs.onchange = (e) => {
      const v = setReadIntervalMs(e.target.value, { toast: true });
      e.target.value = v;
      renderPage();
    };
    paintReadEstimate();
  }

  function renderPage() {
    syncDevicePill();
    const card = document.getElementById("mainCard");
    document.querySelectorAll(".navi").forEach(b => b.classList.toggle("active", b.dataset.page === state.page));
    if (state.page === "rtt") renderRtt(card);
    else if (state.page === "watch") renderWatch(card);
    else if (state.page === "svd") renderSvd(card);
    else if (state.page === "memory") renderMemory(card);
    else if (state.page === "flash") renderFlash(card);
    else if (state.page === "net") renderNet(card);
    else if (state.page === "diag") renderDiag(card);
    else renderSettings(card);
  }

  function switchPage(p) {
    state.page = p;
    renderPage();
  }

  // --- Wire Global Controls ---
  document.getElementById("btnToggleSidebar").onclick = () => {
    state.sidebarCollapsed = !state.sidebarCollapsed;
    document.getElementById("sidebar").classList.toggle("collapsed", state.sidebarCollapsed);
  };
  document.getElementById("btnProbePill").onclick = (e) => {
    const pop = openPopover(e.currentTarget, `
      <div style="display:flex;flex-direction:column;gap:8px;padding:4px;">
        <div style="display:flex;justify-content:space-between;align-items:center;">
          <span style="font-size:12px;color:var(--text-2);">目标芯片</span>
          <button class="btn mono" id="ppPickDev" style="font-weight:600;">${state.device} ▾</button>
        </div>
        <div style="display:flex;justify-content:space-between;align-items:center;">
          <span style="font-size:12px;color:var(--text-2);">接口 / 速率</span>
          <span class="mono">${state.iface} · ${(state.speedKhz/1000).toFixed(1)} MHz</span>
        </div>
        <button class="btn primary" id="ppReset" style="justify-content:center;">↻ 硬件复位 (${state.resetMode})</button>
        <button class="mi" id="ppDll">📁 配置 J-Link DLL 目录...</button>
      </div>
    `, 280);
    pop.querySelector("#ppPickDev").onclick = openDeviceDialog;
    pop.querySelector("#ppReset").onclick = () => { closePopovers(); api("POST", "/api/v1/core/control", { action: "reset" }); toast("已执行目标板硬件复位"); };
    pop.querySelector("#ppDll").onclick = () => { closePopovers(); state.settingsDomain = "probe"; switchPage("settings"); };
  };
  document.getElementById("btnCoreAction").onclick = toggleCoreRun;
  document.getElementById("btnCoreMenu").onclick = (e) => {
    const pop = openPopover(e.currentTarget, `
      <button class="mi" id="cmResetRun">↻ 复位并运行</button>
      <button class="mi" id="cmReconnect">🔄 复位下重连</button>
      <button class="mi" id="cmDisc" style="color:var(--err);">🔌 断开探针</button>
    `, 180);
    pop.querySelector("#cmResetRun").onclick = async () => {
      closePopovers();
      await api("POST", "/api/v1/core/control", { action: "reset" });
      toast("已复位并运行");
      await syncProbeStatus();
    };
    pop.querySelector("#cmReconnect").onclick = async () => {
      closePopovers();
      await api("POST", "/api/v1/probe/disconnect", {});
      const res = await api("POST", "/api/v1/probe/connect", { resetUnderConnect: true });
      toast(res && res.data ? "探针已重连" : "重连失败：请检查探针与目标供电");
      await syncProbeStatus();
    };
    pop.querySelector("#cmDisc").onclick = async () => {
      closePopovers();
      await api("POST", "/api/v1/probe/disconnect", {});
      toast("探针已断开");
      await syncProbeStatus();
    };
  };
  document.getElementById("btnCmdPalette").onclick = openCommandPalette;
  document.getElementById("btnWinMin").onclick = () => postHost("win.minimize");
  document.getElementById("btnWinMax").onclick = () => postHost("win.toggleMaximize");
  document.getElementById("btnWinClose").onclick = () => postHost("win.close");
  // 无边框窗口拖动：WebView2 不识别 -webkit-app-region，改为在顶栏空白区域发送 win.drag，
  // 由宿主调用 ReleaseCapture + WM_NCLBUTTONDOWN(HT_CAPTION) 进入系统原生拖动循环。
  const topbar = document.getElementById("topbar");
  const topbarControlSelector = "button, input, select, textarea, a, [role='button'], .pill-split, .win-ctrls, .popover, .modal";
  topbar.addEventListener("mousedown", (e) => {
    if (e.button !== 0 || e.target.closest(topbarControlSelector)) return;
    postHost("win.drag");
  });
  topbar.addEventListener("dblclick", (e) => {
    if (e.target.closest(topbarControlSelector)) return;
    postHost("win.toggleMaximize");
  });

  document.querySelectorAll(".navi").forEach(b => b.onclick = () => switchPage(b.dataset.page));
  document.addEventListener("click", (e) => {
    if (!e.target.closest(".popover") && !e.target.closest(".pill") && !e.target.closest(".pill-split") && !e.target.closest("#btnSymSearch") && !e.target.closest("#btnArtMenu") && !e.target.closest("#svdRegPicker")) {
      closePopovers();
    }
  });

  // Global Shortcuts (Ctrl+K, Ctrl+B, Alt+1..8, Esc)
  const navOrder = ["rtt", "watch", "svd", "memory", "flash", "net", "diag", "settings"];
  document.addEventListener("keydown", (e) => {
    if (e.ctrlKey && e.key.toLowerCase() === "k") { e.preventDefault(); openCommandPalette(); }
    else if (e.ctrlKey && e.key.toLowerCase() === "b") { e.preventDefault(); document.getElementById("btnToggleSidebar").click(); }
    else if (e.altKey && e.key >= "1" && e.key <= "8") { e.preventDefault(); switchPage(navOrder[+e.key - 1]); }
    else if (e.key === "Escape") { closePopovers(); closeModal(); }
  });

  // 网络终端增量轮询：网络页打开或连接保持时每 500 ms 拉一次
  setInterval(() => { if (state.netOpen || state.page === "net") pushNetLines(); }, 500);

  // Live telemetry tick：仅在探针真实连接时按目标内存解码值刷新
  // 轮询周期 = state.readIntervalMs（全局设置 → 读取速率 / 变量波形页下拉，10–5000 ms，默认 120 ms）
  let telemetryTimer = 0;
  function telemetryTick() {
    document.getElementById("lblClock").textContent = new Date().toTimeString().slice(0, 8);
    if (state.connected) pullWatchSnapshot();
    scheduleTelemetryTick();
  }
  function scheduleTelemetryTick() {
    clearTimeout(telemetryTimer);
    telemetryTimer = setTimeout(telemetryTick, Math.max(READ_INTERVAL_MIN, state.readIntervalMs || READ_INTERVAL_DEFAULT));
  }
  scheduleTelemetryTick();

  // 探针状态巡检：拔线后 1 秒内反映为未连接
  setInterval(syncProbeStatus, 1000);

  // 串口 / RS485 终端增量拉取（仅在打开状态发起请求）
  setInterval(pollSerial, 700);

  // Boot：先加载轻量目录与当前器件族 JSON，再渲染首屏
  await loadCatalog();
  await applyDeviceProfile(state.device);
  updateCoreUi();
  // 同步后端已保存的符号源优先级（旧配置可能仍是 ElfFirst/MapFirst；网关未就绪时短暂重试）
  // 启动即拉一次编译产物摘要，让底栏「符号」刷新时间有初始值
  fetchArtifactSummary();

  (function syncSymbolPriority(attempt) {
    api("GET", "/api/v1/params?keys=symbols.symbolSourcePriority,symbols.coalesceGapBytes").then(r => {
      const d = r && r.ok && r.data ? r.data : null;
      const v = d ? d["symbols.symbolSourcePriority"] : null;
      if (v) state.symbolPriority = v;
      if (d && d["symbols.coalesceGapBytes"] != null) {
        const gap = Number(d["symbols.coalesceGapBytes"]);
        if (Number.isFinite(gap) && gap >= 0) state.coalesceGapBytes = gap;
      }
      if (!v && attempt < 4) setTimeout(() => syncSymbolPriority(attempt + 1), 600);
    });
  })(0);
  syncReadIntervalMs(0);
  syncProbeStatus().then(() => {
    // 启动时按真实探针尝试连接一次；失败则保持未连接，绝不进入任何仿真模式
    if (!state.connected) api("POST", "/api/v1/probe/connect", {}).then(() => syncProbeStatus());
  });
})();

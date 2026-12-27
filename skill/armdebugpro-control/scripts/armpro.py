#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""armpro.py - 通过本地 HTTP 网关驱动 ARMDebugPro，用于问题排查与自动化测试。

依赖：仅 Python 3 标准库（无需 pip 安装）。

端点发现
    读取 %USERPROFILE%\\.armdebugpro\\session.json （由网关启动时写入），
    获取 endpoint / token / pid。可用 --session 指定路径，或环境变量 ARMDEBUG_SESSION。

认证
    默认发送 `X-ArmDebug-LocalUI: 1` 头（被网关视为本地 UI，绕过 Bearer 校验，
    同时跳过 FullAutomation 写操作门禁）。传入 --bearer 则改用 session.json 中的
    Bearer Token（受安全模式限制，写操作可能返回 403）。

常用示例
    python armpro.py wait-ready
    python armpro.py status
    python armpro.py doctor
    python armpro.py connect
    python armpro.py halt
    python armpro.py core-regs
    python armpro.py reg-read 0xE000ED28 --width 4
    python armpro.py mem-read 0x20000000 --length 64
    python armpro.py mem-search 0x20000000 "0x0000" --length 4096
    python armpro.py rtt-logs --levels INFO,ERROR --regex error --limit 100 --raw
    python armpro.py diag-report
    python armpro.py set-param probe.interface JTAG
    python armpro.py logs --n 30
    python armpro.py check-popup --seconds 5
    python armpro.py confirm --kind button --title "请按下 KEY1" --hold 20 --var "g_flag=1"
    python armpro.py confirm --hold 15 --reg R0=0x20000000 --mem 0x20000004:u32=5
    python armpro.py confirm-cancel --id auto-0f3c...

退出码
    0 成功  1 接口返回 ok=false  3 网络/连接失败  4 请求超时(疑似原生弹窗阻塞)  2 检出 J-Link 弹窗
"""
import argparse
import json
import os
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

LOCALUI_NAME = "X-ArmDebug-LocalUI"
LOCALUI_VALUE = "1"


# --------------------------------------------------------------------------- #
# 会话发现
# --------------------------------------------------------------------------- #
def find_session(explicit=None):
    candidates = []
    if explicit:
        candidates.append(explicit)
    env = os.environ.get("ARMDEBUG_SESSION")
    if env:
        candidates.append(env)
    home = os.path.expanduser("~")
    candidates.append(os.path.join(home, ".armdebugpro", "session.json"))
    candidates.append(os.path.join(os.getcwd(), ".armdebugpro", "session.json"))
    for c in candidates:
        if c and os.path.isfile(c):
            try:
                with open(c, "r", encoding="utf-8") as f:
                    data = json.load(f)
                if data.get("endpoint"):
                    data["_path"] = c
                    return data
            except Exception:
                continue
    return None


def pid_alive(pid):
    if not pid:
        return None
    if os.name != "nt":
        try:
            os.kill(int(pid), 0)
            return True
        except Exception:
            return False
    try:
        out = subprocess.run(
            ["tasklist", "/FI", "PID eq %s" % pid, "/NH"],
            capture_output=True, text=True, timeout=5,
            encoding="utf-8", errors="replace",
        )
        return str(pid) in (out.stdout or "")
    except Exception:
        return None


# --------------------------------------------------------------------------- #
# 软件（ARMDebugPro.exe）定位 / 启动 —— 调用 skill 的前提是软件必须已打开
# --------------------------------------------------------------------------- #
def _script_base_dir():
    """返回本 CLI 实际所在的目录（scripts 的绝对路径）。

    PyInstaller 单文件模式下 `__file__` 指向 %TEMP%\\_MEIxxxx 的解压副本，
    用它做相对定位会找不到随 skill 分发的文件，必须改用 `sys.executable`。
    """
    if getattr(sys, "frozen", False):
        return os.path.dirname(os.path.abspath(sys.executable))
    return os.path.dirname(os.path.abspath(__file__))


def resolve_app_exe(explicit=None):
    """定位 ARMDebugPro.exe（用于 open-app / --auto-launch）。

    查找顺序：显式 --app → 环境变量 ARMDEBUG_APP → skill 自带的
    bin/ARMDebugPro.exe（相对本 CLI 所在目录，供 skill 脱离仓库独立运行）
    → 从脚本目录向上回溯仓库根的 dist/ARMDebugPro.exe → 当前目录 dist/ARMDebugPro.exe。
    显式指定时即使不存在也原样返回，便于给出准确报错。
    """
    if explicit:
        return explicit
    candidates = []
    env = os.environ.get("ARMDEBUG_APP")
    if env:
        candidates.append(env)
    here = _script_base_dir()
    # skill 自带的发布件：<skill>/bin/ARMDebugPro.exe（scripts 的上一级）。
    # 与 skill 一起分发后，脱离 E:\ARMDebugPro 仓库也能直接启动软件。
    candidates.append(os.path.join(os.path.dirname(here), "bin", "ARMDebugPro.exe"))
    root = here
    for _ in range(6):
        candidates.append(os.path.join(root, "dist", "ARMDebugPro.exe"))
        root = os.path.dirname(root)
    candidates.append(os.path.join(os.getcwd(), "dist", "ARMDebugPro.exe"))
    for c in candidates:
        if c and os.path.isfile(c):
            return os.path.abspath(c)
    return None


def launch_app(exe_path, headless=False):
    """启动 ARMDebugPro 软件（独立进程，不随本 CLI 退出）。返回 Popen。"""
    cmd = [exe_path] + (["--headless"] if headless else [])
    kwargs = dict(stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    if os.name == "nt":
        kwargs["creationflags"] = getattr(subprocess, "DETACHED_PROCESS", 0) | \
            getattr(subprocess, "CREATE_NEW_PROCESS_GROUP", 0)
    try:
        return subprocess.Popen(cmd, **kwargs)
    except Exception as e:
        print("启动 ARMDebugPro 失败：%s（路径=%s）" % (e, exe_path), file=sys.stderr)
        sys.exit(3)


def _gateway_ok(base, timeout=2.0):
    """轻量探测网关是否可用（不触发 sys.exit，供等待循环使用）。"""
    try:
        req = urllib.request.Request(
            base.rstrip("/") + "/api/v1/system/status",
            headers={LOCALUI_NAME: LOCALUI_VALUE, "Accept": "application/json"})
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return r.status == 200
    except Exception:
        return False


def _wait_for_session(explicit, timeout=30.0, interval=0.5):
    """启动后轮询：直到 session.json 出现、pid 存活且网关可用。返回 session 或 None。"""
    deadline = time.time() + timeout
    while time.time() < deadline:
        s = find_session(explicit)
        if s and s.get("endpoint") and pid_alive(s.get("pid")) is not False \
                and _gateway_ok(s["endpoint"]):
            return s
        time.sleep(interval)
    return None


def cmd_open_app(args):
    """启动/确认 ARMDebugPro 软件已在运行。软件必须先打开，网关才可用。"""
    exe = resolve_app_exe(args.app)
    if not exe or not os.path.isfile(exe):
        print("未找到 ARMDebugPro 可执行文件（默认查找 skill 自带 bin/ARMDebugPro.exe，"
              "其次仓库 dist/ARMDebugPro.exe）。请用 --app 指定路径。", file=sys.stderr)
        sys.exit(3)
    if args.pid and pid_alive(args.pid) is not False:
        print("ARMDebugPro 已在运行（pid=%s），无需重复启动。" % args.pid)
        return
    print("启动 ARMDebugPro：%s%s" % (exe, "  --headless" if args.headless else ""))
    launch_app(exe, headless=bool(args.headless))
    sess = _wait_for_session(args.session, timeout=args.timeout)
    if not sess:
        print("已启动但网关在 %.0fs 内未就绪，请检查软件界面/日志。" % args.timeout, file=sys.stderr)
        sys.exit(3)
    print("ARMDebugPro 已就绪：%s（pid=%s）" % (sess.get("endpoint"), sess.get("pid")))


# --------------------------------------------------------------------------- #
# HTTP 客户端
# --------------------------------------------------------------------------- #
class Client:
    def __init__(self, session, use_bearer=False, timeout=30):
        self.base = session["endpoint"].rstrip("/")
        self.token = session.get("token")
        self.use_bearer = use_bearer
        self.timeout = timeout

    def _headers(self):
        h = {"Content-Type": "application/json", "Accept": "application/json"}
        if self.use_bearer and self.token:
            h["Authorization"] = "Bearer " + self.token
        else:
            h[LOCALUI_NAME] = LOCALUI_VALUE
        return h

    def call(self, method, path, body=None):
        url = self.base + path
        data = None
        if body is not None:
            data = json.dumps(body).encode("utf-8")
        req = urllib.request.Request(url, data=data, method=method, headers=self._headers())
        raw, status = "", 0
        try:
            with urllib.request.urlopen(req, timeout=self.timeout) as r:
                raw = r.read().decode("utf-8", "replace")
                status = r.status
        except urllib.error.HTTPError as e:
            raw = e.read().decode("utf-8", "replace")
            status = e.code
        except urllib.error.URLError as e:
            print("[NET ERROR] %s (base=%s)" % (e.reason, self.base), file=sys.stderr)
            sys.exit(3)
        except TimeoutError:
            print("[TIMEOUT] 请求超时——连接可能被 J-Link 原生模态框阻塞。请运行 check-popup 确认。",
                  file=sys.stderr)
            sys.exit(4)
        try:
            env = json.loads(raw)
        except json.JSONDecodeError:
            env = {"ok": status < 400, "raw": raw}
        env["_status"] = status
        return env


def emit(env, as_json=False):
    if as_json:
        print(json.dumps({k: v for k, v in env.items() if k != "_status"},
                         ensure_ascii=False, indent=2))
    elif not env.get("ok", False):
        err = env.get("error") or {}
        print("FAIL  HTTP %s  %s: %s" % (env.get("_status"),
              err.get("code", "?"), err.get("message", "")), file=sys.stderr)
    else:
        print(json.dumps(env.get("data"), ensure_ascii=False, indent=2))
    if not env.get("ok", False):
        sys.exit(1)


def parse_scalar(s):
    low = s.lower()
    if low in ("true", "false"):
        return low == "true"
    if low.startswith("0x") or low.startswith("0X"):
        try:
            return int(s, 16)
        except ValueError:
            return s
    try:
        return int(s)
    except ValueError:
        pass
    try:
        return float(s)
    except ValueError:
        return s


# --------------------------------------------------------------------------- #
# 原生弹窗检测（Windows）
# --------------------------------------------------------------------------- #
def enum_windows():
    if os.name != "nt":
        return []
    import ctypes
    from ctypes import wintypes
    user32 = ctypes.windll.user32
    results = []
    proto = ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)

    def _cb(hwnd, _lparam):
        if not user32.IsWindowVisible(hwnd):
            return True
        n = user32.GetWindowTextLengthW(hwnd)
        tb = ctypes.create_unicode_buffer(n + 1)
        user32.GetWindowTextW(hwnd, tb, n + 1)
        cb = ctypes.create_unicode_buffer(256)
        user32.GetClassNameW(hwnd, cb, 256)
        wp = wintypes.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(wp))
        results.append({"hwnd": int(hwnd), "title": tb.value,
                        "class": cb.value, "pid": int(wp.value)})
        return True

    user32.EnumWindows(proto(_cb), 0)
    return results


def find_jlink_popups(pid=None):
    hits = []
    for w in enum_windows():
        t = (w["title"] or "").lower()
        if "j-link" in t or "segger" in t or "jlink" in t:
            if pid is None or w["pid"] == int(pid):
                hits.append(w)
    return hits


def cmd_check_popup(args, session):
    pid = args.pid or (session or {}).get("pid")
    deadline = time.time() + max(0.0, args.seconds)
    seen = {}
    first = True
    while True:
        for h in find_jlink_popups(pid):
            seen[h["hwnd"]] = h
        if not first and not args.seconds:
            break
        if time.time() >= deadline:
            break
        first = False
        time.sleep(max(0.05, args.interval / 1000.0))
    if seen:
        print("DETECTED %d J-Link/SEGGER 原生窗口（应为 0）：" % len(seen))
        for h in seen.values():
            print("  pid=%s class='%s' title='%s'" % (h["pid"], h["class"], h["title"]))
        sys.exit(2)
    print("OK: 未检出任何 J-Link/SEGGER 原生窗口（pid=%s）" % pid)


def cmd_preflight(cli, args):
    """硬性前置门禁：未连接真实目标 / 型号不符 → 退出码非 0，调用方不得继续、不得判通过。"""
    env = cli.call("GET", "/api/v1/system/status")
    if not env.get("ok"):
        err = env.get("error") or {}
        print("PRECHECK FAIL  网关状态不可读：%s（HTTP %s）" % (
            err.get("message", "?"), env.get("_status")), file=sys.stderr)
        sys.exit(3)
    d = env.get("data") or {}
    state = d.get("state") or "Unknown"
    connected = bool(d.get("connected")) or state.startswith("Connected")
    device = d.get("device")
    family = d.get("deviceFamily")
    probes = d.get("probes") or []
    probe = probes[0] if probes else {}

    print("PRECHECK  version=%s  state=%s  connected=%s" % (
        d.get("version", "?"), state, connected))
    print("          device=%s  deviceFamily=%s" % (device, family))
    if probe:
        print("          probe: model=%s  sn=%s  dll=%s" % (
            probe.get("model", "?"), probe.get("serialNumber", "?"),
            probe.get("dllVersion", "?")))

    problems = []
    # 1) 必须已连接真实目标（连不上就不许继续）
    if not connected or state == "Disconnected":
        problems.append("未连接真实目标（state=%s, connected=%s）——请先 connect 再操作" % (state, connected))
    if args.require_halted and state != "ConnectedHalted":
        problems.append("要求已暂停，但 state=%s（先 halt）" % state)
    # 2) 型号必须存在且（可选）严格匹配
    if not device:
        problems.append("未读到单片机型号 probe.device（为空）")
    elif args.expect_device and str(device).strip().lower() != args.expect_device.strip().lower():
        problems.append("单片机型号不符：期望 %s，实际 %s" % (args.expect_device, device))
    # 3) 可选：读 DBGMCU_IDCODE 交叉核验真实芯片（能抓到“架构对但型号/连接不对”）
    if args.verify_idcode and connected:
        r = cli.call("GET", "/api/v1/registers/read?address=0x5C001000&width=4&coreIndex=0")
        if r.get("ok"):
            rd = r.get("data") or {}
            val = rd.get("value")
            # DBGMCU_IDCODE 的 DEV_ID 位于低 12 位（0x10036485 -> 0x485）
            dev_id = (val & 0xFFF) if isinstance(val, int) else None
            print("          DBGMCU_IDCODE=%s  DEV_ID=0x%03X" % (rd.get("hex", "?"), dev_id or 0))
            if val in (0, 0xFFFFFFFF):
                problems.append("DBGMCU_IDCODE 读到无效值 %s（探针可能未真正连到目标）" % rd.get("hex", "?"))
        else:
            problems.append("读 DBGMCU_IDCODE 失败：%s" % ((r.get("error") or {}).get("code", "?")))

    if problems:
        print("PRECHECK FAIL —— 门禁未通过，禁止继续（不得执行测试/操作，更不得判通过）：", file=sys.stderr)
        for p in problems:
            print("  - " + p, file=sys.stderr)
        sys.exit(3 if (not connected or state == "Disconnected") else 1)

    print("PRECHECK OK —— 已连接真实目标且型号校验通过，可继续。")


# --------------------------------------------------------------------------- #
# 子命令
# --------------------------------------------------------------------------- #
def _auto_int(text):
    """解析整数：支持 0x 十六进制与十进制（如 0x1000 / 4096）。"""
    s = str(text).strip().replace("_", "")
    return int(s, 16) if s.lower().startswith("0x") else int(s, 10)


def build_parser():
    p = argparse.ArgumentParser(description="ARMDebugPro 本地网关控制/排查 CLI")
    p.add_argument("--session", help="session.json 路径")
    p.add_argument("--bearer", action="store_true", help="改用 Bearer Token 而非 X-ArmDebug-LocalUI")
    p.add_argument("--timeout", type=float, default=30.0, help="单次请求超时秒（默认 30）")
    p.add_argument("--json", action="store_true", help="输出原始 JSON 信封")
    p.add_argument("--auto-launch", action="store_true",
                   help="软件未打开时自动启动 ARMDebugPro（默认不自动启动，直接报错提示先打开软件）")
    p.add_argument("--app", default=None,
                   help="ARMDebugPro.exe 路径（默认查找 skill 自带 bin/ARMDebugPro.exe，其次 dist/ARMDebugPro.exe）")
    sub = p.add_subparsers(dest="cmd", required=True)

    sp = sub.add_parser("open-app", help="启动 ARMDebugPro 软件（调用 skill 前必须先打开软件）")
    sp.add_argument("--headless", action="store_true", help="以 --headless 方式启动（无 GUI）")
    sp.add_argument("--pid", type=int, default=None, help="若该 pid 已在运行则跳过启动")

    sub.add_parser("status", help="GET /api/v1/system/status")
    sub.add_parser("doctor", help="状态 + 最近日志 + 弹窗自检")

    sp = sub.add_parser("preflight", help="前置门禁：确认已连接真实目标且型号正确（未通过则退出码非 0，禁止继续）")
    sp.add_argument("--expect-device", default=None,
                    help="严格校验单片机型号（大小写不敏感）；与实际 probe.device 不一致即判失败")
    sp.add_argument("--verify-idcode", action="store_true",
                    help="额外读 DBGMCU_IDCODE(0x5C001000) 交叉核验真实芯片（需已连接）")
    sp.add_argument("--require-halted", action="store_true",
                    help="要求内核已暂停（state=ConnectedHalted）")

    sp = sub.add_parser("wait-ready", help="轮询直到网关就绪")
    sp.add_argument("--timeout", type=float, default=30.0)
    sp.add_argument("--interval", type=float, default=0.5)

    sp = sub.add_parser("connect", help="POST /api/v1/probe/connect")
    sp.add_argument("--reset", action="store_true", help="resetUnderConnect=true")

    sub.add_parser("disconnect", help="POST /api/v1/probe/disconnect")

    for name in ("halt", "run", "reset", "resetandhalt"):
        sp = sub.add_parser(name, help="POST /api/v1/core/control action=%s" % name)
        sp.add_argument("--core", type=int, default=0)
        sp.add_argument("--sync-all", action="store_true")

    sp = sub.add_parser("core-regs", help="GET /api/v1/core/registers")
    sp.add_argument("--core", type=int, default=0)

    sp = sub.add_parser("reg-read", help="GET /api/v1/registers/read")
    sp.add_argument("address")
    sp.add_argument("--width", type=int, default=4, choices=(1, 2, 4))
    sp.add_argument("--core", type=int, default=0)

    sp = sub.add_parser("reg-write", help="POST /api/v1/registers/write")
    sp.add_argument("address")
    sp.add_argument("value")
    sp.add_argument("--width", type=int, default=4, choices=(1, 2, 4))
    sp.add_argument("--mask", default=None)
    sp.add_argument("--core", type=int, default=0)
    sp.add_argument("--no-verify", action="store_true")

    sp = sub.add_parser("mem-read", help="GET /api/v1/memory/read")
    sp.add_argument("address")
    sp.add_argument("--length", type=_auto_int, default=64, help="读取字节数，支持 0x 前缀（默认 64）")
    sp.add_argument("--core", type=int, default=0)

    sp = sub.add_parser("mem-write", help="POST /api/v1/memory/write")
    sp.add_argument("address")
    sp.add_argument("hexdata")

    sp = sub.add_parser("mem-search", help="GET /api/v1/memory/search（内存搜索）")
    sp.add_argument("address", help="起始地址，如 0x20000000")
    sp.add_argument("pattern", help="搜索内容：十六进制以 0x 开头（如 0xDEADBEEF，允许空格/短横线）或加 --encoding hex；否则按文本")
    sp.add_argument("--length", type=_auto_int, default=1024, help="搜索字节数 [1,16384]，支持 0x 前缀（默认 1024）")
    sp.add_argument("--encoding", default="auto", choices=("auto", "hex", "text"),
                    help="auto=按 pattern 是否以 0x 开头自动判断")
    sp.add_argument("--bypass-xip", action="store_true", help="跳过 XIP 守卫（0x90000000..0x9FFFFFFF）")

    sub.add_parser("diag", help="POST /api/v1/diagnostics/run")
    sub.add_parser("diag-report", help="GET /api/v1/diagnostics/report（实时 CFSR/HFSR 健康度）")

    sp = sub.add_parser("flash", help="POST /api/v1/flash/program")
    sp.add_argument("file")
    sp.add_argument("--erase-mode", default=None, choices=(None, "Sector", "Chip", "Page"))
    sp.add_argument("--no-verify", action="store_true")
    sp.add_argument("--run", action="store_true", help="resetAndRunAfterFlash=true")

    sp = sub.add_parser("erase", help="POST /api/v1/flash/erase")
    sp.add_argument("--mode", default="Sector", choices=("Sector", "Chip", "Page"))

    sp = sub.add_parser("logs", help="GET /api/v1/audit/logs（打印最近 n 条）")
    sp.add_argument("--n", type=int, default=30)

    sp = sub.add_parser("params", help="GET /api/v1/params")
    sp.add_argument("--prefix", default=None)
    sp.add_argument("--keys", default=None)

    sub.add_parser("params-schema", help="GET /api/v1/params/schema（全部可设参数与约束）")
    sp = sub.add_parser("params-export", help="GET /api/v1/params/export（导出全量参数）")
    sp.add_argument("--out", default=None, help="写入 UTF-8 JSON 文件（避免 PowerShell 重定向产生 UTF-16）")
    sp = sub.add_parser("params-import", help="POST /api/v1/params/import（从 UTF-8 JSON 快照导入，自动跳过只读键）")
    sp.add_argument("file", help="快照 JSON 文件路径（UTF-8）")
    sp = sub.add_parser("params-reset", help="POST /api/v1/params/reset（可只重置某个前缀）")
    sp.add_argument("--prefix", default=None)

    sp = sub.add_parser("set-param", help="PATCH /api/v1/params 单个键")
    sp.add_argument("key")
    sp.add_argument("value")
    sp.add_argument("--dry-run", action="store_true", help="只校验不落盘（dryRun=true）")

    sp = sub.add_parser("rtt-logs", help="GET /api/v1/rtt/logs（带过滤的 RTT 日志）")
    sp.add_argument("--channel", type=int, default=None, help="只取该通道")
    sp.add_argument("--levels", default=None, help="级别过滤，逗号分隔，如 INFO,ERROR")
    sp.add_argument("--regex", default=None, help="正文正则（大小写不敏感，默认错=忽略）")
    sp.add_argument("--since-seq", type=int, default=None, help="只取 seq 大于该值的日志（增量拉取）")
    sp.add_argument("--limit", type=int, default=500, help="最多返回条数 [1,5000]（默认 500）")
    sp.add_argument("--raw", action="store_true", help="按行打印 text 而不是 JSON")

    sp = sub.add_parser("core-reg-write", help="POST /api/v1/core/registers/write（需已 Halt）")
    sp.add_argument("index", type=int)
    sp.add_argument("value")
    sp.add_argument("--core", type=int, default=0)
    sp.add_argument("--no-verify", action="store_true")

    sp = sub.add_parser("reg-batch", help="POST /api/v1/registers/batch/read")
    sp.add_argument("addresses", nargs="+")
    sp.add_argument("--width", type=int, default=4, choices=(1, 2, 4))
    sp.add_argument("--core", type=int, default=0)

    sp = sub.add_parser("get", help="任意 GET，路径如 /api/v1/watch/snapshot")
    sp.add_argument("path")

    sp = sub.add_parser("post", help="任意 POST，正文为 JSON 字符串（省略则 {}）")
    sp.add_argument("path")
    sp.add_argument("json", nargs="?", default="{}")

    sp = sub.add_parser("delete", help="任意 DELETE，路径如 /api/v1/watch/symbols/g_cnt")
    sp.add_argument("path")

    sp = sub.add_parser("check-popup", help="检测 J-Link/SEGGER 原生弹窗")
    sp.add_argument("--seconds", type=float, default=0.0, help="持续检测时长（0=仅一次）")
    sp.add_argument("--interval", type=float, default=200.0, help="轮询间隔毫秒")
    sp.add_argument("--pid", type=int, default=None)

    sp = sub.add_parser("confirm", help="POST /api/v1/ui/confirm-human-action：现场采集自动判定（弹框无按钮）")
    sp.add_argument("--kind", default="custom", choices=("custom", "button", "card", "touch", "restart"),
                    help="检查点类型，决定弹框默认标题")
    sp.add_argument("--title", default=None)
    sp.add_argument("--message", default="", help="提示给操作人员的说明文本")
    sp.add_argument("--hold", type=float, default=60.0,
                    help="判定上限秒（默认 60）；超时按失败结束，不会自动放行")
    sp.add_argument("--var", action="append", default=None,
                    help="变量/符号（可重复）：NAME[=期望] / @ADDR[:TYPE][=期望] / reg:R0[=期望]；"
                         "运算符 = != >= <= > < ~(包含)")
    sp.add_argument("--reg", action="append", default=None,
                    help="内核寄存器（可重复）：R0-R15 / SP / LR / PC / xPSR / MSP / PSP，可带 =期望")
    sp.add_argument("--mem", action="append", default=None,
                    help="显式内存（可重复）：0xADDR[:TYPE][=期望]，如 0x20000000:u32=0xA5A5")
    sp.add_argument("--no-watch", action="store_true",
                    help="默认观测不附带监控变量（默认未给 --var 时把当前 watch 变量带入）")
    sp.add_argument("--no-registers", action="store_true",
                    help="默认观测不附带内核寄存器（仅目标已 Halt 时可读）")
    sp.add_argument("--id", default=None, help="自定义会话 id（便于随后 confirm-cancel 中止）")
    sp.add_argument("--poll-ms", type=int, default=200,
                    help="轮询间隔毫秒（默认 200，范围 50-5000）")
    sp.add_argument("--confirm-text", default=None, help="已废弃：弹框无按钮，保留仅为兼容旧脚本")
    sp.add_argument("--cancel-text", default=None, help="已废弃：弹框无按钮，保留仅为兼容旧脚本")
    sp.add_argument("--auto", action="store_true",
                    help="已废弃：confirm 恒为自动判定，保留仅为兼容旧脚本")

    sp = sub.add_parser("confirm-cancel", help="POST /api/v1/ui/confirm-cancel：中止进行中的自动确认")
    sp.add_argument("--id", required=True, help="要中止的会话 id（由 confirm --id 指定或取自其响应）")

    return p


def main():
    try:
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    except Exception:
        pass
    args = build_parser().parse_args()

    # 调用 skill 的前提：ARMDebugPro 软件必须已打开（网关由其托管）。先显式处理 open-app。
    if args.cmd == "open-app":
        return cmd_open_app(args)

    session = find_session(args.session)

    # check-popup 不强依赖会话
    if args.cmd == "check-popup":
        return cmd_check_popup(args, session)

    # 软件未打开（无会话 / 进程已退出 / 网关不可用）→ 默认拒绝，提示先打开软件；--auto-launch 可自动拉起
    gateway_ok = bool(session and _gateway_ok(session.get("endpoint")))
    if (not gateway_ok) and getattr(args, "auto_launch", False):
        exe = resolve_app_exe(getattr(args, "app", None))
        if exe and os.path.isfile(exe):
            print("软件未打开，--auto-launch 已启用，正在启动 ARMDebugPro：%s" % exe, file=sys.stderr)
            launch_app(exe, headless=False)
            session = _wait_for_session(args.session, timeout=args.timeout)
            gateway_ok = bool(session and _gateway_ok(session.get("endpoint")))
    if not gateway_ok:
        if not session:
            reason = "无 session.json，软件可能未启动"
            hint = ("  请先启动桌面程序（或 `python armpro.py open-app` 自动启动），"
                    "再运行 `python armpro.py wait-ready` 确认就绪。")
        elif pid_alive(session.get("pid")) is False:
            reason = "session.json 存在但进程已退出（pid=%s）" % session.get("pid")
            hint = "  请重新启动 ARMDebugPro（或 `python armpro.py open-app` 自动启动）。"
        else:
            # 进程在、端口在，但 /system/status 无响应：这是后端卡死（常见于 J-Link 调用死锁），
            # 不是“软件未打开”。必须区分，否则会把真实故障误判成没启动软件而反复重启。
            reason = ("进程 pid=%s 存活，但 /api/v1/system/status 无响应——后端可能已卡死"
                      "（典型为 J-Link 调用死锁），不是“软件未打开”" % session.get("pid"))
            hint = ("  先用 `python armpro.py check-popup` 排除原生弹窗；"
                    "若仍无响应，重启 ARMDebugPro（必要时拔插 J-Link 探针）。")
        print("ERROR: 当前网关不可用：%s\n%s\n"
              "  若使用非默认路径，用 `--app` 指定 ARMDebugPro.exe，"
              "或用 `--auto-launch` 让本命令自动拉起软件。"
              % (reason, hint), file=sys.stderr)
        sys.exit(3)

    alive = pid_alive(session.get("pid"))
    if alive is False:
        print("警告：session.json 中的 pid=%s 未在运行，网关可能已退出或已换成新实例。"
              % session.get("pid"), file=sys.stderr)

    cli = Client(session, use_bearer=args.bearer, timeout=args.timeout)
    cmd = args.cmd

    if cmd == "status":
        emit(cli.call("GET", "/api/v1/system/status"), args.json)

    elif cmd == "preflight":
        cmd_preflight(cli, args)

    elif cmd == "doctor":
        st = cli.call("GET", "/api/v1/system/status")
        emit(st, args.json)
        lg = cli.call("GET", "/api/v1/audit/logs")
        if lg.get("ok"):
            items = (lg.get("data") or [])[-8:]
            print("\n最近日志:")
            for it in items:
                print("  %s [%s] %s" % (it.get("ts", ""), it.get("level", ""), it.get("message", "")))
        hits = find_jlink_popups(session.get("pid"))
        print("\n弹窗自检: %s" % ("检出 %d 个!" % len(hits) if hits else "无"))

    elif cmd == "wait-ready":
        deadline = time.time() + args.timeout
        while time.time() < deadline:
            env = cli.call("GET", "/api/v1/system/status")
            if env.get("ok"):
                print("READY %s" % cli.base)
                emit(env, args.json)
                return
            time.sleep(args.interval)
        print("TIMEOUT: 网关 %s 在 %.0fs 内未就绪" % (cli.base, args.timeout), file=sys.stderr)
        sys.exit(3)

    elif cmd == "connect":
        emit(cli.call("POST", "/api/v1/probe/connect",
                      {"resetUnderConnect": bool(args.reset)}), args.json)

    elif cmd == "disconnect":
        emit(cli.call("POST", "/api/v1/probe/disconnect", {}), args.json)

    elif cmd in ("halt", "run", "reset", "resetandhalt"):
        emit(cli.call("POST", "/api/v1/core/control",
                      {"action": cmd, "coreIndex": args.core, "syncAllCores": bool(args.sync_all)}),
             args.json)

    elif cmd == "core-reg-write":
        emit(cli.call("POST", "/api/v1/core/registers/write",
                      {"index": args.index, "value": args.value, "coreIndex": args.core,
                       "verify": not args.no_verify}), args.json)

    elif cmd == "reg-batch":
        items = [{"address": a, "width": args.width} for a in args.addresses]
        emit(cli.call("POST", "/api/v1/registers/batch/read",
                      {"items": items, "coreIndex": args.core}), args.json)

    elif cmd == "core-regs":
        emit(cli.call("GET", "/api/v1/core/registers?coreIndex=%d" % args.core), args.json)

    elif cmd == "reg-read":
        emit(cli.call("GET", "/api/v1/registers/read?address=%s&width=%d&coreIndex=%d"
                      % (args.address, args.width, args.core)), args.json)

    elif cmd == "reg-write":
        body = {"address": args.address, "value": args.value, "width": args.width,
                "coreIndex": args.core, "verify": not args.no_verify}
        if args.mask:
            body["mask"] = args.mask
        emit(cli.call("POST", "/api/v1/registers/write", body), args.json)

    elif cmd == "mem-read":
        emit(cli.call("GET", "/api/v1/memory/read?address=%s&length=%d&coreIndex=%d"
                      % (args.address, args.length, args.core)), args.json)

    elif cmd == "mem-write":
        emit(cli.call("POST", "/api/v1/memory/write",
                      {"address": args.address, "data": args.hexdata}), args.json)

    elif cmd == "mem-search":
        q = ["startAddress=%s" % urllib.parse.quote(args.address, safe=""),
             "length=%d" % args.length,
             "pattern=%s" % urllib.parse.quote(args.pattern, safe="")]
        if args.encoding != "auto":
            q.append("encoding=%s" % args.encoding)
        if args.bypass_xip:
            q.append("bypassXipGuard=true")
        emit(cli.call("GET", "/api/v1/memory/search?" + "&".join(q)), args.json)

    elif cmd == "diag":
        emit(cli.call("POST", "/api/v1/diagnostics/run", {}), args.json)

    elif cmd == "diag-report":
        emit(cli.call("GET", "/api/v1/diagnostics/report"), args.json)

    elif cmd == "rtt-logs":
        q = ["limit=%d" % args.limit]
        if args.channel is not None:
            q.append("channel=%d" % args.channel)
        if args.levels:
            q.append("levels=%s" % urllib.parse.quote(args.levels, safe=","))
        if args.regex:
            q.append("regex=%s" % urllib.parse.quote(args.regex, safe=""))
        if args.since_seq is not None:
            q.append("sinceSeq=%d" % args.since_seq)
        env = cli.call("GET", "/api/v1/rtt/logs?" + "&".join(q))
        if args.raw:
            if env.get("ok"):
                for it in (env.get("data") or []):
                    print("%s [%s] ch%d %s" % (it.get("ts", ""), it.get("level", ""),
                                               it.get("ch", 0), it.get("text", "")))
            else:
                emit(env)
        else:
            emit(env, args.json)

    elif cmd == "flash":
        body = {"filePath": args.file, "verify": not args.no_verify,
                "resetAndRun": bool(args.run)}
        if args.erase_mode:
            body["eraseMode"] = args.erase_mode
        emit(cli.call("POST", "/api/v1/flash/program", body), args.json)

    elif cmd == "erase":
        emit(cli.call("POST", "/api/v1/flash/erase", {"eraseMode": args.mode}), args.json)

    elif cmd == "logs":
        env = cli.call("GET", "/api/v1/audit/logs")
        if args.json:
            emit(env, True)
        elif env.get("ok"):
            items = (env.get("data") or [])[-args.n:]
            for it in items:
                print("%s [%s] %s" % (it.get("ts", ""), it.get("level", ""), it.get("message", "")))
        else:
            emit(env)

    elif cmd == "params":
        q = []
        if args.prefix:
            q.append("prefix=%s" % args.prefix)
        if args.keys:
            q.append("keys=%s" % args.keys)
        path = "/api/v1/params" + (("?" + "&".join(q)) if q else "")
        emit(cli.call("GET", path), args.json)

    elif cmd == "set-param":
        emit(cli.call("PATCH", "/api/v1/params",
                      {"updates": {args.key: parse_scalar(args.value)},
                       "dryRun": bool(args.dry_run)}), args.json)

    elif cmd == "params-schema":
        emit(cli.call("GET", "/api/v1/params/schema"), args.json)

    elif cmd == "params-export":
        env = cli.call("GET", "/api/v1/params/export")
        if args.out and env.get("ok"):
            data = env.get("data") or {}
            try:
                with open(args.out, "w", encoding="utf-8") as f:
                    json.dump(data, f, ensure_ascii=False, indent=2)
            except OSError as e:
                print("写入快照文件失败：%s（%s）" % (args.out, e), file=sys.stderr)
                sys.exit(2)
            print("已导出参数快照到 %s（UTF-8，%d 项）" % (args.out, len(data)))
        else:
            emit(env, args.json)

    elif cmd == "params-import":
        try:
            with open(args.file, "r", encoding="utf-8") as f:
                payload = json.load(f)
        except FileNotFoundError:
            print("快照文件不存在：%s" % args.file, file=sys.stderr)
            sys.exit(2)
        except (json.JSONDecodeError, UnicodeDecodeError) as e:
            print("快照文件不是有效 UTF-8 JSON：%s（%s）" % (args.file, e), file=sys.stderr)
            sys.exit(2)
        emit(cli.call("POST", "/api/v1/params/import", payload), args.json)

    elif cmd == "params-reset":
        body = {}
        if args.prefix:
            body["prefix"] = args.prefix
        emit(cli.call("POST", "/api/v1/params/reset", body), args.json)

    elif cmd == "confirm":
        # 弹框只做采集展示（无任何按钮），判定完全由网关完成
        body = {"kind": args.kind, "message": args.message,
                "timeoutMs": int(max(1.0, args.hold) * 1000),
                "pollIntervalMs": max(50, min(5000, int(args.poll_ms)))}
        if args.title:
            body["title"] = args.title
        if args.id:
            body["id"] = args.id
        if args.var:
            body["variables"] = list(args.var)
        if args.mem:
            body["memory"] = list(args.mem)
        if args.reg:
            body["registers"] = list(args.reg)
        if not (args.var or args.mem or args.reg) and args.no_watch:
            body["includeWatch"] = False
        if args.no_registers:
            body["includeRegisters"] = False

        # 无期望值 → 网关按「相对基线发生变化」判定；此时必须有可读基线，否则 409
        has_expect = any(
            op in str(spec)
            for spec in list(args.var or []) + list(args.reg or []) + list(args.mem or [])
            for op in ("!=", ">=", "<=", "==", "=", ">", "<", "~"))
        if not has_expect:
            print("提示：未提供期望值，网关将按「变量/内存/寄存器相对基线变化」判定；"
                  "若全部不可读会返回 409 CONFIRM_FAILED。", file=sys.stderr)
        if args.auto:
            print("提示：--auto 已废弃，confirm 恒为自动判定（弹框无确定/取消按钮）。", file=sys.stderr)

        # 该请求会阻塞到判定结束或超时，客户端超时须覆盖 hold + 缓冲
        cli.timeout = max(cli.timeout, args.hold + 5.0)
        env = cli.call("POST", "/api/v1/ui/confirm-human-action", body)
        if args.json:
            emit(env, True)
        elif env.get("ok"):
            data = env.get("data") or {}
            reason = data.get("reason") or ""
            verdict = {
                "auto-confirmed": "自动确认通过（期望值已满足）",
                "auto-changed": "自动确认通过（检测到变量/内存/寄存器变化）",
                "auto-timeout": "自动确认超时（判定条件未满足，按失败处理）",
                "auto-cancelled": "自动确认已取消",
            }.get(reason, "自动确认结束（%s）" % (reason or "unknown"))
            print("%s  id=%s  mode=%s  耗时 %.1fs" % (
                verdict, data.get("id"), data.get("mode"), (data.get("elapsedMs") or 0) / 1000.0))
            vars_ = data.get("variables") or []
            ops = {"ne": "!=", "gt": ">", "lt": "<", "ge": ">=", "le": "<=", "contains": "包含"}
            srcs = {"watch": "变量", "symbol": "变量", "address": "内存",
                    "memory": "内存", "register": "寄存器"}
            for v in vars_:
                before = (v.get("before") or {}).get("display")
                after = (v.get("after") or {}).get("display")
                exp = v.get("expect")
                if exp is None:
                    exp_txt = "无期望"
                else:
                    op = ops.get(v.get("compare") or "eq", "")
                    exp_txt = "期望 %s%s" % (op + " " if op else "", exp)
                flags = []
                if v.get("changed"):
                    flags.append("已变化")
                if v.get("matched") is False:
                    flags.append("不符合预期")
                if v.get("error"):
                    flags.append(str(v.get("error")))
                print("  - [%s] %s @%s: %s -> %s  [%s] %s%s" % (
                    srcs.get(v.get("source") or "", v.get("source") or "-"),
                    v.get("name"), v.get("address") or "-", before, after,
                    v.get("status"), exp_txt,
                    "  (" + ", ".join(flags) + ")" if flags else ""))
            if vars_:
                if data.get("expectCount"):
                    print("期望值校验: %s/%s 符合（allMatched=%s）" % (
                        data.get("matchedCount"), data.get("expectCount"), data.get("allMatched")))
                else:
                    print("变化检测: %s 项发生变化（未提供期望值）" % data.get("changedCount"))
            if not data.get("confirmed"):
                sys.exit(1)
        else:
            err = env.get("error") or {}
            if err.get("code") == "CONFIRM_FAILED":
                print("提示：CONFIRM_FAILED = 没有任何可读观测项（探针未连接 / 内核未 Halt / "
                      "符号未解析）；请先确认连接状态，或改用带期望值的写法。", file=sys.stderr)
            emit(env)

    elif cmd == "confirm-cancel":
        env = cli.call("POST", "/api/v1/ui/confirm-cancel", {"id": args.id})
        if args.json:
            emit(env, True)
        elif env.get("ok"):
            data = env.get("data") or {}
            print("中止请求已提交: id=%s  cancelled=%s%s" % (
                data.get("id"), data.get("cancelled"),
                "" if data.get("cancelled") else "（该 id 当前没有正在进行的确认会话）"))
            if not data.get("cancelled"):
                sys.exit(1)
        else:
            emit(env)

    elif cmd == "get":
        emit(cli.call("GET", args.path), args.json)

    elif cmd == "post":
        try:
            body = json.loads(args.json)
        except json.JSONDecodeError:
            print("post 的 JSON 参数无法解析：%s" % args.json, file=sys.stderr)
            sys.exit(2)
        emit(cli.call("POST", args.path, body), args.json)

    elif cmd == "delete":
        emit(cli.call("DELETE", args.path), args.json)


if __name__ == "__main__":
    main()

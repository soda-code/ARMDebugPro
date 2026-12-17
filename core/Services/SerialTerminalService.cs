using System.IO.Ports;
using System.Text;

namespace ArmDebugPro.Core.Services;

/// <summary>终端一行：Tx=true 表示本机下发的数据，false 表示从串口收到的数据。</summary>
public sealed record SerialTerminalLine(long Seq, string Ts, string Text, bool Tx);

/// <summary>
/// 串口 / RS485 终端服务：打开 COM 口后后台线程按行切分接收数据，网关按 seq 拉取增量。
/// RS485 复用同一实现（USB-RS485 转换器在硬件层做半双工方向切换，发送前后置 DTR/RTS）。
/// </summary>
public sealed class SerialTerminalService : IDisposable
{
    private const int MaxLines = 2000;
    private const int FlushIdleMs = 250;

    private readonly object _sync = new();
    private readonly Queue<SerialTerminalLine> _lines = new();
    private SerialPort? _port;
    private Thread? _worker;
    private volatile bool _running;
    private long _seq;
    private long _rxBytes;
    private long _txBytes;
    private string _error = "";

    public bool IsOpen
    {
        get { lock (_sync) return _port?.IsOpen == true; }
    }

    public static IReadOnlyList<string> Ports()
    {
        try
        {
            return SerialPort.GetPortNames()
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public object Status()
    {
        lock (_sync)
        {
            return new
            {
                open = _port?.IsOpen == true,
                port = _port?.PortName ?? "",
                baudRate = _port?.BaudRate ?? 0,
                dataBits = _port?.DataBits ?? 8,
                parity = _port?.Parity.ToString() ?? "None",
                stopBits = _port?.StopBits.ToString() ?? "One",
                rxBytes = _rxBytes,
                txBytes = _txBytes,
                buffered = _lines.Count,
                lastSeq = _seq,
                dtr = _port?.DtrEnable ?? false,
                rts = _port?.RtsEnable ?? false,
                error = _error
            };
        }
    }

    /// <summary>
    /// 打开串口。<paramref name="assertDtrRts"/> 默认 false：
    /// CH340/CP210x/FT232 等 USB-UART 在打开句柄瞬间会把 DTR/RTS 拉到有效电平，
    /// 而多数开发板把 DTR 经电容接 MCU 的 NRST（Arduino/ESP 风格），会导致「一开串口就复位」。
    /// 只有用户显式勾选（部分 USB-RS485 适配器靠 DTR/RTS 供电或做方向）时才置位。
    /// </summary>
    public (bool Ok, string? Error) Open(string portName, int baudRate, int dataBits, string parity, string stopBits, bool assertDtrRts = false)
    {
        portName = (portName ?? "").Trim().ToUpperInvariant();
        if (portName.Length == 0)
            return (false, "SERIAL_PORT_REQUIRED");
        if (!portName.StartsWith("COM", StringComparison.Ordinal))
            return (false, "SERIAL_PORT_INVALID");
        if (baudRate is < 300 or > 4_000_000)
            return (false, "SERIAL_BAUD_INVALID");

        if (!Enum.TryParse<Parity>(parity ?? "None", true, out var parityEnum))
            parityEnum = Parity.None;
        stopBits = string.IsNullOrWhiteSpace(stopBits) ? "One" : stopBits;
        if (!Enum.TryParse<StopBits>(stopBits, true, out var stopEnum))
            stopEnum = StopBits.One;
        dataBits = dataBits is >= 5 and <= 8 ? dataBits : 8;

        lock (_sync)
        {
            // 参数完全一致时不重开，避免打断接收缓冲
            if (_port is { IsOpen: true } p
                && p.PortName.Equals(portName, StringComparison.OrdinalIgnoreCase)
                && p.BaudRate == baudRate
                && p.DataBits == dataBits
                && p.Parity == parityEnum
                && p.StopBits == stopEnum)
            {
                if (assertDtrRts && (!p.DtrEnable || !p.RtsEnable))
                {
                    try { p.DtrEnable = true; p.RtsEnable = true; } catch { /* ignore */ }
                }
                return (true, null);
            }
        }

        // 必须在锁外关闭旧端口：读线程的 Enqueue 也要拿同一把锁，持锁 Join 会互相等待
        Close();

        try
        {
            var port = new SerialPort(portName, baudRate, parityEnum, dataBits, stopEnum)
            {
                ReadTimeout = 60,
                WriteTimeout = 1000,
                ReadBufferSize = 8192,
                WriteBufferSize = 8192,
                Encoding = Encoding.UTF8,
                NewLine = "\n"
            };

            port.Open();

            // 默认完全不写 DTR/RTS：板子把 DTR 经电容接 NRST（Arduino / CH340 一键下载电路）时，
            // 这两根线任何电平变化都会触发一次复位。只有用户显式勾选（RS485 适配器供电/控向）才置位。
            if (assertDtrRts)
            {
                try { port.DtrEnable = true; port.RtsEnable = true; } catch { /* 虚拟串口可能不支持 */ }
            }

            port.DiscardInBuffer();
            port.DiscardOutBuffer();

            var worker = new Thread(() => ReadLoop(port))
            {
                IsBackground = true,
                Name = $"serial-{portName}"
            };

            lock (_sync)
            {
                _port = port;
                _error = "";
                _running = true;
                _worker = worker;
            }

            worker.Start();
            return (true, null);
        }
        catch (UnauthorizedAccessException)
        {
            _error = "SERIAL_PORT_BUSY";
            return (false, "SERIAL_PORT_BUSY");
        }
        catch (ArgumentException)
        {
            _error = "SERIAL_PORT_INVALID";
            return (false, "SERIAL_PORT_INVALID");
        }
        catch (IOException ex)
        {
            _error = "SERIAL_OPEN_FAILED: " + ex.Message;
            return (false, _error);
        }
        catch (Exception ex)
        {
            _error = "SERIAL_OPEN_FAILED: " + ex.Message;
            return (false, _error);
        }
    }

    public void Close()
    {
        SerialPort? port;
        Thread? worker;
        lock (_sync)
        {
            _running = false;
            port = _port;
            worker = _worker;
            _port = null;
            _worker = null;
        }

        try { port?.Close(); } catch { /* ignore */ }
        try { port?.Dispose(); } catch { /* ignore */ }

        // 读线程会被 ReadTimeout 唤醒，最多等待 500ms，避免 UI 关闭时长时间挂起（此处不持锁，避免死锁）
        if (worker is not null)
        {
            try { if (worker.IsAlive) worker.Join(500); } catch { /* ignore */ }
        }
    }

    private void ReadLoop(SerialPort port)
    {
        var pending = new StringBuilder(256);
        var lastRx = DateTime.UtcNow;

        try
        {
            while (_running)
            {
                // 端口被 Close/Dispose 后访问 IsOpen 会抛异常，这里必须自保护
                bool open;
                try { open = port.IsOpen; } catch { open = false; }
                if (!open) break;

                string chunk = "";
                try
                {
                    chunk = port.ReadExisting();
                }
                catch (TimeoutException)
                {
                    // 正常：这段时间没有数据
                }
                catch (Exception ex)
                {
                    // 主动关闭时端口已释放，属正常退出，不记录错误
                    if (_running) { lock (_sync) _error = "SERIAL_READ_FAILED: " + ex.Message; }
                    break;
                }

                if (chunk.Length > 0)
                {
                    lock (_sync) _rxBytes += Encoding.UTF8.GetByteCount(chunk);
                    pending.Append(chunk);
                    lastRx = DateTime.UtcNow;
                    DrainLines(pending, force: false);
                }
                else if (pending.Length > 0 && (DateTime.UtcNow - lastRx).TotalMilliseconds > FlushIdleMs)
                {
                    // 无换行结尾的半包：空闲 250ms 后作为一行输出
                    DrainLines(pending, force: true);
                }

                if (pending.Length > 4096) DrainLines(pending, force: true);
                Thread.Sleep(20);
            }
        }
        catch
        {
            // 后台线程的异常绝不能外泄：未捕获异常会直接终止整个进程
        }
        finally
        {
            try
            {
                if (pending.Length > 0) Enqueue(pending.ToString().TrimEnd('\r', '\n', '\0'), false);
            }
            catch
            {
                // ignore
            }
        }
    }

    private void DrainLines(StringBuilder pending, bool force)
    {
        while (true)
        {
            var text = pending.ToString();
            int idx = text.IndexOf('\n');
            if (idx < 0)
            {
                if (!force || text.Length == 0) return;
                pending.Clear();
                Enqueue(text.TrimEnd('\r', '\0'), false);
                return;
            }

            var line = text[..idx].TrimEnd('\r', '\0');
            pending.Remove(0, idx + 1);
            if (line.Length > 0) Enqueue(line, false);
        }
    }

    private void Enqueue(string text, bool tx)
    {
        if (string.IsNullOrEmpty(text)) return;
        lock (_sync)
        {
            _lines.Enqueue(new SerialTerminalLine(++_seq, DateTime.Now.ToString("HH:mm:ss.fff"), text, tx));
            while (_lines.Count > MaxLines) _lines.Dequeue();
        }
    }

    public IReadOnlyList<SerialTerminalLine> ReadAfter(long afterSeq, int limit)
    {
        limit = Math.Clamp(limit, 1, 500);
        lock (_sync)
        {
            return _lines.Where(l => l.Seq > afterSeq).Take(limit).ToArray();
        }
    }

    public (bool Ok, string? Error, int Bytes) Write(string text, bool hex, bool appendCrLf)
    {
        lock (_sync)
        {
            if (_port?.IsOpen != true)
                return (false, "SERIAL_NOT_OPEN", 0);

            byte[] payload;
            if (hex)
            {
                var parsed = ParseHex(text);
                if (parsed is null) return (false, "SERIAL_HEX_INVALID", 0);
                payload = parsed;
            }
            else
            {
                var body = appendCrLf ? text + "\r\n" : text;
                payload = Encoding.UTF8.GetBytes(body);
            }

            if (payload.Length == 0) return (false, "SERIAL_EMPTY_PAYLOAD", 0);

            try
            {
                _port.Write(payload, 0, payload.Length);
                _txBytes += payload.Length;
                _error = "";
            }
            catch (Exception ex)
            {
                _error = "SERIAL_WRITE_FAILED: " + ex.Message;
                return (false, _error, 0);
            }
        }

        Enqueue(text, true);
        return (true, null, text.Length);
    }

    private static byte[]? ParseHex(string text)
    {
        var clean = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch) || ch == ',' || ch == '-') continue;
            if (!Uri.IsHexDigit(ch)) return null;
            clean.Append(ch);
        }
        if (clean.Length == 0 || clean.Length % 2 != 0) return null;

        var bytes = new byte[clean.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = Convert.ToByte(clean.ToString(i * 2, 2), 16);
        return bytes;
    }

    public void Dispose()
    {
        Close();
        lock (_sync) _lines.Clear();
    }
}

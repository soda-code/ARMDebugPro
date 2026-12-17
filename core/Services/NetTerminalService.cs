using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ArmDebugPro.Core.Services;

/// <summary>网络终端一行：Tx=true 表示本机下发，false 表示远端返回的数据包。</summary>
public sealed record NetTerminalLine(long Seq, string Ts, bool Tx, string Hex, string Ascii, int Length);

/// <summary>
/// lwIP / 以太网调试终端：以 TCP 客户端、TCP 服务端或 UDP 方式与目标板（lwIP 协议栈）通信。
/// 接收在后台线程按包切分成行，网关按 seq 拉取增量，模型与串口终端一致。
/// </summary>
public sealed class NetTerminalService : IDisposable
{
    private const int MaxLines = 2000;
    private const int MaxHexBytes = 256;
    private const int MaxAsciiChars = 160;

    private readonly object _sync = new();
    private readonly Queue<NetTerminalLine> _lines = new();
    private TcpClient? _tcp;
    private TcpListener? _listener;
    private UdpClient? _udp;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Thread? _rx;
    private long _seq;
    private long _rxBytes;
    private long _txBytes;
    private string _mode = "";
    private string _peer = "";
    private string _local = "";
    private string _error = "";
    private volatile bool _open;

    public bool IsOpen { get { lock (_sync) return _open; } }
    public string Mode { get { lock (_sync) return _mode; } }
    public string Peer { get { lock (_sync) return _peer; } }
    public string Local { get { lock (_sync) return _local; } }
    public string LastError { get { lock (_sync) return _error; } }

    /// <summary>打开连接。mode：tcp-client / tcp-server / udp；host 为本机模式下的远端地址。</summary>
    public (bool Ok, string Message) Open(string mode, string host, int port)
    {
        Close();
        if (port is < 1 or > 65535) return (false, "端口需在 1~65535 之间");
        try
        {
            _cts = new CancellationTokenSource();
            switch (mode)
            {
                case "tcp-server":
                {
                    _listener = new TcpListener(IPAddress.Any, port);
                    _listener.Start();
                    lock (_sync)
                    {
                        _mode = mode;
                        _local = $"0.0.0.0:{port}";
                        _peer = "等待客户端连接…";
                        _error = "";
                        _open = true;
                    }
                    _rx = new Thread(() => AcceptLoop(_cts.Token)) { IsBackground = true, Name = "net-accept" };
                    _rx.Start();
                    AddLine(new byte[0], false, $"已监听 0.0.0.0:{port}，等待目标板（lwIP）或调试客户端接入");
                    return (true, $"TCP 服务端已监听 {port}");
                }
                case "tcp-client":
                {
                    var client = new TcpClient();
                    var task = client.ConnectAsync(host, port);
                    if (!task.Wait(4000)) { client.Dispose(); return (false, $"连接 {host}:{port} 超时"); }
                    _tcp = client;
                    _stream = client.GetStream();
                    lock (_sync)
                    {
                        _mode = mode;
                        _peer = $"{host}:{port}";
                        _local = client.Client.LocalEndPoint?.ToString() ?? "";
                        _error = "";
                        _open = true;
                    }
                    _rx = new Thread(() => ReceiveLoop(_cts.Token)) { IsBackground = true, Name = "net-rx" };
                    _rx.Start();
                    AddLine(new byte[0], false, $"已连接 {host}:{port}");
                    return (true, $"已连接 {host}:{port}");
                }
                case "udp":
                {
                    var udp = new UdpClient();
                    udp.Connect(host, port);
                    _udp = udp;
                    lock (_sync)
                    {
                        _mode = mode;
                        _peer = $"{host}:{port}";
                        _local = udp.Client.LocalEndPoint?.ToString() ?? "";
                        _error = "";
                        _open = true;
                    }
                    _rx = new Thread(() => ReceiveLoop(_cts.Token)) { IsBackground = true, Name = "net-rx" };
                    _rx.Start();
                    AddLine(new byte[0], false, $"UDP 已绑定远端 {host}:{port}");
                    return (true, $"UDP 目标 {host}:{port}");
                }
                default:
                    return (false, $"未知模式：{mode}");
            }
        }
        catch (Exception ex)
        {
            Close();
            lock (_sync) { _error = ex.Message; }
            return (false, ex.Message);
        }
    }

    public void Close()
    {
        var cts = _cts;
        _cts = null;
        try { cts?.Cancel(); } catch { }
        try { _stream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        try { _udp?.Dispose(); } catch { }
        try { _listener?.Stop(); } catch { }
        _stream = null;
        _tcp = null;
        _udp = null;
        _listener = null;
        lock (_sync)
        {
            if (_open) AddLineLocked(new byte[0], false, "连接已关闭");
            _open = false;
            _mode = "";
            _peer = "";
            _local = "";
        }
    }

    /// <summary>发送一段字节；hex 参数由调用方解码后传入原始字节。</summary>
    public (bool Ok, string Message) Send(byte[] data)
    {
        if (data.Length == 0) return (false, "发送内容为空");
        if (!IsOpen) return (false, "尚未建立连接");
        try
        {
            string mode;
            lock (_sync) mode = _mode;
            if (mode == "udp")
            {
                if (_udp == null) return (false, "UDP 未就绪");
                _udp.Send(data, data.Length);
            }
            else
            {
                if (_stream == null) return (false, mode == "tcp-server" ? "等待客户端接入后再发送" : "TCP 未就绪");
                _stream.Write(data, 0, data.Length);
                _stream.Flush();
            }
            Interlocked.Add(ref _txBytes, data.Length);
            AddLine(data, true, data.Length == 0 ? "(空包)" : "");
            return (true, $"已发送 {data.Length} B");
        }
        catch (Exception ex)
        {
            lock (_sync) { _error = ex.Message; }
            return (false, ex.Message);
        }
    }

    /// <summary>返回 sinceSeq 之后的新行与统计信息，供前端轮询增量。</summary>
    public object Snapshot(long sinceSeq, int maxLines)
    {
        List<NetTerminalLine> fresh;
        lock (_sync)
        {
            fresh = _lines.Where(l => l.Seq > sinceSeq).TakeLast(Math.Clamp(maxLines, 1, MaxLines)).ToList();
        }
        return new
        {
            open = IsOpen,
            mode = Mode,
            peer = Peer,
            local = Local,
            error = LastError,
            rxBytes = Interlocked.Read(ref _rxBytes),
            txBytes = Interlocked.Read(ref _txBytes),
            seq = Interlocked.Read(ref _seq),
            lines = fresh.Select(l => new { seq = l.Seq, ts = l.Ts, tx = l.Tx, hex = l.Hex, ascii = l.Ascii, length = l.Length }),
        };
    }

    private void AcceptLoop(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && _listener != null)
            {
                var client = _listener.AcceptTcpClient();
                _tcp = client;
                _stream = client.GetStream();
                lock (_sync) { _peer = client.Client.RemoteEndPoint?.ToString() ?? "client"; }
                AddLine(new byte[0], false, $"客户端已接入：{_peer}");
                ReceiveLoop(token);
                lock (_sync) { _peer = "等待客户端连接…"; }
                if (token.IsCancellationRequested) break;
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or InvalidOperationException)
        {
            if (!token.IsCancellationRequested) lock (_sync) { _error = ex.Message; }
        }
    }

    private void ReceiveLoop(CancellationToken token)
    {
        var buffer = new byte[4096];
        while (!token.IsCancellationRequested)
        {
            try
            {
                int n;
                if (_udp != null)
                {
                    var remote = new IPEndPoint(IPAddress.Any, 0);
                    var data = _udp.Receive(ref remote);
                    n = data.Length;
                    if (n > 0)
                    {
                        Interlocked.Add(ref _rxBytes, n);
                        AddLine(data, false, "");
                    }
                    continue;
                }
                var stream = _stream;
                if (stream == null) break;
                n = stream.Read(buffer, 0, buffer.Length);
                if (n <= 0) { AddLine(new byte[0], false, "远端已关闭连接"); break; }
                Interlocked.Add(ref _rxBytes, n);
                AddLine(buffer.AsSpan(0, n).ToArray(), false, "");
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
            {
                if (!token.IsCancellationRequested) lock (_sync) { _error = ex.Message; }
                break;
            }
        }
    }

    private void AddLine(byte[] data, bool tx, string note)
    {
        lock (_sync) AddLineLocked(data, tx, note);
    }

    private void AddLineLocked(byte[] data, bool tx, string note)
    {
        var hex = data.Length == 0
            ? (string.IsNullOrEmpty(note) ? "(空)" : note)
            : string.Join(' ', data.Take(MaxHexBytes).Select(b => b.ToString("X2")))
              + (data.Length > MaxHexBytes ? $" …(+{data.Length - MaxHexBytes} B)" : "");
        var ascii = data.Length == 0
            ? ""
            : new string(data.Take(MaxAsciiChars).Select(b => b is >= 0x20 and <= 0x7E ? (char)b : '.').ToArray());
        _lines.Enqueue(new NetTerminalLine(++_seq, DateTime.Now.ToString("HH:mm:ss.fff"), tx, hex, ascii, data.Length));
        while (_lines.Count > MaxLines) _lines.Dequeue();
    }

    public void Dispose()
    {
        Close();
        _cts?.Dispose();
    }
}
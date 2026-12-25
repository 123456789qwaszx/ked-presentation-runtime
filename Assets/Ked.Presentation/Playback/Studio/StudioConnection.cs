using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Studio가 새로 시작한 프로세스만 연결한다. Tools의 시각 미리보기 연결과 서로 끊지 않는다.
public sealed class StudioConnection : IDisposable
{
    public readonly StudioDisplay Display;
    private readonly TcpClient _client = new();
    private volatile bool _closed;
    private JObject _latest;
    private JObject _pending;
    private readonly TemplateLaunch _launch;
    private readonly int _port;
    private readonly System.Diagnostics.Stopwatch _timer = System.Diagnostics.Stopwatch.StartNew();
    private long _sentRevision, _sentEdit, _sentChange, _nextReport;
    public bool Closed => _closed;

    public static StudioConnection Open(TemplateLaunch launch)
    {
        if (launch == null || launch.Distribution || !launch.Supports("display")) return null;
        string setting = Environment.GetEnvironmentVariable("KED_STUDIO_READING");
        if (setting == null) return null;
        string[] parts = setting.Split(':');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int port) || port < 1 || port > 65535 ||
            !TemplateLaunch.Id(parts[1]) || !Guid.TryParseExact(parts[2], "N", out _))
            return null;
        try
        {
            if (!launch.First(parts[2])) return null;
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            return new StudioConnection(launch, port, new StudioDisplay(parts[1], launch.ProjectId, parts[2],
                current.Id, launch.Supports("replaceText")));
        }
        catch (Exception e) when (e is SocketException || e is IOException || e is PlatformNotSupportedException)
        {
            return null;
        }
    }

    private StudioConnection(TemplateLaunch launch, int port, StudioDisplay display)
    {
        _launch = launch;
        Display = display;
        _port = port;
        new Thread(Run) { IsBackground = true, Name = "Ked Studio reading" }.Start();
    }

    // Unity에서 화면을 확인한 뒤에만 새 응답을 내보낸다. 멈춘 화면을 연결 스레드가 대신 확인할 수 없다.
    public void Tick(Func<string, bool> replace)
    {
        if (_closed) return;
        var pending = Interlocked.Exchange(ref _pending, null);
        if (pending != null)
        {
            try { if (_launch.Current()) Display.Apply(pending, replace); else Dispose(); }
            catch (Exception) { Dispose(); return; }
        }
        long now = _timer.ElapsedMilliseconds;
        if (_sentRevision == Display.Revision && _sentEdit == Display.Edit && _sentChange == Display.ReportChange && now < _nextReport) return;
        _sentRevision = Display.Revision;
        _sentEdit = Display.Edit;
        _sentChange = Display.ReportChange;
        _nextReport = now + 1000;
        Interlocked.Exchange(ref _latest, Display.Snapshot());
    }

    private void Run()
    {
        try
        {
            _client.Connect(IPAddress.Loopback, _port);
            _client.ReceiveTimeout = _client.SendTimeout = 3000;
            _client.NoDelay = true;
            using var stream = _client.GetStream();
            while (!_closed)
            {
                var snapshot = Interlocked.Exchange(ref _latest, null);
                if (snapshot != null)
                {
                    LivePreviewServer.WriteStudioReport(stream, snapshot);
                    JObject reply = LivePreviewServer.Read(stream);
                    if (reply["edit"] != null) Interlocked.Exchange(ref _pending, reply);
                }
                Thread.Sleep(40);
            }
        }
        catch (Exception e) when (e is IOException || e is SocketException || e is InvalidOperationException ||
                                   e is JsonException || e is ObjectDisposedException || e is ArgumentException)
        {
            // Studio를 닫아도 일반 재생을 계속한다.
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        _closed = true;
        _client.Close();
    }
}

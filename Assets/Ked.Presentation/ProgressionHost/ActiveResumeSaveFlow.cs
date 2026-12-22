// LineDisplayed에 연결한다. 수동 슬롯과 동일한 경로와 줄 좌표를 쓴다.
public sealed class ActiveResumeSaveFlow
{
    private readonly ProgressionSaveBridge _bridge;
    private readonly IProgressionSaveHost _host;

    public ActiveResumeSaveFlow(ProgressionSaveBridge bridge, IProgressionSaveHost host)
    {
        _bridge = bridge;
        _host = host;
    }

    public bool WriteFailed { get; private set; }
    public event System.Action<bool> WriteStatusChanged;

    public void Update()
    {
        if (!_host.IsRunning || _host.IsPreview || !_bridge.TryCapture(out string point, out _)) return;
        bool failed = false;
        try { _bridge.Coordinator.UpdateResumePoint(_host.PendingPath, point); }
        catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
        {
            failed = true;
            if (!WriteFailed) UnityEngine.Debug.LogWarning("[저장] 자동 저장 보류. " + e.Message);
        }
        if (failed == WriteFailed) return;
        WriteFailed = failed;
        WriteStatusChanged?.Invoke(failed);
    }
}

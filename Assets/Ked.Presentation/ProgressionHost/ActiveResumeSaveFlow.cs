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

    public void Update()
    {
        if (_host.IsRunning && !_host.IsPreview && _bridge.TryCapture(out string point, out _))
            _bridge.Coordinator.UpdateResumePoint(_host.PendingPath, point);
    }
}

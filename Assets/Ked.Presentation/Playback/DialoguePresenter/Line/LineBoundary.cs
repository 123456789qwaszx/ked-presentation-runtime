using Ked.Presentation.Core;

public readonly struct LineMeta
{
    public readonly string lineId;
    public readonly string charName;
    public readonly string rawText;

    public LineMeta(string lineId, string charName, string rawText)
    {
        this.lineId = lineId;
        this.charName = charName;
        this.rawText = rawText;
    }
}

public sealed class LineBoundary
{
    private readonly BacklogRecorder _backlogRecorder;
    private readonly RollbackHistory _rollbackHistory;

    public LineBoundary(
        BacklogRecorder backlogRecorder,
        RollbackHistory rollbackHistory)
    {
        _backlogRecorder = backlogRecorder;
        _rollbackHistory = rollbackHistory;
    }

    public LineMeta BuildLineMeta(EpisodeLine line)
    {
        // 화자가 없으면 null(지문 · 내레이션).
        return new LineMeta(
            line.Id,
            string.IsNullOrEmpty(line.Speaker) ? null : line.Speaker,
            line.Body);
    }

    public void CommitLineEntered(LineMeta meta, string voiceKey, LineRecordDecision decision)
    {
        if (decision.RecordBacklog)
            _backlogRecorder.Record(meta, voiceKey);

        if (decision.AddRollbackPoint)
            _rollbackHistory.AddRollbackPoint(meta);
    }
}
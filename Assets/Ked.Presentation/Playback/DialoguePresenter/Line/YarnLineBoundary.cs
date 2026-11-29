using Ked.Presentation.Core;

public readonly struct YarnLineMeta
{
    public readonly string lineId;
    public readonly string charName;
    public readonly string rawText;

    public YarnLineMeta(string lineId, string charName, string rawText)
    {
        this.lineId = lineId;
        this.charName = charName;
        this.rawText = rawText;
    }
}

public sealed class YarnLineBoundary
{
    private readonly BacklogRecorder _backlogRecorder;
    private readonly RollbackHistory _rollbackHistory;

    public YarnLineBoundary(
        BacklogRecorder backlogRecorder,
        RollbackHistory rollbackHistory)
    {
        _backlogRecorder = backlogRecorder;
        _rollbackHistory = rollbackHistory;
    }

    public YarnLineMeta BuildLineMeta(EpisodeLine line)
    {
        // 화자가 없으면 null — Yarn의 CharacterName과 같다.
        return new YarnLineMeta(
            line.Id,
            string.IsNullOrEmpty(line.Speaker) ? null : line.Speaker,
            line.Body);
    }

    public void CommitLineEntered(YarnLineMeta meta, string voiceKey, LineRecordDecision decision)
    {
        if (decision.RecordBacklog)
            _backlogRecorder.Record(meta, voiceKey);

        if (decision.AddRollbackPoint)
            _rollbackHistory.AddRollbackPoint(meta);
    }
}
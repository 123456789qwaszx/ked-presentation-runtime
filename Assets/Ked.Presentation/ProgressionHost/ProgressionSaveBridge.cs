using System;
using System.Collections.Generic;
using System.IO;
using Ked.Progression;
using Ked.Progression.Save;
using Newtonsoft.Json;

// 장면 진입, 줄 표시, 장면 확정은 서로 다른 저장 시점이다.
// 추가 상태가 없는 템플릿은 기존 연출 문자열을 그대로 읽고 쓴다.
public sealed class ProgressionSaveBridge : IScenePersistence
{
    public SaveCoordinator Coordinator { get; }
    public PlaybackMemory Memory => _memory;
    private readonly PlaybackMemory _memory;
    private readonly Func<bool> _isPreview;
    private readonly IGameSaveState _game;
    private string _entryState;

    public ProgressionSaveBridge(SaveCoordinator coordinator, PlaybackMemory memory,
        Func<bool> isPreview, IGameSaveState game = null)
    {
        Coordinator = coordinator;
        _memory = memory;
        _isPreview = isPreview;
        _game = game;
    }

    public void EnterScene(string chapterId, ChapterState entryState)
    {
        if (_isPreview())
            return;

        _entryState = _game?.Capture();
        Coordinator.EnterScene(chapterId, entryState, _memory.NextSerial);
    }

    public void CommitScene(string chapterId, SceneCommitResult result, SceneRunOutcome outcome)
    {
        if (_isPreview())
            return;

        // 과거 분기는 진입 당시 상태, 이어하기는 확정 이후 상태를 사용한다.
        Coordinator.CommitScene(chapterId, result, _entryState ?? string.Empty,
            Pack(_memory.CaptureBacklog(), _game?.CaptureAfterCommit(result, outcome)),
            _memory.NextSerial, outcome);
    }

    internal bool TryCapture(out string point, out string preview)
    {
        point = preview = null;
        if (_isPreview() || !_memory.TryCaptureResumePoint(out string line, out preview))
            return false;

        point = Pack(line, _game?.Capture());
        return true;
    }

    internal void ReadPastUnit(DialogueLogEntry entry, SceneRecord origin, out string backlog, out string point)
    {
        _memory.ReadPastUnit(entry, origin.Checkpoint.HostSerialStart, out backlog, out point);
        if (_game == null)
            return;

        backlog = Pack(backlog, origin.HostState);
        if (point != null)
            point = Pack(point, origin.HostState);
    }

    // 검증 시점에는 회차를 전환하거나 실행 상태를 바꾸지 않는다.
    // 콘텐츠 검증은 해당 작품의 진행 그래프를 가진 호스트에 맡긴다.
    public Func<string, string, IReadOnlyList<SavedChoice>, string, int, bool> CheckTarget { get; set; }

    public static bool TryGetLineId(SavedLoadPlan plan, out string id)
    {
        id = null;
        if (plan == null) return false;
        try { id = PlaybackMemory.ReadTarget(plan.HostState).LineId; }
        catch (InvalidDataException) { return false; }
        return true;
    }

    public bool CanRestoreTarget(string chapter, string root, SavedLoadPlan plan)
    {
        if (CheckTarget == null || plan == null) return true;
        var target = PlaybackMemory.ReadTarget(plan.HostState);
        return CheckTarget(chapter, root, plan.Path, target.LineId, target.Occurrence);
    }

    public void ValidateRestore(PlaythroughSave save)
    {
        if (save == null) throw new ArgumentNullException(nameof(save));
        // 반환된 적용 동작은 실행하지 않는다. 타이틀에서는 활성 회차를 열지 않는다.
        PrepareRestore(save.HostState, save.PendingLoad, save.ChapterId, save.ChapterCompleted);
        if (!CanRestoreTarget(save.ChapterId, save.CurrentEpisodeId, save.PendingLoad))
            throw new InvalidDataException("저장한 장면의 선택이나 대사를 찾지 못했습니다.");
    }

    internal Action PrepareRestore(string backlog, SavedLoadPlan plan, string chapterId, bool completed)
    {
        string point = plan == null ? null : plan.HostState ?? "";
        string state = null;
        if (_game != null)
        {
            // 첫 장면에서 저장하면 앞 장면의 백로그가 없을 수 있다.
            if (!string.IsNullOrEmpty(backlog))
                backlog = Unpack(backlog, out state);
            if (point != null)
                point = Unpack(point, out state);
            if (string.IsNullOrEmpty(state))
                throw new InvalidDataException("게임 상태가 없습니다.");
        }

        Action restoreMemory = _memory.PrepareRestore(backlog, point);
        Action restoreGame = _game?.PrepareRestore(state, chapterId, completed);
        return () =>
        {
            restoreGame?.Invoke();
            restoreMemory();
        };
    }

    public IReadOnlyList<ScenePathStep> Restore(ResumePoint resume)
    {
        Action apply = PrepareRestore(resume.HostState, resume.LoadPlan, resume.ChapterId, resume.ChapterCompleted);
        var choices = resume.LoadPlan?.Path;
        List<ScenePathStep> path = null;
        if (choices != null)
        {
            path = new List<ScenePathStep>(choices.Count);
            foreach (var choice in choices)
                path.Add(new ScenePathStep(choice.FromEpisodeId, choice.OptionIndex));
        }
        apply();
        return path;
    }

    private sealed class CombinedState
    {
        public int Version;
        public string Playback;
        public string Game;
    }

    private string Pack(string playback, string game)
    {
        if (_game == null)
            return playback;
        if (string.IsNullOrEmpty(game))
            throw new InvalidDataException("저장할 게임 상태가 비었습니다.");

        return JsonConvert.SerializeObject(new CombinedState { Version = 1, Playback = playback, Game = game });
    }

    private static string Unpack(string value, out string game)
    {
        CombinedState data;
        try { data = JsonConvert.DeserializeObject<CombinedState>(value); }
        catch (JsonException error) { throw new InvalidDataException("저장된 게임 상태를 읽지 못했습니다.", error); }
        if (data == null || data.Version != 1 || data.Playback == null || string.IsNullOrEmpty(data.Game))
            throw new InvalidDataException("지원하지 않는 게임 저장 형식입니다.");
        game = data.Game;
        return data.Playback;
    }
}

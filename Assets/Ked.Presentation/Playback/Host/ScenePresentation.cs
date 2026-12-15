using System.Threading.Tasks;
using UnityEngine;

// 재생 단위(노드 하나 / 챕터의 장면) 하나에 필요한 재생 · 연출 동작.
// 부르는 순서는 PlaybackUnit이 소유한다 — 두 호스트(노드 재생 / 진행)는 이 타입을 직접 부르지 않는다.
// 줄 시크(재개 지점까지 빨리 감기)도 여기서 건다. 언제 거는지는 PlaybackUnit이 정한다.
public sealed class ScenePresentation : IPlaybackStage
{
    private readonly IEpisodeNodeRunner _nodeRunner;
    private readonly IPresentationView _presentationView;
    private readonly RollbackHistory _rollbackHistory;
    private readonly ILineAborter _linePresentationAborter;
    private readonly PresentationShotResponseSystem _shotResponseSystem;
    // 화면 효과(vignette·noise 의도, flash 이벤트)와 무대 마스크도 샷처럼 정지에서 기준으로 — 리플레이가 다시 건다.
    private readonly ScreenEffectRig _screenEffects;
    private readonly StageRigRegistry _stages;
    // 어둡게(dim · stage_dim)도 정지에서 걷는다 — 리플레이가 다시 건다.
    private readonly RigDimSystem _rigDim;
    // 무대 틀(컷인 · 그림 팝업)도 마스크처럼 정지에서 중립으로.
    private readonly StageFrameRegistry _frames;
    // 오디오 — BGM은 장면 안에서 완결(장면을 열 때 무음 의도로), 보이스·효과음은 이벤트(정지에서 끊는다).
    private readonly AudioSystem _audio;
    private readonly SceneBgmController _sceneBgm;
    private readonly PresentationStage _presentationStage;
    // 대사창 레이아웃(surface_layout)도 무대처럼 단위마다 처음부터 — 리플레이가 다시 건다.
    private readonly DialogueSurfaceState _dialogueSurfaceState;
    // 대사창도 닫힌 채로 시작한다 — 장면 첫 줄·되감기 표적 줄이 언제나 페이드인한다(표적이 장면 첫 줄이어도).
    private readonly DialogueBoxPresentationController _dialogueBox;
    private readonly PresentationScopeSession _presentationScope;
    private readonly EpisodeSkipController _episodeSkipController;
    private readonly SeekState _seekState;

    public ScenePresentation(
        IEpisodeNodeRunner nodeRunner,
        IPresentationView presentationView,
        RollbackHistory rollbackHistory,
        ILineAborter linePresentationAborter,
        PresentationShotResponseSystem shotResponseSystem,
        ScreenEffectRig screenEffects,
        StageRigRegistry stages,
        RigDimSystem rigDim,
        StageFrameRegistry frames,
        AudioSystem audio,
        SceneBgmController sceneBgm,
        PresentationStage presentationStage,
        DialogueSurfaceState dialogueSurfaceState,
        DialogueBoxPresentationController dialogueBox,
        PresentationScopeSession presentationScope,
        EpisodeSkipController episodeSkipController,
        SeekState seekState)
    {
        _nodeRunner = nodeRunner;
        _presentationView = presentationView;
        _rollbackHistory = rollbackHistory;
        _linePresentationAborter = linePresentationAborter;
        _shotResponseSystem = shotResponseSystem;
        _screenEffects = screenEffects;
        _stages = stages;
        _rigDim = rigDim;
        _frames = frames;
        _audio = audio;
        _sceneBgm = sceneBgm;
        _presentationStage = presentationStage;

        // 팝업이 뒤를 어둡게 할 때 쓰는 시스템을 잇는다.
        _frames.Popups.Dim = _rigDim;

        // 덮는 화면이 사라질 때 그 안에 선 리그를 장부에서 치운다 — 닫으면 판 · 인물이 함께 사라진다.
        _stages.OverlayDestroying += overlay => _presentationStage.characterRigs.RemoveIn(overlay.Space);
        _dialogueSurfaceState = dialogueSurfaceState;
        _dialogueBox = dialogueBox;
        _presentationScope = presentationScope;
        _episodeSkipController = episodeSkipController;
        _seekState = seekState;
    }

    public void BeginScene()
    {
        // 앞 단위가 시크 도중에 끝났다면 그 표적은 이 단위의 것이 아님.
        _seekState.End(SeekEndReason.SceneReset); 

        _presentationView.GoToPresentationView();
        _presentationStage.Clear();

        // 덮는 화면은 장면과 함께 사라진다 — 안의 리그를 장부가 치운 뒤에 부순다.
        _stages.DestroyOverlays();
        _frames.Popups.Clear();
        _dialogueSurfaceState.Reset();
        _dialogueBox?.CloseAll();
        _sceneBgm?.BeginScene();
        _presentationScope.Start();
    }

    public async Task PlayEpisodeAsync(string nodeName)
    {
        try
        {
            await _nodeRunner.RunNodeAsync(nodeName);
        }
        finally
        {
            // 지금 에피소드의 수명이 끝났으므로
            // one-shot Episode Skip도 여기서 끝난다.
            _episodeSkipController.Reset();
        }
    }
    
    // 표적 줄까지 시크한다. 로드 시크는 백로그를 다시 적는다(LineRecordPolicy).
    // 루트부터의 재생은 줄 좌표만으로 결정된다.
    void IPlaybackStage.BeginResume(LineTarget target, bool playPrelude)
    {
        _seekState.Begin(new SeekTarget(
            SeekKind.Load,
            target.LineId,
            target.Occurrence,
            playsTargetPrelude: playPrelude));
    }

    bool IPlaybackStage.IsSeeking => _seekState.IsSeeking;

    void IPlaybackStage.AbandonSeek() => _seekState.End(SeekEndReason.Abandoned);

    public void PrepareReplay()
    {
        // 같은 단위를 루트부터 다시 달린다 — 새 재생 구간이다.
        _presentationView.GoToPresentationView();
        _presentationStage.Clear();

        // 덮는 화면은 장면과 함께 사라진다 — 안의 리그를 장부가 치운 뒤에 부순다.
        _stages.DestroyOverlays();
        _frames.Popups.Clear();
        _dialogueSurfaceState.Reset();
        _dialogueBox?.CloseAll();
        _sceneBgm?.BeginScene();
        _presentationScope.Start();
    }

    public async Task StopAsync()
    {
        _episodeSkipController.Reset();

        if (_nodeRunner.IsRunning)
            await _nodeRunner.StopAsync();

        _linePresentationAborter.AbortCurrentLine();
        _rollbackHistory.ClearRollbackPoints();
        _shotResponseSystem.Clear();

        if (_screenEffects != null)
            _screenEffects.ResetToBaselineImmediate();

        _stages.ResetAllMasksToBaseline();
        _rigDim.ClearImmediate();
        _frames.ResetAll();

        if (_audio != null)
        {
            _audio.Voice.Stop();
            _audio.Sfx.StopAll();
        }

        _presentationScope.End();
    }
}

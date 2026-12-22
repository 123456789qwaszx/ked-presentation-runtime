using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ked.Progression;

// 회차 정지와 재개 후 어디로 돌아갈지는 실행 호스트가 결정한다.
public interface IProgressionSaveHost : IPlaybackHost
{
    bool IsPreview { get; }
    IReadOnlyList<CommittedChoice> PendingPath { get; }
    bool CanResumeScene(string chapterId, string episodeId);
    Task TransitionAndResumeAsync(Action change);
}

// 선택 사항. 템플릿의 상태는 연출 기억과 같은 저장본에 실린다.
// CaptureAfterCommit은 저장 성공을 가정한 값을 계산만 한다.
// PrepareRestore는 검증을 마친 뒤 예외 없이 적용할 동작을 돌려준다.
public interface IGameSaveState
{
    string Capture();
    string CaptureAfterCommit(SceneCommitResult result, SceneRunOutcome outcome);
    Action PrepareRestore(string state, string chapterId, bool chapterCompleted);
}

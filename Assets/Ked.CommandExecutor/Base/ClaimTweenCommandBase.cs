using System.Collections;

// 상태 전이와 수명 관리 정책 통합:
// (ResolveRefs -> ClaimTarget -> 트윈 -> Commit / OnSkip / OnStepLifetimeFinished)
public abstract class ClaimTweenCommandBase : CommandBase
{
    private CommandTween _tween;
    private bool _resolved;
    private bool _hasClaimedTarget;

    // 스텝 경계에서 남은 트윈을 몇 배로 돌릴지.
    private const float StepFinishSpeedUp = 30f;
    
    protected abstract float TweenDuration { get; }

    protected abstract void ResolveRefs();
    protected abstract void ClaimTarget();
    protected abstract CommandTween CreateTween(float duration);
    protected abstract void OnCommitFinalState();


    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        if (!_resolved)
        {
            _resolved = true;
            ResolveRefs();
        }
        
        ClaimTarget();
        _hasClaimedTarget = true;

        float duration = TweenDuration;

        if (duration <= 0f)
        {
            Commit();
            yield break;
        }

        CommandTween tween = CreateTween(duration);
        tween.OnComplete = Commit;
        _tween = tween;

        if (WaitForCompletion)
        {
            while (tween.IsActive)
                yield return null;
        }
    }

    protected override void OnSkip()
    {
        if (!_resolved)
        {
            _resolved = true;
            ResolveRefs();
        }

        if (!_hasClaimedTarget)
        {
            ClaimTarget();
            _hasClaimedTarget = true;
        }

        Commit();
    }

    protected override void OnStepLifetimeFinished()
    {
        if (!_hasClaimedTarget)
            return;

        _tween.Speed = StepFinishSpeedUp;
    }

    private void Commit()
    {
        OnCommitFinalState();

        _hasClaimedTarget = false;
        _tween = null;
    }
}

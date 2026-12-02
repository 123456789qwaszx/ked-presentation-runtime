using System;
using System.Collections;
using UnityEngine;

[Serializable]
public sealed class WaitCommandSpec : CommandSpecBase
{
    public float duration = 0.2f;
}

public sealed class WaitCommand : CommandBase
{
    private readonly WaitCommandSpec _spec;
    private CommandTween _tween;

    // 파서가 세운다. 기다리지 않는 pause는 아무것도 아니다 — 대사 줄 머리가 기다림을 내린 것(docs/PLAN_line-beat.md Q1).
    public override bool WaitForCompletion => _spec.wait;

    public WaitCommand(WaitCommandSpec spec)
    {
        _spec = spec;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        float seconds = Mathf.Max(0f, _spec.duration);

        if (!_spec.wait || seconds <= 0f)
            yield break;

        // 쓰는 값은 없다 — 재생의 시계로 seconds만큼 기다리려고 트윈을 건다(느린 배속이면 그만큼 길어진다).
        _tween = CommandTweens.Play(null, seconds, null);

        while (_tween != null && _tween.IsActive)
        {
            // 기다리는 도중 압축(빨리 넘기기·시크)이 켜지면 그 자리에서 끝낸다 —
            // 줄의 남은 커맨드도 압축되어 같은 프레임에 끝 상태로 가고, 그 뒤에야 관문이 다음 줄을 연다.
            if (scope.Token.IsCancellationRequested || scope.ShouldCompressCommandExecution)
            {
                _tween.Stop();
                _tween = null;
                yield break;
            }

            yield return null;
        }

        _tween = null;
    }

    protected override void OnSkip()
    {
        _tween?.Stop();

        _tween = null;
    }
}
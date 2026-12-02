using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도는 트윈의 목록. 만드는 곳(Play) · 돌리는 곳(Tick) · 대상으로 끝내는 곳(Complete · Stop)이 여기 하나다.
///
/// 시간은 호스트가 준다 — 호스트의 Update가 Tick(이번 프레임에 흐른 초)을 한 번 부른다.
/// 부르지 않으면 아무것도 움직이지 않는다. 느린 배속 같은 재생의 빠르기는 호스트가 넘기는 초에 이미 들어 있다.
///
/// 한 프레임의 차례:
///   1. Tick — 지난 프레임까지 만들어진 트윈을 흐른 만큼 민다(진행도 콜백 → 끝났으면 OnComplete)
///   2. 커맨드(코루틴)가 돈다 — 여기서 Play로 만든 트윈은 다음 Tick에 처음 쓴다
///
/// 목록은 전역이다. 재생을 시작할 때 비운다(도메인을 다시 읽지 않는 에디터 설정에서 앞 재생의 트윈이 남지 않게).
/// </summary>
public static class CommandTweens
{
    private static readonly List<CommandTween> Active = new();
    private static readonly Predicate<CommandTween> IsFinished = tween => !tween.IsActive;

    // Tick이 목록을 도는 동안에는 목록에서 빼지 않는다 — 끝난 트윈은 표시만 하고 Tick의 끝에서 한꺼번에 뺀다.
    private static bool _ticking;

    /// <summary>
    /// 트윈 하나를 만들어 돌린다. onProgress는 진행도(0 → 1, 곧은 시간)를 받는다 — 만든 프레임에는 불리지 않고 다음 Tick부터 불린다.
    /// target은 이 트윈이 움직이는 것이다(Complete · Stop이 이것으로 가린다). 가릴 일이 없으면 null.
    /// </summary>
    public static CommandTween Play(object target, float duration, Action<float> onProgress, Action onComplete = null)
    {
        CommandTween tween = new(target, duration, onProgress, onComplete);
        Active.Add(tween);
        return tween;
    }

    /// <summary>도는 트윈을 모두 deltaSeconds만큼 민다. 호스트의 Update가 프레임마다 한 번 부른다.</summary>
    public static void Tick(float deltaSeconds)
    {
        // 이번 Tick의 콜백이 만든 트윈은 다음 Tick부터 돈다.
        int count = Active.Count;

        _ticking = true;

        try
        {
            for (int i = 0; i < count; i++)
            {
                CommandTween tween = Active[i];

                if (!tween.IsActive)
                    continue;

                // 대상이 부서졌으면(장면이 내려갔다) 조용히 내린다.
                if (IsDestroyed(tween.Target))
                {
                    tween.Stop();
                    continue;
                }

                try
                {
                    tween.Advance(deltaSeconds);
                }
                catch (Exception exception)
                {
                    // 콜백이 던지면 그 트윈만 내린다 — 프레임마다 같은 예외를 되풀이하지 않고, 다른 트윈은 계속 돈다.
                    tween.Stop();
                    Debug.LogException(exception);
                }
            }
        }
        finally
        {
            _ticking = false;
        }

        Active.RemoveAll(IsFinished);
    }

    /// <summary>
    /// target의 트윈을 모두 끝값으로 확정한다(끝값 쓰기 → OnComplete). 노드를 새로 잡는 쪽이 앞 트윈을 끝내는 길이다 —
    /// 앞 커맨드의 확정이 돌아야 나중 쓰기가 이긴다.
    /// </summary>
    public static void Complete(object target)
    {
        if (target == null)
            return;

        // 콜백이 새 트윈을 만들 수 있다 — 지금 있는 것까지만 본다.
        int count = Active.Count;

        for (int i = 0; i < count; i++)
        {
            CommandTween tween = Active[i];

            if (tween.IsActive && ReferenceEquals(tween.Target, target))
                tween.Complete();
        }

        RemoveFinished();
    }

    /// <summary>target의 트윈을 모두 확정 없이 내린다(값은 지금 자리에 남는다).</summary>
    public static void Stop(object target)
    {
        if (target == null)
            return;

        for (int i = 0; i < Active.Count; i++)
        {
            if (ReferenceEquals(Active[i].Target, target))
                Active[i].Stop();
        }

        RemoveFinished();
    }

    /// <summary>도는 트윈을 모두 확정 없이 내린다.</summary>
    public static void StopAll()
    {
        for (int i = 0; i < Active.Count; i++)
            Active[i].Stop();

        RemoveFinished();
    }

    private static void RemoveFinished()
    {
        if (!_ticking)
            Active.RemoveAll(IsFinished);
    }

    private static bool IsDestroyed(object target)
        => target is UnityEngine.Object unityObject && unityObject == null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearOnPlay()
    {
        Active.Clear();
        _ticking = false;
    }
}

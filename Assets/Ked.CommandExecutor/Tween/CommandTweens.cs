using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 트윈의 생성, 실행, 종료를 관리한다.
/// 시간은 호스트가 Tick으로 전달한다.
/// </summary>
public static class CommandTweens
{
    private static readonly List<CommandTween> Active = new();
    private static readonly Predicate<CommandTween> IsFinished = tween => !tween.IsActive;

    private static bool _ticking;

    /// <summary>
    /// 트윈을 생성하고 등록한다.
    /// 진행도 콜백은 다음 Tick부터 호출된다.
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
        // Tick 시작 시점의 트윈만 실행한다.
        int count = Active.Count;
        
        // 순회 중 목록 변경을 방지하고, 종료된 트윈은 Tick 이후 정리한다.
        _ticking = true;

        try
        {
            for (int i = 0; i < count; i++)
            {
                CommandTween tween = Active[i];

                if (!tween.IsActive)
                    continue;

                // 파괴된 Unity 객체를 대상으로 하는 트윈은 중단한다.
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
                { // 예외가 발생한 트윈만 중단한다.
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
    /// 대상의 모든 트윈을 완료한다.
    /// 새 트윈이 기존 트윈의 최종 상태를 먼저 확정할 때 사용한다.
    /// </summary>
    public static void Complete(object target)
    {
        if (target == null)
            return;

        // 콜백이 새 트윈을 만들 수 있으므로 기존 트윈만 처리한다.
        int count = Active.Count;

        for (int i = 0; i < count; i++)
        {
            CommandTween tween = Active[i];

            if (tween.IsActive && ReferenceEquals(tween.Target, target))
                tween.Complete();
        }

        RemoveFinished();
    }

    /// <summary>대상의 모든 트윈을 현재 상태에서 중단한다.</summary>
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

    /// <summary>모든 트윈을 현재 상태에서 중단한다.</summary>
    public static void StopAll()
    {
        for (int i = 0; i < Active.Count; i++)
            Active[i].Stop();

        RemoveFinished();
    }

    private static void RemoveFinished()
    {
        // Tick 순회 중에는 목록을 변경하지 않는다.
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

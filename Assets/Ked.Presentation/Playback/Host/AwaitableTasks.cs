using System;
using System.Threading;
using UnityEngine;

// 재생의 기다림 — Unity Awaitable 위의 작은 도움 셋. 한 프레임은 Awaitable.NextFrameAsync()를 바로 쓴다.
// Yarn의 YarnTask(Awaitable 래퍼)가 하던 것을 같은 꼴로 옮겼다 — 4단계(docs/PLAN_runtime-owns-script.md).
public static class AwaitableTasks
{
    private static readonly AwaitableCompletionSource CompletedSource = new();

    /// <summary>이미 끝난 기다림 — 기다릴 것이 없는 자리에서 돌려준다. 한 번만 기다린다.</summary>
    public static Awaitable Completed
    {
        get
        {
            CompletedSource.SetResult();
            Awaitable awaitable = CompletedSource.Awaitable;
            CompletedSource.Reset();
            return awaitable;
        }
    }

    /// <summary>토큰이 취소될 때까지 프레임마다 본다. 취소되어도 던지지 않는다.</summary>
    public static async Awaitable WaitUntilCanceled(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
            await Awaitable.NextFrameAsync();
    }

    /// <summary>기다리되 취소 예외(OperationCanceledException)는 삼킨다 — 취소된 것은 끝난 것으로 본다.</summary>
    public static async Awaitable SuppressCancellationThrow(this Awaitable awaitable)
    {
        try
        {
            await awaitable;
        }
        catch (OperationCanceledException)
        {
        }
    }
}

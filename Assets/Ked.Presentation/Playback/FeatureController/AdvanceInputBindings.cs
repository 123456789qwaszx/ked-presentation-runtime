using System;
using UnityEngine;

[Serializable]
public sealed class AdvanceInputBindings
{
    [Header("Advance")]
    public KeyCode advance = KeyCode.Space;

    [Header("Rapid Skip")]
    public KeyCode rapidSkipLeft = KeyCode.LeftControl;
    public KeyCode rapidSkipRight = KeyCode.RightControl;

    [Header("SpeedUp Mode")]
    public KeyCode speedUpHold = KeyCode.None;
    public KeyCode speedUpToggle = KeyCode.S;

    [Header("Slow Playback")]
    [Tooltip("느린 배속 — 누를 때마다 보통 → 0.5 → 0.25 → 보통. 쓰지 않으려면 None.")]
    public KeyCode slowToggle = KeyCode.D;

    [Header("VN Features")]
    public KeyCode autoToggle = KeyCode.A;
    public KeyCode rollback = KeyCode.R;

    [Tooltip("지금 줄 다시 재생 — 이 줄을 처음부터 다시 본다. 쓰지 않으려면 None.")]
    public KeyCode replayLine = KeyCode.T;

    // 그 일은 타이틀과 시스템 메뉴가 한다(framework-scope 4단계).

    public bool IsRapidSkipHeld() => IsHeld(rapidSkipLeft) || IsHeld(rapidSkipRight);
    public bool IsSpeedUpHeld() => IsHeld(speedUpHold);
    public bool IsSpeedUpTogglePressed() => IsPressed(speedUpToggle);
    public bool IsSlowTogglePressed() => IsPressed(slowToggle);
    public bool IsAutoTogglePressed() => IsPressed(autoToggle);
    public bool IsRollbackPressed() => IsPressed(rollback);
    public bool IsReplayLinePressed() => IsPressed(replayLine);
    public bool IsAdvancePressed() => IsPressed(advance);


    private static bool IsHeld(KeyCode key)
    {
        return key != KeyCode.None && Input.GetKey(key);
    }

    private static bool IsPressed(KeyCode key)
    {
        return key != KeyCode.None && Input.GetKeyDown(key);
    }
}

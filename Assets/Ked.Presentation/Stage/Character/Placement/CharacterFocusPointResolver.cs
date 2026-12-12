using UnityEngine;

public static class CharacterFocusPointResolver
{
    /// <summary>
    /// focus 측정에 필요한 두 입력: 측정 노드와 그 로컬 오프셋.
    ///
    /// 이 수식이 사는 유일한 자리다 — 사본을 만들지 말 것.
    /// </summary>
    public static void ResolveFocusMeasureInputs(
        CharacterRigRefs rigRefs,
        string tuningKey,
        CharacterFocusPreset preset,
        Vector2 commandOffset,
        CharacterFocusTuningDBSO tuningDb,
        CharacterFacing facing,
        bool mirrorCommandOffset,
        out RectTransform measureRect,
        out Vector3 focusLocalOffset)
    {
        // Focus는 "캐릭터의 논리적 위치"를 가리켜야 한다.
        // 즉 CharacterPortrait_VisualOffset를 사용한다.
        measureRect = rigRefs.CharacterPortrait_VisualOffset;

        // FocusPoint 자체는 캐릭터 facing을 따른다.
        // 하지만 commandOffset은 용도에 따라 mirror 여부가 달라진다.
        // 예: 카메라 focus offset은 mirror되는 편이 자연스럽지만,
        //     일부 emoji placement offset은 screen-space 보정처럼 유지되어야 할 수 있다.
        Vector2 focusOffset = tuningDb.ResolveOffset(tuningKey, preset, Vector2.zero);
        focusOffset = facing.MirrorX(focusOffset);

        Vector2 effectiveCommandOffset = mirrorCommandOffset
            ? facing.MirrorX(commandOffset)
            : commandOffset;

        focusOffset += effectiveCommandOffset;

        focusLocalOffset = new Vector3(focusOffset.x, focusOffset.y, 0f);
    }
}
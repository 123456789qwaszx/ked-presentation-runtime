using System;
using UnityEngine;

/// <summary>이모지 커맨드의 바탕 — 누구에게(슬롯), 무엇을(이모지 이름).</summary>
[Serializable]
public abstract class EmojiRigCommandSpecBase : CommandSpecBase
{
    [Header("Role")]
    [Tooltip("대본이 캐릭터를 부르는 이름 — 슬롯 키 · 캐릭터 키 · @별칭. CharacterRigResolver가 슬롯으로 풉니다.")]
    public string roleKey;

    [Header("Emoji")]
    [Tooltip("emojis.json의 이모지 이름.")]
    public string emojiName;
}

/// <summary>이모지 커맨드가 함께 쓰는 것 — 슬롯을 풀고 접두를 만든다.</summary>
public static class EmojiRigTargets
{
    /// <summary>
    /// 대상을 슬롯으로 푼다. 이모지는 캐릭터를 모른다 — 여기서 받는 것은 설 자리와 접두뿐이다.
    /// 설 자리는 연기 노드의 끝(CharacterPortrait_Shake)이다 — 이모지가 몸짓(motion · 흔들림 · 기울임)을 따라간다.
    /// 그 아래의 ActingScale(char_scale_to)과 Mirror는 따르지 않는다 — 크기는 깊이만 따르고, 좌우는 로케이터가 스스로 뒤집는다.
    /// </summary>
    public static void Resolve(
        PresentationStage stage,
        string roleKey,
        out string slotKey,
        out RectTransform standNode,
        out string rolePrefix)
    {
        slotKey = CharacterRigResolver.ResolveSlotKey(stage, roleKey);

        CharacterRigRefs rig = CharacterRigResolver.ResolveRig(stage, roleKey);
        standNode = rig.CharacterPortrait_Shake;

        // 캐릭터 리그의 접두와 같은 규칙이다(SetupCharRigCommandSpec.ResolvedRolePrefix).
        rolePrefix = slotKey.EndsWith("_", StringComparison.Ordinal) ? slotKey : $"{slotKey}_";
    }

    /// <summary>
    /// 그 슬롯의 배역 앵커(CharacterPortrait_VisualOffset) — 설 자리와 깊이 사이에 낀, 캐릭터마다 다른 그림 보정이다.
    /// 로케이터가 이것을 되돌려 머리 자리 표의 뜻(발에서 잰 px, 깊이의 크기)을 지킨다(EmojiLocatorSystem).
    /// </summary>
    public static RectTransform RoleAnchorOf(PresentationStage stage, string roleKey)
        => CharacterRigResolver.ResolveRig(stage, roleKey).CharacterPortrait_VisualOffset;
}

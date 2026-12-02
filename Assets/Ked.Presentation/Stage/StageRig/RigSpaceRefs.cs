using UnityEngine;

/// <summary>
/// 리그 공간 — 리그가 서는 자리. 인물 · 배경 리그는 무대가 아니라 이것을 안다(CharacterRigRefs.Space).
///
///   Root   리그 좌표 계산의 경계(RigSpaceRoot) — 자리 · 초점을 이 공간의 좌표로 잰다
///   Mount  리그 루트의 부모 — 형제 순서가 그리는 차례다(깊이 순 — RigDrawOrder)
///
/// 깊이의 크기(SlotDepthSystem) · 그리는 차례(RigDrawOrder) · 어둡게(RigDimSystem)는 리그 공간 단위로 돈다.
/// 무대(StageRigRefs)는 리그 공간 하나에 마스크 · 카메라를 더한 것이다 — 카메라 · 창 같은 부품은 공간을 가진 쪽의 일이고
/// 리그는 모른다(docs/PLAN_overlay-screens.md D3).
/// </summary>
public sealed class RigSpaceRefs
{
    /// <summary>자리의 이름 — 대본이 slot · bg_spawn에 적는 낱말이고 어둡게(stage_dim)가 가리키는 키다.</summary>
    public string Key { get; }

    public RectTransform Root { get; }

    public RectTransform Mount { get; }

    public RigSpaceRefs(string key, RectTransform root, RectTransform mount)
    {
        Key = key;
        Root = root;
        Mount = mount;
    }
}

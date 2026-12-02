/// <summary>
/// 무대 리그의 계층 — 프리팹이 아니라 이 스키마가 소유한다. 캐릭터 리그(CharacterRigSchema)와 같은 규율이다.
///
/// 노드의 자리가 그 노드의 뜻이다:
///   Stage_Root      세상의 자리. 안 움직인다. 리그 좌표 계산의 경계(RigSpaceRoot)
///     Mask_Root     장면 전환 마스크. 카메라 위에 있어야 카메라가 밀어낸 내용을 자른다
///       (카메라 리그) 샷의 축마다 노드 하나 — CameraRigSchema가 소유한다. 이 리그는 그 가장 안쪽(Mount)만 안다
///         (리그)      캐릭터 · 배경 리그가 카메라 리그의 가장 안쪽(Mount) 아래에 바로 선다. 형제 순서 = 깊이 순(RigDrawOrder)
///     MaskEdge_Root 마스크 테두리 그래픽. Mask_Root의 형제(마스크에 잘리지 않아야 한다)
///
/// 무대 루트 바깥(창 · 컷인 판 · 그림 팝업)은 무대 틀이다 — StageFrameBuilder. 틀은 이 리그를 알고, 리그는 틀을 모른다.
/// 카메라 리그와도 같은 방향이다 — 무대 리그가 카메라 리그를 마스크 아래에 세우고 리그가 그 Mount에 선다. 카메라 리그는 무대를 모른다.
///
/// 카메라 리그는 본 무대에만 선다(2026-12-03 — docs/PLAN_overlay-screens.md D4). 덮는 화면 · 촬영소는 마스크 바로 아래에
/// 리그가 설 자리({무대 키}_Mount)만 둔다 — 샷은 본 무대만 움직인다(StageRoles).
///
/// 깊이 층은 없다(2026-12-02 — docs/PLAN_slot-depth.md). 깊이는 슬롯마다의 숫자이고, 카메라 반응은 샷이 리그 루트에,
/// 그리는 차례는 RigDrawOrder가 형제 순서로 쓴다. 어둡게도 리그마다 곱한다(RigDimSystem) — 층의 판은 걷었다.
///
/// 모든 노드는 stretch 앵커 · 피벗 중앙 · 항등 트랜스폼으로 선다. 그래서 중립값이 상수이고 바인드가 필요 없다.
/// 노드 이름 = "{무대 키}_{노드}" — 한 씬에 무대가 여럿이라 접두사로 가른다.
/// </summary>
public static class StageRigSchema
{
    public enum Refs
    {
        Stage_Root,
        Mask_Root,
        MaskEdge_Root,
    }

    public sealed class NodeDef
    {
        public Refs Id;
        public Refs? Parent;
    }

    public static readonly NodeDef[] Nodes =
    {
        new() { Id = Refs.Stage_Root, Parent = null },
        new() { Id = Refs.Mask_Root, Parent = Refs.Stage_Root },
        new() { Id = Refs.MaskEdge_Root, Parent = Refs.Stage_Root },
    };

    public static string NodeName(string stageKey, Refs id) => $"{stageKey}_{id}";
}

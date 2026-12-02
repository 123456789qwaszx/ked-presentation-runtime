/// <summary>
/// 편집기의 깊이 리그 도구(Ked/깊이 리그)가 재생 중인 무대를 찾는 계약이다(docs/PLAN_slot-depth.md §4).
/// 조립(예제의 SampleBootstrap)이 구현한다 — 도구는 씬에서 이 계약을 가진 것을 찾아 슬롯의 깊이를 밀고, 깊이 곡선의 키를 잡는다.
/// 런타임 경로는 이 계약을 쓰지 않는다. 재생 전에는 무대 · 깊이 시스템이 없다(null).
/// </summary>
public interface IDepthRigSource
{
    /// <summary>재생 중인 무대 — 살아 있는 리그를 여기서 꺼낸다. 조립 전이면 null.</summary>
    PresentationStage DepthRigStage { get; }

    /// <summary>슬롯의 깊이를 푸는 시스템. 조립 전이면 null.</summary>
    SlotDepthSystem DepthRigSystem { get; }

    /// <summary>깊이 → 크기 · Y의 곡선을 든 에셋. 도구가 이 곡선에 키를 잡는다.</summary>
    CharacterDepthTuningSO DepthRigTuning { get; }
}

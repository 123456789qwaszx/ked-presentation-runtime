using System;
using System.Collections.Generic;

/// <summary>
/// 그리는 차례 — 깊이가 정한다(docs/PLAN_slot-depth.md D12). 층이 형제 순서로 하던 일을 대신한다.
/// 한 무대의 리그는 모두 카메라 리그의 가장 안쪽(Mount) 아래 형제이고, 깊이가 얕은(먼) 리그가 앞 형제 = 뒤에 그려진다.
/// 깊이가 같으면 배경(bg_spawn)이 인물보다 뒤이고, 그다음에는 먼저 선 쪽이 뒤다 — 판의 바탕을 인물과 같은 깊이로 나중에 세워도
/// 인물을 덮지 않는다. 깊이가 움직이다 두 리그가 엇갈리면 그 순간 차례가 뒤집힌다.
/// 리그가 설 때(slot · bg_spawn)와 깊이가 바뀔 때(depth) 그 무대를 다시 맞춘다.
/// </summary>
public sealed class RigDrawOrder
{
    private readonly CharacterRigRegistry _rigs;

    private readonly List<CharacterRigRefs> _alive = new();
    private readonly List<CharacterRigRefs> _onStage = new();

    private int _nextStandOrder;

    public RigDrawOrder(CharacterRigRegistry rigs)
    {
        _rigs = rigs ?? throw new ArgumentNullException(nameof(rigs));
    }

    /// <summary>새로 선 리그에 선 차례를 매기고 그 무대를 맞춘다. 리그가 장부에 오른 뒤에 부른다.</summary>
    public void Stand(CharacterRigRefs rig)
    {
        rig.StandOrder = _nextStandOrder++;
        Apply(rig.Space);
    }

    /// <summary>그 리그 공간에 선 리그의 형제 순서를 깊이 순으로 맞춘다. 이미 맞으면 아무것도 건드리지 않는다.</summary>
    public void Apply(RigSpaceRefs space)
    {
        if (space == null)
            return;

        _alive.Clear();
        _onStage.Clear();
        _rigs.CollectAliveRigs(_alive);

        for (int i = 0; i < _alive.Count; i++)
        {
            CharacterRigRefs rig = _alive[i];

            // 다른 자리에 붙은 리그(시험 · 옛 계층)는 세지 않는다.
            if (rig.Space == space && rig.RigRoot.parent == space.Mount)
                _onStage.Add(rig);
        }

        _onStage.Sort(Compare);

        // 뒤에서부터 맨 뒤 형제로 보내면 앞에서부터의 차례가 된다 — 장부에 없는 형제(다시 선언되어 곧 부서질 옛 리그)는 그 앞에 남는다.
        if (IsInOrder(_onStage))
            return;

        for (int i = 0; i < _onStage.Count; i++)
            _onStage[i].RigRoot.SetAsLastSibling();
    }

    private static bool IsInOrder(List<CharacterRigRefs> ordered)
    {
        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i - 1].RigRoot.GetSiblingIndex() > ordered[i].RigRoot.GetSiblingIndex())
                return false;
        }

        return true;
    }

    private static int Compare(CharacterRigRefs a, CharacterRigRefs b)
    {
        int byDepth = a.Depth.CompareTo(b.Depth);

        if (byDepth != 0)
            return byDepth;

        // 같은 깊이 — 배경이 인물보다 뒤다. 덮으려면 깊이를 더 깊게 준다.
        if (a.IsBackground != b.IsBackground)
            return a.IsBackground ? -1 : 1;

        return a.StandOrder.CompareTo(b.StandOrder);
    }
}

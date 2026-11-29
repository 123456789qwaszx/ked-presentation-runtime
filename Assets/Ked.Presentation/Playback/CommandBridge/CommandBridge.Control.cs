using Ked.Presentation.Core;

public sealed partial class StageCommandBridge
{
    private const float DefaultPauseSeconds = 0.18f;

    // <<pause 시간>> — 다른 커맨드와 같은 시간 토큰(12fr · 0.5s · 0.5). 전경이다 — 그 앵커의 뒤 명령을 붙잡는다(docs/PLAN_line-anchor.md A7).
    private void EnqueueWaitSpec(string durationToken)
        => Collect(new WaitCommandSpec
        {
            duration = YarnDurationParser.Parse(durationToken, DefaultPauseSeconds),
            wait = true,
        });

    private void EnqueuePresentationActorAliasSpec(string aliasSymbol, string roleKey)
        => Collect(new SetPresentationActorAliasCommandSpec
        {
            aliasSymbol = aliasSymbol,
            roleKey = roleKey
        });

    // ── 바로 실행하는 명령 — 쌓지 않는다. 표 밖이다(CommandBridge.cs의 BindImmediate) ──────
    // 줄의 대사창 표시는 줄 태그(#boxhide · #boxfadein …)가 정한다 — 커맨드로 끄고 켜지 않는다.
    private void SetSurfaceLayout(string presetKey)
        => _dialogueBoxPresentation.SetSurfaceLayout(presetKey);

    private void ResetSurfaceLayout()
        => _dialogueBoxPresentation.ResetSurfaceLayout();
}

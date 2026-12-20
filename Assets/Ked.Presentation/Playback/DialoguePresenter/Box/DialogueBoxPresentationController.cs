using System.Collections.Generic;
using Ked.Presentation.Core;
using TMPro;
using UnityEngine;

public partial class DialogueBoxPresentationController
{
    private const DialogueBoxKind DefaultLineBoxKind = DialogueBoxKind.Surface;

    private const float FadeUpDuration = 0.25f;
    private const float FadeDownDuration = 0.1f;

    // 표면 — 줄의 글이 서는 곳(대사창 · 메신저 …). 종류마다의 갈래는 표면 안에 있다(IPresentationLineSurface).
    // 메신저 · 쌓이는 글의 표면이 올라 있지 않으면 그 줄도 기본 표면(대사창)에 선다.
    private readonly LineSurfaceTable _surfaces;
    private readonly DialogueBoxCurrentState _boxState;
    private readonly DialogueSurfaceState _surfaceState;
    private readonly DialogueSpeakerPresentationPolicyDBSO _speakerPolicyDb;

    // 표면이 없어 대사창으로 돌린 종류 — 종류마다 한 번만 알린다.
    private readonly HashSet<DialogueBoxKind> _warnedMissingSurfaces = new();

    // 마지막 ShowLineAsync가 고른 표면 — 타자기의 글상자를 여기서 받는다.
    private IPresentationLineSurface _lineSurface;

    public DialogueBoxPresentationController(
        DialogueBoxCurrentState dialogueBoxState,
        LineSurfaceTable surfaces,
        DialogueSurfaceState surfaceState,
        DialogueSpeakerPresentationPolicyDBSO speakerPolicyDb)
    {
        _boxState = dialogueBoxState;
        _surfaces = surfaces;
        _surfaceState = surfaceState;
        _speakerPolicyDb = speakerPolicyDb;
    }

    // 타이프라이터가 글자를 채워 넣을 대상.
    // ShowLineAsync가 레이아웃을 얹은 뒤에 읽어야 함.
    public TMP_Text LineTextTarget => (_lineSurface ?? _surfaces.Default).LineTextTarget;

    // 마지막 ShowLineAsync가 고른 표면이 타자기를 쓰는가.
    // 메신저 줄은 말풍선이 한 번에 선다 — 줄 흐름이 타자기 단계를 건너뛴다.
    public bool UsesTypewriter { get; private set; } = true;

    internal bool ShowsLine => _boxState.IsVisible;

    // 마지막 ShowLineAsync가 고른 표면이 화자 이름 자리까지 줄의 글로 보이는가(쌓이는 글).
    // 줄 흐름이 타자기에 넘길 글을 고른다.
    public bool KeepsCharacterName { get; private set; }

    // 같은 줄의 앞 앵커와 글 구간을 오갈 때 이미 얹은 표면만 가린다. #boxhide는 그대로 둔다.
    internal void SetPreviewVisible(bool visible)
    {
        if (_boxState.IsVisible)
            _boxState.Box?.SetVisibleImmediate(visible);
    }

    public async Awaitable ShowLineAsync(
        DialogueBoxPresentationContext ctx)
    {
        DialogueSpeakerPresentationPolicyDBSO.Entry speakerPolicy = default;
        bool hasSpeakerPolicy = false;

        if (ctx.HasCharacterName) 
        {
            hasSpeakerPolicy = _speakerPolicyDb.TryFind(ctx.CharacterName,
                out speakerPolicy);
        }

        DialogueBoxKind nextBoxKind = ResolveNextBoxKind(ctx, hasSpeakerPolicy, speakerPolicy);

        // 들어오는 표면과, 그 표면이 이 종류의 줄을 다루는 법.
        IPresentationLineSurface incoming = _surfaces.For(nextBoxKind);
        LineSurfaceTraits traits = incoming.TraitsOf(nextBoxKind);

        // 줄을 모아 보이는 종류의 덩이를 적는다(시크가 지나가는 줄은 ObservePassThroughLine이 적는다).
        _surfaceState.ObserveLine(nextBoxKind, RunLineOf(ctx), traits.Accumulates);

        DialogueBoxTransitionKind transitionKind = ResolveTransitionKind(ctx, _boxState.BoxKind, nextBoxKind);

        // 나가는 표면. 종류가 대사창 ↔ 메신저로 바뀔 때만 들어오는 표면과 다르다.
        IPresentationLineSurfaceView outgoing = _boxState.IsVisible ? _boxState.Box : null;

        UsesTypewriter = traits.UsesTypewriter;
        KeepsCharacterName = traits.KeepsCharacterName;
        _lineSurface = incoming;

        string displayCharacterName = ctx.CharacterName;

        if (ctx.HasCharacterName && hasSpeakerPolicy && !string.IsNullOrWhiteSpace(speakerPolicy.fallbackDisplayName))
            displayCharacterName = speakerPolicy.fallbackDisplayName;

        await ApplyTransitionAsync(
            transitionKind,
            nextBoxKind,
            incoming,
            outgoing,
            displayCharacterName,
            ctx);

        // Only the still-valid run is allowed to commit the current box state.
        if (ctx.Run.IsValid)
            _boxState.Commit(nextBoxKind, incoming, transitionKind);
    }

    /// <summary>
    /// 시크가 지나가는 줄(대사창을 그리지 않는다)도 쌓이는 글의 덩이에 적는다.
    /// 되감기 · 로드는 장면 루트부터 다시 달려 표적 줄 앞의 줄을 그리지 않고 지나간다 — 여기서 적지 않으면
    /// 표적 줄에는 그 줄 하나만 쌓인다. 종류는 그리는 줄과 같은 규칙으로 푼다(ResolveNextBoxKind).
    /// </summary>
    public void ObservePassThroughLine(EpisodeLine line, string[] tags)
    {
        DialogueBoxPresentationContext ctx = new(line, tags, run: null, useImmediateTransition: true);

        DialogueSpeakerPresentationPolicyDBSO.Entry speakerPolicy = default;
        bool hasSpeakerPolicy = ctx.HasCharacterName && _speakerPolicyDb.TryFind(ctx.CharacterName, out speakerPolicy);

        DialogueBoxKind kind = ResolveNextBoxKind(ctx, hasSpeakerPolicy, speakerPolicy);

        _surfaceState.ObserveLine(kind, RunLineOf(ctx), _surfaces.For(kind).TraitsOf(kind).Accumulates);
    }

    // 덩이에 적을 줄 — 화자 · 글 · 줄 태그를 그대로 든다. 읽는 법은 표면이 정한다.
    private static SurfaceRunLine RunLineOf(DialogueBoxPresentationContext ctx)
        => new(ctx.CharacterName, ctx.Text, ctx.FullText, ctx.Metadata);

    private DialogueBoxKind ResolveNextBoxKind(
        DialogueBoxPresentationContext ctx,
        bool hasSpeakerPolicy,
        DialogueSpeakerPresentationPolicyDBSO.Entry speakerPolicy)
    {
        DialogueBoxKind kind = ResolveAuthoredBoxKind(ctx, hasSpeakerPolicy, speakerPolicy);

        // 제 표면에 서는 종류(메신저 · 쌓이는 글)인데 그 표면이 없다(그 화면이 없는 호스트) — 대사창으로 보인다.
        if (NeedsOwnSurface(kind) && !_surfaces.Has(kind))
        {
            if (_warnedMissingSurfaces.Add(kind))
                Debug.LogWarning($"[DialogueBox] {kind} 줄이 왔지만 그 표면이 없다 — 대사창으로 보인다.");

            return DefaultLineBoxKind;
        }

        return kind;
    }

    // 대사창이 아닌 제 표면에 서는 종류 — 표(LineSurfaceTable)에 그 표면이 올라 있어야 한다.
    private static bool NeedsOwnSurface(DialogueBoxKind kind)
        => kind == DialogueBoxKind.Messenger || kind == DialogueBoxKind.Stack;

    private static DialogueBoxKind ResolveAuthoredBoxKind(
        DialogueBoxPresentationContext ctx,
        bool hasSpeakerPolicy,
        DialogueSpeakerPresentationPolicyDBSO.Entry speakerPolicy)
    {
        if (DialogueBoxTagResolver.TryResolveBoxKind(
                ctx.Metadata,
                out DialogueBoxKind metadataBoxKind))
            return metadataBoxKind;

        if (hasSpeakerPolicy && speakerPolicy.useBoxKindOverride)
            return speakerPolicy.boxKind;

        return DefaultLineBoxKind;
    }

    private DialogueBoxTransitionKind ResolveTransitionKind(
        DialogueBoxPresentationContext ctx,
        DialogueBoxKind? currentBoxKind,
        DialogueBoxKind nextBoxKind)
    {
        if (ctx.UseImmediateTransition)
            return DialogueBoxTransitionKind.Cut;

        if (DialogueBoxTagResolver.TryResolveTransitionKind(ctx.Metadata, 
                out DialogueBoxTransitionKind metadataTransition))
            return metadataTransition;

        if (!_boxState.IsVisible || currentBoxKind.HasValue == false)
            return DialogueBoxTransitionKind.FadeIn;

        if (currentBoxKind.Value == nextBoxKind)
            return DialogueBoxTransitionKind.Keep;

        return DialogueBoxTransitionKind.FadeOutIn;
    }

    // 들어오는 표면에 이 줄을 얹는다 — 무엇을 어떻게 그리는가는 표면이 안다(대사창: 배치 · 초상 · 글, 메신저: 기록 전체).
    private void ApplyContent(
        DialogueBoxKind kind,
        IPresentationLineSurface incoming,
        string displayCharacterName,
        DialogueBoxPresentationContext ctx)
    {
        incoming.ShowLine(new LineSurfaceContent(
            kind,
            ctx.Text,
            ctx.FullText,
            ctx.CharacterName,
            displayCharacterName,
            ctx.HasCharacterName,
            ctx.Metadata,
            _surfaceState.RunBefore,
            animate: !ctx.UseImmediateTransition));
    }

    // 나가는 뷰가 들어오는 뷰와 다르면 그 자리에서 감춘다(대사창 ↔ 메신저의 즉시 전환).
    private static void HideIfOther(
        IPresentationLineSurfaceView outgoing,
        IPresentationLineSurfaceView incoming)
    {
        if (outgoing != null && !ReferenceEquals(outgoing, incoming))
            outgoing.SetVisibleImmediate(false);
    }

    private async Awaitable ApplyTransitionAsync(
        DialogueBoxTransitionKind transitionKind,
        DialogueBoxKind nextBoxKind,
        IPresentationLineSurface incoming,
        IPresentationLineSurfaceView outgoing,
        string displayCharacterName,
        DialogueBoxPresentationContext ctx)
    {
        bool immediate = ctx.UseImmediateTransition;
        LinePresentationRun run = ctx.Run;

        // 페이드 아웃할 뷰. 보이는 뷰가 없으면(태그로 전환을 강제한 경우) 지금까지처럼 들어오는 뷰를 내린다.
        IPresentationLineSurfaceView leaving = outgoing ?? incoming;

        switch (transitionKind)
        {
            // 같은 종류 - 레이아웃이 그대로라 보이는 채로 교체.
            case DialogueBoxTransitionKind.Keep:
            case DialogueBoxTransitionKind.Cut:
                HideIfOther(outgoing, incoming);
                ApplyContent(nextBoxKind, incoming, displayCharacterName, ctx);
                incoming.SetVisibleImmediate(true);
                
                break;

            // 지금 안 보이는 상태다 - 교체가 화면에 드러나지 않음.
            case DialogueBoxTransitionKind.FadeIn:
                HideIfOther(outgoing, incoming);
                ApplyContent(nextBoxKind, incoming, displayCharacterName, ctx);

                if (immediate)
                    incoming.SetVisibleImmediate(true);
                else 
                {
                    incoming.PrepareHidden();
                    await incoming.FadeInAsync(FadeUpDuration, run.VisualToken);
                }
                
                break;

            // 보이는 중에 종류가 바뀐다 - 교체를 페이드 뒤로 미뤄야 함.
            // 여기서 먼저 교체하면 레이아웃과 화자 이름이 툭 바뀐 뒤에 페이드아웃됨.
            case DialogueBoxTransitionKind.FadeOutIn:
                if (immediate) 
                {
                    HideIfOther(outgoing, incoming);
                    ApplyContent(nextBoxKind, incoming, displayCharacterName, ctx);
                    incoming.SetVisibleImmediate(true);
                    break;
                }

                await leaving.FadeOutAsync(FadeDownDuration, run.VisualToken);

                if (!run.IsValid)
                    break;

                leaving.SetVisibleImmediate(false);

                ApplyContent(nextBoxKind, incoming, displayCharacterName, ctx);

                incoming.PrepareHidden();
                await incoming.FadeInAsync(FadeUpDuration, run.VisualToken);

                break;

            // 감추는 것이 목적이지만 내용은 얹는다 —
            // 타이프라이터가 이 박스의 TMP_Text에 계속 쓰기 때문이다.
            // 보이는 중이면 FadeOutIn과 같은 까닭으로 사라진 뒤에 얹는다 —
            // 먼저 얹으면 앞 줄 글자가 툭 지워지고 이름표·레이아웃이 바뀐 채 페이드아웃된다.
            // 타이프라이터는 ShowLineAsync가 끝난 뒤에 글자 칸을 받으므로 늦지 않다.
            case DialogueBoxTransitionKind.Hide:
                if (immediate || !_boxState.IsVisible)
                {
                    HideIfOther(outgoing, incoming);
                    ApplyContent(nextBoxKind, incoming, displayCharacterName, ctx);
                    incoming.SetVisibleImmediate(false);
                    break;
                }

                await leaving.FadeOutAsync(FadeDownDuration, run.VisualToken);

                if (!run.IsValid)
                    break;

                leaving.SetVisibleImmediate(false);
                ApplyContent(nextBoxKind, incoming, displayCharacterName, ctx);
                incoming.SetVisibleImmediate(false);

                break;
        }
    }

    // 무대 스텝 — 보이는 판(대사창 또는 메신저 패널)을 닫는다. 내용은 건드리지 않는다(얹을 줄이 없다).
    // 표면이 여럿이라 대사창이 아니라 커밋된 표면(_boxState.Box)을 닫는다.
    // 중단되면(run 무효) 상태를 적지 않는다 — 부른 쪽이 CleanupStale로 정리한다.
    public async Awaitable HideForStageStepAsync(LinePresentationRun run, bool immediate)
    {
        if (!_boxState.IsVisible)
            return;

        IPresentationLineSurfaceView visible = _boxState.Box ?? _surfaces.Default;

        if (!immediate)
        {
            await visible.FadeOutAsync(FadeDownDuration, run.VisualToken);

            if (!run.IsValid)
                return;
        }

        visible.SetVisibleImmediate(false);
        _boxState.MarkHidden();
    }

    // 표면을 모두 닫는다. 덩이는 건드리지 않는다 — 시크 통과가 줄마다 부른다.
    public void CloseAll()
    {
        foreach (IPresentationLineSurface surface in _surfaces.All)
            surface.CloseImmediate();

        _boxState.Reset();
    }

    // 중단된 전환이 건드린 뷰를 커밋된 상태로 되돌린다 — 커밋된 뷰만 보이고, 다른 뷰는 감춘다.
    public void CleanupStale()
    {
        IPresentationLineSurfaceView committed = _boxState.IsVisible ? _boxState.Box : null;

        foreach (IPresentationLineSurface surface in _surfaces.All)
            surface.SetVisibleImmediate(ReferenceEquals(committed, surface));
    }
}
using System.Collections.Generic;
using System.Text;
using Ked.Presentation.Core;
using UnityEngine;
using Yarn.Unity;

/// <summary>
/// 대본의 커맨드가 들어오는 곳. 커맨드 이름을 표에서 찾아 그 함수를 부르고, 함수가 CommandSpec(실행할 것)을 모은다.
///
/// 커맨드 하나를 더하려면 두 곳만 적는다:
///   1. CommandBridge.Table.cs      표에 한 줄 — 이름 · 인자 자리 · 생략값
///   2. CommandBridge.&lt;영역&gt;.cs    함수 하나 — 글자를 값으로 읽어 Collect(new …CommandSpec)
///
/// 대본의 연출 명령은 모두 줄의 앵커에 붙는다 — &lt;&lt;at 앵커 명령 …&gt;&gt;. 들어오는 길은 이것 하나다:
///   CollectAt이 모아 두고 → 줄이 그 앵커에 닿으면 TryParseInline이 표에서 이름을 찾아 함수를 부른다.
/// at 없이 쓴 무대 커맨드는 Yarn에 등록되어 있지 않다 — Yarn이 모르는 커맨드라고 알린다.
///
/// Yarn에 등록하는 것(Bind): 줄의 구조(at · gap)와 바로 실행하는 명령(surface_layout · surface_reset).
/// </summary>
public sealed partial class YarnCommandBridge
{
    // ── 커맨드를 푸는 데 쓰는 것 ─────────────────────────────────────────
    // 배경(bg_*)도 이 리그로 선다 — 캐스팅하지 않은 슬롯.
    private readonly RectTransform _charRigPrefab;

    // motion · shot_shake가 이름으로 찾는 목록. 재생 중에 바뀔 수 있다 — UseMotions.
    private MotionLibrary _motions;

    // 팝업을 그림 리그로 풀 때 읽는다(배율 · 페이드 길이). 없으면 기본값 — 연결 확인은 조립이 한다.
    private readonly PopupPresetDBSO _popupPreset;

    private readonly Dictionary<string, Handler> _table;

    // 지금 풀고 있는 커맨드의 스펙이 쌓이는 곳 — Collect가 여기에 더한다.
    private List<CommandSpecBase> _output;

    // ── 재생에 잇는 것 — Bind가 채운다 ───────────────────────────────────
    private YarnPlaybackDriver _playbackDriver;
    private CommandRoleGate _roleGate;
    private DialogueBoxPresentationController _dialogueBoxPresentation;

    // 커맨드 하나를 풀어 담는 스크래치 — 커맨드 하나가 스펙 여럿을 낳는다(cast · bg_spawn).
    private readonly List<CommandSpecBase> _parsed = new();

    public YarnCommandBridge(
        RectTransform charRigPrefab,
        MotionLibrary motions = null,
        PopupPresetDBSO popupPreset = null)
    {
        _charRigPrefab = charRigPrefab;
        _motions = motions ?? MotionLibrary.Empty;
        _popupPreset = popupPreset;
        _table = BuildTable();
    }

    /// <summary>
    /// 모션 목록을 바꿔 든다 — 이 뒤에 오는 motion · shot_shake부터 새 목록에서 찾는다. 이미 도는 모션은 제 클립으로 끝까지 돈다.
    /// 부르는 곳은 조립 루트의 "작가 자산 다시 읽기" 하나다(에디터 재생 중 — docs/PLAN_author-asset-reload.md).
    /// </summary>
    public void UseMotions(MotionLibrary motions)
    {
        _motions = motions ?? MotionLibrary.Empty;
    }

    /// <summary>재생에 잇는다 — Yarn에 커맨드를 등록하고, 모은 스펙을 넘길 곳을 받는다.</summary>
    public void Bind(
        DialogueRunner runner,
        YarnPlaybackDriver playbackDriver,
        PresentationStage stage,
        DialogueBoxPresentationController dialogueBoxPresentation)
    {
        _playbackDriver = playbackDriver;
        _roleGate = new CommandRoleGate(stage);
        _dialogueBoxPresentation = dialogueBoxPresentation;

        BindLineStructure(runner);
        BindImmediate(runner);
    }

    // 줄의 구조 — 커맨드가 아니다. 다음 대사 줄의 앵커에 붙는다.
    private void BindLineStructure(DialogueRunner runner)
    {
        // <<at 표지 명령 …>> — 다음 대사 줄의 표지 [beat=표지/] 자리에서 실행할 명령(docs/PLAN_line-beat.md).
        runner.AddCommandHandler<string, string[]>(
            LineBeatSchedule.AtCommandName, CollectAt);

        // <<gap 이름 길이>> — 다음 대사 줄의 그 앵커가 열린 뒤 다음 앵커가 열리기까지의 최소 시간(docs/PLAN_line-anchor.md A8).
        runner.AddCommandHandler<string, string[]>(
            LineBeatSchedule.GapCommandName, CollectGap);
    }

    // 바로 실행하는 명령 — 스펙으로 쌓지 않고 그 자리에서 한다(CommandBridge.Control.cs). <<at>>을 붙이지 않는다.
    private void BindImmediate(DialogueRunner runner)
    {
        runner.AddCommandHandler<string>(
            "surface_layout", SetSurfaceLayout);

        runner.AddCommandHandler(
            "surface_reset", ResetSurfaceLayout);
    }

    /// <summary>
    /// 바로 실행하는 명령을 그 자리에서 한다 — 구운 표의 길에서 에피소드 재생기가 부른다(Yarn의 길은 BindImmediate가 Yarn에 등록한 같은 함수다).
    /// 모르는 이름이면 false. 이름의 목록은 코어 YarnCommandTextExtractor.ImmediateCommands와 같아야 한다.
    /// </summary>
    public bool TryRunImmediate(in StageCommand command)
    {
        switch (command.Name)
        {
            case "surface_layout":
                SetSurfaceLayout(command.Arg(0));
                return true;

            case "surface_reset":
                ResetSurfaceLayout();
                return true;

            default:
                return false;
        }
    }

    /// <summary>표에 있는 커맨드인가.</summary>
    public bool Knows(string commandName)
        => commandName != null && _table.ContainsKey(commandName);

    /// <summary>표의 커맨드 이름 전부.</summary>
    public IEnumerable<string> CommandNames => _table.Keys;

    /// <summary>
    /// 커맨드 하나를 스펙(0개 이상)으로 풀어 output 뒤에 붙인다 — 표에서 이름을 찾아 그 함수를 부른다.
    /// 모르는 이름이면 false — 호출부가 소리 낸다(침묵 금지).
    /// </summary>
    public bool TryParse(StageCommand command, List<CommandSpecBase> output)
    {
        if (!_table.TryGetValue(command.Name, out Handler handler))
            return false;

        _output = output;

        try
        {
            handler(command);
        }
        finally
        {
            _output = null;
        }

        return true;
    }

    // 함수들이 만든 스펙을 지금 풀고 있는 커맨드의 것으로 모은다.
    private void Collect(CommandSpecBase spec) => _output.Add(spec);

    // <<at 표지 명령 …>> — 모으기만 한다. 명령 글은 닿았을 때 푼다(TryParseInline) — 대상 슬롯은 그때의 무대로 판정한다.
    private void CollectAt(string beat, params string[] command)
    {
        string[] args = new string[(command?.Length ?? 0) + 1];
        args[0] = beat;

        if (command != null)
            command.CopyTo(args, 1);

        if (!LineBeatSchedule.TryReadAt(args, "at", out AtCommand at, out string error))
        {
            Debug.LogError($"[줄의 자리] {AuthoredText(LineBeatSchedule.AtCommandName, args)} — {error}. 실행하지 않는다.");
            return;
        }

        _playbackDriver.EnqueueAt(at);
    }

    // <<gap 이름 길이>> — 모으기만 한다. 줄에 들어갈 때 그 줄의 앵커에 붙는다(InlineCommandTrack.Begin).
    private void CollectGap(string anchor, params string[] rest)
    {
        string[] args = new string[(rest?.Length ?? 0) + 1];
        args[0] = anchor;

        if (rest != null)
            rest.CopyTo(args, 1);

        if (!LineBeatSchedule.TryReadGap(args, "gap", out GapCommand gap, out string error))
        {
            Debug.LogError($"[줄의 자리] {AuthoredText(LineBeatSchedule.GapCommandName, args)} — {error}. 간격을 두지 않는다.");
            return;
        }

        _playbackDriver.EnqueueGap(gap);
    }

    // 줄의 앵커에 놓인 명령(<<at>>)을 스펙으로 풀어 output 뒤에 붙인다. authored는 로그용 — 대본에 쓴 꼴.
    // output에 이미 든 것은 같은 앵커의 앞 명령이다 — 대상 판정이 그 선언(actor · slot · cast)을 본다.
    // 전경 명령(wait — pause · screen_cover)도 받는다 — 그 앵커의 뒤 명령을 붙잡고, 다음 앵커는 그것이 끝난 뒤에 열린다
    // (docs/PLAN_line-anchor.md A7 · AR3).
    public bool TryParseInline(in StageCommand command, string authored, List<CommandSpecBase> output)
    {
        _parsed.Clear();

        if (!TryParse(command, _parsed))
        {
            Debug.LogError($"[줄의 자리] 표에 없는 커맨드 '{command.Name}': {authored}. 실행하지 않는다.");
            return false;
        }

        if (!_roleGate.TryAccept(output, _parsed, out string reason))
        {
            Debug.LogError($"[줄의 자리] {authored} — {reason}. 실행하지 않는다.");
            return false;
        }

        output.AddRange(_parsed);
        return true;
    }

    private static string AuthoredText(string commandName, string[] args)
    {
        var sb = new StringBuilder("<<").Append(commandName);

        for (int i = 0; i < args.Length && args[i] != null; i++)
            sb.Append(' ').Append(args[i]);

        return sb.Append(">>").ToString();
    }

    // 숫자 인자. 비면 fallback(생략), 못 읽으면 경고 + fallback — 조용히 0이 되지 않는다.
    private static float Float(StageCommand c, int index, float fallback)
    {
        string token = c.Arg(index);

        if (token == null)
            return fallback;

        if (YarnNumberParser.TryParseFloat(token, out float value))
            return value;

        Debug.LogWarning(
            $"[YarnCommandBridge] <<{c.Name}>> 인자 {index}가 숫자가 아니다 ('{token}'). {fallback}으로 간다.");

        return fallback;
    }

    // 부호 있는 단위 토큰("-2u", "+0.5u"). 캐릭터·샷·배경 핸들러가 함께 쓴다.
    private static float ParseSignedUnit(
        string token,
        float fallbackUnits = 0f)
    {
        if (string.IsNullOrWhiteSpace(token))
            return YarnUnitParser.Parse(token, fallbackUnits);

        string trimmed = token.Trim();

        if (trimmed.StartsWith("-", System.StringComparison.Ordinal))
            return -YarnUnitParser.Parse(trimmed[1..], Mathf.Abs(fallbackUnits));

        if (trimmed.StartsWith("+", System.StringComparison.Ordinal))
            return YarnUnitParser.Parse(trimmed[1..], Mathf.Abs(fallbackUnits));

        return YarnUnitParser.Parse(trimmed, fallbackUnits);
    }
}

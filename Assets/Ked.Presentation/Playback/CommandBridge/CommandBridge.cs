using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 대본의 커맨드가 들어오는 곳. 커맨드 이름을 표에서 찾아 그 함수를 부르고, 함수가 CommandSpec(실행할 것)을 모은다.
///
/// 커맨드 하나를 더하려면 두 곳만 적는다:
///   1. CommandBridge.Table.cs      표에 한 줄 — 이름 · 인자 자리 · 생략값
///   2. CommandBridge.&lt;영역&gt;.cs    함수 하나 — 글자를 값으로 읽어 Collect(new …CommandSpec)
///
/// 대본의 연출 명령은 모두 줄의 앵커에 붙는다 — &lt;&lt;at 앵커 명령 …&gt;&gt;. 들어오는 길은 이것 하나다:
///   굽기가 줄의 앵커에 모아 두고(EpisodeLine.Anchors) → 줄이 그 앵커에 닿으면 TryParseInline이 표에서 이름을 찾아 함수를 부른다.
/// at 없이 쓴 무대 커맨드는 굽기가 받지 않는다 — 그 에피소드를 굽지 못한 것으로 알린다.
///
/// 바로 실행하는 명령(surface_layout · surface_reset)은 에피소드 재생기가 TryRunImmediate로 부른다.
/// </summary>
public sealed partial class StageCommandBridge
{
    private readonly RectTransform _charRigPrefab;       // 캐릭터 및 배경 리그를 생성할 때 사용하는 프리팹
    private MotionLibrary _motions;                      // 이름으로 모션을 검색하는 라이브러리
    private readonly PopupPresetDBSO _popupPreset;       // 팝업 연출의 기본 설정
    private readonly Dictionary<string, Handler> _table; // 커맨드 이름과 처리 함수를 연결하는 표(명령어 사전)
    
    private CommandRoleGate _roleGate;                                  // 커맨드가 대상으로 삼을 무대
    private DialogueBoxPresentationController _dialogueBoxPresentation; // 대사창을 직접 제어하는 명령이 사용할 컨트롤러

    private List<CommandSpecBase> _output;                  // 스펙을 최종적으로 전달할 외부 리스트
    private readonly List<CommandSpecBase> _parsed = new(); // 현재 커맨드 하나를 해석한 결과를 임시로 보관하는 리스트

    public StageCommandBridge(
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

    /// <summary>재생에 잇는다 — 대상 판정이 볼 무대와, 바로 실행하는 명령이 다룰 대사창을 받는다.</summary>
    public void Bind(
        PresentationStage stage,
        DialogueBoxPresentationController dialogueBoxPresentation)
    {
        _roleGate = new CommandRoleGate(stage);
        _dialogueBoxPresentation = dialogueBoxPresentation;
    }

    /// <summary>
    /// 바로 실행하는 명령을 그 자리에서 한다 — 에피소드 재생기가 부른다. 함수는 CommandBridge.Control.cs.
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

    // 숫자 인자. 비면 fallback(생략), 못 읽으면 경고 + fallback — 조용히 0이 되지 않는다.
    private static float Float(StageCommand c, int index, float fallback)
    {
        string token = c.Arg(index);

        if (token == null)
            return fallback;

        if (YarnNumberParser.TryParseFloat(token, out float value))
            return value;

        Debug.LogWarning(
            $"[StageCommandBridge] <<{c.Name}>> 인자 {index}가 숫자가 아니다 ('{token}'). {fallback}으로 간다.");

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

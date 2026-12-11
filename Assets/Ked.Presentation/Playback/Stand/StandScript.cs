using System.Text;

/// <summary>
/// 「세워 보기」의 대본 — 맞춘 요청(StandRequest.TryResolve)을 장면 하나짜리 짧은 대본으로 짓는다(docs/PLAN_player.md §5.3).
/// 대본과 같은 커맨드(bg_spawn · slot · cast · place)로 세우므로 이름 찾기 · 앵커(배율 · 자리) · 이모지의 자리 · 다시 읽기가
/// 대본과 같은 길을 지난다 — 인물 파일을 고치면 지금 줄을 다시 트는 것으로 다시 선다.
///
///   title: ked_stand
///   ---
///   &lt;&lt;at start bg_spawn stand_bg dune_day stage00 far&gt;&gt;     배경이 있을 때만
///   &lt;&lt;at start bg_fade_in stand_bg 0fr&gt;&gt;
///   &lt;&lt;at start slot stand stage00 mid&gt;&gt;
///   &lt;&lt;at start cast stand maru a 01&gt;&gt;
///   &lt;&lt;at start place stand -6u 0u 0fr&gt;&gt;                    곁에 세울 인물이 없으면 0u(가운데)
///   &lt;&lt;at start fade_in stand 0fr&gt;&gt;
///   &lt;&lt;at start slot stand_beside stage00 mid&gt;&gt;              곁에 세울 인물이 있을 때만
///   &lt;&lt;at start cast stand_beside dain a 01&gt;&gt;
///   &lt;&lt;at start place stand_beside 6u 0u 0fr&gt;&gt;
///   &lt;&lt;at start fade_in stand_beside 0fr&gt;&gt;
///   세워 보기 · maru · a · 01 · 곁에 dain · a · 01 #caption #line:ked_stand
///   ===
///
/// 인물은 fade_in으로 드러낸다 — 슬롯의 초상(CharacterPortraitSprite_Root)은 알파 0으로 태어난다(리그 프리팹 · 스키마).
/// 보통의 대본이 fade_in으로 들이는 것과 같다. 다시 세울 때도 slot이 새 리그를 지으므로 대본마다 이 줄이 있어야 보인다.
/// 프리팹의 알파는 바꾸지 않는다 — 바꾸면 모든 대본에서 인물이 fade_in 앞에 한 번 번쩍 보인다.
///
/// 줄은 대사창 없는 꼴(#caption)이다 — 인물을 가리지 않는다. 넘기면 장면이 끝난다(끝 카드).
/// 이름은 TryResolve가 대본에 적을 수 있는 것만 들인다 — 여기서는 다시 보지 않는다.
/// </summary>
public static class StandScript
{
    /// <summary>대본 목록에 실을 때의 자리 — 프로젝트의 파일이 아니다. 알림에 보인다.</summary>
    public const string File = "(세워 보기)";

    /// <summary>에피소드의 이름 — 장면의 루트이자 진행 노드의 대사 입구.</summary>
    public const string EpisodeName = "ked_stand";

    /// <summary>하나뿐인 줄의 ID.</summary>
    public const string LineId = "line:ked_stand";

    public const string FigureSlot = "stand";
    public const string BesideSlot = "stand_beside";
    public const string BackgroundTarget = "stand_bg";

    /// <summary>곁에 세울 인물이 있을 때 둘이 서는 자리(u — 화면 폭의 1/48. 1920이면 240px). 가운데에서 왼쪽 · 오른쪽으로 같은 거리다.</summary>
    public const string BesideDistance = "6u";

    public static string Build(StandRequest resolved)
    {
        StringBuilder yarn = new();

        yarn.Append("title: ").Append(EpisodeName).Append('\n');
        yarn.Append("---\n");

        if (resolved.Background != null)
        {
            Command(yarn, $"bg_spawn {BackgroundTarget} {resolved.Background} stage00 far");
            Command(yarn, $"bg_fade_in {BackgroundTarget} 0fr");
        }

        bool beside = resolved.Beside != null;

        Figure(yarn, FigureSlot, resolved.Figure, beside ? "-" + BesideDistance : "0u");

        if (beside)
            Figure(yarn, BesideSlot, resolved.Beside, BesideDistance);

        yarn.Append("세워 보기 · ").Append(resolved.Figure.Describe());

        if (beside)
            yarn.Append(" · 곁에 ").Append(resolved.Beside.Describe());

        yarn.Append(" #caption #").Append(LineId).Append('\n');
        yarn.Append("===\n");

        return yarn.ToString();
    }

    private static void Figure(StringBuilder yarn, string slot, StandFigure figure, string x)
    {
        Command(yarn, $"slot {slot} stage00 mid");
        Command(yarn, $"cast {slot} {figure.Character} {figure.Outfit} {figure.Expression}");
        Command(yarn, $"place {slot} {x} 0u 0fr");
        Command(yarn, $"fade_in {slot} 0fr");
    }

    private static void Command(StringBuilder yarn, string command) =>
        yarn.Append("<<at start ").Append(command).Append(">>\n");
}

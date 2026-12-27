using Ked.AssetKeys;
using Ked.Presentation.Core;
using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// 「세워 보기」 — 대본의 줄 없이 "이 인물 · 이 옷 · 이 표정을 이 배경 앞에 세워라"(docs/PLAN_player.md §5.3).
/// 재료를 맞추는 툴(Story Assets)이 인물의 배율 · 자리를 고치며 무대를 보려고 부른다.
///
///   받는 길    요청 파일의 "stand" 칸(PlayerRequestFile) · 명령줄의 --stand · --background · --beside(TryParseArguments)
///   맞추기     이름을 프로젝트의 그림 목록과 맞춘다(TryResolve) — 대본과 같은 규칙이다:
///              인물 · 옷은 대소문자를 가리지 않는다 · 표정 번호는 두 자리로 맞춘다(PortraitResolver.NormalizeEmotionCode) ·
///              배경은 backgrounds/ 아래의 키다. 없으면 까닭을 돌려준다 — 부르는 쪽은 무대를 그대로 두고 알린다.
///   세우기     맞춘 것을 짧은 대본으로 짓는다(StandScript) — cast · bg_spawn으로 대본과 같은 길로 선다.
///
/// 이 파일은 유니티를 모른다 — 요청을 읽고 가르는 일은 EditMode 시험이 본다(StandRequestTests).
/// </summary>
public sealed class StandRequest
{
    /// <summary>가운데에 세울 인물.</summary>
    public StandFigure Figure;

    /// <summary>곁에 세울 인물 — 키를 견준다. 없으면 null.</summary>
    public StandFigure Beside;

    /// <summary>배경의 키(assets/backgrounds/ 아래 · 확장자 없음). 없으면 null — 빈 배경이다.</summary>
    public string Background;

    /// <summary>
    /// 명령줄의 세 칸을 읽는다 — <c>--stand 인물[:옷[:표정]]</c> · <c>--background 배경</c> · <c>--beside 인물[:옷[:표정]]</c>.
    /// stand가 비었으면 false(세워 보기가 아니다 — problem은 null). 꼴이 틀렸으면 false와 까닭.
    /// </summary>
    public static bool TryParseArguments(string stand, string background, string beside, out StandRequest request, out string problem)
    {
        request = null;
        problem = null;

        if (string.IsNullOrWhiteSpace(stand))
        {
            if (!string.IsNullOrWhiteSpace(background) || !string.IsNullOrWhiteSpace(beside))
                problem = "--background · --beside는 --stand와 함께 쓴다 — --stand가 없다.";

            return false;
        }

        if (!StandFigure.TryParse(stand, "--stand", out StandFigure figure, out problem))
            return false;

        StandFigure besideFigure = null;

        if (!string.IsNullOrWhiteSpace(beside) && !StandFigure.TryParse(beside, "--beside", out besideFigure, out problem))
            return false;

        request = new StandRequest
        {
            Figure = figure,
            Beside = besideFigure,
            Background = Clean(background),
        };

        return true;
    }

    /// <summary>
    /// 이름을 프로젝트의 그림과 맞춘다. pictureFiles는 assets/ 아래의 PNG — 상대 경로('/'로 잇고 원래 표기 유지 · ProjectPictures.Files).
    /// 맞추면 이름을 폴더의 것(소문자)으로, 표정을 두 자리로 바꾼 새 요청을 돌려준다. 못 맞추면 false와 까닭.
    /// </summary>
    public bool TryResolve(IEnumerable<string> pictureFiles, out StandRequest resolved, out string problem)
    {
        resolved = null;
        HashSet<string> files = new(StringComparer.Ordinal);

        try
        {
            foreach (string file in pictureFiles)
            {
                AssetKind kind;
                if (file.StartsWith("portraits/", StringComparison.Ordinal)) kind = AssetKind.Portrait;
                else if (file.StartsWith("backgrounds/", StringComparison.Ordinal)) kind = AssetKind.Background;
                else continue;
                var key = AssetKey.FromProjectPath(kind, "assets/" + file);
                string prefix = kind == AssetKind.Portrait ? PortraitsFolder : BackgroundsFolder;
                if (!files.Add(prefix + "/" + key.Value + PictureExtension))
                    throw new FormatException("중복 그림: " + file);
            }
        }
        catch (FormatException e) { problem = e.Message; return false; }

        if (!TryResolveFigure(Figure, files, "", out StandFigure figure, out problem))
            return false;

        StandFigure beside = null;

        if (Beside != null && !TryResolveFigure(Beside, files, "곁에 세울 ", out beside, out problem))
            return false;

        string background = null;

        if (Background != null)
        {
            try { background = AssetKey.Parse(AssetKind.Background, Background).Value; }
            catch (FormatException)
            {
                problem = $"배경 '{Background}'는 대본에 적을 수 없는 이름이다 — 빈칸 · # · 따옴표 · 괄호 · '..'를 쓰지 않는다.";
                return false;
            }

            if (!files.Contains(BackgroundsFolder + "/" + background + PictureExtension))
            {
                problem = $"배경 '{Background}'가 없다 — assets/{BackgroundsFolder}/{Background}{PictureExtension}.";
                return false;
            }
        }

        resolved = new StandRequest { Figure = figure, Beside = beside, Background = background };
        return true;
    }

    // 대본에 적는 그림의 자리 — ProjectPictures의 것과 같다(이 파일은 유니티를 몰라 글자로 둔다 · 시험이 둘을 견준다).
    public const string PortraitsFolder = "portraits";
    public const string BackgroundsFolder = "backgrounds";
    public const string PictureExtension = ".png";

    // cast의 생략값 — CommandBridge.Table의 cast와 같다(옷 a · 표정 1). 세워 보기는 그것이 없는 인물이면 첫 옷 · 첫 표정을 세운다(TryResolveFigure).
    public const string DefaultOutfit = "a";
    public const string DefaultExpression = "1";

    private static bool TryResolveFigure(StandFigure asked, HashSet<string> files, string who, out StandFigure resolved, out string problem)
    {
        resolved = null;
        problem = null;

        string character = PortraitKeyNormalizer.CharacterKey(asked.Character);
        string outfit = asked.Outfit == null ? null : PortraitKeyNormalizer.VariantKey(asked.Outfit);
        string expression = asked.Expression == null ? null : PortraitResolver.NormalizeEmotionCode(asked.Expression);

        if (!IsScriptName(character) || character.Contains("/"))
        {
            problem = $"{who}인물 '{asked.Character}'는 대본에 적을 수 없는 이름이다 — 빈칸 · # · 따옴표 · 괄호 · '/'를 쓰지 않는다.";
            return false;
        }

        if (outfit != null && (!IsScriptName(outfit) || outfit.Contains("/")))
        {
            problem = $"{who}인물 '{asked.Character}'의 옷 '{asked.Outfit}'는 대본에 적을 수 없는 이름이다.";
            return false;
        }

        if (expression != null && expression.Length == 0)
        {
            problem = $"{who}인물 '{asked.Character}'의 표정 '{asked.Expression}'은 번호가 아니다 — 한두 자리 숫자(1 · 01)로 적는다.";
            return false;
        }

        // portraits/<인물>/<옷>/<표정>.png — 인물 · 옷 · 표정 번호를 모은다(1.png도 01이다 — PortraitResolver와 같다).
        SortedSet<string> characters = new(StringComparer.Ordinal);
        Dictionary<string, SortedSet<string>> outfits = new(StringComparer.Ordinal);

        foreach (string file in files)
        {
            string[] parts = file.Split('/');

            if (parts.Length != 4 || parts[0] != PortraitsFolder || !parts[3].EndsWith(PictureExtension, StringComparison.Ordinal))
                continue;

            characters.Add(parts[1]);

            if (parts[1] != character)
                continue;

            if (!outfits.TryGetValue(parts[2], out SortedSet<string> codes))
                outfits[parts[2]] = codes = new SortedSet<string>(StringComparer.Ordinal);

            string code = PortraitResolver.NormalizeEmotionCode(parts[3].Substring(0, parts[3].Length - PictureExtension.Length));

            if (code.Length > 0)
                codes.Add(code);
        }

        if (!characters.Contains(character))
        {
            problem = $"{who}인물 '{asked.Character}'가 없다 — assets/{PortraitsFolder}/{asked.Character}/에 그림이 없다." + Listing("있는 인물", characters);
            return false;
        }

        // 옷을 적지 않았으면 cast의 생략값(a), 그 인물에게 a가 없으면 이름 순으로 첫 옷.
        outfit ??= outfits.ContainsKey(DefaultOutfit) ? DefaultOutfit : First(outfits.Keys);

        if (!outfits.TryGetValue(outfit, out SortedSet<string> expressions))
        {
            problem = $"{who}인물 '{asked.Character}'에게 옷 '{asked.Outfit}'의 그림이 없다." + Listing("있는 옷", new SortedSet<string>(outfits.Keys, StringComparer.Ordinal));
            return false;
        }

        // 표정을 적지 않았으면 cast의 생략값(01), 그 옷에 01이 없으면 번호 순으로 첫 표정 — 툴이 "아무 표정이나 세워 보라"고 할 때다.
        string defaultExpression = PortraitResolver.NormalizeEmotionCode(DefaultExpression);
        expression ??= expressions.Contains(defaultExpression) ? defaultExpression : First(expressions);

        if (expression == null || !expressions.Contains(expression))
        {
            problem = $"{who}인물 '{asked.Character}'의 옷 '{outfit}'에 표정 {expression ?? "(번호)"}의 그림이 없다." + Listing("있는 표정", expressions);
            return false;
        }

        resolved = new StandFigure { Character = character, Outfit = outfit, Expression = expression };
        return true;
    }

    // 대본(yarn)의 커맨드 인자 · 줄 글에 그대로 적을 수 있는 이름인가 — 빈칸은 인자를 가르고, 나머지는 줄 글의 표시(#태그 · [마크업] · {변수})다.
    internal static bool IsScriptName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        foreach (char c in name)
        {
            if (char.IsWhiteSpace(c) || c == '#' || c == '"' || c == '<' || c == '>' || c == '[' || c == ']' ||
                c == '{' || c == '}' || c == ':' || c == '\\')
                return false;
        }

        return true;
    }

    private static string First(IEnumerable<string> names)
    {
        string first = null;

        foreach (string name in names)
        {
            if (first == null || string.CompareOrdinal(name, first) < 0)
                first = name;
        }

        return first;
    }

    private static string Listing(string label, SortedSet<string> names)
    {
        if (names.Count == 0)
            return $" ({label}: 없음)";

        const int shown = 12;
        StringBuilder list = new();
        int count = 0;

        foreach (string name in names)
        {
            if (count == shown)
            {
                list.Append($" 외 {names.Count - shown}");
                break;
            }

            if (count > 0)
                list.Append(" · ");

            list.Append(name);
            count++;
        }

        return $" ({label}: {list})";
    }

    internal static string Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>로그에 적을 한 줄 — <c>maru · a · 01 (배경 dune_day · 곁에 dain · a · 01)</c>.</summary>
    public string Describe()
    {
        StringBuilder text = new(Figure.Describe());
        List<string> more = new();

        if (Background != null)
            more.Add("배경 " + Background);

        if (Beside != null)
            more.Add("곁에 " + Beside.Describe());

        if (more.Count > 0)
            text.Append(" (").Append(string.Join(" · ", more)).Append(')');

        return text.ToString();
    }
}

/// <summary>세워 볼 인물 하나 — 인물 · 옷 · 표정. 옷 · 표정이 null이면 맞출 때 정한다(cast의 생략값 a · 01, 없으면 첫 옷 · 첫 표정).</summary>
public sealed class StandFigure
{
    public string Character;
    public string Outfit;
    public string Expression;

    /// <summary>명령줄의 꼴 <c>인물[:옷[:표정]]</c>을 읽는다. 빈 칸(<c>maru::02</c>)은 생략값이다.</summary>
    public static bool TryParse(string token, string from, out StandFigure figure, out string problem)
    {
        figure = null;
        problem = null;

        string[] parts = (token ?? "").Split(':');

        if (parts.Length > 3)
        {
            problem = $"{from} '{token}' — 인물[:옷[:표정]] 꼴이어야 한다(예: maru:a:01).";
            return false;
        }

        string character = StandRequest.Clean(parts[0]);

        if (character == null)
        {
            problem = $"{from} '{token}' — 인물의 이름이 비었다.";
            return false;
        }

        figure = new StandFigure
        {
            Character = character,
            Outfit = parts.Length > 1 ? StandRequest.Clean(parts[1]) : null,
            Expression = parts.Length > 2 ? StandRequest.Clean(parts[2]) : null,
        };

        return true;
    }

    public string Describe() => $"{Character} · {Outfit ?? "-"} · {Expression ?? "-"}";
}

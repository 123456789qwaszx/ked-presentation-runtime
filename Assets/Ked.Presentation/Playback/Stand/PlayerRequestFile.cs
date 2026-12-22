using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// 요청 파일(<c>&lt;프로젝트&gt;/player-request.json</c>)의 내용 — docs/PLAN_player.md §5.3.
///
/// <code>
/// { "line": "line:g020_evl1" }                         그 줄로 간다
/// { "previewLine": "line:g020_evl1" }                  저장하지 않고 앞 앵커부터 미리 본다
/// { "previewLine": "line:g020_evl1", "atUs": 800000 }  첫 앵커에서 0.8초 뒤 화면에 멈춘다
/// { "previewLine": "line:g020_evl1", "trace": true }   미리 보기의 실행 순서와 시각도 기록한다
/// { "story": "leafia" }                                그 이야기의 첫 챕터를 처음부터 — line이 없을 때만 본다
/// { "stand": { "character": "maru", "outfit": "a", "expression": "01",
///              "background": "dune_day",
///              "beside": { "character": "dain", "outfit": "a", "expression": "01" } } }
///                                                      세워 보기 — 있으면 line · story를 보지 않는다
/// </code>
///
///   모르는 칸은 넘어간다(툴의 새 판이 칸을 더해도 옛 플레이어가 깨지지 않는다).
///   stand의 outfit · expression · background · beside는 없어도 된다(cast의 생략값 a · 01 — 없으면 첫 옷 · 첫 표정 · 빈 배경 · 혼자).
///   표정은 글("01")로도 수(1)로도 받는다.
/// 이 파일은 유니티를 모른다 — EditMode 시험이 본다(StandRequestTests).
/// </summary>
public sealed class PlayerRequestFile
{
    public string Line;
    public string Story;
    public string PreviewLine;
    public string StudioRequest;
    public string KedLaunch;
    public bool Trace;
    public long? AtUs;
    public const string TimeArgument = "--at-us";

    public static bool TryReadTimeArgument(string[] args, out long? timeUs)
    {
        timeUs = null;
        int index = Array.IndexOf(args, TimeArgument);
        if (index < 0)
            return true;
        if (index + 1 >= args.Length || Array.LastIndexOf(args, TimeArgument) != index ||
            !TryMicroseconds(args[index + 1], out long us))
            return false;
        timeUs = us;
        return true;
    }

    private static bool TryMicroseconds(string text, out long us) =>
        long.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out us)
        && us >= 0;

    /// <summary>세워 보기. 없으면 null.</summary>
    public StandRequest Stand;

    /// <summary>글을 읽는다. 읽지 못했으면 false와 까닭(그 꼴을 함께 적는다).</summary>
    public static bool TryRead(string json, out PlayerRequestFile request, out string problem)
    {
        request = null;
        problem = null;

        JObject root;

        try
        {
            root = JToken.Parse(json ?? "", new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }) as JObject;
        }
        catch (JsonException error)
        {
            problem = $"JSON이 아니다 — {Shape} ({error.Message})";
            return false;
        }

        if (root == null)
        {
            problem = $"비어 있거나 {{ }}가 아니다 — {Shape}";
            return false;
        }

        if (!TryText(root, "line", "line", out string line, out problem) ||
            !TryText(root, "story", "story", out string story, out problem))
            return false;

        string studio = root["studioRequest"]?.Type == JTokenType.String ? (string)root["studioRequest"] : null;
        string intent = root["kedLaunch"]?.Type == JTokenType.String ? (string)root["kedLaunch"] : null;
        bool trace = false;
        if (root.TryGetValue("trace", out JToken traceToken))
        {
            if (traceToken.Type != JTokenType.Boolean || root["previewLine"] == null)
            {
                problem = "trace는 previewLine과 함께 true 또는 false로 지정한다.";
                return false;
            }
            trace = (bool)traceToken;
        }

        long? atUs = null;
        if (root.TryGetValue("atUs", out JToken time))
        {
            if (root["previewLine"] == null || trace || time.Type != JTokenType.Integer ||
                !TryMicroseconds(time.ToString(Formatting.None), out long value))
            {
                problem = "atUs는 previewLine과 함께 0 이상의 정수 마이크로초로 지정한다. trace와 함께 쓸 수 없다.";
                return false;
            }
            atUs = value;
        }

        // 별도 키를 쓴다. 옛 Player가 모르는 옵션만 무시하고 일반 line의 저장 경로로 들어가면 안 된다.
        if (root.TryGetValue("previewLine", out JToken preview))
        {
            string id = preview.Type == JTokenType.String ? StandRequest.Clean((string)preview) : null;
            if (id == null || root["line"] != null || root["story"] != null || root["stand"] != null)
            {
                problem = "previewLine은 비어 있지 않은 줄 ID 하나만 받는다. line · story · stand와 함께 쓸 수 없다.";
                return false;
            }
            request = new PlayerRequestFile { StudioRequest = studio, KedLaunch = intent, PreviewLine = id, Trace = trace, AtUs = atUs };
            return true;
        }

        StandRequest stand = null;
        JToken standToken = root["stand"];

        if (standToken != null && standToken.Type != JTokenType.Null)
        {
            if (standToken is not JObject standObject)
            {
                problem = $"\"stand\"는 {{ \"character\": \"인물\", … }} 꼴이어야 한다 — {Shape}";
                return false;
            }

            if (!TryFigure(standObject, "stand", out StandFigure figure, out problem) ||
                !TryText(standObject, "background", "stand.background", out string background, out problem))
                return false;

            StandFigure beside = null;
            JToken besideToken = standObject["beside"];

            if (besideToken != null && besideToken.Type != JTokenType.Null)
            {
                if (besideToken is not JObject besideObject)
                {
                    problem = "\"stand.beside\"는 { \"character\": \"인물\", \"outfit\": \"옷\", \"expression\": \"표정\" } 꼴이어야 한다.";
                    return false;
                }

                if (!TryFigure(besideObject, "stand.beside", out beside, out problem))
                    return false;
            }

            stand = new StandRequest { Figure = figure, Beside = beside, Background = background };
        }

        request = new PlayerRequestFile { StudioRequest = studio, KedLaunch = intent, Line = line, Story = story, Stand = stand };
        return true;
    }

    /// <summary>알림에 함께 적는 꼴.</summary>
    public const string Shape =
        "{ \"line\": \"줄 ID\" } · { \"previewLine\": \"줄 ID\" } · { \"story\": \"이야기\" } · { \"stand\": { \"character\": \"인물\" } } 가운데 하나다.";

    private static bool TryFigure(JObject json, string where, out StandFigure figure, out string problem)
    {
        figure = null;

        if (!TryText(json, "character", where + ".character", out string character, out problem) ||
            !TryText(json, "outfit", where + ".outfit", out string outfit, out problem) ||
            !TryText(json, "expression", where + ".expression", out string expression, out problem))
            return false;

        if (character == null)
        {
            problem = $"\"{where}.character\"(세울 인물)가 비었다.";
            return false;
        }

        figure = new StandFigure { Character = character, Outfit = outfit, Expression = expression };
        return true;
    }

    // 글 칸 하나 — 없거나 null · 빈 글이면 null. 수는 글로 받는다(표정 1). 그 밖의 꼴(배열 · 객체)은 잘못이다.
    private static bool TryText(JObject json, string name, string where, out string value, out string problem)
    {
        value = null;
        problem = null;

        JToken token = json[name];

        if (token == null || token.Type == JTokenType.Null)
            return true;

        if (token.Type != JTokenType.String && token.Type != JTokenType.Integer)
        {
            problem = $"\"{where}\"는 글이어야 한다.";
            return false;
        }

        value = StandRequest.Clean(Convert.ToString(((JValue)token).Value, System.Globalization.CultureInfo.InvariantCulture));
        return true;
    }
}

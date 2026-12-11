using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// 인물의 설정 — 프로젝트의 <c>assets/portraits/&lt;인물&gt;/character.json</c>(docs/PLAN_player.md §5.2 · P4).
///
/// <code>
/// {
///   "format": "ked-character/1",
///   "scale": 0.585366,                       배율
///   "offset": [0, 223.9024],                 서는 자리의 어긋남(px)
///   "emoji": [0, 800],                       이모지가 뜨는 자리 — 발에서 잰 px, y는 위
///   "outfits": { "b": { "scale": 0.62, "offset": [0, 200], "emoji": [0, 760] } }
///                                            옷마다의 배율 · 자리 · 이모지의 자리(플레이어 0.5부터 배율 · 자리 — N3)
///   "expressions": { "01": "웃음" }          툴만 쓰는 칸 — 표정의 이름(Story Assets). 읽지 않는다
/// }
/// </code>
///
///   적지 않은 칸은 기본값이다 — 배율 1 · 자리 0 · 이모지는 무대의 기본 자리. 모르는 칸은 넘어간다.
///   옷에 적지 않은 칸은 **칸마다** 인물의 값을 따른다(옷에 배율만 적으면 자리는 인물의 자리). 옷 항목이 없으면 인물의 값이다.
///   옷의 항목은 여기서 완성된 값으로 지어 표에 넣는다 — 표(RoleAnchorTuningDBSO)는 섞지 않고 찾기만 한다.
///   "expressions"는 재료 툴(Story Assets)이 표정 번호에 붙이는 이름이다 — 플레이어는 읽지 않는다(대본은 표정을 번호로 부른다).
///   플레이어가 읽는 칸을 더할 때 이 이름을 다른 뜻으로 쓰지 않는다(docs/PLAN_player.md §5.2).
///   파일이 없으면 기본값으로 선다(알리지 않는다). 깨졌으면 까닭을 돌려준다 — 그 인물은 기본값으로 선다.
///   인물의 이름은 그림과 같은 폴더 이름이다(대소문자를 가리지 않는다).
///
/// 읽은 값은 표 둘에 넣는다 — 배율 · 자리는 RoleAnchorTuningDBSO(앵커 커맨드가 읽는다), 이모지의 자리는
/// EmojiLocatorTuningDBSO(이모지 로케이터가 읽는다). 표는 에셋이 아니라 켤 때 짓는 그릇이다 — 값은 프로젝트에만 있다.
/// 플레이어(SampleBootstrap)와 값을 뽑는 메뉴(PresentationTuningExporter)가 이 길 하나를 쓴다.
/// </summary>
public static class ProjectCharacters
{
    public const string FileName = "character.json";
    public const string Format = "ked-character/1";

    /// <summary>
    /// 초상 폴더(assets/portraits) 아래 인물마다의 character.json을 읽어 표 둘을 채운다 — 전에 든 것은 비운다.
    /// 읽지 못한 파일의 까닭을 돌려준다(부르는 쪽이 알린다). 폴더가 없으면 표가 빈다 — 모두 기본값이다.
    /// </summary>
    public static List<string> Fill(string portraitsFolder, RoleAnchorTuningDBSO anchors, EmojiLocatorTuningDBSO emojiLocators)
    {
        List<string> problems = new();
        List<RoleAnchorTuningDBSO.Entry> anchorEntries = new();
        List<EmojiLocatorTuningDBSO.Entry> locatorEntries = new();

        foreach (string path in FindFiles(portraitsFolder))
        {
            string character = Path.GetFileName(Path.GetDirectoryName(path));

            try
            {
                Read(File.ReadAllText(path), character, anchorEntries, locatorEntries);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException
                                          || error is JsonException || error is FormatException
                                          || error is InvalidCastException || error is ArgumentException)
            {
                problems.Add(
                    $"assets/portraits/{character}/{FileName}을 읽지 못했다 — 그 인물은 기본값(배율 1 · 자리 0)으로 선다. ({error.Message})");
            }
        }

        anchors.UseEntries(anchorEntries);
        emojiLocators.UseEntries(locatorEntries);
        return problems;
    }

    /// <summary>파일들의 표식 — 자리 · 크기 · 고친 시각. 같으면 바뀐 것이 없다(다시 읽기가 견준다).</summary>
    public static string StampOf(string portraitsFolder)
    {
        StringBuilder stamp = new();

        foreach (string path in FindFiles(portraitsFolder))
        {
            try
            {
                FileInfo info = new(path);
                stamp.Append(path).Append('|').Append(info.Length).Append('|').Append(info.LastWriteTimeUtc.Ticks).Append('\n');
            }
            catch (Exception)
            {
                // 그 사이에 지워졌다 — 다음 박자에 다시 본다.
            }
        }

        return stamp.ToString();
    }

    // 글 하나를 읽어 표의 항목으로 — 다 읽은 뒤에만 더한다(깨진 파일의 반쪽이 들어가지 않게).
    private static void Read(
        string text,
        string character,
        List<RoleAnchorTuningDBSO.Entry> anchorEntries,
        List<EmojiLocatorTuningDBSO.Entry> locatorEntries)
    {
        JObject json = JObject.Parse(text);

        string format = (string)json["format"];

        if (format != Format)
            throw new FormatException($"\"format\"이 \"{Format}\"가 아니다(\"{format}\")");

        float scale = ReadScale(json, 1f, "scale");
        Vector2 offset = ReadPoint(json, "offset", Vector2.zero);

        List<RoleAnchorTuningDBSO.Entry> anchors = new()
        {
            new RoleAnchorTuningDBSO.Entry { key = character, variant = "", offset = offset, visualScale = scale },
        };

        List<EmojiLocatorTuningDBSO.Entry> locators = new();

        if (json["emoji"] != null)
            locators.Add(Locator(character, "", ReadPoint(json, "emoji", default)));

        if (json["outfits"] != null)
        {
            if (json["outfits"] is not JObject outfits)
                throw new FormatException("\"outfits\"는 { \"옷\": { \"scale\": 1, \"offset\": [x, y], \"emoji\": [x, y] } } 꼴이어야 한다");

            foreach (JProperty outfit in outfits.Properties())
            {
                if (outfit.Value is not JObject values)
                    throw new FormatException($"\"outfits\"의 \"{outfit.Name}\"은 {{ \"scale\": 1, \"offset\": [x, y], \"emoji\": [x, y] }} 꼴이어야 한다");

                // 옷에 배율이나 자리를 적었을 때만 그 옷의 항목을 짓는다 — 적지 않은 칸은 인물의 값.
                if (values["scale"] != null || values["offset"] != null)
                {
                    anchors.Add(new RoleAnchorTuningDBSO.Entry
                    {
                        key = character,
                        variant = outfit.Name,
                        offset = ReadPoint(values, "offset", offset),
                        visualScale = ReadScale(values, scale, $"outfits.{outfit.Name}.scale"),
                    });
                }

                if (values["emoji"] != null)
                    locators.Add(Locator(character, outfit.Name, ReadPoint(values, "emoji", default)));
            }
        }

        anchorEntries.AddRange(anchors);
        locatorEntries.AddRange(locators);
    }

    // "scale" — 0보다 크다. 없으면 fallback. where는 알림에 적을 칸의 이름.
    private static float ReadScale(JObject json, float fallback, string where)
    {
        if (json["scale"] == null)
            return fallback;

        float scale = json["scale"].Value<float>();

        if (!(scale > 0f))
            throw new FormatException($"\"{where}\"은 0보다 커야 한다");

        return scale;
    }

    private static EmojiLocatorTuningDBSO.Entry Locator(string character, string outfit, Vector2 position)
        => new() { character = character, variant = outfit, position = position };

    // [x, y] — 없으면 fallback.
    private static Vector2 ReadPoint(JObject json, string name, Vector2 fallback)
    {
        JToken token = json[name];

        if (token == null)
            return fallback;

        if (token is not JArray point || point.Count != 2)
            throw new FormatException($"\"{name}\"은 [x, y]여야 한다");

        return new Vector2(point[0].Value<float>(), point[1].Value<float>());
    }

    // 인물 폴더마다의 character.json — 자리 순. 폴더가 없으면 빈다.
    private static List<string> FindFiles(string portraitsFolder)
    {
        List<string> paths = new();

        if (string.IsNullOrEmpty(portraitsFolder) || !Directory.Exists(portraitsFolder))
            return paths;

        foreach (string folder in Directory.GetDirectories(portraitsFolder))
        {
            string path = Path.Combine(folder, FileName);

            if (File.Exists(path))
                paths.Add(path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }
}

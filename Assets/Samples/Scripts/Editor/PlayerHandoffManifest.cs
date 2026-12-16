using System;
using System.Linq;
using System.Xml.Linq;

/// <summary>
/// 넘겨받기의 선언 — 플레이어의 Android 선언 파일(AndroidManifest.xml)에 "이 Intent를 받는다"를 적는다(docs/PLAN_player.md §5.6).
///
/// 유니티가 지은 선언 파일에서 첫 화면(MAIN · LAUNCHER를 받는 activity)을 찾아 받는 조건을 하나 더한다.
/// 어느 activity가 첫 화면인지는 유니티의 설정(Activity · GameActivity)에 따라 달라지므로 이름으로 찾지 않는다.
/// 이 파일은 유니티를 모른다 — tests/PlayerRuntime이 본다. 빌드에 거는 곳은 Editor/PlayerHandoffBuild.cs다.
/// </summary>
public static class PlayerHandoffManifest
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    /// <summary>선언 파일의 글에 받는 조건을 더한 글. 이미 있으면 그대로다. 첫 화면을 찾지 못하면 false와 까닭.</summary>
    public static bool TryPatch(string manifest, out string patched, out string problem)
    {
        patched = manifest;
        problem = null;

        XDocument document;

        try
        {
            document = XDocument.Parse(manifest ?? "");
        }
        catch (Exception error)
        {
            problem = $"선언 파일을 읽지 못했다. ({error.Message})";
            return false;
        }

        XElement launcher = document.Descendants("activity").FirstOrDefault(IsLauncher);

        if (launcher == null)
        {
            problem = "선언 파일에 첫 화면(MAIN · LAUNCHER를 받는 activity)이 없다.";
            return false;
        }

        // 다른 앱이 켤 수 있어야 한다.
        launcher.SetAttributeValue(Android + "exported", "true");

        if (!launcher.Elements("intent-filter").Any(Receives))
        {
            launcher.Add(new XElement("intent-filter",
                new XElement("action", new XAttribute(Android + "name", PlayerHandoff.Action)),
                new XElement("category", new XAttribute(Android + "name", "android.intent.category.DEFAULT")),
                new XElement("data", new XAttribute(Android + "mimeType", PlayerHandoff.MimeType))));
        }

        patched = (document.Declaration == null ? "" : document.Declaration + Environment.NewLine) + document.ToString();
        return true;
    }

    private static bool IsLauncher(XElement activity) => activity.Elements("intent-filter").Any(filter =>
        filter.Elements("action").Any(a => (string)a.Attribute(Android + "name") == "android.intent.action.MAIN") &&
        filter.Elements("category").Any(c => (string)c.Attribute(Android + "name") == "android.intent.category.LAUNCHER"));

    private static bool Receives(XElement filter) =>
        filter.Elements("action").Any(a => (string)a.Attribute(Android + "name") == PlayerHandoff.Action);
}

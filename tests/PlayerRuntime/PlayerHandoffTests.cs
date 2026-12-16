using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

// 넘겨받기(docs/PLAN_player.md §5.6) — 요청 읽기 · 답 짓기 · 묶음 풀기 · 선언 파일 고치기. Android와 닿는 곳은 여기서 보지 못한다.
[TestFixture]
public class PlayerHandoffTests
{
    private string _folder;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "ked-handoff-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    // ── 요청 ──

    [Test]
    public void 이_시각_확인은_story가_같이_와도_미리_보기로_읽는다()
    {
        // 편집 앱이 보내는 꼴 그대로다(KED 모바일 Handoff.ToJson).
        const string json = "{\"v\":1,\"project\":\"sample-project\",\"revision\":3,\"story\":\"dune_bazaar\"," +
                            "\"previewLine\":\"line:db01_024\",\"atUs\":400000,\"pack\":\"0f3c9a1b2c3d4e5f\"}";

        Assert.True(PlayerHandoff.TryRead(json, out PlayerHandoff handoff, out string problem), problem);
        Assert.That(handoff.Project, Is.EqualTo("sample-project"));
        Assert.That(handoff.Revision, Is.EqualTo(3));
        Assert.That(handoff.Pack, Is.EqualTo("0f3c9a1b2c3d4e5f"));
        Assert.That(handoff.Request.PreviewLine, Is.EqualTo("line:db01_024"));
        Assert.That(handoff.Request.AtUs, Is.EqualTo(400000));
        Assert.That(handoff.Request.Line, Is.Null);
        Assert.That(handoff.Request.Story, Is.Null);

        JObject reply = JObject.Parse(handoff.Applied());
        Assert.That((string)reply["type"], Is.EqualTo("applied"));
        Assert.That((int)reply["v"], Is.EqualTo(1));
        Assert.That((int)reply["revision"], Is.EqualTo(3));
        Assert.That((string)reply["line"], Is.EqualTo("line:db01_024"));
        Assert.That((long)reply["atUs"], Is.EqualTo(400000));
        Assert.That((bool)reply["partial"], Is.False);
        Assert.That(reply["error"], Is.Null);
    }

    [Test]
    public void 줄부터_재생과_미리_보기와_열기만을_가른다()
    {
        Assert.True(PlayerHandoff.TryRead("{\"v\":1,\"project\":\"p\",\"revision\":4,\"story\":\"s\",\"line\":\"line:a\"}", out PlayerHandoff play, out _));
        Assert.That(play.Request.Line, Is.EqualTo("line:a"));
        Assert.That(play.Request.PreviewLine, Is.Null);
        Assert.That(play.Pack, Is.Null);
        Assert.That(JObject.Parse(play.Applied())["atUs"], Is.Null);

        Assert.True(PlayerHandoff.TryRead("{\"v\":1,\"project\":\"p\",\"revision\":5,\"story\":\"s\",\"previewLine\":\"line:a\"}", out PlayerHandoff preview, out _));
        Assert.That(preview.Request.PreviewLine, Is.EqualTo("line:a"));
        Assert.That(preview.Request.AtUs, Is.Null);

        // 줄이 없으면 작품만 받는다 — story만으로 재생을 시작하지 않는다(이어하기 저장을 덮지 않는다).
        Assert.True(PlayerHandoff.TryRead("{\"v\":1,\"project\":\"p\",\"revision\":6,\"story\":\"s\"}", out PlayerHandoff open, out _));
        Assert.That(open.Request, Is.Null);
        JObject reply = JObject.Parse(open.Applied());
        Assert.That(reply["line"], Is.Null);
        Assert.That((int)reply["revision"], Is.EqualTo(6));
    }

    [Test]
    public void 읽지_못한_요청은_까닭과_함께_번호를_돌려준다()
    {
        Assert.False(PlayerHandoff.TryRead("아니다", out PlayerHandoff none, out string problem));
        Assert.That(none, Is.Null);
        Assert.That(problem, Does.Contain("JSON"));
        Assert.That((string)JObject.Parse(PlayerHandoff.FailedWithoutRequest(none, problem))["type"], Is.EqualTo("error"));

        // 모르는 판.
        Assert.False(PlayerHandoff.TryRead("{\"v\":2,\"project\":\"p\",\"revision\":9}", out PlayerHandoff newer, out problem));
        Assert.That(problem, Does.Contain("v2"));
        JObject reply = JObject.Parse(PlayerHandoff.FailedWithoutRequest(newer, problem));
        Assert.That((int)reply["revision"], Is.EqualTo(9));
        Assert.That((string)reply["error"], Does.Contain("v2"));

        // 작품의 이름이 없다 · 경로가 되지 못한다.
        Assert.False(PlayerHandoff.TryRead("{\"v\":1,\"revision\":1}", out _, out _));
        Assert.False(PlayerHandoff.TryRead("{\"v\":1,\"project\":\"../..\",\"revision\":1}", out _, out _));

        // 요청 파일이 받지 않는 꼴(atUs만) — 번호는 돌려준다.
        Assert.False(PlayerHandoff.TryRead("{\"v\":1,\"project\":\"p\",\"revision\":7,\"atUs\":5}", out PlayerHandoff bad, out problem));
        Assert.That(bad.Revision, Is.EqualTo(7));
        Assert.That(problem, Does.Contain("atUs"));
    }

    [Test]
    public void 폴더_이름은_경로를_벗어나지_못한다()
    {
        Assert.That(PlayerHandoff.SafeName("sample-project"), Is.EqualTo("sample-project"));
        Assert.That(PlayerHandoff.SafeName("../내 작품/x"), Is.EqualTo("내작품x"));
        Assert.That(PlayerHandoff.SafeName(null), Is.EqualTo(""));
    }

    // ── 묶음 ──

    private string Zip(string name, params (string Path, string Text)[] files)
    {
        string path = Path.Combine(_folder, name);

        using (FileStream file = File.Create(path))
        using (ZipArchive zip = new ZipArchive(file, ZipArchiveMode.Create))
        {
            foreach ((string entryPath, string text) in files)
            {
                using Stream stream = zip.CreateEntry(entryPath, CompressionLevel.Fastest).Open();
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        return path;
    }

    [Test]
    public void 묶음을_풀고_바뀐_파일만_다시_쓰고_없어진_파일은_지운다()
    {
        string project = Path.Combine(_folder, "projects", "p");
        string first = Zip("1.zip",
            ("ked-project.json", "{}"),
            ("game/story/s/a.yarn", "가"),
            ("game/story/s/b.yarn", "나"),
            ("assets/backgrounds/x.png", "그림"),
            ("stories/s/secret.txt", "원고는 넘어오지 않는다"));

        PlayerHandoff.SyncResult result = PlayerHandoff.Sync(first, project, "aaaa");
        Assert.That((result.Skipped, result.Written, result.Kept, result.Removed), Is.EqualTo((false, 4, 0, 0)));
        Assert.That(File.ReadAllText(Path.Combine(project, "game", "story", "s", "a.yarn")), Is.EqualTo("가"));
        Assert.False(Directory.Exists(Path.Combine(project, "stories")));
        Assert.That(File.ReadAllText(Path.Combine(project, PlayerHandoff.PackMarkName)), Is.EqualTo("aaaa"));

        // 플레이어가 쓰는 것(기록 · 잠금)은 작품 폴더 바로 아래에 있다 — 건드리지 않는다.
        File.WriteAllText(Path.Combine(project, "player.log"), "기록");
        string kept = Path.Combine(project, "game", "story", "s", "a.yarn");
        System.DateTime stamp = new System.DateTime(2020, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(kept, stamp);

        // 같은 지문 — 열어 보지도 않는다.
        Assert.True(PlayerHandoff.Sync(first, project, "aaaa").Skipped);

        // b가 바뀌고 그림이 빠지고 c가 생겼다.
        string second = Zip("2.zip",
            ("ked-project.json", "{}"),
            ("game/story/s/a.yarn", "가"),
            ("game/story/s/b.yarn", "나나"),
            ("game/story/s/c.yarn", "다"));

        result = PlayerHandoff.Sync(second, project, "bbbb");
        Assert.That((result.Skipped, result.Written, result.Kept, result.Removed), Is.EqualTo((false, 2, 2, 1)));
        Assert.That(File.GetLastWriteTimeUtc(kept), Is.EqualTo(stamp), "내용이 같은 파일은 고친 시각이 그대로여야 살피기가 다시 읽지 않는다");
        Assert.That(File.ReadAllText(Path.Combine(project, "game", "story", "s", "b.yarn")), Is.EqualTo("나나"));
        Assert.False(File.Exists(Path.Combine(project, "assets", "backgrounds", "x.png")));
        Assert.That(File.ReadAllText(Path.Combine(project, "player.log")), Is.EqualTo("기록"));
        Assert.That(File.ReadAllText(Path.Combine(project, PlayerHandoff.PackMarkName)), Is.EqualTo("bbbb"));

        // 지문이 없는 요청(편집 앱의 옛 판)은 늘 맞춰 본다.
        result = PlayerHandoff.Sync(second, project, null);
        Assert.That((result.Skipped, result.Written, result.Kept), Is.EqualTo((false, 0, 4)));
        Assert.False(File.Exists(Path.Combine(project, PlayerHandoff.PackMarkName)));
    }

    [Test]
    public void 폴더_밖을_가리키는_묶음은_받지_않는다()
    {
        string project = Path.Combine(_folder, "projects", "p");
        string bad = Zip("bad.zip", ("game/../../outside.txt", "밖"));

        Assert.Throws<InvalidDataException>(() => PlayerHandoff.Sync(bad, project, "cccc"));
        Assert.False(File.Exists(Path.Combine(_folder, "projects", "outside.txt")));
        Assert.False(File.Exists(Path.Combine(project, PlayerHandoff.PackMarkName)));

        File.WriteAllText(Path.Combine(_folder, "not.zip"), "zip이 아니다");
        Assert.Throws<InvalidDataException>(() => PlayerHandoff.Sync(Path.Combine(_folder, "not.zip"), project, "dddd"));
    }

    [Test]
    public void 견본의_게임_대본을_묶어_풀면_그대로다()
    {
        string game = Path.Combine(TestContext.CurrentContext.TestDirectory, "game");
        string[] files = Directory.GetFiles(game, "*.yarn", SearchOption.AllDirectories);
        Assert.That(files, Is.Not.Empty);

        string zip = Zip("sample.zip", files.Select(f => ("game/" + Path.GetRelativePath(game, f).Replace('\\', '/'), File.ReadAllText(f))).ToArray());
        string project = Path.Combine(_folder, "projects", "sample-project");
        PlayerHandoff.SyncResult result = PlayerHandoff.Sync(zip, project, "eeee");

        Assert.That(result.Written, Is.EqualTo(files.Length));
        foreach (string file in files)
            Assert.That(File.ReadAllText(Path.Combine(project, "game", Path.GetRelativePath(game, file))), Is.EqualTo(File.ReadAllText(file)));
    }

    // ── 선언 파일 ──

    private const string UnityManifest =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
        "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"com.unity3d.player\">\n" +
        "  <application>\n" +
        "    <activity android:name=\"com.unity3d.player.UnityPlayerGameActivity\" android:launchMode=\"singleTask\" android:exported=\"true\">\n" +
        "      <intent-filter>\n" +
        "        <category android:name=\"android.intent.category.LAUNCHER\" />\n" +
        "        <action android:name=\"android.intent.action.MAIN\" />\n" +
        "      </intent-filter>\n" +
        "      <meta-data android:name=\"unityplayer.UnityActivity\" android:value=\"true\" />\n" +
        "    </activity>\n" +
        "    <activity android:name=\"other.Activity\" />\n" +
        "  </application>\n" +
        "</manifest>";

    [Test]
    public void 첫_화면에_받는_조건을_한_번만_더한다()
    {
        Assert.True(PlayerHandoffManifest.TryPatch(UnityManifest, out string patched, out string problem), problem);

        System.Xml.Linq.XNamespace android = "http://schemas.android.com/apk/res/android";
        System.Xml.Linq.XDocument document = System.Xml.Linq.XDocument.Parse(patched);
        System.Xml.Linq.XElement launcher = document.Descendants("activity").First();
        Assert.That((string)launcher.Attribute(android + "exported"), Is.EqualTo("true"));
        Assert.That((string)launcher.Attribute(android + "launchMode"), Is.EqualTo("singleTask"));

        System.Xml.Linq.XElement[] filters = launcher.Elements("intent-filter").ToArray();
        Assert.That(filters.Length, Is.EqualTo(2));
        Assert.That((string)filters[1].Element("action").Attribute(android + "name"), Is.EqualTo("app.ked.player.action.OPEN"));
        Assert.That((string)filters[1].Element("category").Attribute(android + "name"), Is.EqualTo("android.intent.category.DEFAULT"));
        Assert.That((string)filters[1].Element("data").Attribute(android + "mimeType"), Is.EqualTo("application/zip"));
        Assert.That(document.Descendants("activity").Last().Elements("intent-filter"), Is.Empty);
        Assert.That(patched, Does.StartWith("<?xml"));

        // 다시 고쳐도 늘지 않는다.
        Assert.True(PlayerHandoffManifest.TryPatch(patched, out string again, out _));
        Assert.That(System.Xml.Linq.XDocument.Parse(again).Descendants("intent-filter").Count(), Is.EqualTo(2));
    }

    [Test]
    public void 첫_화면이_없는_선언_파일은_까닭을_알린다()
    {
        Assert.False(PlayerHandoffManifest.TryPatch("<manifest><application /></manifest>", out _, out string problem));
        Assert.That(problem, Does.Contain("첫 화면"));
        Assert.False(PlayerHandoffManifest.TryPatch("<manifest", out _, out problem));
        Assert.That(problem, Does.Contain("읽지 못했다"));
    }
}

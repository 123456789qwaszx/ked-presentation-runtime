using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

[TestFixture]
public class L08Tests
{
    private static readonly string Docs = Environment.GetEnvironmentVariable("KED_L08") ??
        Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../../../ked-launcher/docs/L08"));
    private static readonly string[] Features = { "studioHome", "distributionHome", "previewLine", "previewStart", "seek", "stand" };
    private string _root;
    private string Manifest => Path.Combine(_root, "ked-project.json");
    private string Script => Path.Combine(_root, "game/script");

    [SetUp]
    public void Setup()
    {
        if (!Directory.Exists(Docs)) Assert.Ignore("Set KED_L08 to the L08 contract directory.");
        _root = Path.Combine(Path.GetTempPath(), "야간 열차 " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TearDown]
    public void Cleanup()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root,true);
    }

    private void Copy(string fixture)
    {
        string dir = Path.Combine(Docs,"fixtures",fixture);
        foreach (var path in Directory.GetFiles(dir,"*",SearchOption.AllDirectories).OrderBy(Path.GetFileName))
        {
            string relative = Path.GetRelativePath(dir,path);
            if (relative.StartsWith("story")) continue;
            string dest = Path.Combine(_root,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(path,dest,true);
        }
    }

    private TemplateLaunch Open(string intent = "studioHome", string version = "1.0.0") =>
        TemplateLaunch.Resolve(new[] { "--project", _root, "--ked-launch", intent }, "ked-template-classic", version, Features);

    [Test]
    public void EmptyAndEngineOptions()
    {
        Copy("empty");
        var args = TemplateLaunch.ApplicationArguments(new[] { "KedPlayer.exe", "--project", _root,
            "-logFile","player.log","--ked-launch","studioHome","-screen-width","1920" });
        CollectionAssert.AreEqual(new[] { "--project",_root,"--ked-launch","studioHome" },args);
        Assert.Catch<IOException>(() => Open());
        Assert.IsEmpty(Directory.GetDirectories(_root));
    }

    [Test]
    public void Cli17()
    {
        Copy("classic");
        var info = JObject.Parse(File.ReadAllText(Manifest));
        var cases = JArray.Parse(File.ReadAllText(Path.Combine(Docs,"examples/cli.json")));
        Assert.AreEqual(17,cases.Count);
        foreach (var item in cases)
        {
            if ((bool)item["distribution"]) info["distribution"] = true;
            else info.Remove("distribution");
            File.WriteAllText(Manifest,info.ToString());
            string[] args = item["argv"].Values<string>().Select(a => a == @"D:\KED\야간 열차" ? _root : a).ToArray();
            bool accepted;
            try { TemplateLaunch.Resolve(args,"ked-template-classic","1.0.0",Features); accepted = true; }
            catch (InvalidDataException) { accepted = false; }
            Assert.AreEqual((bool)item["accept"],accepted,item.ToString());
        }
    }

    [Test]
    public void Display9()
    {
        var data = JObject.Parse(File.ReadAllText(Path.Combine(Docs,"examples/display.json")));
        Assert.AreEqual(9,data["cases"].Count());
        foreach (var item in data["cases"])
        {
            bool used = (bool)item["consumed"];
            bool Consume() => StudioDisplay.TryConsume((JObject)data["pending"], (JObject)item["reply"], ref used);
            Assert.AreEqual((bool)item["accept"],Consume());
            Assert.False(Consume());
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void EditRequiresMatchingFrameAndFeature(bool enabled)
    {
        var display = new StudioDisplay(Guid.NewGuid().ToString("N"),Guid.NewGuid().ToString("N"),
            Guid.NewGuid().ToString("N"),1234,enabled);
        display.Observe(new object(),"line:demo_001","previewLine",true);
        var packet = display.Snapshot();
        Assert.Null(packet["story"]);
        Assert.AreEqual(enabled,(bool)packet["editable"]);
        packet.Remove("editable");
        packet.Remove("result");
        packet["text"] = "수정";
        packet["edit"] = 1;
        int applied = 0;
        bool Replace(string text) { applied++; return true; }
        packet["pid"] = 1235;
        display.Apply(packet, Replace);
        Assert.Zero(applied);
        packet["pid"] = 1234;
        display.Apply(packet, Replace);
        display.Apply(packet, Replace);
        Assert.AreEqual(enabled ? 1 : 0,applied);
    }

    [Test]
    public void PublishedOnly()
    {
        Copy("classic");
        var launch = Open();
        Assert.False(Directory.Exists(Path.Combine(_root,"story")));
        CollectionAssert.AreEqual(new[] { "z_depart", "a_arrive" }, launch.Script.Chapters);
        Assert.AreEqual("z_depart",launch.Script.StartChapterId);
        Assert.True(launch.Script.Book.TryFindLine("line:demo_001",out var episode,out var line));
        Assert.AreEqual("z_depart_intro",episode.Name);
        Assert.AreEqual("나는 표를 두 장 샀다.",line.Body);
        Assert.True(launch.Script.HasLine("line:demo_002"));
        Assert.Throws<InvalidDataException>(() => Open(version:"2.0.0"));
        Assert.Throws<InvalidDataException>(() => TemplateLaunch.Resolve(new[] { "--project",_root,"--ked-launch","previewStart" },
            "ked-template-classic","1.0.0",Features.Where(f => f != "previewStart")));
        string json = File.ReadAllText(Manifest);
        foreach (var extra in new[] { "\"name\":\"duplicate\",", "\"story\":1,", "\"distribution\":false," })
        {
            File.WriteAllText(Manifest,json.Insert(1,extra));
            Assert.That(() => Open(), Throws.InstanceOf<JsonException>().Or.InstanceOf<InvalidDataException>());
        }
    }

    [Test]
    public void SaveAndCommunication()
    {
        Copy("classic");
        var studio = Open();
        string path = studio.SaveRoot("user");
        Assert.AreEqual(Path.Combine("user","saves","studio",studio.ProjectId,"ked-template-classic","1"),path);
        Assert.IsNull(Open("previewStart").SaveRoot("user"));
        var request = new PlayerRequestFile { KedLaunch = "seek", StudioRequest = Guid.NewGuid().ToString("N"),
            PreviewLine = "line:demo_002", AtUs = -1 };
        Assert.False(studio.Accept(request));
        Assert.True(studio.Home);
        request.AtUs = 600000;
        Assert.True(studio.Accept(request));
        Assert.False(studio.Accept(request));
        Assert.Null(studio.SaveRoot("user"));
        var info = JObject.Parse(File.ReadAllText(Manifest));
        info["name"] = "다른 이름";
        File.WriteAllText(Manifest,info.ToString());
        Assert.AreEqual(path,Open().SaveRoot("user"));
        request.StudioRequest = Guid.NewGuid().ToString("N");
        Assert.False(studio.Accept(request));
        Assert.True(Open().Accept(request));
        info["distribution"] = true;
        File.WriteAllText(Manifest,info.ToString());
        var release = Open("distributionHome");
        Assert.AreEqual(Path.Combine("user","saves","release",studio.ProjectId,"ked-template-classic","1"),release.SaveRoot("user"));
        Assert.Null(release.StudioFolder);
        Assert.Null(StudioConnection.Open(release));
        Assert.Null(LivePreviewServer.Open(release));
        Assert.False(release.Accept(request));
        Assert.False(Directory.Exists(Path.Combine(_root,".ked")));
    }

    [Test]
    public void DialogueAndVersion()
    {
        Copy("dialogue");
        var launch = TemplateLaunch.Resolve(new[] { "--at-us","600000","--ked-launch","seek",
            "--project", _root, "--preview-line","line:demo_001" }, "ked-template-classic","1.0.0",Features);
        Assert.AreEqual(600000,launch.AtUs);
        Assert.AreEqual("letter",launch.Script.StartChapterId);
        Assert.True(launch.Script.Book.TryFindLine(launch.PreviewLine,out _,out var line));
        Assert.AreEqual("편지를 보낸 사람은 나였다.",line.Body);
        var info = JObject.Parse(File.ReadAllText(Manifest));
        info["template"]["saveVersion"] = 2;
        File.WriteAllText(Manifest,info.ToString());
        Assert.Throws<InvalidDataException>(() => Open());
        var updated = TemplateLaunch.Resolve(new[] { "--project",_root,"--ked-launch","studioHome" },
            "ked-template-classic","1.0.0",Features,saveVersion:2);
        Assert.AreEqual(Path.Combine("user","saves","studio",launch.ProjectId,"ked-template-classic","2"),updated.SaveRoot("user"));
    }

    [Test]
    public void Schedule()
    {
        Copy("cycle");
        TemplateLaunch Cycle() => TemplateLaunch.Resolve(new[] { "--project",_root,"--ked-launch","studioHome" },
            "ked-template-cycle","1.0.0",Features.Append("schedule"));
        Assert.AreEqual(8,Cycle().Script.Chapters.Count);
        string path = Path.Combine(_root,"game/cycle/schedule.json");
        var rows = JArray.Parse(File.ReadAllText(path));
        rows[0]["ChapterId"] = "missing";
        File.WriteAllText(path,rows.ToString());
        Assert.Throws<InvalidDataException>(() => Cycle());
    }

    [TestCase("missing")]
    [TestCase("duplicate")]
    [TestCase("outside")]
    [TestCase("orphan")]
    public void RejectDamage(string kind)
    {
        Copy("classic");
        string yarn = Path.Combine(Script,"z_depart_room.yarn");
        string index = Path.Combine(Script,"index.json");
        switch (kind)
        {
            case "missing": File.Delete(yarn); break;
            case "duplicate": File.WriteAllText(yarn,File.ReadAllText(yarn).Replace("demo_001","demo_002")); break;
            case "outside": File.WriteAllText(index,File.ReadAllText(index).Replace("z_depart.progression","../z_depart.progression")); break;
            case "orphan": File.WriteAllText(Path.Combine(Script,"extra.progression.json"),"{}"); break;
        }
        string before = File.ReadAllText(index);
        Assert.Throws<InvalidDataException>(() => Open());
        Assert.AreEqual(before, File.ReadAllText(index));
    }
}

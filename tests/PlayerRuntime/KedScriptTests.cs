using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ked.Presentation.Core;
using NUnit.Framework;

[TestFixture]
public class KedScriptTests
{
    [Test]
    public void OnlyHeadersDisappearAndEveryOccurrenceHasItsOwnRow()
    {
        const string text = "title: shop\n---\n@in\n    s1.slot\n    s1.cast seoha a 01\n    s1.place 0u -3u 0fr\n    s1.scale 1.2 0fr\n    s1.fade 100% 0.5s\n    s1.face 02\n    camera.zoom 1.2 1s\n    gap 3fr\n@a\n    s1.face 03\n    s1.face 03\n서하: 잠깐, [@a]마이. #line:a\n===\n";
        var doc = KedScript.Read(text);
        var program = doc.RequireProgram();
        Assert.That(program,Does.Contain("<<at in cast s1 seoha a 01>>"));
        Assert.That(program,Does.Contain("<<at in char_scale_to s1 1.2 0fr>>"));
        Assert.That(program,Does.Contain("<<at in fade s1 1 0.5s>>"));
        Assert.That(program,Does.Contain("<<at in shot_zoom 1.2 1s>>\n<<gap in 3fr>>"));
        Assert.That(program,Does.Contain("서하: [beat=in/]잠깐, [beat=a/]마이. #line:a"));
        Assert.That(doc.ProgramRow(12),Is.EqualTo(11));
        Assert.That(doc.SourceRow(11),Is.EqualTo(13));
        Assert.That(doc.SourceRow(12),Is.EqualTo(14));
        Assert.That(doc.Header(14),Is.EqualTo(12));
        Assert.That(KedScript.Format(program),Is.EqualTo(text));
        Assert.That(EpisodeScriptReader.Read(program,"shop").Single().IsBaked,Is.True);
        var baked = EpisodeScriptReader.Read(text,"shop").Single();
        Assert.That(baked.IsBaked,Is.True);
        Assert.That(baked.Steps.Single().Line.Source,Does.Contain("shop:15"));
    }

    [Test]
    public void EveryPublishedNameHasAnObjectSpelling()
    {
        string[] lines = {
            "<<at start pause 12fr>>",
            "<<at start actor 12fr>>",
            "<<at start slot s1 12fr>>",
            "<<at start cast s1 12fr>>",
            "<<at start bg_spawn bg_main 12fr>>",
            "<<at start portrait 12fr>>",
            "<<at start portrait_close 12fr>>",
            "<<surface_layout test>>",
            "<<surface_reset test>>",
            "<<at start pose s1 12fr>>",
            "<<at start face s1 12fr>>",
            "<<at start face_swap s1 12fr>>",
            "<<at start motion s1 12fr>>",
            "<<at start emoji s1 12fr>>",
            "<<at start emoji_off s1 12fr>>",
            "<<at start char_move_to s1 12fr>>",
            "<<at start char_scale_to s1 12fr>>",
            "<<at start char_rotate_to s1 12fr>>",
            "<<at start place s1 12fr>>",
            "<<at start left s1 12fr>>",
            "<<at start right s1 12fr>>",
            "<<at start up s1 12fr>>",
            "<<at start down s1 12fr>>",
            "<<at start move_reset s1 12fr>>",
            "<<at start rotate_by s1 12fr>>",
            "<<at start rotate_reset s1 12fr>>",
            "<<at start fade_in s1 12fr>>",
            "<<at start fade_out s1 12fr>>",
            "<<at start fade s1 0.25 12fr>>",
            "<<at start focus_move s1 12fr>>",
            "<<at start focus_rotate s1 12fr>>",
            "<<at start focus_scale s1 12fr>>",
            "<<at start focus_reset s1 12fr>>",
            "<<at start depth s1 12fr>>",
            "<<at start mirror s1 12fr>>",
            "<<at start char_visual s1 12fr>>",
            "<<at start char_visual_focus s1 1 12fr>>",
            "<<at start char_visual_defocus s1 1 12fr>>",
            "<<at start char_visual_dim s1 1 12fr>>",
            "<<at start char_visual_silhouette s1 1 12fr>>",
            "<<at start char_visual_inner_rim s1 1 12fr>>",
            "<<at start char_visual_outer_rim s1 1 12fr>>",
            "<<at start char_visual_clear s1 12fr>>",
            "<<at start shot_zoom 12fr>>",
            "<<at start shot_pan 12fr>>",
            "<<at start shot_focus 12fr>>",
            "<<at start shot_track 12fr>>",
            "<<at start shot_dolly 12fr>>",
            "<<at start shot_roll 12fr>>",
            "<<at start shot_reset 12fr>>",
            "<<at start shot_reset_all 12fr>>",
            "<<at start shot_shake 12fr>>",
            "<<at start bg_sprite bg_main 12fr>>",
            "<<at start bg_fade_in bg_main 12fr>>",
            "<<at start bg_fade_out bg_main 12fr>>",
            "<<at start bg_move bg_main 12fr>>",
            "<<at start bg_scale bg_main 12fr>>",
            "<<at start stage_mask 12fr>>",
            "<<at start stage_mask_reset 12fr>>",
            "<<at start insert_open stage01 12fr>>",
            "<<at start insert_close stage01 12fr>>",
            "<<at start stage_dim 12fr>>",
            "<<at start stage_dim_reset 12fr>>",
            "<<at start dim s1 12fr>>",
            "<<at start cutin_open stage01 12fr>>",
            "<<at start cutin_close stage01 12fr>>",
            "<<at start cutin_panel stage01 12fr>>",
            "<<at start bigcard_open stage01 12fr>>",
            "<<at start bigcard_close stage01 12fr>>",
            "<<at start popup stage01 12fr>>",
            "<<at start popup_close stage01 12fr>>",
            "<<at start screen_cover 12fr>>",
            "<<at start screen_cover_clear 12fr>>",
            "<<at start screen_bars 12fr>>",
            "<<at start screen_bars_clear 12fr>>",
            "<<at start screen_flash 12fr>>",
            "<<at start screen_flash_clear 12fr>>",
            "<<at start screen_vignette 12fr>>",
            "<<at start screen_vignette_clear 12fr>>",
            "<<at start screen_noise 12fr>>",
            "<<at start screen_noise_clear 12fr>>",
            "<<at start bgm 12fr>>",
            "<<at start stop_bgm 12fr>>",
            "<<at start sfx 12fr>>",
            "<<at start stop_all_sfx 12fr>>",
            "<<at start voice 12fr>>",
            "<<at start stop_voice 12fr>>",
        };
        Assert.That(lines.Length,Is.EqualTo(87));
        foreach (string line in lines)
        {
            string wire = line+"\n대사";
            string source = KedScript.Format(wire);
            Assert.That(source,Does.Not.Contain("<<"),line);
            string expected = Regex.Replace(wire,@"(bg_)?fade_in (\w+)","fade $2 1");
            expected = Regex.Replace(expected,@"(bg_)?fade_out (\w+)","fade $2 0");
            expected = Regex.Replace(expected,@"char_visual_(?!clear)(\w+) (\w+)","char_visual $2 $1");
            expected = expected.Replace("bg_scale ","char_scale_to ");
            Assert.That(KedScript.Compile(source),Is.EqualTo(expected),line);
        }
    }

    [TestCase("<<at in sfx x>>\n[beat=in/] #line:silent")]
    [TestCase("<<at in motion a nod>>\n    서하: [beat=in/]글 #line:if1")]
    [TestCase("<<at in sfx x>>\n<<gap in2 6fr>>\n서하: [beat=in/][beat=in2/]하나 #line:a")]
    [TestCase("<<at in sfx x>>\n서하: 중간 [beat=in/]하나 #line:a")]
    [TestCase("<<at a sfx x>> // keep\r\n// card\r\n<<at start sfx y>>\r\n<<at a sfx z>>\r\n하나 [beat=a/]둘 #stack #line:b\r\n")]
    [TestCase("<<detour other>>\n<<if stat(\"go\") >= 1>>\n<<surface_layout left>>\n<<at start sfx x>>\n하나 #line:a\n<<endif>>")]
    public void PreservesTagsOrderAndSignificantMarkers(string legacy)
        => Assert.That(KedScript.Compile(KedScript.Format(legacy)),Is.EqualTo(legacy));

    [Test]
    public void DefaultDurationsAndPercentageDoNotDependOnLocale()
    {
        var legacy = "<<at in fade_in s1>>\n<<at in bg_fade_out b>>\n<<at in char_visual_defocus s1>>\n<<at in fade s1 0.035 0fr>>\n[beat=in/]대사";
        var text = KedScript.Format(legacy);
        Assert.That(text,Does.Contain("s1.fade 100% 18fr"));
        Assert.That(text,Does.Contain("b.fade 0% 13fr"));
        Assert.That(text,Does.Contain("s1.visual defocus 1 21fr"));
        Assert.That(text,Does.Contain("s1.fade 3.5% 0fr"));
        Assert.That(KedScript.Compile(text),Does.Contain("<<at in fade s1 0.035 0fr>>"));
        Assert.That(KedScript.Compile("@a s1.fade 20% 2s\n나 [@a]너"),Is.EqualTo("<<at a fade s1 0.2 2s>>\n나 [beat=a/]너"));
    }

    [TestCase("@start\n    s1.fade 101% 1s\n대사")]
    [TestCase("@in\n    camera.zom 1\n대사")]
    [TestCase("@a\n대사")]
    [TestCase("@a sfx tune\n===")]
    [TestCase("@in gap nope\n대사")]
    [TestCase("@b camera.zoom 3\n위치 없음")]
    [TestCase("@a camera.zoom 3\n위치 [@a]중복 [@a]")]
    public void RejectsBrokenInputWithLineNumber(string text)
        => Assert.That(() => KedScript.Compile(text),Throws.TypeOf<FormatException>().With.Message.Contains("행"));

    [Test]
    public void SamplesPreserveTheWholeWireScriptExceptCanonicalFades()
    {
        string samples = Environment.GetEnvironmentVariable("KWB_STUDIO_SAMPLES");
        if (string.IsNullOrEmpty(samples)) Assert.Ignore("Set KWB_STUDIO_SAMPLES for Classic and Cycle.");
        int count = 0;
        foreach (var project in new[] {"classic","cycle"})
        foreach (var file in Directory.GetFiles(Path.Combine(samples,project,"game","script"),"*.yarn",SearchOption.AllDirectories))
        {
            string original = File.ReadAllText(file);
            var source = KedScript.Format(original);
            string expected = Regex.Replace(original,@"(bg_)?fade_in (\w+) ","fade $2 1 ");
            expected = Regex.Replace(expected,@"(bg_)?fade_out (\w+) ","fade $2 0 ");
            Assert.That(KedScript.Compile(source),Is.EqualTo(expected),file);
            Assert.That(KedScript.Format(expected),Is.EqualTo(source),file);
            var episodes = EpisodeScriptReader.Read(source,file);
            Assert.That(episodes.All(e => e.IsBaked),Is.True,file);
            Assert.That(episodes.Select(e => e.Steps.Count),Is.EqualTo(EpisodeScriptReader.Read(original,file).Select(e => e.Steps.Count)));
            count++;
        }
        Assert.That(count,Is.GreaterThanOrEqualTo(2));
    }
}

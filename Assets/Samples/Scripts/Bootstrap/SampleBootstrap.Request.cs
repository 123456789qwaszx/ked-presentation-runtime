using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using Ked.Progression;
using UnityEngine;

// 요청 — 바깥(툴 · 런처)이 플레이어에게 "이 줄로 가라"고 말하는 길(docs/PLAN_player.md §5.1 · §5.3).
//
//   켤 때      명령줄의 --line <줄 ID> · --story <이야기>            → FollowStartRequest(Start에서 한 번)
//   켜진 뒤    요청 파일 <프로젝트>/player-request.json              → TryFollowRequestFile(살피기가 0.5초마다)
//                { "line": "line:g020_evl1" }   그 줄로 간다
//                { "story": "leafia" }          그 이야기(game/story/<이야기>)의 첫 챕터를 처음부터 튼다 — line이 없을 때만 본다
//
//   둘은 같은 뜻이고 같은 함수(FollowRequest)로 들어간다.
//   요청 파일은 읽기만 한다 — 지우거나 고치지 않는다. 툴은 같은 줄을 다시 보려면 파일을 다시 쓰면 된다(고친 시각을 본다).
//   켤 때 이미 있던 요청 파일은 따르지 않는다 — 어제의 요청으로 시작하지 않는다.
//   결과(갔다 · 그런 줄이 없다)는 로그로 낸다 — 기록 파일(player.log)에 남고, 못 간 것은 화면의 알림에도 뜬다.
//
//   줄로 가는 방식: 그 줄이 든 장면을 새 회차로 열고, 장면 루트부터 빠르게 쌓아 그 줄에 선다 — 불러오기 · 되감기와 같은 길이다
//   (LineLocator가 자리를 찾고 → KedUIFlow.GoTo → ProgressionLauncher.StartAtAsync).
//   새 회차라서 그 프로젝트의 이어하기 저장을 덮고, 스탯은 챕터의 초기값이다.
//
//   줄로 가기는 미리 보기다 — 그 줄이 조건이 붙은 에피소드(분기 카드) 안이면, 닿는 데 필요한 조건만 맞은 것으로 치고 연다
//   (LinePlace.ConditionedEpisodes → EpisodeScriptRunner.OpenConditions). 스탯은 지어내지 않는다 — 초기값 그대로다.
//   그래서 그 줄에는 언제나 서지만, 그 뒤의 다른 조건 · 선택지의 잠김은 초기값의 스탯으로 판정된다.
public partial class SampleBootstrap
{
    private const string RequestTag = "[요청]";

    private const string LineArgument = "--line";
    private const string StoryArgument = "--story";
    private const string RequestFileName = "player-request.json";

    // 요청 파일의 내용. 칸 이름이 곧 JSON의 이름이다(JsonUtility).
    [Serializable]
    private sealed class PlayerRequest
    {
        public string line;
        public string story;
    }

    // 요청 파일의 자리 — 프로젝트 폴더 바로 아래(기록 파일 곁). game/ 안이 아니다 — 그곳은 Git에 올리는 자리다.
    private string RequestFilePath() => Path.Combine(Path.GetDirectoryName(_gameFolder), RequestFileName);

    // 명령줄의 --line · --story. 타이틀을 띄운 바로 뒤에 한 번 본다 — 있으면 그리로 간다.
    private void FollowStartRequest()
    {
        string line = ReadCommandLineArgument(LineArgument);
        string story = ReadCommandLineArgument(StoryArgument);

        if (string.IsNullOrEmpty(line) && string.IsNullOrEmpty(story))
            return;

        FollowRequest(line, story, "명령줄");
    }

    // 켤 때 이미 있는 요청 파일은 본 것으로 친다 — 그 뒤에 새로 쓰인 것만 따른다.
    private void IgnoreRequestFileAsOfNow()
    {
        string path = RequestFilePath();

        if (File.Exists(path))
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
    }

    // 요청 파일이 새로 쓰였으면 따른다. 그리로 가기 시작했으면 true.
    private bool TryFollowRequestFile()
    {
        string path = RequestFilePath();

        if (!HasGameFileChanged(path))
            return false;

        PlayerRequest request;

        try
        {
            request = JsonUtility.FromJson<PlayerRequest>(File.ReadAllText(path));
        }
        catch (IOException error)
        {
            // 툴이 쓰는 도중이다 — 적어 둔 시각을 지워 다음 살피기가 다시 읽게 한다.
            _gameFileWriteTimes.Remove(path);
            Debug.LogWarning($"{RequestTag} {RequestFileName}을 열지 못했다 — 다시 읽어 본다. ({error.Message})");
            return false;
        }
        catch (Exception error)
        {
            Debug.LogError($"{RequestTag} {RequestFileName}을 읽지 못했다 — {{ \"line\": \"줄 ID\" }} 꼴이어야 한다. ({error.Message})");
            return false;
        }

        if (request == null)
        {
            Debug.LogError($"{RequestTag} {RequestFileName}이 비어 있다 — {{ \"line\": \"줄 ID\" }} 꼴이어야 한다.");
            return false;
        }

        return FollowRequest(request.line, request.story, RequestFileName);
    }

    // 요청 하나를 따른다 — 줄이 있으면 그 줄로, 없고 이야기가 있으면 그 이야기의 첫 챕터로. 가기 시작했으면 true.
    // from은 요청이 온 곳(명령줄 · 요청 파일) — 알릴 때 쓴다.
    private bool FollowRequest(string line, string story, string from)
    {
        if (!string.IsNullOrWhiteSpace(line))
            return GoToLine(line.Trim(), from);

        if (!string.IsNullOrWhiteSpace(story))
            return GoToStory(story.Trim(), from);

        Debug.LogError($"{RequestTag} {from} — line도 story도 비어 있다.");
        return false;
    }

    private bool GoToLine(string lineId, string from)
    {
        // 줄 ID는 .yarn의 #line: 값 그대로다("line:"까지). "line:"을 빼고 준 것도 받는다.
        if (!_scripts.TryFindLine(lineId, out _) && _scripts.TryFindLine("line:" + lineId, out _))
            lineId = "line:" + lineId;

        if (!LineLocator.TryFind(_scenarioDef, _scripts, lineId, out LinePlace place, out string why))
        {
            Debug.LogError($"{RequestTag} {from} — 줄 '{lineId}'로 가지 못했다: {why}.");
            return false;
        }

        // 닿는 길에 조건이 붙은 에피소드가 있으면 그것만 연다 — 조용히 넘기지 않고 무엇을 열었는지 남긴다.
        List<string> openEpisodes = new();
        List<string> openedConditions = new();

        foreach (EpisodeScript episode in place.ConditionedEpisodes)
        {
            openEpisodes.Add(episode.Name);
            openedConditions.Add($"{episode.Name} <<if {episode.Condition}>>");
        }

        if (openEpisodes.Count > 0)
        {
            Debug.Log(
                $"{RequestTag} 줄 '{lineId}'는 조건이 붙은 에피소드 안이다 — 미리 보기라 그 조건을 맞은 것으로 치고 연다" +
                $"(스탯은 챕터의 초기값 그대로다): {string.Join(" · ", openedConditions)}");
        }

        Debug.Log(
            $"{RequestTag} {from} — 줄 '{lineId}'로 간다 " +
            $"(챕터 {place.Chapter.ChapterId} · 장면의 루트 {place.SceneRootEpisodeId} · 간선 {place.Path.Count}개).");

        _kedUI.Flow.GoTo(place.Chapter, place.SceneRootEpisodeId, place.Path, lineId, openEpisodes);
        return true;
    }

    private bool GoToStory(string story, string from)
    {
        if (!ReadsProjectFolder)
        {
            Debug.LogError($"{RequestTag} {from} — 이야기('{story}')는 프로젝트 폴더를 읽을 때만 고를 수 있다.");
            return false;
        }

        ChapterDefinition chapter = FirstChapterOfStory(story);

        if (chapter == null)
        {
            Debug.LogError(
                $"{RequestTag} {from} — 이야기 '{story}'의 챕터가 없다. " +
                $"{GameFolderName}/{StoryFolderName}/{story}/ 에 *{ProgressionFileSuffix}이 있어야 한다.");
            return false;
        }

        Debug.Log($"{RequestTag} {from} — 이야기 '{story}'의 첫 챕터 {chapter.ChapterId}를 처음부터 튼다.");

        _kedUI.Flow.GoTo(chapter, chapter.StartEpisodeId, path: null, lineId: null);
        return true;
    }

    // 그 이야기 폴더의 챕터 가운데 카드 순서(ChapterId 순)로 첫째. 없으면 null.
    private ChapterDefinition FirstChapterOfStory(string story)
    {
        foreach (ChapterDefinition chapter in _scenarioDef.Chapters)
        {
            if (_storyOfChapterId.TryGetValue(chapter.ChapterId, out string owner) &&
                string.Equals(owner, story, StringComparison.OrdinalIgnoreCase))
            {
                return chapter;
            }
        }

        return null;
    }
}

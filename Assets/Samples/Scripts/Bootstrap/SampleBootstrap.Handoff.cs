using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// 넘겨받기 — 폰 · 태블릿의 편집 앱(KED 모바일)이 작품과 요청을 넘기는 길(docs/PLAN_player.md §5.6). Android의 빌드에서만 돈다.
//
//   켤 때      넘겨받은 Intent가 있으면 묶음을 플레이어의 저장 자리에 풀고 그 폴더를 프로젝트로 읽는다 → TryReceiveProjectAtStart(Awake)
//              없으면(아이콘으로 켰다) 마지막으로 받은 작품을 읽는다. 그것도 없으면 알리고 서지 않는다.
//              함께 온 요청은 명령줄의 --line · --preview-line과 같은 자리에서 따른다 → FollowStartHandoff(Start)
//   켜진 뒤    새 Intent가 오면(화면을 나눠 놓고 편집 앱이 바늘을 옮길 때마다 온다) 묶음을 맞추고 요청을 걸어 둔다
//              → ReceiveHandoffWhileRunning(살피기의 맨 앞). 바뀐 파일은 같은 박자의 다시 읽기가 읽고, 그 뒤에 요청을 따른다
//              → TryFollowPendingHandoff(요청 파일보다 먼저)
//   답         요청을 따를 때마다 닫힐 때 돌려줄 답을 걸어 둔다(ked.reply). 기기의 뒤로 가기는 플레이어를 닫고 편집 앱으로 돌아간다.
//
//   요청을 따르는 길은 요청 파일과 같은 함수다(GoToLine · FollowRequest). 요청의 꼴과 묶음 풀기는 PlayerHandoff가 한다 — 유니티 없이 시험한다.
//   Android와 닿는 곳은 아래의 AndroidIntents 하나다.
public partial class SampleBootstrap
{
    private const string HandoffTag = "[넘겨받기]";

    private enum HandoffTake
    {
        None,      // 넘겨받은 것이 없다(또는 이미 본 것이다)
        Received,  // 받았고 묶음을 맞췄다
        Failed,    // 넘겨받았는데 읽지 못했다 — 답에 까닭을 걸어 두었다
    }

    // 켤 때 받은 요청 — Start에서 따른다.
    private PlayerHandoff _startHandoff;

    // 켜진 뒤에 받은 요청 — 살피기가 다시 읽기 뒤에 따른다.
    private PlayerHandoff _pendingHandoff;

    // 마지막으로 본 요청의 글 — 같은 Intent를 두 번 따르지 않는다.
    private string _seenHandoffJson;

    // 넘겨받아 켜졌는가 — 그렇다면 기기의 뒤로 가기가 편집 앱으로 돌아가는 것이다.
    private bool _openedByHandoff;

    // 서지 못한 채로 새 Intent를 기다릴 때의 다음 살피기.
    private float _nextStoppedHandoffWatchTime;

    private static string HandoffProjectsRoot
        => Path.Combine(Application.persistentDataPath, PlayerHandoff.ProjectsFolderName);

    /// <summary>
    /// Android의 빌드에서 프로젝트 폴더를 정한다 — 명령줄도, 실행 파일 곁의 견본도 없다.
    /// 넘겨받았는데 읽지 못했으면 false다 — 앞에 받아 둔 것으로 넘어가지 않는다(자기 것을 보고 있다고 믿게 하지 않는다).
    /// </summary>
    private bool TryReceiveProjectAtStart(out string folder)
    {
        folder = null;

        switch (TakeHandoff(out PlayerHandoff handoff, out string received))
        {
            case HandoffTake.Received:
                _startHandoff = handoff;
                _openedByHandoff = true;
                folder = received;
                return true;

            case HandoffTake.Failed:
                _openedByHandoff = true;
                return false;
        }

        // 넘겨받은 것이 없다 — 마지막으로 받은 작품을 연다.
        try
        {
            string last = Path.Combine(HandoffProjectsRoot, PlayerHandoff.LastProjectFileName);

            if (File.Exists(last))
            {
                string name = PlayerHandoff.SafeName(File.ReadAllText(last).Trim());
                string candidate = Path.Combine(HandoffProjectsRoot, name);

                if (name.Length > 0 && Directory.Exists(Path.Combine(candidate, GameFolderName)))
                {
                    Debug.Log($"{HandoffTag} 넘겨받은 것이 없다 — 마지막으로 받은 작품 '{name}'을 연다.");
                    folder = candidate;
                    return true;
                }
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Debug.LogWarning($"{HandoffTag} 마지막으로 받은 작품을 찾지 못했다. ({error.Message})");
        }

        Debug.LogError(
            $"{HandoffTag} 받은 작품이 없다 — 세우지 않는다. " +
            "편집 앱(KED 모바일)의 ▶나 「이 시각 확인」으로 켠다.");
        return false;
    }

    // 지금의 Intent가 아직 보지 않은 넘겨받기면 받는다 — 묶음을 작품 폴더에 맞추고 그 폴더를 돌려준다.
    private HandoffTake TakeHandoff(out PlayerHandoff handoff, out string projectFolder)
    {
        handoff = null;
        projectFolder = null;

        if (!AndroidIntents.TryReadHandoff(out string json, out bool hasData) || json == _seenHandoffJson)
            return HandoffTake.None;

        _seenHandoffJson = json;

        if (!PlayerHandoff.TryRead(json, out handoff, out string problem))
        {
            FailHandoff(handoff, problem);
            return HandoffTake.Failed;
        }

        string folder = Path.Combine(HandoffProjectsRoot, handoff.FolderName);

        // 켜진 뒤에는 읽고 있는 작품만 받는다 — 프로젝트 폴더는 켤 때 한 번 정한다.
        if (ReadsProjectFolder && !string.Equals(
                Path.GetFullPath(folder), Path.GetFullPath(Path.GetDirectoryName(_gameFolder)), StringComparison.Ordinal))
        {
            FailHandoff(handoff, $"다른 작품('{handoff.Project}')이 왔다 — 플레이어를 닫고 다시 넘긴다.");
            return HandoffTake.Failed;
        }

        try
        {
            Directory.CreateDirectory(HandoffProjectsRoot);

            PlayerHandoff.SyncResult result;

            if (PlayerHandoff.IsUnpacked(folder, handoff.Pack))
            {
                result = new PlayerHandoff.SyncResult(true, 0, 0, 0);
            }
            else
            {
                if (!hasData)
                {
                    FailHandoff(handoff, "묶음의 주소가 오지 않았다.");
                    return HandoffTake.Failed;
                }

                string zip = Path.Combine(Application.temporaryCachePath, "handoff.zip");

                if (!AndroidIntents.TryCopyData(zip, out problem))
                {
                    FailHandoff(handoff, problem);
                    return HandoffTake.Failed;
                }

                result = PlayerHandoff.Sync(zip, folder, handoff.Pack);
                File.Delete(zip);
            }

            File.WriteAllText(Path.Combine(HandoffProjectsRoot, PlayerHandoff.LastProjectFileName), handoff.FolderName);
            Debug.Log($"{HandoffTag} 요청 {handoff.Revision} — 작품 '{handoff.Project}': {result}.");
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException)
        {
            FailHandoff(handoff, $"묶음을 풀지 못했다 — {error.Message}");
            return HandoffTake.Failed;
        }

        projectFolder = folder;
        return HandoffTake.Received;
    }

    private static void FailHandoff(PlayerHandoff handoff, string problem)
    {
        Debug.LogError($"{HandoffTag} {problem}");
        AndroidIntents.SetReply(PlayerHandoff.FailedWithoutRequest(handoff, problem));
    }

    // 켤 때 받은 요청을 따른다. 받은 것이 있었으면 true — 명령줄은 보지 않는다.
    private bool FollowStartHandoff()
    {
        if (_startHandoff == null)
            return false;

        PlayerHandoff handoff = _startHandoff;
        _startHandoff = null;
        FollowHandoff(handoff);
        return true;
    }

    // 살피기의 맨 앞 — 새 Intent가 왔으면 묶음을 맞추고 요청을 걸어 둔다. 바뀐 파일은 바로 뒤의 다시 읽기가 읽는다.
    private void ReceiveHandoffWhileRunning()
    {
        if (!AndroidIntents.Supported)
            return;

        if (TakeHandoff(out PlayerHandoff handoff, out _) == HandoffTake.Received)
            _pendingHandoff = handoff;
    }

    // 걸어 둔 요청을 따른다. 그리로 가기 시작했으면 true. 전환 중에는 다음 살피기로 미룬다.
    private bool TryFollowPendingHandoff()
    {
        if (_pendingHandoff == null || _progressionLauncher == null || _progressionLauncher.IsTransitioning)
            return false;

        PlayerHandoff handoff = _pendingHandoff;
        _pendingHandoff = null;

        _liveServer?.Disconnect();
        _livePreview?.Release();
        return FollowHandoff(handoff);
    }

    // 요청을 따르고, 닫힐 때 돌려줄 답을 걸어 둔다. 그리로 가기 시작했으면 true.
    private bool FollowHandoff(PlayerHandoff handoff)
    {
        // 줄을 받지 않았다 — 작품만 받고 지금 화면에 머문다.
        if (handoff.Request == null)
        {
            Debug.Log($"{HandoffTag} 요청 {handoff.Revision} — 줄을 받지 않았다. 작품만 받았다.");
            AndroidIntents.SetReply(handoff.Applied());
            return false;
        }

        // 못 간 까닭은 요청을 따르는 함수가 오류로 적는다 — 그 글을 답에 싣는다.
        string problem = null;

        void Catch(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error && problem == null)
                problem = condition;
        }

        bool went;
        Application.logMessageReceived += Catch;

        try
        {
            went = handoff.Request.PreviewLine != null
                ? GoToLine(handoff.Request.PreviewLine, "편집 앱", previewLine: true, atUs: handoff.Request.AtUs)
                : FollowRequest(handoff.Request.Line, null, "편집 앱");
        }
        finally
        {
            Application.logMessageReceived -= Catch;
        }

        // 작품은 받았는데 그 줄로 가지 못했으면 "일부만"이다.
        AndroidIntents.SetReply(went ? handoff.Applied() : handoff.Applied(partial: true, note: problem ?? "그 줄로 가지 못했다"));
        return went;
    }

    // Update에서 — 넘겨받아 켜졌으면 기기의 뒤로 가기가 플레이어를 닫고 편집 앱으로 돌아간다(걸어 둔 답이 함께 간다).
    private void TickHandoff()
    {
        if (AndroidIntents.Supported && _openedByHandoff && Input.GetKeyDown(KeyCode.Escape))
            AndroidIntents.Finish();
    }

    // 서지 못했을 때(StopWithoutAssembly) — 이 컴포넌트는 꺼지고 Update가 돌지 않는다. 코루틴은 꺼진 뒤에도 돈다.
    // 뒤로 가기는 그대로 편집 앱으로 돌아가고(까닭을 실은 답이 간다), 새로 넘겨받으면 씬을 다시 열어 처음부터 받는다.
    private void WatchHandoffWhileStopped()
    {
        if (AndroidIntents.Supported)
            StartCoroutine(WatchHandoffWhileStoppedRoutine());
    }

    private IEnumerator WatchHandoffWhileStoppedRoutine()
    {
        while (true)
        {
            if (_openedByHandoff && Input.GetKeyDown(KeyCode.Escape))
            {
                AndroidIntents.Finish();
                yield break;
            }

            if (Time.unscaledTime >= _nextStoppedHandoffWatchTime)
            {
                _nextStoppedHandoffWatchTime = Time.unscaledTime + AuthorAssetWatchInterval;

                if (AndroidIntents.TryReadHandoff(out string json, out _) && json != _seenHandoffJson)
                {
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    yield break;
                }
            }

            yield return null;
        }
    }
}

/// <summary>
/// Android의 Intent와 닿는 얇은 층 — 넘겨받은 요청과 묶음을 읽고, 답을 걸고, 플레이어를 닫는다.
/// 다른 플랫폼과 에디터에서는 아무것도 하지 않는다(<see cref="Supported"/>가 false).
/// 유니티의 activity는 새 Intent를 받으면 제 Intent로 바꿔 둔다 — 그래서 살피기가 지금의 Intent를 읽는 것으로 새 요청을 안다.
/// </summary>
internal static class AndroidIntents
{
#if UNITY_ANDROID && !UNITY_EDITOR
    public static bool Supported => true;

    // Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY — 최근 앱 목록에서 다시 켠 것이다. 옛 Intent가 그대로 오고 묶음의 주소는 이미 닫혔다.
    private const int LaunchedFromHistory = 0x00100000;

    // Activity.RESULT_OK
    private const int ResultOk = -1;

    private static bool _warned;

    private static AndroidJavaObject CurrentActivity()
    {
        using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            return player.GetStatic<AndroidJavaObject>("currentActivity");
    }

    /// <summary>지금의 Intent가 넘겨받기면 요청의 글을 준다. 묶음의 주소가 함께 왔는지도.</summary>
    public static bool TryReadHandoff(out string requestJson, out bool hasData)
    {
        requestJson = null;
        hasData = false;

        try
        {
            using (AndroidJavaObject activity = CurrentActivity())
            using (AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                if (intent == null || intent.Call<string>("getAction") != PlayerHandoff.Action)
                    return false;

                if ((intent.Call<int>("getFlags") & LaunchedFromHistory) != 0)
                    return false;

                requestJson = intent.Call<string>("getStringExtra", PlayerHandoff.RequestExtra) ?? "";

                using (AndroidJavaObject data = intent.Call<AndroidJavaObject>("getData"))
                    hasData = data != null;

                return true;
            }
        }
        catch (Exception error)
        {
            if (!_warned)
                Debug.LogWarning($"[넘겨받기] Intent를 읽지 못했다. ({error.Message})");

            _warned = true;
            return false;
        }
    }

    /// <summary>넘겨받은 묶음을 파일로 옮겨 적는다. 편집 앱이 이 Intent에만 읽기를 허락한 주소다.</summary>
    public static bool TryCopyData(string toPath, out string problem)
    {
        problem = null;

        try
        {
            using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                // android.os.FileUtils.copy는 Android 10(API 29)부터 있다.
                if (version.GetStatic<int>("SDK_INT") < 29)
                {
                    problem = "이 기기의 Android가 낮다 — 넘겨받기는 Android 10부터 된다.";
                    return false;
                }
            }

            using (AndroidJavaObject activity = CurrentActivity())
            using (AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent"))
            using (AndroidJavaObject data = intent.Call<AndroidJavaObject>("getData"))
            using (AndroidJavaObject resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (AndroidJavaObject input = resolver.Call<AndroidJavaObject>("openInputStream", data))
            {
                if (input == null)
                {
                    problem = "넘겨받은 묶음의 주소를 열지 못했다.";
                    return false;
                }

                try
                {
                    using (AndroidJavaObject output = new AndroidJavaObject("java.io.FileOutputStream", toPath))
                    using (AndroidJavaClass files = new AndroidJavaClass("android.os.FileUtils"))
                    {
                        try
                        {
                            files.CallStatic<long>("copy", input, output);
                        }
                        finally
                        {
                            output.Call("close");
                        }
                    }
                }
                finally
                {
                    input.Call("close");
                }
            }

            return true;
        }
        catch (Exception error)
        {
            problem = $"넘겨받은 묶음을 읽지 못했다 — {error.Message}";
            return false;
        }
    }

    /// <summary>닫힐 때 편집 앱에 돌려줄 답을 걸어 둔다. 다시 걸면 새것으로 바뀐다.</summary>
    public static void SetReply(string json)
    {
        try
        {
            using (AndroidJavaObject activity = CurrentActivity())
            using (AndroidJavaObject reply = new AndroidJavaObject("android.content.Intent"))
            {
                using (reply.Call<AndroidJavaObject>("putExtra", PlayerHandoff.ReplyExtra, json))
                {
                }

                activity.Call("setResult", ResultOk, reply);
            }
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[넘겨받기] 답을 걸지 못했다 — 편집 앱은 답 없이 닫힌 것으로 안다. ({error.Message})");
        }
    }

    /// <summary>플레이어를 닫는다 — 편집 앱이 켰으면 그리로 돌아가고 걸어 둔 답이 간다.</summary>
    public static void Finish()
    {
        try
        {
            using (AndroidJavaObject activity = CurrentActivity())
            {
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (AndroidJavaObject current = CurrentActivity())
                        current.Call("finish");
                }));
            }
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[넘겨받기] 닫지 못했다. ({error.Message})");
            Application.Quit();
        }
    }
#else
    public static bool Supported => false;

    public static bool TryReadHandoff(out string requestJson, out bool hasData)
    {
        requestJson = null;
        hasData = false;
        return false;
    }

    public static bool TryCopyData(string toPath, out string problem)
    {
        problem = "넘겨받기는 Android의 빌드에서만 된다.";
        return false;
    }

    public static void SetReply(string json)
    {
    }

    public static void Finish()
    {
    }
#endif
}

#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Android로 지을 때 플레이어의 선언 파일에 넘겨받기의 받는 조건을 적는다(docs/PLAN_player.md §5.6).
/// 유니티가 Gradle 프로젝트를 지은 바로 뒤에 돈다 — 저장소에 선언 파일을 따로 두지 않는다(유니티의 판이 바뀌어도 유니티가 지은 것을 따른다).
/// 고치는 일은 <see cref="PlayerHandoffManifest"/>가 한다 — 유니티 없이 시험한다. 고치지 못하면 빌드를 멈춘다:
/// 받지 못하는 플레이어를 받는 플레이어인 줄 알고 깔게 하지 않는다.
/// </summary>
public sealed class PlayerHandoffBuild : IPostGenerateGradleAndroidProject
{
    private const string Tag = "[넘겨받기]";

    public int callbackOrder => 0;

    // path는 unityLibrary 모듈의 폴더다 — 첫 화면의 activity가 그 선언 파일에 있다.
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");

        if (!File.Exists(manifest))
            throw new BuildFailedException($"{Tag} 선언 파일이 없다 — '{manifest}'");

        if (!PlayerHandoffManifest.TryPatch(File.ReadAllText(manifest), out string patched, out string problem))
            throw new BuildFailedException($"{Tag} 선언 파일에 받는 조건을 적지 못했다 — {problem} ('{manifest}')");

        File.WriteAllText(manifest, patched);
        Debug.Log($"{Tag} 선언 파일에 받는 조건({PlayerHandoff.Action} · {PlayerHandoff.MimeType})을 적었다.");
    }
}
#endif

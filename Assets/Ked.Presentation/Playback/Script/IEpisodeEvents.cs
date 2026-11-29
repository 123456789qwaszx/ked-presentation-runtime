using System;

/// <summary>
/// 에피소드의 소식 — 에피소드 재생기(EpisodeScriptRunner)가 낸다. 개발 도구(등가성 하네스 · 녹화기)가 받는다.
/// 받는 쪽의 예외는 재생을 막지 않는다 — 재생기가 받아 적고 넘어간다.
/// </summary>
public interface IEpisodeEvents
{
    /// <summary>에피소드에 들어섰다 — 들름(detour)도. 이름은 에피소드(노드) 이름. 조건이 맞지 않아 돌지 않는 에피소드는 내지 않는다.</summary>
    event Action<string> EpisodeStarted;

    /// <summary>재생 단위가 연 에피소드 하나(들름 포함)가 끝까지 갔다. 멈춘 것(정지 · 되감기)은 내지 않는다.</summary>
    event Action PlaybackCompleted;
}

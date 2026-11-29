using Ked.Presentation.Core;

/// <summary>
/// 구운 대본에서 줄 ID로 줄을 찾는다 — 읽기만 한다.
/// 백로그의 화자 이름(저장한 기록에는 화자가 없다 — 줄 ID로 찾는다)과 개발 도구(녹화기의 줄 태그)가 쓴다.
/// </summary>
public interface IScriptLineLookup
{
    bool TryFindLine(string lineId, out EpisodeLine line);
}

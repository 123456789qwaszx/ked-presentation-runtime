// 넘김의 계약 — 지금 줄을 넘기거나 서두른다. DialogueAdvanceDispatcher가 부르고, 줄을 내는 쪽이 구현한다:
//   EpisodeScriptRunner   구운 표의 길(docs/PLAN_runtime-owns-script.md 2단계)
//   YarnLineAdvance       Yarn의 길 — 4단계에서 Yarn의 실행기와 함께 걷는다
public interface ILineAdvance
{
    /// <summary>줄을 내는 중인가 — 노드(에피소드)가 도는 동안.</summary>
    bool IsRunning { get; }

    /// <summary>지금 줄을 끝내고 다음으로 간다(LineAdvanceTokens.NextContentToken).</summary>
    void RequestNextLine();

    /// <summary>지금 줄을 서두른다(LineAdvanceTokens.HurryUpToken).</summary>
    void RequestHurryUpLine();
}

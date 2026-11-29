using Yarn.Unity;

// 넘김의 계약(ILineAdvance)의 Yarn 쪽 — DialogueRunner에 그대로 넘긴다.
// Yarn의 길에서만 쓴다. 4단계에서 Yarn의 실행기와 함께 걷는다(docs/PLAN_runtime-owns-script.md).
public sealed class YarnLineAdvance : ILineAdvance
{
    private readonly DialogueRunner _runner;

    public YarnLineAdvance(DialogueRunner runner)
    {
        _runner = runner;
    }

    public bool IsRunning => _runner != null && _runner.IsDialogueRunning;

    public void RequestNextLine() => _runner.RequestNextLine();

    public void RequestHurryUpLine() => _runner.RequestHurryUpLine();
}

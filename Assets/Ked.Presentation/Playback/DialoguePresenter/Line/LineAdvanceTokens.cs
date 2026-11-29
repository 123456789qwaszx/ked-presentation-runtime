using System.Threading;

// 줄 하나의 넘김 신호 둘 — "다음 줄"과 "서두르기". 서두르기는 다음 줄에 이어져 있다(다음 줄이 오면 서두르기도 온 것이다).
//   서두르기   타자기가 남은 글을 서둘러 보이고, 줄 안의 간격을 건너뛴다.
//   다음 줄    이 줄을 끝낸다 — 줄 흐름(LinePresentationFlow)이 기다림을 놓고 빠져나온다.
// 내는 쪽: 에피소드 재생기(구운 표의 길 — EpisodeScriptRunner) · Yarn 어댑터(Yarn의 길 — CustomLinePresenter).
// 끊는 쪽: 넘김의 계약(ILineAdvance) — DialogueAdvanceDispatcher가 부른다(docs/PLAN_runtime-owns-script.md 2단계).
public readonly struct LineAdvanceTokens
{
    public CancellationToken NextContentToken { get; }
    public CancellationToken HurryUpToken { get; }

    public LineAdvanceTokens(CancellationToken nextContentToken, CancellationToken hurryUpToken)
    {
        NextContentToken = nextContentToken;
        HurryUpToken = hurryUpToken;
    }
}

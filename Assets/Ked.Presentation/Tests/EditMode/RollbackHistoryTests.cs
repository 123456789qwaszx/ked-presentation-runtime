using NUnit.Framework;

// 되감기의 표적 — 앞 줄(한 줄 되감기)과 지금 줄(지금 줄 다시 재생). docs/PLAN_author-asset-reload.md 3단계.
public class RollbackHistoryTests
{
    private static RollbackHistory HistoryOf(params string[] lineIds)
    {
        RollbackHistory history = new();

        foreach (string lineId in lineIds)
            history.AddRollbackPoint(new YarnLineMeta(lineId, "화자", "글"));

        return history;
    }

    [Test]
    public void 줄이_없으면_표적도_없다()
    {
        RollbackHistory history = HistoryOf();

        Assert.IsFalse(history.GetRollbackPoint(out _));
        Assert.IsFalse(history.GetCurrentPoint(out _));
    }

    [Test]
    public void 첫_줄에서는_앞_줄이_없고_지금_줄은_있다()
    {
        RollbackHistory history = HistoryOf("line:a");

        Assert.IsFalse(history.GetRollbackPoint(out _), "되감을 앞 줄이 없다");

        Assert.IsTrue(history.GetCurrentPoint(out RollbackPoint current));
        Assert.AreEqual("line:a", current.lineId);
        Assert.AreEqual(0, current.historyIndex);
    }

    [Test]
    public void 앞_줄과_지금_줄을_가려_준다()
    {
        RollbackHistory history = HistoryOf("line:a", "line:b", "line:c");

        Assert.IsTrue(history.GetRollbackPoint(out RollbackPoint previous));
        Assert.AreEqual("line:b", previous.lineId);

        Assert.IsTrue(history.GetCurrentPoint(out RollbackPoint current));
        Assert.AreEqual("line:c", current.lineId);
        Assert.AreEqual(2, current.historyIndex);

        // 지금 줄 뒤에는 걷을 기록이 없다 — 백로그도 진행 기록도 그대로 남는다.
        Assert.AreEqual(0, history.CountPointsAfter(current));
        Assert.AreEqual(1, history.CountPointsAfter(previous));
    }

    [Test]
    public void 같은_줄을_두_번_지나면_지금_줄의_순번은_둘째다()
    {
        RollbackHistory history = HistoryOf("line:a", "line:b", "line:a");

        Assert.IsTrue(history.GetCurrentPoint(out RollbackPoint current));
        Assert.AreEqual("line:a", current.lineId);
        Assert.AreEqual(2, current.occurrence, "시크가 둘째 등장까지 간다");
    }
}

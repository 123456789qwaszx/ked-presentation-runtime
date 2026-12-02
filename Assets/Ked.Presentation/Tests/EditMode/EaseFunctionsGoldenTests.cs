using System;
using System.IO;
using Ked.Presentation.Core;
using NUnit.Framework;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// 코어 EaseFunctions ↔ 굳혀 둔 골든 값(ExportedTuning/ease-golden.json) 등가.
//
// 골든 값은 DOTween 1.2.825의 EaseManager.Evaluate를 표준 Ease 전 항목 × t = i/256(i = 0..256)으로
// 샘플링한 것이다. DOTween을 걷으면서(docs/PLAN_remove-dotween.md) 이 파일이 곡선의 정본이 됐다 —
// 다시 내보낼 수 없으니 손으로 고치지 않는다. VnTool 쪽도 같은 파일로 대조한다.
//
// 항목의 차례도 함께 고정한다: 에셋에 저장된 이징은 EaseKind의 숫자라, 차례가 바뀌면 저장된 곡선이 바뀐다.
// ─────────────────────────────────────────────────────────────────────────────
public class EaseFunctionsGoldenTests
{
    private const float Tolerance = 1e-4f;

    [Serializable]
    private sealed class Golden
    {
        public float overshootOrAmplitude;
        public float period;
        public int sampleCount;
        public GoldenEase[] eases;
    }

    [Serializable]
    private sealed class GoldenEase
    {
        public string name;
        public float[] samples;
    }

    private static Golden Load()
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "ExportedTuning", "ease-golden.json");

        Assert.IsTrue(File.Exists(path), $"골든 파일이 없다: {path}");

        Golden golden = JsonUtility.FromJson<Golden>(File.ReadAllText(path));

        Assert.IsNotNull(golden.eases, "골든 파일에 eases가 없다.");
        Assert.Greater(golden.eases.Length, 0, "골든 파일의 eases가 비었다.");

        return golden;
    }

    [Test]
    public void 골든의_항목과_EaseKind가_이름과_차례까지_같다()
    {
        Golden golden = Load();
        Array kinds = Enum.GetValues(typeof(EaseKind));

        Assert.AreEqual(golden.eases.Length, kinds.Length, "EaseKind 항목 수가 골든의 항목 수와 다르다.");

        for (int i = 0; i < golden.eases.Length; i++)
        {
            Assert.AreEqual(
                golden.eases[i].name, ((EaseKind)i).ToString(),
                $"EaseKind의 {i}번째 항목이 골든과 다르다 — 차례가 바뀌면 에셋에 저장된 이징이 다른 곡선이 된다.");
        }
    }

    [Test]
    public void 전_항목_전_샘플에서_골든과_오차가_한계_미만이다()
    {
        Golden golden = Load();

        foreach (GoldenEase ease in golden.eases)
        {
            EaseKind kind = (EaseKind)Enum.Parse(typeof(EaseKind), ease.name);

            Assert.AreEqual(golden.sampleCount, ease.samples.Length, $"{ease.name}: 샘플 수가 다르다.");

            for (int i = 0; i < ease.samples.Length; i++)
            {
                float t = i / (float)(golden.sampleCount - 1);

                float expected = ease.samples[i];
                float actual = EaseFunctions.Evaluate(kind, t, 1f, golden.overshootOrAmplitude, golden.period);

                Assert.AreEqual(
                    expected, actual, Tolerance,
                    $"{ease.name} @ t={t}: 골든={expected}, Core={actual}");
            }
        }
    }

    [Test]
    public void 기본_상수가_골든을_뽑은_값과_같다()
    {
        Golden golden = Load();

        Assert.AreEqual(
            golden.overshootOrAmplitude,
            EaseFunctions.DefaultOvershootOrAmplitude,
            0f,
            "코어 DefaultOvershootOrAmplitude가 골든을 뽑은 값과 다르다.");

        Assert.AreEqual(
            golden.period,
            EaseFunctions.DefaultPeriod,
            0f,
            "코어 DefaultPeriod가 골든을 뽑은 값과 다르다.");
    }
}

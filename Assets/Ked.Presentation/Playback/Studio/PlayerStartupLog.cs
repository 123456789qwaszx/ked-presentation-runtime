using System;
using UnityEngine;

// ZIP에서 실행한 Player를 검증하는 부모 프로세스가 첫 줄까지의 도달 여부를 읽는다.
// 종료, 장면 이동, 회차 저장은 시작 검사에서 수행하지 않는다.
public static class PlayerStartupLog
{
    public static void Watch(PresentationRuntime runtime, bool titleReady = true)
    {
        if (Environment.GetEnvironmentVariable("KED_VERIFY_LAUNCH") != "1") return;
        if (titleReady) Debug.Log("KED_TITLE_READY");
        runtime.LineFlow.LineDisplayed += Ready;
        void Ready()
        {
            runtime.LineFlow.LineDisplayed -= Ready;
            Debug.Log("KED_LINE_READY");
        }
    }
}

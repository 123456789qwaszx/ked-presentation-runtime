using System.Threading;
using TMPro;
using UnityEngine;

// 타자기가 글을 보이는 동안 부르는 쪽 — 글자 자리의 앵커(InlineCommandTrack) · 자동 진행(AutoAdvanceScheduler).
// 글은 화자 이름과 자리 표지를 뺀 글이다(EpisodeLine.Body) — 글자 자리가 앵커의 자리와 같다.
public interface ILineRevealHandler
{
    /// <summary>글을 대사창에 놓은 직후 — 아직 한 글자도 보이지 않는다.</summary>
    void OnPrepareForLine(string text, TMP_Text view);

    /// <summary>글자를 보이기 시작한다.</summary>
    void OnLineDisplayBegin(string text, TMP_Text view);

    /// <summary>characterIndex번째 글자가 드러나기 직전. 돌려준 작업이 끝날 때까지 그 글자는 기다린다.</summary>
    Awaitable OnCharacterWillAppear(int characterIndex, string text, CancellationToken cancellationToken);

    /// <summary>글이 다 보였다.</summary>
    void OnLineDisplayComplete();

    /// <summary>글이 내려가기 직전.</summary>
    void OnLineWillDismiss();
}

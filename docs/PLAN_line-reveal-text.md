# 보이는 글과 그 자리 — 타자기에 놓는 글을 값 하나로

2026-12-12 · 상태: 계획 (가지 `refactor/overall`) · 정할 것은 §7

## 1. 왜

쌓이는 글(`#stack`)에서 **화자 이름이 있는 줄**은, 글 중간의 `[beat]` 명령이 **이름 길이만큼 일찍** 열린다.

```
<<at a pause 1s>>
기록: 하나둘셋[beat=a/]넷다섯 #stack
```

- 맞는 것: 「기록: 하나둘셋」까지 찍히고 1초 선다.
- 지금(코드로 본 예상): 「기록: 」까지만 찍히고 선다 — `기록: `의 네 글자만큼 이르다.

보통 대사창, 이름 없는 쌓이는 글, 앞 앵커 · start · end는 맞다. 견본(`sample-project`)에는 `#stack` 줄이 없어서 드러나지 않았다.

## 2. 지금 구조

### 2.1 굽기 — 자리는 `Body` 기준이고, 이름의 길이는 버린다

`YarnCommandTextExtractor`가 줄을 구울 때 표지의 자리를 이름을 뺀 글의 자리로 옮긴다.

```csharp
int bodyStart = CharacterPrefix(group.LineText, out string speaker);
group.Body = group.LineText.Substring(bodyStart);
markers[m] = new BeatMarker(markers[m].Name, Math.Max(0, markers[m].Position - bodyStart));
```

구운 줄(`EpisodeLine`)에는 셋이 따로 남는다.

| 칸 | 무엇 |
|---|---|
| `Text` | 화자 이름까지 든 글 — 「이름: 글」 |
| `Body` | 이름을 뺀 글 — `Text`의 뒷부분(`Text.Substring(bodyStart)`) |
| `Anchors` | 앵커 — 자리는 `Body` 기준 |

`bodyStart`는 어디에도 남지 않는다.

### 2.2 줄 흐름 — 자리와 글이 다른 때, 다른 길로 간다

`LinePresentationFlow`에서:

| 행 | 하는 일 | 이때 아는 것 |
|---|---|---|
| 77 | `_inlineCommands.Begin(ctx.Line, …)` — 트랙이 앵커(자리)를 든다 | 표면을 아직 모른다 |
| 113 | `PlayStart()` | |
| 133 | `_boxPresentation.ShowLineAsync(…)` — 표면을 고른다(`KeepsCharacterName`가 여기서 정해진다) | |
| 152 | `ctx.Text = KeepsCharacterName ? ctx.Line.Text : ctx.Line.Body` — 타자기에 놓을 글을 고른다 | 표면을 안다 |
| 153 | `_typewriter.PrepareForContent(ctx.Text)` — 글(문자열)을 TMP에 놓는다 | |
| 160 | `_typewriter.RunTypewriter(…)` | |

글을 고르는 쪽(152행)은 자리를 모르고, 자리를 쓰는 쪽(트랙)은 어느 글이 골라졌는지 모른다.

### 2.3 타자기 → 트랙

- 타자기는 TMP에 놓인 글의 글자 번호(`characterInfo`의 번호)로 `OnCharacterWillAppear(i, …)`를 부른다.
- `InlineCommandTrack`은 그 번호를 `_anchors[_next].Position`(`Body` 기준)과 그대로 견준다.

| 표면 | 타자기에 놓인 글 | 앵커의 자리 기준 | |
|---|---|---|---|
| 대사창 | `Body` | `Body` | 맞다 |
| 쌓이는 글 — 이름 없음 | `Text` = `Body` | `Body` | 맞다 |
| 쌓이는 글 — 이름 있음 | `Text` | `Body` | **`bodyStart`만큼 어긋난다** |
| 메신저 | (타자기 없음) | — | 해당 없음 |

## 3. Yarn 시절은 어땠나

**Yarn Spinner의 결정.** `MarkupParseResult`는 글과 그 글 위의 속성 자리를 한 값으로 든다. 화자 이름도 속성(`character`) 하나다. 이름 없이 보일 때는 그 범위를 지운 결과(`TextWithoutCharacterName`)를 쓰고, 지울 때 뒤의 속성 자리도 함께 당겨진다. 글을 고르면 자리도 그 글에 맞춰 따라온다 — 둘이 어긋날 수 없다.

**이 저장소가 쓰던 모습**(`788db46d`, Yarn을 걷기 전):

```csharp
_inlineCommands.Begin(ctx.Line.TextWithoutCharacterName, ctx.Token.HurryUpToken);   // 75행
ctx.Text = ctx.Line.TextWithoutCharacterName;                                         // 141행
_typewriter.PrepareForContent(ctx.Text);
```

- 트랙과 타자기가 **같은 값**(`TextWithoutCharacterName`)을 받았다. 트랙은 그 값의 속성에서 표지를 읽었다(`CollectMarkers`) — 자리는 타자기가 놓은 글의 자리다.
- 트랙의 마크업 훅(`OnPrepareForLine` · `OnLineDisplayBegin` · `OnLineWillDismiss`)은 그때도 비어 있었다(275~293행). 글과 자리를 맞춘 것은 훅이 아니라 **줄 흐름이 넘긴 값 하나**였다.

**어디서 벗어났나.**
1. 굽기(11-29)가 자리를 `Body` 기준으로 옮기며 이름의 길이를 버렸다 — 글과 자리가 한 값이 아니게 됐다. 그때는 타자기에 놓는 글이 늘 `Body`라 드러나지 않았다.
2. 쌓이는 글(12-03 — `PLAN_line-surfaces`)이 타자기에 `Text`를 놓기 시작했다. 글은 바뀌었는데 자리는 따라오지 않았다.

## 4. 바꾸는 것

**원칙 — 타자기에 놓는 글은 값 하나다: 글과, 그 글에서 `Body`가 시작하는 자리.** 글을 고르는 곳은 하나이고, 그 값만 타자기와 트랙에 간다.

### 4.1 새 값 (이름은 §7 D3)

```csharp
// 타자기에 놓는 글 — 글과, 그 글에서 Body가 시작하는 자리. 앵커의 자리는 Body 기준이다.
public readonly struct LineRevealText
{
    public readonly string Text;
    public readonly int BodyStart;

    public static LineRevealText Body(EpisodeLine line);           // (line.Body, 0)
    public static LineRevealText WithSpeaker(EpisodeLine line);    // (line.Text, line.Text.Length - line.Body.Length)

    // 타자기의 글자 번호 → Body의 자리. 음수면 이름 부분의 글자다.
    public int ToBodyPosition(int characterIndex) => characterIndex - BodyStart;
}
```

`Body`는 언제나 `Text.Substring(bodyStart)`이므로 `Text.Length - Body.Length`가 곧 `bodyStart`다 — 코어(`EpisodeLine` · 굽기)는 바꾸지 않는다.

### 4.2 자리의 기준은 `Body` 그대로

Yarn처럼 자리를 이름까지 든 글 기준으로 굽고 이름의 범위를 함께 적는 안도 있다. 하지 않는다 — `LineBeatSchedule`(자리 규칙 · `Segment`) · 접힘 · ked-story-tools의 코어 사본까지 바뀌는 판 올리기다. `Body` 기준은 Yarn의 `TextWithoutCharacterName`을 기준으로 삼은 것과 같다. 이름까지 보일 때만 그 값이 자리를 옮긴다.

### 4.3 값이 가는 길 — 두 안 (§7 D1)

| | A. 줄 흐름이 둘에 넘긴다 | B. 타자기가 핸들러에 넘긴다 |
|---|---|---|
| 본뜬 것 | 이 저장소의 Yarn 시절(`788db46d`) | Yarn Spinner의 마크업 핸들러 |
| 줄 흐름 | 152행에서 값을 만들어 `PrepareForContent(값)`과 트랙(새 메서드) 둘에 넘긴다 | 152행에서 값을 만들어 `PrepareForContent(값)`에만 넘긴다 |
| 타자기 | 값의 `Text`를 TMP에 놓는다 | 값을 쥐고, `OnLineDisplayBegin(값)`으로 핸들러에 넘긴다 |
| `ILineRevealHandler` | 그대로 | `OnLineDisplayBegin(LineRevealText)` |
| 트랙 | 새 메서드로 값을 받는다 | `OnLineDisplayBegin`에서 값을 받는다 |
| 어긋나지 않는 까닭 | 두 호출이 같은 변수를 쓴다 | 핸들러가 받는 글이 타자기가 놓은 글 그 자체다 |

`Begin`(77행)에서 값을 넘길 수는 없다 — 그때는 표면을 모른다(표면은 133행에서 정해진다). 두 안 모두 `Begin`은 지금처럼 앵커만 든다.

**권고: B.** 타자기가 놓은 글과 핸들러가 받는 글이 구조로 같다. 줄 흐름이 트랙을 따로 부를 일이 없어 152행의 일이 하나다.

### 4.4 바뀌는 파일 (B안)

| 파일 | 바뀌는 것 |
|---|---|
| 새 파일 (Playback/DialoguePresenter/Line) | `LineRevealText` |
| `EllipsisBreathTypewriter` | `PrepareForContent(LineRevealText)` — 값을 쥐고 `Text`를 놓는다. `RunTypewriter`가 `OnLineDisplayBegin(값)`을 부른다 |
| `ILineRevealHandler` | `OnLineDisplayBegin(LineRevealText)` · 머리 주석 — "글자 번호는 이 값의 `Text` 위의 번호다" |
| `InlineCommandTrack` | 값을 받아 두고(`Begin`에서 지운다), `OnCharacterWillAppear`에서 `ToBodyPosition`으로 바꿔 견준다. 음수면 바로 끝낸다 |
| `AutoAdvanceScheduler` | `OnLineDisplayBegin(LineRevealText)` — 받기만 한다 |
| `LinePresentationFlow` | 152~153행 — 값을 만들어 `PrepareForContent`에 넘긴다. `ctx.Text`는 값으로 바뀐다(쓰는 곳을 함께 본다) |

### 4.5 바뀌지 않는 것

코어(`EpisodeLine` · 굽기 · `LineBeatSchedule`) · ked-story-tools · 앞 앵커 · start · end · 관문 · 메신저 · 시크(`PlayRemaining`은 글자 번호를 쓰지 않는다).

## 5. 방금 걷은 3 · 4단계를 되살리나 (§7 D2)

3단계는 `OnPrepareForLine` · `OnLineWillDismiss` · `ContentWillDismiss`, 4단계는 훅의 `string text` · `TMP_Text view` 매개변수를 걷었다.

- Yarn 시절에도 트랙의 그 훅들은 비어 있었다(§3). 글과 자리를 맞춘 것은 줄 흐름이 넘긴 값이었다.
- 그대로 되살리면 빈 훅과 아무도 읽지 않는 `string` · `TMP_Text`가 돌아온다 — 이 문제를 고치지 못한다.
- B안은 4단계에서 걷은 `OnLineDisplayBegin`의 매개변수 자리에 **뜻 있는 값 하나**가 돌아오는 것이다. A안이면 훅은 지금 그대로다.

**권고: 되살리지 않는다.** 필요한 통로만 새 값으로 연다.

## 6. 단계

| | 무엇 | 끝난 것을 아는 법 |
|---|---|---|
| 0 | **재현** — §1의 두 줄을 견본 대본에 잠시 넣고 재생(커밋하지 않는다) | 소유자: 「기록: 」에서 선다 |
| 1 | **고치기** — §4.4 전부. 계약(타자기 · 훅 · 트랙 · 줄 흐름)이 함께 바뀌므로 한 커밋 | 소유자(유니티): 아래 |
| 2 | **문서** — 이 문서의 상태 · `PLAN_line-surfaces.md`에 한 줄(쌓이는 글은 이름까지 놓으므로 자리가 값을 따라 옮겨진다) | 문서만 |

1단계에서 유니티로 볼 것:
- 재현 줄이 「기록: 하나둘셋」까지 찍히고 선다.
- 이름 없는 쌓이는 글 · 보통 대사창의 `[beat]` 자리가 그대로다.
- 이름 안에 둔 표지(`기[beat=a/]록: …`)는 지금처럼 앞 앵커로 열린다(굽기가 자리 0으로 둔다).
- 자동 진행 · 첫 클릭 서두르기 · 되감기 · 시크가 된다.

커밋 제안: `fix: 쌓이는 글에서 [beat]가 화자 이름 길이만큼 일찍 열리던 것 — 타자기에 놓는 글을 값 하나로`

## 7. 정할 것

| | 무엇 | 권고 |
|---|---|---|
| D1 | 값이 가는 길 — A(줄 흐름이 둘에) · B(타자기가 핸들러에) | B |
| D2 | 3 · 4단계를 되살리나 | 되살리지 않는다 — B안이면 `OnLineDisplayBegin`에 새 값 하나 |
| D3 | 새 값의 이름 | 후보: `LineRevealText` · `RevealText` · `TypewriterText` |
| D4 | 재현 줄을 견본에 남기나 — 견본에는 `#stack` 줄이 없다 | 남기지 않는다(시험 대본은 `PLAN_line-surfaces` §6) |

## 8. 하지 않는 것 · 한계

- 자리의 기준을 이름까지 든 글로 바꾸기(§4.2) — 판 올리기.
- 화자 이름 안의 TMP 리치 텍스트 태그(`<b>` 따위) — TMP의 글자 번호에 들지 않아 `Text.Length - Body.Length`와 어긋난다. 그런 이름은 쓰지 않는다고 본다.

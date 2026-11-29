# 대본은 런타임이 쥔다 — Yarn의 실행기를 걷는다 (계획, 2026-11-29)

| | |
|---|---|
| 왜 | 되감기 · 지금 줄 다시 재생(T)을 할 때마다 앞의 배경 · 캐릭터가 만들어지고 사라지는 과정이 스쳐 보인다. 프로젝트를 시작한 때부터 있던 문제다 |
| 원인 | Yarn의 실행기는 노드 처음부터 앞으로만 돈다. 어느 줄에 서려면 Runner를 끝내고 → 무대를 비우고 → 다시 열어 → 줄을 하나씩 실제로 돌려야 한다. 줄과 그 줄의 명령을 미리 알 수 있는 표가 없다 |
| 결정 | 소유자 2026-11-29: ① 에피소드 하나는 곧은 줄의 목록이다 ② 갈림은 `detour`로 다른 에피소드에 보내고 그 에피소드 전체를 `if`로 감싼다 ③ 줄과 명령을 모두 구워 런타임이 쥔다 ④ 에디터에서 미리 굽는다(재생 중 다시 굽기는 편의로 더한다) ⑤ 별도 브랜치에서, 아래 다섯 단계의 차례로 한다 ⑥ 구운 것의 끝 모습은 "`.yarn`이 곧 구운 에셋"이고 그때까지는 에디터 재생을 시작할 때 굽는다(Q1) ⑦ 태그 없는 줄의 ID는 우리 규칙으로 짓는다(Q2) ⑧ Yarn Spinner 패키지는 걷는다(Q8) — ⑥ ~ ⑧은 추천에 맡김 ⑨ 에피소드 한가운데의 조건(줄 몇 개만 감싼 `if`) · `elseif` · 글 안의 `{stat("키")}`는 받지 않는다 — 디렉터에 있기만 하고 쓰지 않는 길이라 디렉터에서 내는 길을 없앤다 |
| 상태 | **1단계 끝(견주기는 걷었다 — 결과를 보지 않기로 했다) · 2단계 끝 · 3단계 끝(이 일의 목적 — 스쳐 보임이 사라졌다) · 4단계 진행 중(4-1 · 4-2a · 4-2b 끝 — §4)** — 브랜치 `refactor/runtime-owns-script`(`dev` `ae293587`에서) |
| 기준 | 이 문서의 "확인한 사실"은 `ae293587`의 코드다 |

## 목표 한 문장

> 런타임이 에피소드를 **줄의 목록**으로 들고 제 커서로 돈다. 어느 줄에 서는 것은 기본 동작이고, 되감기는 Runner를 끝내고 다시 여는 일이 아니다.

## 1. 약속

| | 약속 | 누가 정했나 |
|---|---|---|
| S1 | 에피소드 하나는 곧은 줄의 목록이다 — 에피소드 안에서 줄이 갈리지 않는다 | 소유자 |
| S2 | 갈림의 꼴은 하나다 — 조건이 맞으면 다른 에피소드에 들렀다 돌아온다(`detour`). 조건은 줄이 아니라 들르는 에피소드 전체에 걸린다(노드의 첫 칸 `<<if 식>>` + 마지막 칸 `<<endif>>`). 줄 몇 개만 감싼 조건 · `elseif` · 글 안의 `{stat()}`은 받지 않는다(결정 ⑨) | 소유자 |
| S3 | 줄과 그 줄의 명령은 재생 전에 구워져 있다. 런타임은 구운 표만 읽는다 | 소유자 |
| S4 | 조건은 구울 때가 아니라 에피소드에 들어설 때 푼다. 풀고 나면 들름까지 펼친 곧은 목록 하나다 | 추천에 맡김 |
| S5 | `.yarn` 글 형식은 툴과 주고받는 파일로 남긴다. 형식을 바꾸는 일은 이 계획 밖이다 | Claude의 제안 — 소유자가 따로 정하지 않았다 |

S4가 서는 까닭: 조건이 읽는 스탯은 대사 도중에 바뀌지 않는다 — 쓰기는 에피소드 사이의 진행만 한다(`ProgressionStatFunction`의 주석).

## 2. 지금과 뒤

```
지금   .yarn ─(Yarn Spinner 임포터)─▶ YarnProject ─▶ DialogueRunner ──줄 하나씩──▶ CustomLinePresenter ─▶ LinePresentationFlow
                                                        │ <<at>> · <<gap>> 을 받는 대로 모은다(YarnPlaybackDriver)
                                                        └ 되감기 = Stop → 무대 비움 → StartDialogue → 표적 줄까지 줄 시크

뒤     .yarn ─(우리 굽기 · 에디터)─▶ 구운 표 ─▶ 에피소드 재생기(커서) ──줄──▶ LinePresentationFlow
                                                        └ 되감기 = 커서를 옮긴다
```

## 3. 확인한 사실

**Yarn에 닿는 곳** — 파일 23개(`Playback` 80개 중 16개 · 예제 92개 중 7개). `Stage` · `Core` · `Ked.CommandExecutor` · `Ked.Progression`은 Yarn을 모른다.

| Yarn에 기대는 것 | 기대는 곳 | 새 자리 |
|---|---|---|
| 줄을 차례로 내준다 · 멈춘다 | `YarnEpisodeNodeRunner`(계약 `IEpisodeNodeRunner` — `RunNodeAsync` · `StopAsync` · `IsRunning`) | 에피소드 재생기. **계약이 이미 있어 갈아 끼우는 자리가 하나다** |
| 줄을 받는다 | `CustomLinePresenter`(`DialoguePresenterBase`) → `LinePresentationFlow.RunAsync` | 재생기가 `LinePresentationFlow`를 바로 부른다 |
| 줄의 생김새 | `LocalizedLine`(`TextID` · `CharacterName` · `TextWithoutCharacterName` · `Metadata`) — `LinePresentationContext` · `YarnLineBoundary` · 대사창 | 구운 줄(우리 타입) |
| 넘김 · 서두르기 | `DialogueAdvanceDispatcher` → `RequestNextLine` · `RequestHurryUpLine` · `IsDialogueRunning`, 줄마다의 `LineCancellationToken` | 재생기가 같은 신호를 낸다 |
| 글의 표지 | `MarkupParseResult` · `MarkupAttribute` — `InlineCommandTrack`(`[beat=…/]`의 자리) · `EllipsisBreathTypewriter` · `AutoAdvanceScheduler`(`IActionMarkupHandler`) | 구울 때 푼다 — 코어의 `BeatMarker`(이름 · 글자 자리)가 이미 그 꼴이다 |
| 줄에 붙는 명령 | `YarnCommandBridge.BindLineStructure`가 `at` · `gap`을 Yarn에 등록 → `YarnPlaybackDriver`가 모았다가 줄에 붙인다 | 구운 줄의 앵커에 이미 붙어 있다 |
| 바로 실행하는 명령 | `BindImmediate` — `surface_layout` · `surface_reset`(포크는 `messenger_open` · `messenger_close`) | 구운 표의 줄 사이 칸 |
| 조건 | `ProgressionStatFunction`(`stat()` 하나) | 들름의 조건을 진행의 상태에서 직접 읽는다 |
| 화자의 표시 이름 | `YarnSpeakerNames`(`YarnProject` · `LineProvider.LocaleCode`) | 4단계에서 정한다 |
| 비동기의 타입 | `YarnTask` · `YarnTaskCompletionSource` — 40곳 남짓(대사창 페이드 · 타자기 · 줄의 흐름) | 4단계에서 정한다 |
| 개발 도구에 내주는 것 | `PlaybackToolServices.DialogueRunner` · `StageEquivalenceHarness`(`onNodeStart`) | 4단계 — 재생 도구 훅의 결정(`PLAN_playback-tool-hook.md`)에 닿는다 |

- Yarn에 등록한 명령은 넷(`at` · `gap` · `surface_layout` · `surface_reset`)뿐이다. 연출 명령은 `<<at …>>` 안의 글자로 지나가 `YarnCommandBridge`의 표가 푼다 — 표는 바뀌지 않는다.
- 공개 대본(`Assets/Dialogue/RealTest/real_test_Mirage_Tavern.yarn`): 선택지 · `if` · 변수 · `jump` 0건, `<<at>>` 58건, `#line` 태그 0건. `detour`를 쓰는 대본은 이 저장소에 없다.
- Yarn 프로젝트(`Assets/Dialogue/YarnProject.yarnproject`): `**/*.yarn`, 번역 표 없음(`"localisation": {}`), 기준 언어 `ko`.

**굽기의 바탕** — 코어에 이미 있다(Yarn 패키지 없이 돈다).

- `YarnCommandTextExtractor.ExtractNodes(원문)` → 노드마다 `YarnNodeGroups`(이름 · `YarnLineGroup` 목록) → 줄마다 `LineId` · `LineText` · `Body`(화자와 표지를 뺀 글) · `Anchors`.
- 앵커(`LineAnchor`)는 갈래(앞 · start · 글 · end) · 글자 자리 · 간격 · 명령 목록을 든다. 차례는 `LineBeatSchedule.BuildAnchors`가 짓는다 — **재생(`InlineCommandTrack`)이 부르는 것과 같은 함수다.**
- 모자란 것: 화자 이름, 줄의 꼬리표(`#auto` · 박스 태그), 태그 없는 줄의 ID, 바로 실행하는 명령의 자리, 들름과 조건. `detour`는 지금 묶음을 끊기만 하고 따라가지 않는다. 주석이 "등가성 하네스 전용 · Yarn 문법 해석기가 아니다"라고 적는다 — 재생의 정본으로 올리면 그 한정을 고쳐 적어야 한다.

**되감기의 길** — `PlaybackFeatureController.RequestRollbackTo` → `PlaybackUnit.RestartFromRootAsync` → `ScenePresentation.PrepareReplay` → `SceneRunner.RestartReplayAsync`(장면의 첫 에피소드부터) → `LinePresentationFlow.RunSeekPassThrough`. 프레임이 넘어가는 자리는 `CustomLinePresenter.OnDialogueCompleteAsync`와 `YarnEpisodeNodeRunner.RunNodeAsync`의 양보다. 줄마다 기억하는 것은 줄 ID와 몇 번째 등장인지뿐이다(`RollbackPoint`).

## 4. 단계

단계마다 재생이 돌아간다. 소유자가 유니티에서 확인한 뒤 커밋하고, 그 뒤에 다음 단계로 간다.

### 1단계 — 굽는다. 재생은 아직 Yarn이 한다

**지은 것(11-29 밤 — 공개 `dbd7addf` · 포크 `2b45990`)** — 소유자가 유니티에서 확인했다: 컴파일 · 굽기(공개 1편 줄 16개 · 포크 26편 줄 880개 — 모두 구웠다). **견주기의 결과는 아직 보지 못했다**(11-30 — 실험할 환경이 안 됐다). 칸을 켜고 레피아를 재생해 노드마다 "모두 같다"인지 보는 일이 남았다

| 자리 | 무엇 |
|---|---|
| `Core/Script/EpisodeScript.cs` | 구운 대본의 타입 — `ScriptBook`(폴더 하나 · 에피소드는 이름으로 · 줄은 ID로) → `EpisodeScript`(조건 · 칸 · 줄 · 굽지 못한 까닭) → `EpisodeStep`(줄 · 바로 실행 · 들름) → `EpisodeLine`(ID · 화자 · 글 · 꼬리표 · 앵커) |
| `Core/Script/EpisodeScriptReader.cs` | 굽기의 정본 — 원문 읽기(`YarnCommandTextExtractor`)의 칸 차례를 읽어 받을 것과 받지 않을 것을 가른다. 태그 없는 줄의 ID(Q2) |
| `Core/Reduce/YarnCommandTextExtractor.cs` | 노드의 칸 차례(`Steps`) · 줄의 화자 · 꼬리표 · 쓴 자리 · 붙을 줄이 없던 `<<at>>`의 수를 더 낸다. 접힘(하네스)의 결과는 그대로 |
| `Playback/Script/ScriptBookComparer.cs` | 대본 견주기 — DialogueRunner의 대사 표현자 하나로 줄의 표현자 뒤에 서서, Yarn이 낸 줄과 구운 줄을 맞댄다. 앵커는 재생이 실제로 쓸 것(`InlineCommandTrack.CurrentAnchors`)과 견준다 |
| `Samples/…/SampleBootstrap.Script.cs` | 에디터 재생을 시작할 때 `Assets/Dialogue`의 `.yarn`을 굽고 견주기를 세운다. 인스펙터 칸 **구운 대본 → Compare Baked Script**(기본 꺼짐) |
| `Tests/EditMode/EpisodeScriptReaderTests.cs` | 13개 |

받지 않는 것 — 그 에피소드는 굽지 않고 까닭을 적는다: 선택지 · 줄 몇 개만 감싼 조건 · `elseif` · `else` · `jump` · `return` · `stop` · `once` · Yarn의 문(`set` · `declare` · `call` · `wait` · `enum`) · at 없는 무대 명령 · 붙을 줄이 없는 `<<at>>` · 글 안의 역슬래시 · 중괄호 · 없는 에피소드에 들르기.

세션 밖에서 확인한 것(11-29 — .NET 8 · Unity 없이): 코어(`Core/**`)와 새 시험이 컴파일되고 시험 13개가 통과했다(NUnit 대신 손으로 지은 대역으로 돌렸다 — 유니티의 Test Runner로 다시 돈다). 포크의 레피아 게임 폴더(`.yarn` 26편 · 에피소드 65개 · 줄 880개 — 모두 `#line:`)와 공개 `RealTest`(에피소드 1 · 줄 16 · 태그 없음 16 · 바로 실행 1)를 구웠다 — 굽지 못한 에피소드 0, 책의 문제 0, 원문 경고 0. `Playback` · `Samples`의 두 파일은 Yarn · Unity에 기대 세션에서 컴파일하지 못했다.


| | |
|---|---|
| 만드는 것 | ① 코어: 원문 읽기를 넓혀 **구운 표**를 낸다 — 에피소드마다 줄의 목록, 줄마다 ID · 화자 · 글 · 꼬리표 · 앵커(명령 · 간격), 줄 사이의 바로 실행하는 명령, 들름(가는 에피소드 · 조건) ② 조립 루트: 에디터 재생을 시작할 때 대본 폴더의 원문을 읽어 굽는다(Q1 — 구운 파일은 아직 없다) ③ 견주기: 재생하며 Yarn이 내준 줄과 구운 표의 같은 차례 줄을 줄마다 맞대어 콘솔에 적는다(인스펙터 칸으로 켠다) |
| 닿는 곳 | `Core/Reduce`(읽기 · 새 타입) · `Playback`의 줄 진입 한 곳(견주기) · 조립 루트(재생 시작 때 굽기 · 견주기를 켜는 칸) · EditMode 시험 |
| 못 굽는 것 | S1 · S2를 깨는 대본(줄을 가르는 `if` · 선택지 · `jump` · 변수 쓰기)은 **굽지 않고 까닭을 적는다.** 조용히 넘기지 않는다 |
| 유니티에서 볼 것 | 재생이 전과 같다(재생의 길은 바꾸지 않았다) · 콘솔 `[대본 견주기] <에피소드> — N줄 모두 같다` · 어긋나면 어느 줄의 무엇(ID · 화자 · 글 · 꼬리표 · 앵커의 명령)이 다른지 |
| 끝 | 지금 있는 대본 전부에서 한 줄도 어긋나지 않는다 |

먼저 하는 까닭: 구운 표가 Yarn과 한 줄도 다르지 않다는 것을 확인하고 넘어가야, 2단계에서 문제가 생겼을 때 표를 의심하지 않는다.

### 2단계 — 런타임이 구운 표로 줄을 낸다

**정한 것(11-30 — 모두 추천에 맡김)**

1. **재생의 줄 흐름이 받는 줄은 구운 줄(`EpisodeLine`) 하나다.** `LocalizedLine` · `MarkupParseResult`를 받던 곳(줄 흐름 · 줄 경계 · 대사창 · 앵커 · 타자기)이 `EpisodeLine`을 받는다. 타자기는 글(문자열)만 받고, 글자마다 부르는 쪽의 계약은 우리 것(`ILineRevealHandler`)이다. Yarn의 길은 Yarn이 낸 줄을 `EpisodeLine`으로 바꾸는 어댑터 하나다 — 앵커를 짓는 일(표지 읽기 · `<<at>>` 모으기)이 `InlineCommandTrack`에서 그 어댑터로 옮겨 갔다. `YarnTask`는 그대로(Q5).
2. **넘김 신호의 뜻은 그대로(다음 줄 · 서두르기 — 서두르기는 다음 줄에 이어짐), 내는 쪽만 재생기로.** 타입은 우리 것(`LineAdvanceTokens`). `DialogueAdvanceDispatcher`는 `DialogueRunner` 대신 넘김의 계약(`ILineAdvance` — 도는 중인가 · 다음 줄 · 서두르기)을 받는다. 두 길이 각각 구현한다.
3. **조건은 굽기가 읽고, 에피소드에 들어설 때 한 번 푼다.** 꼴은 `true` · `false` · `stat("키") 비교 정수`를 ` && `로 이은 것(비교 `>=` · `<=` · `>` · `<` · `==` — 디렉터의 `ConditionYarnTranslator`와 같다). 못 읽는 식이면 굽지 않는다. 스탯을 읽는 함수는 조립 루트가 꽂는다 — Yarn의 `stat()`과 같은 상태 · 같은 규칙(`ProgressionStatFunction.Read`). 풀다 던지면(없는 키 · 진행 없음) 소리 내고 그 에피소드는 돌지 않는다.
4. **두 길을 고르는 칸** — 인스펙터 **구운 대본 → Play From Baked Script**(기본 꺼짐 — Yarn의 길). 에디터 재생에서만 돈다(Q1 — 빌드는 Yarn의 길).
5. **바로 실행하는 명령** — 재생기가 브리지에 넘긴다(`YarnCommandBridge.TryRunImmediate` — Yarn에 등록한 것과 같은 함수).

미결로 적어 둔 것: 디렉터는 빈 식을 `false`로 내는데(`YarnSyntax.AppendCondition`) 계약 문서(`docs/runtime-contract.md` §5.1)는 "미정이면 `true`"라고 적는다 — 런타임은 쓰인 대로 읽는다. 디렉터의 길을 정리하는 세션에서 맞춘다.

**지은 것(11-30 — 소유자가 유니티에서 확인)**

| 자리 | 무엇 |
|---|---|
| `Core/Script/EpisodeCondition.cs` | 조건 — 읽기(`TryParse`) · 풀기(`IsMet(스탯을 읽는 함수)`) |
| `Playback/Script/EpisodeScriptRunner.cs` | 에피소드 재생기 — `IEpisodeNodeRunner` · `ILineAdvance`. 칸을 차례로(줄 · 바로 실행 · 들름), 조건, 정지 |
| `Playback/…/Line/LinePresentationHost.cs` | 줄을 보이는 자리 — 줄 하나를 줄 흐름에 넘기고 그 줄의 화면 수명 · 넘김 기다림 · 빠져나옴을 든다(옛 `CustomLinePresenter`의 몫). 정지가 지금 줄을 끊는 자리(`ILineAborter`) |
| `Playback/…/Line/CustomLinePresenter.cs` | Yarn 어댑터로 줄었다 — Yarn의 줄 → `YarnLineReader` → 줄을 보이는 자리. 멈춤의 한 프레임 양보는 여기에만 남았다(Yarn의 일이다) |
| `Playback/YarnBridge/YarnLineReader.cs` · `YarnLineAdvance.cs` | Yarn의 길 — 줄을 구운 줄로, 넘김을 DialogueRunner로 |
| `LineAdvanceTokens` · `ILineAdvance` · `ILineRevealHandler` | 넘김 신호 · 넘김의 계약 · 글을 보이는 동안 부르는 쪽의 계약 |
| 받는 곳 | `LinePresentationFlow` · `LinePresentationContext` · `YarnLineBoundary` · `StepHead`(보이스 키를 start 앵커에서) · `InlineCommandTrack` · `EllipsisBreathTypewriter`(`IAsyncTypewriter`를 걷었다) · `AutoAdvanceScheduler`(`ActionMarkupHandler` → `MonoBehaviour`) · `DialogueBoxPresentationContext` · `LineVoiceController` · `DialogueAdvanceDispatcher` |
| 조립 | `SampleBootstrap.Script.cs`(길을 고른다 · 한 번만 굽는다) · 타자기의 부르는 쪽은 조립 루트가 꽂는다(옛 `CustomLinePresenter.eventHandlers`는 걷었다 — 씬에 남은 값은 다음 저장에서 빠진다) · 진행을 세운 뒤 스탯을 읽는 함수를 꽂는다 |
| 시험 | 조건 셋을 더했다(16개). 세션에서 코어와 함께 컴파일 · 통과(.NET 8, NUnit 대역). `Playback` · `Samples`는 세션에서 컴파일하지 못했다 |

포크에 들인 것(11-30): 패치가 맞지 않은 네 파일은 포크의 고침(메신저 · 쌓이는 글)을 두고 손으로 옮겼다 — 대사창의 `FullText`는 구운 줄의 `Text`(화자 이름까지 든 글 — 이 때 공개에도 더했다)에서, 메신저 기록의 꼬리표는 `ctx.Tags`에서, `TryRunImmediate`에 `messenger_open` · `messenger_close`. 소유자가 포크에서 두 길이 대략 도는 것을 확인했다 — 2단계 볼 것의 목록을 하나하나 맞대지는 않았다. **메신저와 쌓이는 글은 임시방편으로 지은 것이라 차후에 고친다(소유자 11-30)** — 레피아에는 메신저 구간이 없어 이번에 보지 못했다. 녹화기(`PlaybackRecorder`)도 Yarn의 이벤트를 들어 Yarn의 길에서만 돈다(Q7).

구운 표의 길에서 아직 Yarn에 기대는 것: 백로그의 화자 이름(`YarnSpeakerNames` — 줄 ID로 Yarn 프로젝트를 찾는다. 태그 없는 줄은 우리가 지은 ID라 찾지 못한다 — Q6) · 등가성 하네스(`onNodeStart` — Q7) · 재생 도구 훅의 `DialogueRunner`(Q7) · 대본 견주기(짝이 없어 돌지 않는다).


| | |
|---|---|
| 만드는 것 | **에피소드 재생기** — 구운 표를 들고 커서로 줄을 낸다. `IEpisodeNodeRunner`의 새 구현이다. 줄의 생김새 · 넘김과 서두르기 신호 · 글의 표지 · 줄에 붙는 명령 · 바로 실행하는 명령 · 들름과 조건을 Yarn 없이 낸다(§3의 표) |
| 닿는 곳 | `Playback/Host`(재생기) · `Playback/DialoguePresenter/Line`(줄의 타입을 받는 곳 — `LinePresentationFlow` · `LinePresentationContext` · `InlineCommandTrack` · 타자기 · `YarnLineBoundary`) · `DialogueAdvanceDispatcher` · `AutoAdvanceScheduler` · 대사창 · 조립 루트 |
| 두 길 | 이 단계와 다음 단계 동안은 인스펙터 칸으로 Yarn의 길과 구운 표의 길을 고른다 — 나란히 놓고 견주려는 것이다. 4단계에서 칸과 Yarn의 길을 함께 걷는다 |
| 되감기 | 아직 옛 길이다(멈춤 → 비움 → 처음부터 → 줄 시크). 재생기가 같은 계약 뒤에 있어 그대로 돈다 |
| 유니티에서 볼 것 | 앞으로 가는 재생이 전과 같다 — 글 · 화자 · 줄 안의 박자(`[beat]` · `<<gap>>`) · 넘김 · 글 서두르기 · 스텝 서두르기 · `#auto` · 빨리 넘기기(좌 Ctrl) · 빠르게 재생(S) · 느린 배속(D) · 자동 진행 · 백로그 · 목소리 · 저장과 이어하기 · 작가 자산 다시 읽기 · 장면과 챕터의 끝 |
| 끝 | 구운 표의 길로 지금 있는 대본이 처음부터 끝까지 돈다 |

### 3단계 — 되감기 · T · 이어하기를 커서로 한다

**정한 것(11-30)**

- **장면에서 시작하는 것과 무대를 장면 시작점에서 세우는 것은 명백한 의도를 가진 구조다 — 바꾸지 않는다**(소유자). 장면 하나가 스스로 닫혀 있어(장면을 열 때 무대를 비우고 루트가 세운다) 어느 줄의 무대는 그 장면의 루트부터 그 줄까지의 명령만으로 정해진다 — 무대를 저장하지 않고 줄 좌표만 기억하며, 되감기 · T · 백로그 점프 · 이어하기 · 작가 자산 다시 읽기가 이 길 하나로 된다. 되감기도 지금처럼 장면의 첫 에피소드부터다(Q3 · Q4 — 소유자).
- 그래서 "커서를 옮긴다"는 따로 뛰는 것이 아니라 **장면 루트부터 표적 줄 앞까지를 압축해 지나가는 것**이다. 3단계가 바꾸는 것은 그 길이 **프레임을 넘기지 않고** 끝나게 하는 것 하나다 — 화면은 프레임 끝에만 그려지므로, 그 사이에는 직전 화면이 그대로 남는다.
- **정지는 기다리지 않는다 — 재생 하나를 회차로 묶는다**(추천에 맡김). 구운 표의 길에서 프레임을 넘기던 뿌리는 "정지가 지금 줄이 빠져나오기를 기다린다"였다(넘김 기다림 `YarnTask.WaitUntilCanceled`가 취소를 프레임마다 본다 — Unity 6의 `Awaitable.NextFrameAsync`). 정지는 회차를 끝냈다고 적고 노드의 작업을 그 자리에서 끝낸다. 버려진 줄은 다음 프레임에 스스로 빠져나오되 공유 상태를 건드리지 않는다.
- 되감기를 연 프레임과 표적 줄에 닿은 프레임의 차이를 콘솔에 적어 지킨다(`[시크] … N프레임에 표적 줄 …에 닿았다` — 에디터에서만). 구운 표의 길에서는 0이어야 한다.

**지은 것(11-30 — 소유자가 공개 런타임에서 확인: `[시크] Rollback — 시크를 연 뒤 0프레임에 표적 줄 'line:Mirage_Tavern:6'에 닿았다.` · 스쳐 보이는 것이 없어진 것 같다 · 이전과 느낌이 살짝 다르다. 한 장면에 에피소드가 여럿인 포크에서 다시 본다. **포크 `Story.unity`(레피아)에서도 확인했다 — 앞의 배경 · 캐릭터 · 컷인이 스쳐 보이던 현상이 완전히 사라졌다, `[시크] Rollback — 시크를 연 뒤 0프레임에 표적 줄 'line:g020_evl1'에 닿았다.`** — 소유자 11-30)**

| 자리 | 무엇 |
|---|---|
| `EpisodeScriptRunner` | 회차(`Session` — 정지 · 끝남 · 지금 줄의 넘김 신호). `StopAsync`는 기다리지 않는다 — 회차를 끝내고 줄을 버린다(`LinePresentationHost.Abandon`). 노드의 작업(`RunNodeAsync`가 돌려준 것)은 회차가 끝날 때 끝난다. 끝난 회차의 늦은 줄은 지금 회차를 건드리지 않는다 |
| `LinePresentationHost.Abandon` | 회차를 올리고 화면 작업 · 넘김 기다림을 놓는다. 줄마다 들어설 때의 회차를 쥔다(`LinePresentationContext.IsAbandoned`) |
| `LinePresentationFlow` | 버려진 줄은 정리(`CleanupStale` · 줄 표시 상태)를 하지 않고 빠져나온다(`LinePresentationPhase.Abandoned`). 표적 줄에 닿을 때 프레임 수를 적는다 |
| `PlaybackUnit.StopAsync` | 정지의 작업을 멈추기 시작하기 전에 자리에 놓는다 — 정지가 도는 도중에 들어온 요청(그 자리에서 끝난 노드를 기다리던 호스트가 깨어나 되감기로 들어온다)도 같은 정지를 기다린다. 없으면 정지의 남은 정리(롤백 기록 비우기 · 스코프 끝내기)가 새로 연 재생을 지운다 |
| `SeekState.BeganAtFrame` | 시크를 연 프레임 |

Yarn의 길은 그대로다 — 정지가 줄을 기다리고(`CustomLinePresenter` → `EndAsync`), 프레임을 넘긴다. 프레임 기록은 두 길 모두에 나온다(Yarn의 길은 0보다 크다).


| | |
|---|---|
| 만드는 것 | 커서를 표적 줄로 옮기는 길. **그 줄의 무대를 어떻게 세우는지는 이 단계를 시작할 때 정한다**(§6의 Q3) |
| 닿는 곳 | `PlaybackUnit` · `ScenePresentation` · `SeekState` · `LineRecordPolicy` · `RollbackHistory` · `PlaybackFeatureController` · `PlaybackMemory` · 예제의 `SceneRunner` |
| 유니티에서 볼 것 | **되감기 · T · 백로그 점프에서 앞의 것이 스쳐 보이지 않는다** · 표적 줄의 연출이 그 줄 처음부터 다시 돈다 · 선택을 지난 뒤의 되감기 · 에피소드를 넘는 되감기 · 이어하기 · 저장한 뒤 작가 자산을 고쳐 다시 틀기 |
| 끝 | 스쳐 보임이 없다 — 소유자가 포크의 `Story.unity`에서도 확인한다 |

### 4단계 — Yarn의 실행기와 그것을 메우던 것을 걷는다

**정한 것(11-30 — 모두 추천에 맡김)**

1. **대본 에셋은 원문을 든다.** 우리 임포터가 `.yarn`을 들일 때 굽기로 검사하고(굽지 못한 에피소드 · 원문 경고를 그 파일의 것으로 알린다), 에셋에는 원문과 함께 그 파일의 에피소드 이름 목록 · 줄 ID 목록을 둔다. 구운 표 자체는 에셋에 싣지 않는다 — 꼴이 바뀌어도 에셋을 다시 들일 일이 없다.
2. **대본 목록은 스토리 챕터와 같은 길이다.** 에디터는 폴더를 훑고, 빌드는 구운 목록을 쓴다. 굽는 단추는 `Story/폴더의 챕터를 목록에 굽기`와 합친다 — 누를 때 모두 구워 파일을 넘는 줄 ID 겹침을 검사한다. 에피소드 이름의 겹침은 재생을 시작할 때 이름 목록으로 잡는다.
3. **구운 표는 장면(파일) 단위로, 처음 필요할 때 굽고 쥔다.** 파일이 바뀌면 그 파일의 것만 버린다 — 편수 · 줄 수가 늘어도 한 번에 굽는 양이 장면 하나다. (굽는 값: 26편이 세션의 .NET 8 디버그로 한 바퀴 약 19ms, 파일당 0.7ms.)
4. **재생 중 다시 굽기(5단계)를 4단계에 합친다.** 작가 자산 다시 읽기와 같은 꼴로 — 바뀐 파일만 다시 굽고 지금 줄을 다시 튼다. 되감기 · T가 고친 것을 그대로 보인다.
5. **`YarnTask` → Unity `Awaitable`**(Q5). 도움은 `AwaitableTasks` 셋(끝난 기다림 · 취소될 때까지 · 취소 삼키기)과 예제 UI의 페이드 하나(`KedUIUtil.FadeAlphaAsync` — Yarn `Effects.FadeAlphaAsync`와 같은 꼴). 한 프레임은 `Awaitable.NextFrameAsync()`를 바로 쓴다.
6. **백로그의 화자는 줄 ID로 구운 대본에서 찾는다**(Q6). 저장 포맷은 그대로다. 번역 표는 비어 있어 따로 두지 않는다.
7. **재생기가 에피소드의 소식을 낸다**(Q7 — `IEpisodeEvents`: 에피소드에 들어섰다(들름 포함) · 끝까지 갔다). `PlaybackToolServices`는 `DialogueRunner` 대신 소식과 읽기 전용 줄 찾기(`IScriptLineLookup`)를 담는다. 하네스도 소식을 받는다. 포크 녹화기는 포크에 들일 때 고친다.
8. 걷는 것: Yarn의 실행기 · 등록(`at` · `gap` · `surface_*` · `messenger_*` · `stat()`) · `YarnPlaybackDriver`의 모으기 · `ScenePresentation`의 버리기 둘 · `CustomLinePresenter` · `YarnLineReader` · `YarnLineAdvance` · `YarnEpisodeNodeRunner` · `ScriptBookComparer` · 칸 둘 · `.yarnproject`(공개 1 · 포크 2) · ysls 둘 · `YarnSpinnerProjectSettings.json` · manifest의 `dev.yarnspinner.unity`(v3.2.1) · 씬의 Yarn 부품(DialogueRunner · InMemoryVariableStorage · 마커 처리기 둘과 palette — `PresentationSample.unity` · 포크 `Story.unity`). 계약 `IPresentationDialogueBoxView` · `IChapterOptionsBoxView`의 반환 타입이 `Awaitable`로 바뀐다(포크의 뷰도).
9. **4단계 마지막에 이름만 바꾸는 커밋을 따로 한다**: `YarnCommandBridge` → `StageCommandBridge`(폴더 `CommandBridge`), `YarnPlaybackDriver` → `CommandPlaybackDriver`, `YarnLineBoundary` / `YarnLineMeta` → `LineBoundary` / `LineMeta`. `.yarn` 형식을 읽는 이름(`YarnCommandTextExtractor` · `YarnLineGroup` · `YarnNodeGroups` · `YarnNodeStep(Kind)` · `Yarn*Parser`)은 그대로 둔다 — 형식의 이름이다.

**걸음** — 컴파일이 되는 단위로 나눠 소유자가 유니티에서 본다.

| 걸음 | 무엇 | |
|---|---|---|
| 4-1 | 비동기 타입을 `Awaitable`로(재생 · 예제 UI). Yarn 어댑터는 Yarn의 시그니처 그대로 | 끝(11-30) |
| 4-2a | 구운 표의 길만 남긴다 — Yarn의 길 · 견주기 · 칸 둘을 걷고, 화자 · 에피소드의 소식 · 줄 찾기를 들인다 | 끝(11-30) |
| 4-2b | 우리 임포터 · 대본 에셋 · 대본 목록 · 장면 단위 굽기 · 재생 중 다시 굽기 · 패키지와 씬 부품을 걷는다. Yarn의 임포터가 `.yarn` 확장자를 쥐고 있어 우리 임포터는 패키지를 걷는 걸음에 함께 들어간다 | 끝(11-30) |
| 4-3 | 이름 바꾸기(따로 한 커밋) · 주석에 남은 "Yarn 노드" 같은 말을 고친다 | 끝(11-30) — 지난 계획 문서(`docs/PLAN_*.md` · 분석)는 쓴 때의 이름 그대로 둔다. 살아 있는 문서(README 둘 · SCOPE-BOUNDARY · ASSEMBLY-BOUNDARY · camera-rig)는 고쳤다 |

**지은 것 — 4-1 · 4-2a(11-30, 소유자가 유니티에서 확인)**

| 자리 | 무엇 |
|---|---|
| `AwaitableTasks` | 끝난 기다림(`Completed`) · 취소될 때까지 기다리기(`WaitUntilCanceled` — 던지지 않는다) · 취소 삼키기(`SuppressCancellationThrow` — 타자기는 거르기에 걸리지 않는 취소를 던질 수 있어 줄 흐름이 삼킨다) |
| `EpisodeScriptRunner` | `IEpisodeEvents`(`EpisodeStarted` — 조건이 맞아 실제로 도는 에피소드만 · `PlaybackCompleted` — 끝까지 갔을 때만, 멈춘 것은 내지 않는다) · `IScriptLineLookup`. 받는 쪽의 예외는 재생을 막지 않는다 |
| `YarnCommandBridge.Bind` | 무대 · 대사창만 받는다. Yarn 등록과 `<<at>>` · `<<gap>>` 모으기를 걷었다 — 줄의 앵커는 굽기가 짓는다(`EpisodeLine.Anchors`) |
| `YarnPlaybackDriver` | 실행하는 몫(`BeginUnit` · `PlayInStep` · `UnitHasWaits`)만 남았다 |
| `ScenePresentation` | 남은 명령을 버리던 둘을 걷었다 — 붙을 줄이 없는 `<<at>>`은 굽기가 알린다(`StrayAtCount`) |
| 예제 | 재생기는 언제나 구운 표다. 백로그의 화자는 `IScriptLineLookup`으로 구운 줄의 `Speaker`. 스탯은 에피소드의 조건만 읽는다(`ProgressionStatFunction.Read`). 하네스 · 도구는 소식을 받는다 |

**지은 것 — 4-2b(11-30, 소유자가 유니티에서 확인 — 들일 때 `[대본 굽기] RealTest/real_test_Mirage_Tavern.yarn — 태그 없는 줄 16개.` · 재생 중 대본을 고치면 반영된다)**

| 자리 | 무엇 |
|---|---|
| `DialogueScriptAsset` | `.yarn` 하나 = 대본 에셋 하나(장면). 원문 · 에피소드 이름 목록 · 줄 ID 목록 · 대본 폴더 아래의 자리 |
| `DialogueScriptImporter`(Editor) | `.yarn`을 들인다. 한 번 구워 보고 굽지 못한 에피소드 · 파일의 문제 · 원문 경고 · 태그 없는 줄의 수를 그 파일의 것으로 알린다. 다른 파일로 들르는 것은 보지 않는다 — 목록이 본다 |
| `ScriptCatalog` | 대본 목록. 파일은 처음 필요할 때 굽는다 — 어느 파일인지는 에셋의 목록으로 안다. 들름은 목록 전체의 이름으로 본다(다른 파일로 들러도 된다). 이름 겹침은 만들 때 알린다(앞의 것). `Replace` — 바뀐 파일만 다시 굽고, 굽지 못한 것이 있으면 옛 표를 지킨다. `CheckAll` — 모두 굽고 파일을 넘는 줄 ID 겹침까지 본다 |
| 예제 | 에디터는 대본 폴더를 훑고 빌드는 `dialogueScripts` 목록을 쓴다. 메뉴 `Story/폴더의 챕터 · 대본을 목록에 굽기 (빌드용)`가 두 목록을 채우고 대본을 모두 구워 본다 — 폴더가 없거나 비었으면 아무것도 덮어쓰지 않는다(빈 `Story` 폴더에서 눌러 챕터 목록이 지워진 일이 있었다). 재생 중 다시 굽기는 작가 자산 다시 읽기의 살피기(0.5초)에 얹었다 — 바뀌면 지금 줄을 다시 튼다. 재생 중에 새로 만든 파일은 다음 재생에 보인다 |
| 걷은 것 | 패키지(`dev.yarnspinner.unity` — manifest · lock) · 어셈블리 참조 둘 · `YarnProject.yarnproject` · `YarnSpinnerProjectSettings.json` · ysls 둘 · 씬의 DialogueRunner · 변수 저장소 · 마커 처리기 오브젝트 · `CustomLinePresenter` 오브젝트(`Dialogue System`과 그 아래 `AutoAdvanceScheduler`는 남는다) |

| | |
|---|---|
| 걷는 것 | `YarnEpisodeNodeRunner` · `CustomLinePresenter` · `BindLineStructure` · `BindImmediate` · `YarnPlaybackDriver`의 모으기 · 줄 시크의 지나가기(3단계에서 쓸모가 없어진 만큼) · 멈춤과 노드 끝의 프레임 양보 · `ProgressionStatFunction`의 Yarn 등록 · 2단계의 고르는 칸 · 1단계의 견주기 · 씬의 DialogueRunner |
| 더하는 것 | 우리 임포터가 `.yarn`을 직접 들인다 — 파일 하나가 구운 대본 에셋 하나(Q1). 재생 시작 때 굽던 임시 길을 걷는다. Yarn Spinner 패키지를 걷는다(Q8) |
| 정해야 걷는 것 | `YarnTask`의 새 타입 · 화자의 표시 이름(`YarnSpeakerNames`) · 재생 도구 훅이 내주던 `DialogueRunner` · 등가성 하네스(§6의 Q5 ~ Q7) |
| 유니티에서 볼 것 | 2 · 3단계의 확인 목록이 그대로 통과한다 · 컴파일 오류가 없다 |

### 5단계 — 재생 중에 `.yarn`이 바뀌면 다시 굽는다 (4단계에 합쳤다 — 11-30)

| | |
|---|---|
| 만드는 것 | 에디터 재생 중에 대본이 바뀌면 다시 굽고, 재생기가 새 표를 들고, 지금 줄을 다시 튼다. 작가 자산 다시 읽기(`PLAN_author-asset-reload.md`)와 같은 꼴이다 — 조립 루트가 알아채고 받는 곳에 넘긴다 |
| 유니티에서 볼 것 | story-tools에서 고친 대사 · 연출이 재생을 멈추지 않고 보인다 · 깨진 대본이면 옛 표 그대로 + 콘솔에 까닭 |
| 차례 | 4단계에서 Yarn Spinner의 임포터를 걷기 전에는 지금의 편의가 살아 있다. 패키지를 지운다면 4단계와 함께 넣는다 |

## 5. 닿는 다른 저장소

| | 닿는 것 |
|---|---|
| 포크(작업공간 `runtime/`) | 단계마다 패치로 들인다. 포크의 바로 실행하는 명령(`messenger_open` · `messenger_close`)이 구운 표의 같은 칸에 실려야 한다 |
| ked-story-tools | 줄 읽기(`YarnLineReader`)가 코어의 `LineBeatSchedule`을 함께 쓴다 — 코어의 읽기를 넓힐 때 그 사본이 어긋나지 않게 본다. `.yarn`을 쓰는 것은 그대로다(S5) |
| ked-story-director | 내보내는 `.yarn`과 진행 JSON은 그대로다(S5). `detour`와 조건이 실제로 어떤 꼴로 나오는지는 **보지 않았다** — 1단계에서 그 파일로 굽기를 확인한다 |

## 6. 정할 것 (그 단계에 들어설 때 하나씩 묻는다)

| | 무엇 | 언제 |
|---|---|---|
| Q1 | **정했다(11-29, 추천에 맡김)** — 끝의 모습: 우리 임포터가 `.yarn`을 직접 들인다(파일 하나가 구운 대본 에셋 하나 · git에는 `.yarn`만 · 바뀌면 유니티가 다시 들인다). `.yarn` 확장자는 지금 Yarn Spinner의 `YarnImporter`가 쥐고 있어 패키지를 걷는 4단계에 옮긴다. **1 ~ 3단계는 조립 루트가 에디터 재생을 시작할 때 대본 폴더의 원문을 읽어 굽는다**(스토리 폴더의 챕터를 훑는 것 · 등가성 하네스가 원문을 읽는 것과 같은 꼴). 이 기간의 빌드는 Yarn의 길이다. 구운 표의 꼴(코어의 타입 하나)은 어느 길이든 같다 | 1단계 |
| Q2 | **정했다(11-29, 추천에 맡김)** — `#line:` 태그가 있으면 그 값 그대로(`line:` 접두사까지 전체 — 지금과 같다). 없으면 `line:<에피소드 이름>:<차례>`(차례는 그 에피소드 안에서 0부터). 구울 때 "`<파일>` — 태그 없는 줄 N개. 줄을 끼우거나 빼면 저장의 재개 지점이 밀린다"고 한 줄로 알린다. Yarn이 짓던 꼴은 흉내 내지 않는다 — 1단계의 견주기는 태그 없는 줄의 ID를 맞대지 않고 그 수를 적는다. 태그 없는 대본으로 만든 옛 저장은 구운 표의 길에서 재개 지점의 줄을 찾지 못한다 | 1단계 |
| Q3 | 그 줄의 무대를 세우는 방식 | 3단계 |
| Q4 | 되감기의 단위 — 지금은 장면의 첫 에피소드부터다. 커서가 에피소드를 넘는 방식 | 3단계 |
| Q5 | **정했다(11-30)** — Unity `Awaitable`(§4 4단계의 정한 것 5) | 4단계 |
| Q6 | **정했다(11-30)** — 줄 ID로 구운 대본에서 화자를 찾는다. 번역 표는 따로 두지 않는다(정한 것 6) | 4단계 |
| Q7 | **정했다(11-30)** — 에피소드의 소식(`IEpisodeEvents`)과 줄 찾기(`IScriptLineLookup`)(정한 것 7) | 4단계 |
| Q8 | **정했다(11-29)** — 걷는다. Q1의 끝 모습이 그것을 요구한다. VS Code의 Yarn 자동완성 정의(ysls)는 애초에 쓰는 일이 없었다(소유자) | 4단계 |

## 7. 하지 않는 것

- `.yarn` 글 형식을 바꾸는 일(S5).
- 명령이 무대를 미는 방식 — `Stage`와 `YarnCommandBridge`의 표는 건드리지 않는다. 3단계의 Q3에서 필요가 드러나면 그때 따로 정한다.
- 코어의 리듀서로 재생의 무대를 세우는 일. 리듀서는 툴이 유니티와 같은 화면을 짓는 자리에 둔다.

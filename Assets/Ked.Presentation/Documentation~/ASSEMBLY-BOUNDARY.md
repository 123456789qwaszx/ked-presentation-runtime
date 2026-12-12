# 어셈블리 경계 (U13-a, 2026-10-26 Playback 분리 · 2026-10-27 세 저장소)

> **2026-11-06 재배치.** 폴더 `Runtime/` → `Stage/`(어셈블리 `Ked.Presentation.Runtime` → `Ked.Presentation.Stage`),
> 테스트 `Core/Tests/EditMode/` → `Tests/EditMode/`(어셈블리 `Ked.Presentation.Core.Tests` → `Ked.Presentation.Tests.EditMode`).
> 이 문서는 모듈 전체의 경계를 적으므로 `Stage/`에서 `Documentation~/`로 옮겼다. 입구는 모듈 뿌리의 `README.md`다.

> **세 저장소.** 원본은 [ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime) 하나다.
> 포트폴리오에서 따로 보이려고 이 폴더(`Assets/Ked.Presentation/`, Playback 제외)를 [ked-stage-runtime](https://github.com/123456789qwaszx/ked-stage-runtime)에,
> 실행기(`Assets/Ked.CommandExecutor/`)를 [ked-command-executor](https://github.com/123456789qwaszx/ked-command-executor)에 떼어 두었다(분리본).
> `Ked.Presentation.Playback`과 예제는 원본에만 있다.
> 이 문서는 세 조각이 한 프로젝트에 모였을 때의 경계를 적는다 — 어느 저장소에서 읽든 같은 문서다(분리본은 원본의 한 벌, 원본 각 폴더의 `Documentation~/vendoring.md`).

`Assets/Ked.Presentation/Stage/`(2026-11-06까지 이름은 `Runtime/`)는 **하나의 어셈블리**다. 왜 이렇게 생겼는지를 여기 남긴다.
경계는 코드 어디에도 안 보이고 `.asmdef` 파일 안에만 있어서, 근거가 없으면 다음 사람이
"왜 폴더가 이렇게 묶여 있지"를 알 수 없다.

**목적**: `Ked.Presentation.Core`(순수 C# 상태 계산 층)를 뽑아 외부 도구(VnTool)가
참조할 수 있게 하는 것. U13-a에서 경계를 긋고, **U13-b에서 실제로 뽑았다** —
지금은 VnTool에 `src/Ked.Presentation.Core`로 복사 반입돼 있다.

---

## 1. 어셈블리

| 어셈블리 | 위치 | 내용 |
|---|---|---|
| `Ked.CommandExecutor` | `Assets/Ked.CommandExecutor/` | **실행기** — 커맨드 수명(`CommandBase` · `ClaimTweenCommandBase`) · `CommandRunScope` · `CommandExecutor` · `SequencePlayer` · 포트 · 트윈(`CommandTween` · `CommandTweens`) (참조 없음. **무대·재생·Yarn을 모른다**) |
| `Ked.Presentation.Core` | `Assets/Ked.Presentation/Core/` | 순수 상태 계산 — 정지 프레임 리듀스·이징·튜닝 (**엔진 의존 0**, 참조 0) |
| `Ked.Presentation.Stage` | `Assets/Ked.Presentation/Stage/` | **무대** 실행 계층 — 기능 하나에 폴더 하나, 시스템과 그 커맨드가 같이 산다(2026-11-06): `PresentationStage`(무대 상태) · Grammar(낱말 해석) · StageRig · Character(Rig · Portrait · Placement · Visual · Motion · Commands — 배경 = 캐스팅하지 않은 슬롯) · Shot · ScreenEffect(+ StageMask) · Audio · Control · Equivalence · Diagnostics (참조: Core · CommandExecutor) |
| `Ked.Presentation.Playback` | `Assets/Ked.Presentation/Playback/` | 대사 재생 루프와 연출 기억 — 줄 진행·선택지(DialoguePresenter) · 재생 제어·롤백 기록·백로그·VN 재생 상태(FeatureController) · 대본 커맨드 → 스펙(CommandBridge — 커맨드 표와 영역별 함수) · 재생 호스트 계약·재생 단위(Host) · 연출 기억과 그 입구 `PlaybackMemory`(Memory) · 등가성 하네스(Diagnostics) (참조: Core · Stage · CommandExecutor · TextMeshPro · UnityEngine.UI) |
| `Ked.Progression` · `Ked.Progression.Save` | `Assets/Ked.Progression/{Core,Save}/` | 진행 판정 코어와 진행 저장 (**엔진 의존 0**. 원본은 형제 저장소 `ked-progression-runtime`, [vendoring.md](../../Ked.Progression/Documentation~/vendoring.md)) |
| `Ked.Presentation.Editor` (에디터 전용) | `Assets/Ked.Presentation/Editor/` | 무대 에디터 도구 — 초상 DB 빌더 · 튜닝 덤프 익스포터 (참조: Core · Stage · CommandExecutor · UnityEngine.UI) |
| `Assembly-CSharp` (기본) | `Assets/Samples/Scripts/` | **예제 층** — Game(부트스트랩·조립·저장 흐름) · UI · ProgressionHost(진행 런타임을 꽂는 어댑터) |
| `Ked.Samples.UI.Editor` | `Assets/Samples/UI/Kit/Common/Editor/` | 예제 UI 도구 — 화면 짓기 · 폰트 교체 (2026-11-06까지 폰트 교체는 `Assets/Samples/Editor/`의 Assembly-CSharp-Editor) |
| `Ked.Presentation.Tests.EditMode` | `Assets/Ked.Presentation/Tests/EditMode/` | EditMode 테스트 (참조: Core · Stage · Editor) |

> **에디터 도구는 런타임 폴더 안에 두지 않는다.** 한때 런타임 트리 안에 에디터 전용
> 어셈블리가 하나 더 있었으나, 그러면 폴더를 읽는 사람이 매번 "이건 빌드에 들어가나"를
> 확인해야 한다. 본체 뿌리의 `Assets/Ked.Presentation/Editor/`로 모으면 **위치가 곧 답이다.**
> 그 폴더는 에디터 전용 어셈블리라 예제 타입을 쓰면 컴파일이 깨진다 — 씬에서는 본체 계약
> (`IStageMount` · `IRigPrefabSource`)으로만 찾는다.

**의존 방향은 한쪽뿐이다.**

```
Assembly-CSharp (예제) ──> Ked.Presentation.Playback ──> Ked.Presentation.Stage ──> Ked.Presentation.Core
                                   │                              │
                                   └──────────────────────────────┴──> Ked.CommandExecutor (실행기 — 밖으로 나가는 참조 0)
Ked.Presentation.Editor (에디터 전용) ────────────────────> Ked.Presentation.Stage
        └────────────────> Ked.Progression.Save ──> Ked.Progression
        ✗ 역방향 불가 (컴파일러가 막는다)
```

연출 쪽 셋과 진행 쪽 둘은 서로 모른다. 둘을 잇는 것은 예제 층의 `ProgressionHost/`뿐이다.
순수 코어(`Ked.Presentation.Core` · `Ked.Progression` · `Ked.Progression.Save`)는 유니티도 모른다.

---

## 2. 왜 일곱 폴더가 한 어셈블리인가

두 사실이 겹친 결과다.

1. **`.asmdef`는 자기 폴더 트리를 덮지, 형제 폴더를 묶지 못한다.**
2. **코어 폴더들은 서로 순환한다** — `CharacterRig ↔ ShotResponse`(depth가 리그 값이면서 철도 층을 고르고,
   focus가 리그 체인·ScreenPoint·shot을 함께 본다), `Commands → CharacterRig · ShotResponse · …`,
   `CharacterRig → PresentationCore`(`PresentationStage`의 레지스트리).
   어셈블리 그래프는 비순환이어야 하므로 이들은 **한 어셈블리일 수밖에 없다.**

그래서 한 부모 폴더(지금의 `Stage/`, 2026-11-06까지 이름은 `Runtime/`)에 모았다. 폴더를 나누고 싶으면 먼저 폴더 간 순환을 없애야 한다.
(2026-11-06에 안의 폴더를 기능별로 다시 나눴다 — `CharacterRig`·`ShotResponse`의 캐릭터 쪽은 `Character/`로, 샷은 `Shot/`으로. 순환은 그대로라 어셈블리는 여전히 하나다.)

> 2026-10-27 대조: 한때 적혀 있던 `ScreenEffect ↔ CharacterRig`·`ScreenEffect ↔ BackgroundRig` 순환은 지금 **0건**이다.
> (BackgroundRig 폴더는 2026-10-29에 없어졌다 — 배경은 캐스팅하지 않은 캐릭터 슬롯이다.)
> `CharacterRig ↔ ShotResponse`는 자연스러운 순환이라 끊지 않는다 — 억지로 끊으면 depth가 두 곳에 생긴다
> ([PLAN_stage-seam.md](../../../docs/PLAN_stage-seam.md) §3).

## 3. 대사 재생 루프는 왜 이름 있는 어셈블리가 됐나 (2026-10-26)

처음에는 대사 재생 루프(줄 진행·롤백·백로그·시크·Yarn 브리지)를 "글루"로 보고 기본 어셈블리에 두었다.
기본 어셈블리는 모든 asmdef를 자동 참조하므로 "글루 → 코어" 단방향이 공짜로 성립하고, asmdef를 씌워 얻는 것이 없었다.

롤백·백로그·시크·선택 기록이 **이 저장소의 상품**이라고 정하면서(`docs/PLAN_playback-unit.md` E1·E5) 이유가 생겼다.
예제(UI·Game·ProgressionHost)와 같은 어셈블리에 있으면 "연출이 스스로 기억하는 것"의 경계가 코드에 보이지 않고,
그 안쪽이 예제 타입을 집어도 컴파일러가 막지 않는다. 그래서 `Ked.Presentation.Playback`으로 묶었다.

기본 어셈블리에 남은 것은 **예제뿐**이다. 예제에 asmdef가 없는 이유는 처음과 같다 — "예제 → 상품" 단방향이 공짜로 선다.

옮길 때 걸린 것은 셋이었다.

- **대사창·선택지창 뷰 베이스**(`PresentationDialogueBoxViewBase`, `PresentationOptionsBoxViewBase`, `VNDefaultOptionsPanel`)는
  UI 프레임(`UIBase`)을 상속한다. `UI/DialogueBox/`에 남겼고, Playback은 그 계약(`IPresentationDialogueBoxView` · `IPresentationOptionsBoxView`)만 안다.
  (2026-11-06) 선택지 상자 계약과 항목(`CustomOptionItem`)은 예제의 진행 호스트로 옮겼다(`IChapterOptionsBoxView`) —
  대사 안 선택지를 지원하지 않게 된 뒤 본체에 쓰는 곳이 없었다. `->`를 알리던 `UnsupportedOptionsPresenter`도 같은 날 걷었다 — 본체 Playback에 선택지 코드는 없다.
- **예제 조립부**(`PresentationAssembler`, `PresentationSceneRefs`)는 UI 매니저·패치 서비스를 세운다. `Game/`으로 옮겼다(2026-11-04 둘을 걷고 `SampleBootstrap`의 부분 파일 `SampleBootstrap.Presentation.cs`로 합침).
- **연출 기억 코덱**(`PresentationMemory`, 예전 `ProgressionHost/PresentationSaveState`)은 진행 저장의 JSON 설정을 빌려 쓰고 있었다.
  자기 설정을 갖게 해 진행 참조를 끊었다. 형식(camelCase)은 그대로다.

### 호스트가 보는 면 (P3)

예제 층(호스트)이 Playback에서 만지는 것은 `PresentationRuntime`의 둘뿐이다.

| | 무엇 | 호스트가 하는 말 |
|---|---|---|
| `Unit` (`PlaybackUnit`) | 재생 단위의 수명 | 열어라 · 이 노드를 재생해라 · 멈춰라 · 루트부터 다시(표적 색인을 돌려받는다) · 시크 중인가 |
| `Memory` (`PlaybackMemory`) | 연출 기억의 입구 | 꺼내라(백로그 · 단위 선택 · 재개 지점) · 되돌려라 · 과거 단위의 이 줄을 읽어라 |

문자열 형식(`PresentationMemory`), 재개 지점·줄 좌표(`LineTarget` — `PresentationResumePoint`는 대사 안 선택지와 함께 2026-11-05에 걷혔다), 과거 단위 셈법(`BacklogForkPoints`),
무대 계약(`IPlaybackStage`)은 `internal`이다 — 호스트가 백로그·선택 기록·줄 좌표의 생김새를 집으면 **컴파일러가 막는다**.
이어하기도 따로 부르지 않는다. `Memory.Restore`가 재개 지점을 예약하면 다음에 열리는 단위가 그 줄까지 시크한다.

## 4. `CommandBridge`(옛 `YarnBridge`)는 Stage가 아니라 Playback에 있다 — 대본 커맨드의 뜻도 여기 있다 (2026-11-29)

`StageCommandBridge` 하나가 대본의 커맨드를 받아 `CommandSpec`으로 푼다. 커맨드 표(`CommandBridge.Table.cs`)가
이름 · 인자 자리 · 생략값을 갖고, 영역별 파일(`CommandBridge.<영역>.cs`)의 함수가 글자를 값으로 읽어 스펙을 모은다.
대본의 연출 명령은 모두 `<<at 앵커 명령>>`으로 줄에 붙고, 그 명령이 이 표를 지난다 — at 없이 쓴 무대 커맨드는 Yarn에 등록되어 있지 않다(2026-11-29에 노드 끝의 암묵 스텝을 걷었다). 실행은 기능 폴더마다 있는 커맨드와 팩토리가 한다(`Stage/Character/Commands/` 등).
커맨드 하나를 더하려면 표에 한 줄, 함수 하나를 적는다.

2026-10-27 ~ 11-29 사이에는 뜻이 `Stage/Grammar/`의 `StageCommandParser`에 있고 브리지는 등록 · 전달(Forward)만 했다 —
같은 이름이 등록 · 전달 · 표 · 함수 네 곳에 적혀 흐름을 따라가기 어려워 되돌렸다. 등가성 하네스의 폴드(`StageReducer`)는
그때도 지금도 제 구현을 갖는다(브리지 · 파서를 부르지 않는다).

Stage의 `Yarn.Unity` 참조는 여전히 **0**이다 — 코어가 Yarn을 모르는 상태가 U13-b(순수 코어 추출)의 전제다.
Yarn을 아는 것은 Playback부터다. 대사창 표면 레이아웃(`surface_*`)은 재생 쪽이라 브리지에 남는다.
대사창 표시는 커맨드가 아니라 줄 태그(`#boxhide` · `#boxfadein` …)가 정한다(2026-11-03 `box_hide/show/close` 제거). 대사창이 열리기 전에 연출만 하는 자리는 그 줄의 앞 앵커(첫 글자 앞의 `[beat=이름/]`)다 — 대사창을 닫는다(docs/PLAN_line-anchor.md · `<<step>>`은 2026-11-22에 걷었다).

## 5. ⚠ `partial class`는 어셈블리를 넘을 수 없다

이 작업에서 **세 번 걸린 함정**이다. 참조는 인터페이스로 끊을 수 있지만,
같은 타입의 조각이 두 어셈블리에 있으면 방법이 없다.

이 저장소는 "provider 계약과 그 구현을 한 파일에 둔다"는 관습이 있었다. 읽기엔 좋지만
경계에서는 정확히 벽이 된다 — 계약은 코어가, 구현은 UI가 가져야 하는데 한 파일이라 못 가른다.

**그래서 생긴 것이 `Assets/Samples/Scripts/UI/Providers/`다.**
UI 타입이 기능 폴더의 계약을 구현하는 partial을 전부 여기 모았다.

| UI/Providers/ | 구현하는 계약 | 계약의 위치 |
|---|---|---|
| `PresentationUIRoot.cs` | `IStageMount` — 무대가 서는 자리 하나 | `Stage/StageRig/` |

> 2026-11-05: 무대 계약 셋(`IShotResponseStageProvider` · `IStageDepthContentSlotProvider` · `IStageMaskProvider`)과
> 그 구현 partial 넷을 걷었다. 무대는 `StageRigBuilder`가 `IStageMount` 아래에 세우고, 참조는 `StageRigRegistry`가 내준다.
> 씬이 무대 노드 76개를 이름으로 들고 있던 것이 곧 두 번째 스키마였다.

> **새 provider를 만들 때**: 계약(interface)은 그것을 필요로 하는 기능 폴더에,
> 구현 partial은 `UI/Providers/`에. **한 파일에 같이 두지 말 것.**

## 6. 코어가 바깥을 필요로 할 때 — 포트

코어가 호스트에게 무언가 요구해야 하면 `Runtime/PresentationCore/Execution/CommandRuntimePorts.cs`에
인터페이스를 두고, 구현은 바깥 어셈블리(Playback 또는 예제)가 갖는다. 기존 예:

- (`IInputSource` · `ITimeSource` · `ISignalBus` · `ISignalLatch`는 `hold_signal`·`raise_signal`과 함께 2026-11-03에 걷었다.)
- (`IUIThemePatchPort`는 `ui_patch` 커맨드용이었다. 2026-11-03에 `ui_patch`와 함께 걷었다.)
- `ICommandPacePolicy` — 실행기가 재생 정책에서 받는 하나: 실행을 압축할지(빨리 넘기기·시크).
  속도 올리기는 타자기만 빠르게 하므로 시간 배율은 없다(2026-11-03).
  구현은 Playback의 `PresentationSessionContext`가 VN 재생 상태를 접어서 준다. `CommandRunScope`는 이 정책과
  무대(`PresentationStage`)만 받는다 — VN의 자동·속도·스킵·시크 깃발은 스코프에 없다(2026-10-27)

Playback이 예제에게 요구할 때도 같다. 계약은 Playback에, 구현은 예제에 —
대사창 뷰(`IPresentationDialogueBoxView`)와 화면 전환(`IPresentationView`)이 그렇다.

## 7. 트윈 — 외부 플러그인이 없다

트윈은 실행기가 직접 돌린다(`Ked.CommandExecutor/Tween/` — `CommandTween` · `CommandTweens`). DOTween은 2026-12-02에 걷었다
([docs/PLAN_remove-dotween.md](../../../docs/PLAN_remove-dotween.md)).

- 실행기는 곧은 진행도(0 → 1)만 낸다. 이징은 코어(`EaseFunctions`)에 있고, 무대 쪽이 콜백 안에서 직접 건다
  (`EaseFunctions.Evaluate(이징, progress)`). 트윈을 만드는 입구는 `CommandTweens.Play` 하나다.
- **시간은 호스트가 준다.** 호스트의 `Update`가 `CommandTweens.Tick(초)`를 부르지 않으면 아무것도 움직이지 않는다 —
  예제는 `SampleBootstrap.Update`가 재생의 시계(`PlaybackClock.DeltaTime`)를 넘긴다.

---

## 8. 경계 오류를 만났을 때

컴파일러가 "type or namespace not found"를 내면 대개 **경계를 넘으려 한 것**이다. 순서대로 물어보라.

1. **안쪽 어셈블리의 코드가 바깥 타입을 쓰려는가?** (Core ← Stage ← Playback ← 예제)
   → 그 코드가 정말 안쪽 것인지 다시 본다. 아니면 바깥으로 옮긴다(`YarnBridge`, 뷰 베이스가 그랬다).
   → 안쪽이 맞다면 **포트 인터페이스**를 만든다(§6).
2. **같은 타입의 `partial`이 양쪽에 있는가?**
   → 파일을 가른다(§5). 인터페이스로는 못 푼다.
3. **확장 메서드가 안 보이는가?**
   → 그 확장이 어느 어셈블리에 있는지 본다. `Assembly-CSharp`이면 asmdef가 필요하다.

## 9. `Ked.Presentation.Stage`는 "순수 코어"가 아니다

이 어셈블리는 **의도적으로 `UnityEngine`·`MonoBehaviour`에 의존한다** — 실행 계층이다.
순수 상태 계산은 U13-b에서 `Ked.Presentation.Core`로 뽑혀 나갔고(§1),
이 어셈블리는 그 계산을 실제 무대에 재생하는 쪽을 맡는다.

참고 수치(U13-a 착수 시점, `Assets/Scripts` 572파일 기준):

- `Commands/` 116파일 중 `MonoBehaviour`는 **1개**, `PresentationCore/` 54파일 중 **2개**
  → 엉킴은 `MonoBehaviour`가 아니라 **`RectTransform`을 상태 담지체로 쓰는 것**(402회)이다
- 커맨드 51개가 이미 "목표 계산(`ClaimTarget`)"과 "트윈"을 나눠 두었다
  → 정지 프레임(2b)에 필요한 것은 앞쪽뿐이고, DOTween 의존은 뒤쪽에 몰려 있다
- `ShotResponse/CharacterPlacementTargetLedger.cs`가 "트윈이 끝났다면 어디 있을 것인가"를
  이미 별도 딕셔너리로 들고 있다 → `StageState`의 원형이다

---

## 10. 세 조각 — 실행기 · 무대 · 재생 (2026-10-27)

이 저장소의 관심사는 둘이 아니라 셋이다. 리포지토리를 가르기 전에 이 안에서 먼저 선을 그었다
(①②③, [PLAN_stage-seam.md](../../../docs/PLAN_stage-seam.md)).

```
재생 (Playback · 예제)  ──▶  무대 (Core · Stage의 리그·shot·커맨드·파서)
         │                              ▲
         └──────▶  실행기 (PresentationCore의 CommandBase · ClaimTweenCommandBase · CommandRunScope · LifetimeScope · 포트)
```

- 리졸버는 `CommandRunScope`가 아니라 `PresentationStage`를 받는다 — 무대가 실행기를 모른다(①).
- 스코프는 `ICommandPacePolicy`뿐이다 — 실행기가 VN도 무대도 모른다(②·④).
- 대본 커맨드의 뜻은 `StageCommandBridge`가 갖는다(§4 — 2026-10-27 ~ 11-29에는 `StageCommandParser`).
- 무대가 필요한 커맨드는 생성자로 받고, 팩토리가 들고 넘긴다(④). `PresentationCore/`에는 실행기만 남았다 —
  무대 상태(`PresentationStage`)는 `Stage/`로(무대 키 enum · 깊이 칸 계약은 2026-11-05 `StageRig/`로 대체), 토큰 파서는 `Commands/Parser/`로.

실행기는 그대로 떼어 낼 수 있는 조각이 됐다 — `Assets/Ked.CommandExecutor/`(어셈블리 `Ked.CommandExecutor`, 분리본 ked-command-executor).
`Ked.Presentation.Stage`는 `PresentationCore/`가 빠지고 실행기를 참조한다. 무대(`Core` · `Stage` · `Editor` · 데이터·프리팹·셰이더)의 분리본은 ked-stage-runtime이다.

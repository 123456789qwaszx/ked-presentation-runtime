# Ked.Presentation — 연출 런타임

비주얼 노벨의 연출을 **계산하고**(Core), **무대에서 실행하고**(Stage), **대사 한 줄씩 재생한다**(Playback).

## 설치

Unity 6000.3.16f1에서 외부 게임 프로젝트의 `Packages/manifest.json`의 dependencies에 아래 세 항목을 추가한다. 저장소 네 개를 같은 부모 폴더에 둔다. 형제 저장소의 첫 준비는 Presentation 저장소에서 `bash scripts/setup-local-packages.sh`로 할 수 있다.

```json
{
  "com.ked.command-executor": "file:../../ked-command-executor/Assets/Ked.CommandExecutor",
  "com.ked.progression": "file:../../ked-progression-runtime/Assets/Ked.Progression",
  "com.ked.presentation": "file:../../ked-presentation-runtime/Assets/Ked.Presentation"
}
```

원본 프로젝트는 Assets 아래에서 직접 컴파일하므로 자신을 다시 설치하지 않는다. 다른 프로젝트에 설치하면 프리팹, 프리셋, 셰이더, 대사 재생과 진행 어댑터가 함께 들어간다. 게임 씬, UI, 저장 정책과 Studio 실행 요청의 배선은 호스트가 제공한다. 입력은 기존 Unity Input을 사용할 수 있게 한다. EditMode의 일부 등가성 시험은 프로젝트의 ExportedTuning 기준 파일이 필요하므로 원본 환경에서 수행한다.

## 게임 씬에서 연출 조립하기

한 씬에서 한 번 조립한다. 템플릿은 씬의 컴포넌트, 대사창과 화면 인터페이스, 프리셋과 프로젝트에서 읽은 대본 목록을 `PresentationBindings`에 담는다. 무대와 화면 효과의 마운트는 씬이 소유한다. 격자처럼 리그를 참조하는 뷰는 `StageReady`로 연결할 수 있다.

1. `var presentation = PresentationAssembler.Assemble(bindings);`로 무대, 명령 실행, 대사와 재생 제어를 준비한다. 이 시점에는 진행 호스트가 없다.
2. 템플릿이 진행 호스트를 만들고 `presentation.Runtime.AttachHost(host)`를 한 번 호출한다. 진행과 저장 정책, 화면 전환은 템플릿이 정한다.
3. `Update`에서 `presentation.Tick(Time.unscaledDeltaTime, Time.maximumDeltaTime)`을 한 번 호출한다. 시간 미리보기 중에는 시계, 트윈, 이모지가 함께 멈춘다.
4. 대본은 처음 넘긴 `ScriptCatalog`의 내용을 갱신한다. 모션과 이모지는 `UseMotions`, `UseEmojis`로 교체한다. 개발 도구는 `presentation.Tools`에서 실제 재생과 같은 줄과 롤백 기록을 읽는다.
5. 씬을 닫을 때 템플릿이 연결한 이벤트를 해제하고 `presentation.Dispose()`를 호출한다. 씬 오브젝트와 템플릿이 제공한 프리셋은 호출자가 관리한다.

## 어셈블리 — 폴더 하나에 어셈블리 하나

| 폴더 | 어셈블리 | 하는 일 | 참조 |
|---|---|---|---|
| `Core/` | `Ked.Presentation.Core` | 계산. 커맨드가 끝나면 노드가 어떤 값이어야 하는가(`NodeTargets` · `ShotIntents`), 커맨드를 정지 프레임으로 접는 리듀서, 대본 낱말(`12fr` · `2u`), 이징·모션 수학, 튜닝 형식. 순수 C#(엔진 참조 0)이라 저작 툴과 같은 코드를 쓴다 | 없음 |
| `Stage/` | `Ked.Presentation.Stage` | 무대 실행. 캐릭터·무대 리그, 커맨드와 트윈, 샷, 화면 효과, 오디오. 리그 프리팹 · 셰이더 · 프리셋 기본값도 여기 있다 | Core · Ked.CommandExecutor |
| `Playback/` | `Ked.Presentation.Playback` | 대사 재생. 대본 목록 · 에피소드 재생기, 대사창·줄 표시, 진행 입력·자동·스킵, 되감기·백로그(연출 기억), 등가성 하네스 | Core · Stage · Ked.CommandExecutor · TMP · UGUI |
| `ProgressionHost/` | `Ked.Presentation.ProgressionHost` | Chapter 로딩, 줄 위치 검색, Stat 읽기, 장면 실행과 확정, [저장·복원](Documentation~/T04-02B-4D-Saves.md) | Core · Playback · Ked.Progression · Ked.Progression.Save |
| `Editor/` | `Ked.Presentation.Editor` | 에디터 도구. 모션 내보내기, 초상 DB 빌더. 게임 튜닝 내보내기는 Classic에서 제공 | Core · Stage |
| `Tests/EditMode/` | `Ked.Presentation.Tests.EditMode` | EditMode 테스트(Unity 계산과의 대조 포함) | Core · Stage · Editor |

## Stage 안 — 기능 하나에 폴더 하나

시스템과 그것을 움직이는 커맨드가 같은 폴더에 산다. 대본의 커맨드를 스펙으로 푸는 곳은 `Playback/CommandBridge/`의 `StageCommandBridge`다(표 `CommandBridge.Table.cs` + 영역별 함수).

| 폴더 | 무엇 |
|---|---|
| `PresentationStage.cs` | 무대 하나의 상태 — 모든 기능의 입구 |
| `IntentTransition.cs` | 의도 하나를 따라가는 전환 — 샷 · 화면 효과 · 캐릭터 스타일이 함께 쓴다 |
| `Grammar/` | `Tokens/` 낱말 해석(시간 · 거리 · 숫자 토큰), 그림 팝업 프리셋(브리지가 그림 리그로 풀 때 읽는다) |
| `StageRig/` | 무대 리그 — Stage00/01/02 · 카메라 · 깊이 층 · 층의 어둡기 판 · 마운트, 마스크(`Mask/` — stage_mask), 그 커맨드(`Commands/`) |
| `StageFrame/` | 무대 틀 — 무대 루트 바깥의 창(컷인의 팝 · 회전, `CutIn/`), 그 커맨드. 컷인 판 · 그림 팝업은 무대 안의 리그다 |
| `Character/` | 캐릭터 리그 — `Rig/` 스키마·빌더·레지스트리 · `Portrait/` 초상 · `Placement/` 초점·배치·깊이 계산 · 확정 쓰기 · `Visual/` 비주얼 · `Motion/` 모션 클립 · `Commands/` |
| `Shot/` | 카메라 Pan·Zoom, 샷 커맨드 |
| `ScreenEffect/` | 화면 효과 리그(덮개 · flash · noise · vignette), 그 커맨드 |
| `Audio/` | BGM · SFX · 보이스, 그 커맨드 |
| `Control/` | wait · actor 별칭 |
| `Equivalence/` · `CoreBridge/` · `Diagnostics/` | 실제 무대 캡처 · 유니티↔코어 변환 · 초점 디버그 뷰 |
| `Prefabs/` · `Resources/` · `Presets/` | 리그 프리팹 · 셰이더와 재질 · 커맨드 프리셋과 튜닝 기본값 |

## 의존 방향

```
예제(Assembly-CSharp) ──> ProgressionHost ──> Ked.Progression.Save ──> Ked.Progression
                          └──> Playback ──> Stage ──> Core
                                        └──> Ked.CommandExecutor
Editor ──> Stage
```

언제나 아래로만 향한다. Core는 아무것도 모르고, Stage는 Yarn을 모른다.

## 원본과 사본

이 저장소가 **원본**이다.
- `Core/`는 저작 툴(ked-story-compositor)에 `src/Ked.Presentation.Core`로 복사 반입돼 있다.
- Playback을 뺀 나머지는 포트폴리오용 분리본 ked-stage-runtime에 한 벌 있다.

## 더 읽을 곳

`Documentation~/`는 Unity Project 창에 보이지 않는다(파일 탐색기나 GitHub에서 연다).
- `Documentation~/ASSEMBLY-BOUNDARY.md` — 경계를 이렇게 그은 이유
- `Documentation~/vendoring.md` — 분리본 맞추기
- `Documentation~/BLUR-DECISIONS.md` — 흐림 효과의 결정 기록
- `Core/Documentation~/target-boundary.md` — 목표 계산을 순수 함수로 떼어 낸 규약과 이유(값 하나가 재생과 정지 프레임에 쓰인다 · 정상 재생과 롤백이 같은 값을 읽는 규칙)
- `Core/Documentation~/transform-math-and-epsilon.md` — 코어 좌표 계산의 규약과 허용 오차

# ked-presentation-runtime

Yarn 형식의 대본(`.yarn`)을 재생하는 **비주얼 노벨 화면 연출 런타임**입니다.
대사 진행과 캐릭터·배경·화면 효과 등의 연출을 분리하고, 대본의 명령어로 연출을 조합할 수 있도록 구현했습니다.
대본은 런타임이 직접 읽어 굽고 재생합니다. Yarn Spinner 패키지는 쓰지 않습니다(`docs/PLAN_runtime-owns-script.md`). `EpisodeScriptReader`는 기존 재생 형식과 KED 객체 문법을 모두 읽습니다. `KedScript.Format`은 연출을 객체 문법으로, `KedScript.Compile`은 객체 문법을 기존 Player용 대본으로 변환합니다. 오류 위치는 원본 기준입니다.

```text
@in
    s1.slot
    s1.cast seoha a 01
    s1.fade 100% 0.5s
@a
    camera.zoom 1.2 1s
서하: 잠깐, [@a]마이.
```

## 패키지와 실행 프로젝트

Unity 6000.3.16f1용 [com.ked.presentation](Assets/Ked.Presentation/README.md)의 루트는 `Assets/Ked.Presentation`입니다. 이 저장소는 패키지와 테스트를 관리합니다. 루트 Unity 프로젝트의 빌드 목록은 비어 있습니다.

화면 구현과 Presentation 에셋은 각 템플릿에서 관리합니다. 화면의 생명주기는 [UIPresentationFlow](https://github.com/123456789qwaszx/UIPresentationFlow), 연출 연결은 Ked.Presentation의 인터페이스를 따릅니다.

- [Classic](https://github.com/123456789qwaszx/ked-template-classic/tree/dev)에서 PresentationSample 씬, UI, 저장, Studio 연동, 모래 시장과 Windows 빌드를 관리합니다.
- [Cycle](https://github.com/123456789qwaszx/ked-template-cycle/tree/dev)은 상위 일정 시스템과 Chapter 실행을 검증하는 두 번째 소비자입니다.
- [실행 흐름과 이관 배경](docs/T02-02.md) 및 [이관 전 사용 설명](https://github.com/123456789qwaszx/ked-presentation-runtime/blob/276fe67a4b57ebc781e5c98df34d29929a300cba/README.md)을 참고하세요. 이전 문서에서 Samples, sample-project, 릴리스 메뉴를 언급하는 부분은 이제 Classic에 해당합니다.

## 로컬 패키지 설정

런타임만 개발할 때는 저장소 루트에서 다음을 실행합니다. 명령 실행기, 진행 패키지, UIPresentationFlow를 같은 부모 폴더에 준비합니다. 템플릿을 실행할 때는 해당 템플릿의 설치 스크립트를 사용합니다. 기존 작업 폴더의 브랜치는 자동 전환하지 않습니다.

```bash
bash scripts/setup-local-packages.sh
dotnet test tests/PlayerRuntime -c Release
dotnet test tests/ProgressionCore -c Release
dotnet run --project tests/ProgressionHost -c Release
```

.NET 8 테스트는 순수 계산, 재생, 진행 및 장면 확정을 검사합니다. Unity 전용 EditMode 테스트에 필요한 기준 데이터는 `ExportedTuning`에 유지합니다. 템플릿의 패키지 연결은 템플릿 루트에서 `python3 ../ked-presentation-runtime/scripts/verify-template.py`로 검사합니다.

## 둘러볼 곳

### 1. 게임과의 연결

호스트가 재생할 Chapter와 UI, 저장 구현을 선택합니다. SceneRunner는 최종 Scene을 저장한 뒤 확정 상태를 전달합니다. 다음 Chapter는 기존 드라이버가 종료된 뒤 시작합니다. Classic은 끝 카드를 열고 Cycle은 일정으로 복귀합니다.

### 2. 대본의 꼴

대사 줄 앞에 그 줄의 연출을 `<<at 앵커 명령 …>>`으로 적는다 — 연출 명령은 모두 `at`으로 줄에 붙는다.

```yarn
<<at in bg_sprite bg_main class_day>>
<<at in bg_fade_in bg_main 30fr>>
<<at in bgm audio/bgm_idoberg-relaxing-guitar-loop-v5-245859 2s>>
하린: 무대의 나는 그대로야.
```

커맨드의 이름 · 인자 자리 · 생략값은 `Assets/Ked.Presentation/Playback/CommandBridge/CommandBridge.Table.cs`에 있다.

### 3. 대사 실행 흐름

`Assets/Ked.Presentation/Playback/DialoguePresenter/Line/`

한 줄의 대사가 들어온 뒤 연출 실행, 텍스트 출력, 입력 대기, 스킵 및 상태 복원으로 이어지는 흐름을 담당합니다.
이 폴더는 이름 있는 어셈블리 `Ked.Presentation.Playback`의 일부입니다. 롤백 기록·백로그·줄 시크·선택 기록과
재생 단위(`Host/PlaybackUnit.cs`)까지 — 저장이 없어도 연출이 스스로 기억하는 것을 같은 어셈블리가 소유합니다
([ASSEMBLY-BOUNDARY.md](Assets/Ked.Presentation/Documentation~/ASSEMBLY-BOUNDARY.md)).
호스트(예제)가 만지는 것은 재생 단위와 연출 기억의 입구(`Memory/PlaybackMemory.cs`) 둘뿐입니다.

주요 파일:

* `CustomLinePresenter.cs`
* `VNLinePresentationFlow.cs`
* `VNLinePresentationState.cs`
* `VNSeekState.cs`

### 4. 연출 명령과 실행 구조

* `com.ked.command-executor/Runtime` — 실행기, 스텝 수명, 압축 정책과 공통 트윈
* `Assets/Ked.Presentation/Playback/CommandBridge/` — 대본 커맨드가 들어오는 곳(`StageCommandBridge`) — 커맨드 표(`CommandBridge.Table.cs`)와 영역별 함수
* `Assets/Ked.Presentation/Stage/Grammar/` — 낱말 해석(`Tokens/`) · 그림 팝업 프리셋
* `Assets/Ked.Presentation/Stage/{Character,Shot,ScreenEffect,Audio,Control}/` — 기능마다 시스템과 그 커맨드 · 팩토리
* `Assets/Ked.Presentation/Stage/` — 무대 실행 층(리그 · 샷 · 화면 효과 · 오디오, 뿌리의 `PresentationStage`가 무대 하나의 상태)

연출 명령의 생성과 실행, 실행 수명 관리(스텝/런 스코프) 구조를 확인할 수 있습니다.

### 5. 순수 코어 — 목표 계산

`Assets/Ked.Presentation/Core/`

연출 커맨드는 트윈을 시작하기 전에 "끝나면 노드가 어떤 값이어야 하는가"를 먼저 정합니다.
이 계산을 엔진 의존이 없는 순수 C# 함수로 떼어 두었습니다 — 노드는 `NodeTargets`, 카메라는 `ShotIntents`이고,
메서드 이름은 실행 커맨드를 따릅니다(`MoveByCommandCharR` → `NodeTargets.MoveBy` — `place` · `left` · `right` · `up` · `down`이 지납니다).

떼어 낸 이유는 나온 값 하나가 세 곳에 쓰이기 때문입니다.

```
                    NodeTarget  (NodeTargets.MoveBy …)
       ┌────────────────────┼────────────────────┐
  ① 장부 예약           ② 트윈 종점            ③ 상태 폴드
  같은 줄의 다음 커맨드가  실제 재생              정지 프레임
  중간값 대신 끝값을 잰다                       (저작 툴 미리보기 · 등가성 판정)
```

계산이 한 자리에 있으니 재생 결과와 정지 프레임이 갈라질 자리가 없습니다.
커맨드 쪽은 세 줄입니다.

```csharp
NodeTarget target = RigTargets.MoveBy(_rect, _spec, _startPos);  // 계산 (Unity → Core 경계)
_rig.PlacementTargets.Reserve(_rect, target, Releases);          // 장부 예약, 확정 때 저절로 풀린다
_destPos = target.Value.XY.ToUnity();                            // 트윈 종점
```

같은 Core가 저작 툴(ked-story-compositor)에도 복사 반입돼 미리보기를 접습니다.
런타임에서는 접은 상태가 실제 재생한 무대와 같은지를
`Assets/Ked.Presentation/Playback/Host/StageEquivalenceHarness.cs`가 라인마다 판정합니다.

규약과 그 이유는 [target-boundary.md](Assets/Ked.Presentation/Core/Documentation~/target-boundary.md),
좌표 계산과 허용 오차는 [transform-math-and-epsilon.md](Assets/Ked.Presentation/Core/Documentation~/transform-math-and-epsilon.md)에 있습니다.

### 6. 진행 층

* `com.ked.progression/Runtime/Core` — 판정 코어와 챕터 실행 경계
* `Assets/Ked.Presentation/ProgressionHost/` — 진행 코어를 연출에 꽂는 얇은 어댑터. Scene 실행 순서, 로딩, 최종 확정 알림

챕터 JSON을 실어 불변식을 검사하고, 대사 재생 뒤 한 번 판정해 선택지를 띄우고
스탯 반영과 이동을 장면 경계에서 한 번에 커밋하는 루프는
[ProgressionDriver.cs](https://github.com/123456789qwaszx/ked-progression-runtime/blob/main/Assets/Ked.Progression/Runtime/Core/ProgressionDriver.cs)와
[SceneRunner.cs](Assets/Ked.Presentation/ProgressionHost/SceneRunner.cs)에 있습니다.

`ProgressionDriver`는 `ISceneRunner`를 통해 게임의 `SceneRunner`를 실행합니다. SceneRunner는
재생·선택·저장처럼 비동기 또는 실패를 재현해야 하는 경계만 계약으로 두고, 고정된 게임 상태와
서비스는 구체 타입으로 사용합니다. 코어는 유니티 없이 돕니다 —
`dotnet test tests/ProgressionCore/ProgressionCore.csproj`.
SceneRunner의 실행 순서와 리플레이·롤백·로드·정지 규칙도 유니티 없이 검증합니다 —
`dotnet run --project tests/ProgressionHost/ProgressionHost.csproj`.

저장도 같은 경계로 나뉩니다. 챕터·장면·경로·스탯과 슬롯·갈라지기는 패키지의 `Ked.Progression.Save`가,
줄 위치·백로그는 저장이 없어도 연출이 늘 들고 있는 기억이고, 진행 저장에는 문자열 한 칸(`HostState`)으로 실립니다 —
[PlaybackMemory.cs](Assets/Ked.Presentation/Playback/Memory/PlaybackMemory.cs)가 꺼내고 되돌립니다.
저장 브리지는 Classic 저장소에서 `dotnet run --project tests/SaveLifecycle -c Release`로 검증합니다.

## 개발 환경

* Unity `6000.3.16f1`

## 편집 무대

`Ked.Presentation.Preview.StageTimeline`은 이전 대사의 확정 상태와 현재 대사의 시각별 명령을 받아 `Sample(초)`에서 슬롯, 배경, 카메라와 투영 좌표를 반환한다. 각 명령의 시간은 Ked.Animation.Core 트랙으로 평가하고 보간은 런타임 이징을 사용한다. 게임 진행, 음원 재생, 대화창 스킨과 일시적인 화면 효과는 포함하지 않는다.

`Assets/Ked.Presentation/Preview`에 ked-animation-core 0.3.0 (0bd1aae011023df000eb039c358ece260b74c489)의 src/Ked.Animation.Core Release netstandard2.1 출력을 고정했다. Unity의 Preview 어셈블리와 독립 빌드가 같은 DLL을 사용한다. `dotnet build src/Ked.Presentation.Preview -c Release`로 Studio용 라이브러리를 만들고 `dotnet test tests/PlayerRuntime -c Release`로 검사한다.

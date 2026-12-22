# ked-presentation-runtime

Yarn 형식의 대본(`.yarn`)을 재생하는 **비주얼 노벨 화면 연출 런타임**입니다.
대사 진행과 캐릭터·배경·화면 효과 등의 연출을 분리하고, 대본의 명령어로 연출을 조합할 수 있도록 구현했습니다.
대본은 런타임이 직접 읽어 굽고 재생합니다 — Yarn Spinner 패키지는 쓰지 않습니다(`docs/PLAN_runtime-owns-script.md`).

## 템플릿에서 사용하는 패키지

[com.ked.presentation](Assets/Ked.Presentation/README.md)의 루트는 `Assets/Ked.Presentation`입니다. 현재 프로젝트는 이 소스와 기존 게임을 함께 실행하는 회귀 검증 환경입니다. 외부 프로젝트에서는 패키지만 참조합니다. [실행 경로와 분리 순서](docs/T02-02.md)를 참고하세요.

## 이 저장소의 범위

> **Yarn 대본을 줄 단위로 연출하고, 지금 재생 중인 단위 하나 안에서 그 연출을 기억하고 되감는다.**

- **여기 있는 것** — 연출 명령 구현과 실행기 연결, 한 줄의 표시, 전진·스킵·롤백·백로그·줄 시크, 재생 단위의 수명,
  연출 기억(저장이 없어도 들고 있는 줄 위치·선택 기록·백로그), 정지 프레임 계산.
- **공통 패키지** — [ked-command-executor](https://github.com/123456789qwaszx/ked-command-executor)는 명령 실행과 수명을, [ked-progression-runtime](https://github.com/123456789qwaszx/ked-progression-runtime)은 챕터 진행과 저장 정책을 담당합니다.
- **저작** — 외부 툴이 만든 Yarn 대본과 챕터 JSON을 재생합니다.
- **무대** — 리그, 개별 연출 명령, 파서, 정지 프레임 계산은 여기서 관리합니다. [ked-stage-runtime](https://github.com/123456789qwaszx/ked-stage-runtime)은 무대의 분리본입니다.

결정의 근거는 [docs/PLAN_playback-unit.md](docs/PLAN_playback-unit.md)(E1–E5)와 [SCOPE-BOUNDARY.md](SCOPE-BOUNDARY.md)에 있습니다.

## 로컬 패키지 설정

Unity를 닫고 이 저장소의 루트에서 아래 명령을 실행합니다. Windows에서는 Git Bash를 사용합니다.

```bash
bash scripts/setup-local-packages.sh
```

이 명령은 빠진 형제 저장소만 복제하고, CI와 같은 커밋에서 각 저장소에 `local/presentation` 브랜치를 만듭니다. 기존 폴더의 브랜치와 작업 파일은 그대로 둡니다. 이전 버전에 `package.json`이 없으면 해당 저장소의 작업을 저장한 뒤 `git fetch origin`, `git switch dev`, `git pull --ff-only origin dev`로 갱신하고 다시 실행하세요.

| 저장소 | Unity가 사용하는 경로 | 수정하는 코드 |
|---|---|---|
| `ked-command-executor` | `../ked-command-executor/Assets/Ked.CommandExecutor` | CommandBase, SequencePlayer, 공통 트윈 |
| `ked-progression-runtime` | `../ked-progression-runtime/Assets/Ked.Progression` | ProgressionDriver, SaveCoordinator |
| `ked-presentation-runtime` | `Assets/Ked.Presentation`, `Assets/Samples` | 개별 연출 명령, SceneRunner, 저장 브리지 |

세 저장소를 같은 상위 폴더에 두고 Unity 6000.3.16f1에서 이 프로젝트만 엽니다. `Packages/manifest.json`의 `file:` 경로는 `Packages` 기준입니다. Unity의 Packages 창에서 수정한 파일은 각 형제 저장소에 바로 저장됩니다. 같은 코드를 Assets에 복사하면 어셈블리와 GUID가 중복됩니다.

### 패키지 변경과 검증

1. 공통 코드를 수정했다면 해당 패키지 저장소에서 테스트하고 커밋을 원격에 올립니다.
2. 이 프로젝트가 사용할 버전을 바꿀 때 [설정 스크립트](scripts/setup-local-packages.sh) 끝의 해당 커밋 SHA를 갱신합니다. 기존 로컬 폴더는 현재 작업 파일을 계속 사용합니다. CI는 스크립트가 지정한 커밋을 새로 받습니다.
3. 아래 네 검증을 실행하고 이 저장소의 변경을 커밋합니다. 패키지 저장소에서만 푸시하면 이 저장소의 Actions는 실행되지 않습니다.

```bash
dotnet test tests/PlayerRuntime -c Release
dotnet test tests/ProgressionCore -c Release
dotnet run --project tests/ProgressionHost -c Release
dotnet run --project tests/SaveLifecycle -c Release
```

Unity Test Runner에서는 두 패키지의 EditMode 테스트와 Progression의 PlayMode 테스트를 확인할 수 있습니다. 실제 샘플 씬에서 명령 스킵, 되감기, 장면 전환과 저장 후 이어하기도 확인합니다.

## 사용법

`Assets/Samples/Scenes/PresentationSample.unity`를 열고 재생한다. 재생은 언제나 **챕터 → 장면 → 에피소드**다.

재생할 것은 **스토리 폴더**가 정한다 — 하이어라키 `[VNAppBootstrap]`(`SampleBootstrap`)의 **Story Folder**(기본 `Assets/Dialogue/Story`)에 든
`*.progression.json`이 모두 챕터 카드로 서고, 타이틀의 **[처음부터]**가 그 카드 화면을 연다. [ked-story-director](https://github.com/123456789qwaszx/ked-story-director)가 낸
`exported/`(챕터 JSON과 Yarn)를 그 폴더에 넣으면 된다 — 연출을 Story Tools로 붙이면 Yarn은 Story Tools가 넣는다([아래](#툴로-만든-것을-유니티에서-보기)). 이 저장소에는 대본이 들어 있지 않다 — 폴더가 비어 있으면 시작할 때 알리고 아무것도 세우지 않는다.

장면 경계마다 확정해 저장하고, 슬롯 저장·불러오기와 백로그 줄에서 갈라지기가 있다.

| 키 | 동작 |
|---|---|
| `Space` | 다음 대사 |
| `좌/우 Ctrl` (누르는 동안) | 빨리 넘기기 |
| `R` | 한 줄 되감기 |
| `T` | 지금 줄 다시 — 이 줄을 처음부터 다시 본다 |
| `A` | 자동 진행 토글 |
| `S` | 빠르게 토글 |
| `D` | 느리게 — 누를 때마다 보통 → 0.5 → 0.25 → 보통 |
| `F1` | 화면 지점 덧그림 — `place`에 적는 값의 격자(Shift+F1 이름 있는 지점). 개발용 — 에디터에서만 |
| `F2` | 인물 표지 — 초점 · 슬롯의 자리 · 마우스 자리에 초점을 두는 `place` 값. 개발용 — 에디터에서만 |
| `F3` | 화면의 알림(오류)을 닫는다 |

## 툴로 만든 것을 유니티에서 보기

작가 · 연출가 · 애니메이터의 툴 셋([ked-story-director](https://github.com/123456789qwaszx/ked-story-director) ·
[ked-story-tools](https://github.com/123456789qwaszx/ked-story-tools) · [ked-motion-tool-characterRig](https://github.com/123456789qwaszx/ked-motion-tool-characterRig))은
저장할 때마다 이 프로젝트의 파일을 다시 쓴다 — 연출가와 애니메이터도 이 씬을 열어 결과를 본다. 툴은
[ked-launcher](https://github.com/123456789qwaszx/ked-launcher)로 받고, 툴 쪽에서 처음 한 번 잇는 법은 그 안내서
([GUIDE.md](https://github.com/123456789qwaszx/ked-launcher/blob/main/docs/GUIDE.md))에 있다. 여기는 유니티 쪽이다.

| 툴 | 쓰는 것 | 이 프로젝트의 자리 |
|---|---|---|
| Story Director | 챕터 JSON(`*.progression.json`) | `Assets/Dialogue/Story/<이야기>/` — 설정의 「내보내기」에서 진행 JSON의 복제할 폴더로 고른다 |
| Story Tools | 게임용 대본(`.yarn` — 작가의 대사와 연출을 합친 것) | 같은 폴더 — 「이야기 잇기…」의 게임 폴더로 고른다 |
| Character Rig | `motions.json` · `emojis.json` | `Assets/` 안(보통 `Assets/Dialogue/`) — 「게임 파일 자리…」에서 고르고, 아래의 칸에 꽂는다 |

`[VNAppBootstrap]`(`SampleBootstrap`)의 칸:

| 칸 | 넣을 것 |
|---|---|
| 스토리 › **Story Folder** | 기본 `Assets/Dialogue/Story` 그대로. 하위 폴더까지 훑으므로 이야기마다 폴더를 둔다. 바꾸더라도 `Assets/Dialogue` 안에 둔다 — 대본(`.yarn`)은 `Assets/Dialogue`(하위 폴더 포함)에서만 찾는다 |
| 작가 자산 › **Motions Json** | Character Rig가 쓰는 모션 파일. 비우면 에디터에서만 `Assets/Dialogue/motions.json`을 시작할 때 한 번 읽는다 — **재생 중에 다시 읽는 것은 꽂은 파일뿐이다** |
| 작가 자산 › **More Motions Json** | 모션 파일이 여럿일 때 더한다. 같은 이름이 두 파일에 있으면 콘솔에 오류를 남기고 앞의 것을 쓴다 |
| 작가 자산 › **Emojis Json** | Character Rig가 쓰는 이모지 파일. 비우면 Motions Json과 같은 식으로 `Assets/Dialogue/emojis.json`을 한 번 읽는다 |
| 작가 자산 › **Replay Line When Author Assets Change** | 켜 둔다(기본) — 파일이 바뀌면 지금 줄을 다시 튼다. 끄면 다시 읽기만 하고 `T` · `R`로 직접 다시 본다 |

칸을 고쳤으면 씬을 저장한다. 이모지의 그림은 `Resources/Emojis/<키>`에서 찾는다 — 키는 Character Rig에서 고른 PNG의 이름(확장자 없이)이다.
그 PNG를 `Resources/Emojis/` 폴더(예: `Assets/Samples/Content/Resources/Emojis/`)에 넣고 Texture Type을 **Sprite (2D and UI)** 로 둔다.

재생하는 동안(에디터):

- 툴에서 저장하면 0.5초 안에 그 파일을 다시 들이고 **지금 줄을 처음부터 다시 튼다**(`T`와 같은 일). 툴을 만지는 동안 유니티 창이 뒤에 있어도
  재생은 돈다(프로젝트 설정의 Run In Background가 켜져 있다).
- 다시 읽는 것은 재생을 시작할 때 있던 대본 파일과 꽂은 모션 · 이모지 파일이다. 새 장면 · 챕터 파일이 생겼거나 챕터 JSON이 바뀌었으면 재생을
  멈췄다 다시 켠다(시작할 때 폴더를 훑는다).
- 읽지 못한 파일(툴이 쓰는 도중 · 잘못된 꼴)은 콘솔에 까닭을 남기고 옛것을 그대로 쓴다 — 파일이 다시 바뀌면 다시 읽는다.
- 게임용 대본(`.yarn`)은 손으로 고치지 않는다 — 대사는 Story Director에서, 연출은 Story Tools에서 고친다. 손으로 고치면 Story Tools가 알리고
  합치기를 멈춘다(「덮어쓰기」로 다시 합치면 손으로 고친 것은 사라진다).
- 오류 · 예외는 콘솔과 함께 게임 화면의 왼쪽 위에도 뜬다(`F3`으로 닫는다). 화면에 띄우지 않으려면 `[VNAppBootstrap]`의
  **Show Problems On Screen**을 끈다.

## 플레이어 — 유니티 바깥의 프로젝트 폴더를 튼다

이 프로젝트를 빌드한 실행 파일(**플레이어**)은 유니티 에셋 대신 **프로젝트 폴더**의 `game/`을 디스크에서 읽을 수 있다 —
툴만 깐 사람도 자기가 만든 것을 본다. 계획과 약속은 [docs/PLAN_player.md](docs/PLAN_player.md)(§5), 시험용 폴더는
[sample-project/](sample-project/README.md)다. 대본과 진행은 `game/`에서, 그림과 소리는 `assets/`에서 읽는다.

```
KedPlayer.exe --project <프로젝트 폴더> [--line <줄 ID>] [--story <이야기>]
KedPlayer.exe --project <프로젝트 폴더> --preview-line line:db01_023
```

| | |
|---|---|
| 읽는 것 | `<프로젝트>/game/` 아래의 `*.progression.json` · `*.yarn` · `motions.json` + `*.motions.json` · `emojis.json` |
| 다시 읽기 | 0.5초마다 다시 훑는다 — 바뀐 것을 다시 읽고 지금 줄을 다시 튼다. 새 파일 · 없어진 파일 · 바뀐 진행 JSON도 따라온다 |
| 알림 | 오류는 화면에 뜨고(`F3`으로 닫는다), `<프로젝트>/player.log`에 정보 · 경고 · 오류가 모두 남는다 |
| 줄 미리 보기 | `--preview-line` 또는 `player-request.json`의 `{ "previewLine": "line:db01_023" }`로 앞 앵커부터 재생한다. 이어하기와 슬롯을 보존한다. [지원 범위와 시크 계획](docs/PLAN_playback-preview.md) |
| 줄의 정지 화면 | 줄 미리 보기에 `--at-us 400000` 또는 `"atUs": 400000`을 더하면 첫 앵커에서 0.4초 시점의 화면을 소리 없이 확인한다. 같은 줄은 가능한 경우 시작 상태를 재사용한다. [견본과 지원 명령](docs/PLAN_playback-preview.md#한-줄의-특정-시각에서-멈추기) |
| 줄의 실행 시각 기록 | 줄 미리 보기에 `--trace-line` 또는 `"trace": true`를 더하면 `player-trace.json`에 앵커·명령·글자·줄 준비 시각을 남긴다. [PowerShell에서 확인하기](docs/PLAN_playback-preview.md#한-줄의-실제-실행-시각을-확인하는-법) |
| 줄로 가기 | 새 회차를 시작하고 이어하기를 바꾼다. 켤 때는 `--line` · `--story`, 켜진 뒤에는 `<프로젝트>/player-request.json`에 `{ "line": "<줄 ID>" }`를 쓴다 |
| 켜져 있음 | 프로젝트 폴더를 읽는 동안 `<프로젝트>/player.lock`을 쥔다 — 같은 프로젝트로는 하나만 뜬다(에디터의 재생도 센다). 툴은 그 파일이 쓰기로 열리는지로 안다 |
| 자리 | 켜질 때마다 실행 파일의 경로를 `%LOCALAPPDATA%\Ked\programs\player.txt`에 적는다 — 툴이 읽어 플레이어를 켠다 |

- **유니티 에디터의 재생도 같은 길로 읽는다** — `[VNAppBootstrap]`의 **Project Folder** 칸에 폴더를 적는다(예: `sample-project`).
  칸을 비우면 위의 절에 적은 대로 `Assets/Dialogue`를 읽는다. 빌드한 플레이어는 이 칸을 보지 않는다.
- 세이브와 설정은 PC에 남는다 — 세이브는 `%USERPROFILE%\AppData\LocalLow\Ked\KedPlayer\`(에디터의 재생도 같은 곳), 설정은 레지스트리 `HKCU\Software\Ked\KedPlayer`.
- `--project` 없이 켜면 실행 파일 곁의 견본 프로젝트(`sample-project/` — 릴리스의 묶음에 함께 든다)를 튼다. 곁에 견본이 없으면 "프로젝트를 주지 않았다"고 알리고 서지 않는다. 플레이어는 유니티 에셋의 이야기를 읽지 않는다 — 프로젝트 폴더만 읽는다.
- **릴리스의 묶음**은 메뉴 `Ked/Player/릴리스 묶음 만들기`가 낸다 — 빌드 → 견본 프로젝트를 곁에 → zip → `release.json`(`Builds/Player/`). 판 번호는 Player Settings의 Version이다. **깨끗한 사본에서 짓는다** — `Resources` 폴더의 것은 모두 빌드에 들어가므로, Assets에 Git에 없는 파일이 있으면 메뉴가 알리고 멈춘다. 차례는 [`docs/PLAN_player.md`](docs/PLAN_player.md) §5.4.
- PowerShell에서는 `.\KedPlayer.exe --project "<절대 경로>"`로 켠다.

## 둘러볼 곳

### 1. 실행 예제

`Assets/Samples/Scenes/PresentationSample.unity`

프로젝트의 전체 동작을 확인할 수 있는 유일한 씬입니다.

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
* `Assets/Samples/Scripts/ProgressionHost/` — 진행 코어를 연출에 꽂는 얇은 어댑터. Scene 실행 순서, 로딩, 저장 브리지

챕터 JSON을 실어 불변식을 검사하고, 대사 재생 뒤 한 번 판정해 선택지를 띄우고
스탯 반영과 이동을 장면 경계에서 한 번에 커밋하는 루프는
[ProgressionDriver.cs](https://github.com/123456789qwaszx/ked-progression-runtime/blob/main/Assets/Ked.Progression/Runtime/Core/ProgressionDriver.cs)와
[SceneRunner.cs](Assets/Samples/Scripts/ProgressionHost/SceneRunner.cs)에 있습니다.

`ProgressionDriver`는 `ISceneRunner`를 통해 게임의 `SceneRunner`를 실행합니다. SceneRunner는
재생·선택·저장처럼 비동기 또는 실패를 재현해야 하는 경계만 계약으로 두고, 고정된 게임 상태와
서비스는 구체 타입으로 사용합니다. 코어는 유니티 없이 돕니다 —
`dotnet test tests/ProgressionCore/ProgressionCore.csproj`.
SceneRunner의 실행 순서와 리플레이·롤백·로드·정지 규칙도 유니티 없이 검증합니다 —
`dotnet run --project tests/ProgressionHost/ProgressionHost.csproj`.

저장도 같은 경계로 나뉩니다. 챕터·장면·경로·스탯과 슬롯·갈라지기는 패키지의 `Ked.Progression.Save`가,
줄 위치·백로그는 저장이 없어도 연출이 늘 들고 있는 기억이고, 진행 저장에는 문자열 한 칸(`HostState`)으로 실립니다 —
[PlaybackMemory.cs](Assets/Ked.Presentation/Playback/Memory/PlaybackMemory.cs)가 꺼내고 되돌립니다.
`dotnet run --project tests/SaveLifecycle/SaveLifecycle.csproj`.

## 개발 환경

* Unity `6000.3.16f1`

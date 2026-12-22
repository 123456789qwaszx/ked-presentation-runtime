# KED Novel UI

Classic과 Cycle에서 사용할 수 있는 공통 화면 소스다. `Ked.Samples.UI`와 `Ked.Samples.UI.Editor`의 이름 및 스크립트 GUID를 그대로 유지한다. 화면 부품은 게임 진행이나 저장을 호출하지 않는다. 별도의 Ked.NovelUI.Playback 어셈블리가 재생과 저장 기능을 연결한다.

## 설치

Unity 6000.3 프로젝트와 네 저장소를 같은 부모 폴더에 둔다. 게임의 `Packages/manifest.json`에서 다음 의존성을 지정한다. Classic은 `bash scripts/setup-local-packages.sh`가 의존 저장소를 준비한다.

```json
{
  "dependencies": {
    "com.ked.command-executor": "file:../../ked-command-executor/Assets/Ked.CommandExecutor",
    "com.ked.progression": "file:../../ked-progression-runtime/Assets/Ked.Progression",
    "com.ked.presentation": "file:../../ked-presentation-runtime/Assets/Ked.Presentation",
    "com.ked.ui-presentation-flow": "file:../../UIPresentationFlow/Assets/UIPresentationFlow",
    "com.ked.novel-ui": "file:../../ked-presentation-runtime/Assets/Ked.NovelUI"
  }
}
```

## 화면 제작

| 위치 | 관리 대상 |
|---|---|
| 패키지의 `Screens/<묶음>/Scripts`, `Editor`, `Sprites` | 화면 컴포넌트, 제작 명세, 그림 |
| 패키지의 `Common`, `Art`, `asset-manifest.json` | 공용 부품, 제작 도구, TTF와 OFL, 스프라이트와 규격 |
| 게임의 `Assets/KedUI/Screens/<묶음>` | 생성된 Prefabs와 편집 가능한 Presentation |
| 게임의 `Assets/KedUI/Common/Fonts` | 해당 게임이 생성하고 사용하는 SDF와 글꼴 묶음 |

앱의 에디터 빌더가 화면 목록과 캔버스를 구성한다. `KedUIUnits.Rules`로 프리팹과 Presentation 경로를 정하고, `KedUIFonts.Ensure`로 게임 글꼴을 준비한다. TMP 기본 리소스와 SDF 셰이더는 게임에서 준비한다. 공통 이미지의 임포트 설정은 원본 프로젝트에서 관리한다.

## 재생 화면 연결

`Ked.Samples.UI`는 게임 진행과 재생을 참조하지 않는다. 별도 어셈블리 `Ked.NovelUI.Playback`이 화면 부품을 `Ked.Presentation.Playback`과 `Ked.Progression`의 계약으로 변환한다. asmdef를 사용하는 템플릿은 위 어셈블리들과 `UIPresentationFlow.Runtime`을 참조한다.

```csharp
// using Ked.Samples.UI;
// 등록된 PlayScreen과 게임의 선택지 프리팹으로 한 번만 만든다.
var adapters = new PlayScreenAdapters(playScreen, optionItemPrefab);
adapters.Bind(bindings, presentationView, surfaceLayoutDb);
var presentation = PresentationAssembler.Assemble(bindings);
var options = adapters.Options;
```

- 템플릿이 화면 전환을 담당할 `IPresentationView`와 대사창 배치 DB를 제공한다. 기존의 무대, 입력, 대본과 화자 정책을 그대로 사용한다.
- 일반 대사창, 누적형 대사창, 메신저는 연출 런타임이 호출한다. Stack 또는 Messenger 전용 패널이 없으면 기본 대사창을 사용한다.
- 메신저는 게임이 지정한 그림 조회 함수를 우선한다. 기본 경로는 `Resources/Messenger/Avatars`와 `Resources/Messenger/Images`다. 초상 셰이더 `Resources/KedUI/PortraitCapture`는 패키지에 포함된다.
- `adapters.Options`는 대화 선택지를 위한 `IChapterOptionsView`다. 템플릿이 `presentation.Runtime.Unit`과 함께 SceneRunner 또는 CycleSession에 전달한다. 일정 선택이나 게임의 다음 화면은 템플릿에서 관리한다.
- 선택지 프리팹은 게임에서 `OptionItemSpec.Build(kit)`로 만든다. 기존 프리팹의 CustomOptionItem 스크립트 GUID를 유지한다.

## 재생 조작

화면 등록과 런타임 조립 후 `PlayScreenControls`를 한 번 만든다. 조립한 런타임과 같은 재생 상태, 입력 폴러를 사용한다. 롤백 대상이 있을 때만 `Runtime.Host`에 현재 재생 단위의 재실행을 요청한다.

```csharp
var controls = new PlayScreenControls(ui, presentation.Runtime, presentation.State,
    inputPoller, new[] { 2f, 4f, 8f })
{
    ChapterLabel = CurrentLabel,
    IsTransitioning = () => exiting,
    SaveSpeed = StoreSpeed
};
```

- 템플릿은 필요한 콜백만 제공한다. 표시는 진입 시와 대사 출력 시 갱신된다. 배속은 설정 화면과 같은 후보를 전달하며 마지막 배속에서 끌 때는 설정을 유지한다.
- Root 전환 전에 새로 진입하는지 기록하고 표시 직후 `Present(entering)`을 호출한다. 같은 화면을 다시 표시할 때는 `false`로 HUD 상태를 유지한다. 화면을 닫을 때 `Unbind()`, UI 호스트를 파괴할 때 `Dispose()`를 호출한다.
- 매 프레임 `RefreshModes()`로 키보드 조작도 반영한다. 메뉴와 백로그 버튼, Esc 처리와 저장·화면 전환은 템플릿이 담당한다.
- 폴러는 UI가 입력을 가진 다음 프레임까지 차단한다. 외부 미리 보기의 즉시 시크 여부는 현재 상태인 `UiOwnsInput`으로 판단한다.

## 환경설정 화면을 선택하는 방법

기본 설정 패널은 음량·대사·재생·화면 중 한 개 이상을 사용한다. 게임 빌더에서 원하는 Page 프리팹만 만들어 `SettingsSpec.Build(kit, pages)`에 넘긴다. 포함한 탭은 기본 순서대로 배치되고 나머지는 Refs를 유지한 채 숨겨진다. 게임은 `SettingsPanel.IsTabVisible(tab)`으로 열 수 있는 탭을 확인한다. 탭 구성이나 화면 형식이 크게 다른 프로젝트는 자체 패널과 Page를 등록해도 된다.

- `SettingsSpec.AudioPage(kit)`은 공통 음량 조작만 만든다. 개별 음성 행이 필요하면 두 번째 인자에 템플릿이 준비한 `(string Id, string Name, Sprite Face)` 목록을 넘긴다. 기본 레이아웃은 최대 3명이며 Face는 생략할 수 있다. 그림은 게임의 해당 화면 묶음 또는 공용 에셋 폴더에 둔다. 기록 카드와 값을 공유하려면 같은 ID를 쓴다.
- 설정값의 저장, 초기화와 엔진 적용은 게임 코드가 담당한다. 재생 버튼은 게임이 넘긴 배속 목록과 선택적 `SaveSpeed` 콜백만 사용한다. 재생 설정 페이지를 제외해도 퀵메뉴는 그대로 동작한다.
- 빌드 후 `KedUIValidate.Run(problems, viewTypes)`에 게임의 화면 타입 목록을 넘기면 채택한 기본 화면의 프리팹과 Presentation 누락을 검사한다. 메뉴의 단독 검사는 생성된 프리팹을 기준으로 한다. 묶음 참조와 위젯 검사는 기존처럼 출력 폴더 전체에 적용한다.

## 시스템 메뉴와 확인·안내창

템플릿이 `SystemMenuPanel.Model`로 각 버튼의 표시 여부(`ShowSave`, `ShowLoad` 등)와 활성 상태(`CanSave`, `CanLoad` 등)를 정하고 이벤트에 동작을 연결한다. 기존 `HasSaveSlots`는 저장과 불러오기를 함께 설정한다. 버튼을 숨겨도 런타임 기능이나 편집기 접근은 바뀌지 않는다.

`Ked.Samples.UI`의 `ModalControls`는 UIManager당 한 번 생성한다. 확인창을 닫고 포커스를 복원한 뒤 수락한 경우에만 호출자가 전달한 작업을 실행한다. 같은 종류의 창을 다시 열면 기존 요청을 교체한다.

```csharp
var modals = new ModalControls(ui, presentationOf, onOtherClosed: Unbind);
modals.Confirm(ConfirmPanel.Question.Overwrite, () => SaveIntoSlot(slotId), slotNumber);
```

- 템플릿에서 저장 성공을 확인한 뒤 `modals.Notice(NoticePanel.Message.Saved, slotNumber)`를 호출한다.
- Esc 입력 시 `modals.TryCancel()`이 true이면 그 프레임의 취소 처리를 끝낸다.
- UIPF의 `PushPanel`, `PopPanel`, `PopAllPanels`에 `afterClosed: modals.OnPanelClosed`를 전달한다. 모달은 구독과 대기 중인 수락 동작을 해제하고 나머지 패널은 템플릿의 정리 함수를 호출한다. UI 호스트가 종료될 때 `modals.Dispose()`를 호출한다.

## 백로그와 이동

`Ked.NovelUI.Playback`의 `BacklogControls`에 재생 런타임, 대본 조회기, 패널 전체 닫기 함수를 전달한다. 줄 ID로 화자를 찾고 회차 내 순번으로 같은 줄의 여러 등장을 구분한다. 대본을 찾지 못해도 백로그에 저장된 본문은 표시한다.

```csharp
var backlog = new BacklogControls(runtime, scriptLines, CloseAllPanels, BacklogJumpScope.CurrentScene);
```

- 백로그를 열 때 `backlog.Present(panel, ClosePanel)`, 닫을 때 `Unbind()`, 매 프레임 `RefreshVoice()`, 호스트 종료 시 `Dispose()`를 호출한다. 패널을 닫아도 재생 중인 음성은 이어진다.
- 플레이어의 이동 버튼은 `None`이면 전부 숨기고 기본값 `CurrentScene`이면 현재 장면에서 되돌릴 수 있는 줄에 표시한다. `All`은 템플릿이 `CanJumpToPast`와 `RequestPastJump`를 모두 제공한 경우에만 이전 장면까지 확장한다. 이전 장면을 복원할 때의 확인창, 안내 문구(`PastJumpHint`), 저장과 게임 상태 복구는 템플릿이 맡는다.
- 편집기는 패널이 닫힌 상태에서도 `await backlog.TryJumpInCurrentSceneAsync(entry)`로 현재 장면의 기록으로 이동할 수 있다. 플레이어 표시 범위와 무관하며 재생이 멈췄거나 시간 미리 보기·시크 중이면 요청을 거부한다. 과거 장면으로 전환하거나 새 회차를 만들지 않는다.

## 저장과 불러오기

`SaveSlotControls`는 `ISaveSlots`와 `ModalControls`, 전환 시 실행할 동작을 받는다. 저장 화면은 `Present(page, save: true)`, 불러오기 화면은 `Present(page, save: false)`로 연다. 페이지의 `afterClosed`에 `Unbind()`를 연결하고 앱 종료 시 `Dispose()`를 호출한다. 화면을 직접 설계하는 경우에는 `ISaveSlots`만 연결해도 된다.

슬롯 한 쪽은 여섯 칸이다. 저장 탭은 새로 저장할 칸을 우선 선택한다. 불러오기 탭은 읽을 수 있는 슬롯만 선택할 수 있다. 메뉴와 탭의 노출, 저장 가능 조건과 회차 전환 후 어느 화면을 열지는 게임이 결정한다.

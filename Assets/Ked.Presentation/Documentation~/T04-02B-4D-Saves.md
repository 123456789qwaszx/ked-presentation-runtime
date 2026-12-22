# T04-02B-4D · 저장과 복원

## 1. 변경 전 Classic 실행 경로

조사 기준은 Classic `3d66ef9`, Presentation `ce5f47c`, Progression `6157c86`이다. 아래의 파일명은 각 저장소에서 검색할 수 있다.

| 시점 | 호출 순서와 결과 |
|---|---|
| 게임 준비 | `SampleBootstrap.InstallProgression`에서 `CreateSaveServices`가 같은 폴더와 콘텐츠 버전을 사용하는 저장소, 회차, 슬롯, 분기 서비스를 만든다. `SceneRunner`에 `ProgressionSaveBridge`를 전달하고 `InstallProgressionSaves`가 줄 표시 이벤트를 구독한다. |
| 장면 진입 | `SceneRunner.EnterSceneAsync`에서 `PlaybackUnit.OpenAsync`가 이전 재생을 정리하고 장면 경계를 정한다. 브리지가 `SaveCoordinator.EnterScene`에 장면 루트, 진입 당시 Stat과 다음 줄 순번을 전달한다. 첫 장면에서 회차 파일을 만들고 활성 회차를 지정한다. |
| 이어하기 기록 | `LineDisplayed`가 `ActiveResumeSaveFlow.Update`를 부른다. `PlaybackMemory.TryCaptureResumePoint`가 마지막 롤백 지점의 대사 ID와 같은 장면 내 등장 순번을 읽는다. `UpdateResumePoint`는 진입 당시 Stat과 현재 선택 경로를 포함해 활성 회차의 `PendingLoad`를 갱신한다. 미리보기와 시크 중에는 기록하지 않는다. |
| 수동 저장 | `KedUIFlow.Record`에서 저장 탭을 열고 카드를 선택한 뒤 확인한다. `ManualSaveFlow`가 줄 좌표와 미리보기 문구를 얻고 `SaveCoordinator.Capture`와 `PendingPath`를 `SaveSlotService.Create/Overwrite`에 넘긴다. 저장소는 새 본문을 먼저 기록하고 목록의 참조를 교체한다. 기존 슬롯 ID와 라벨은 유지한다. |
| 장면 확정 | `SceneRunner.CommitScene`에서 `SaveCoordinator.CommitScene`이 장면 진입점, 확정한 경로, 줄 순번 범위, 종료 Stat과 백로그를 기록하고 일시적인 재생 계획을 비운다. 마지막 장면도 디스크 확정 성공 뒤에만 챕터 종료를 알린다. |
| 타이틀 이어하기 | `HasProgressionResumePoint`는 조회만 한다. 클릭하면 `ProgressionLauncher.Resume`이 `LoadActiveResumePoint`로 활성 회차에 연결한다. Classic은 완료 챕터, 사라진 루트, 손상된 연출 기억에 기존 새 게임 처리 규칙을 사용한다. |
| 수동 불러오기 | `ManualSaveFlow.LoadAsync`가 슬롯을 읽는다. `TransitionAndResumeAsync`가 기존 드라이버를 멈추고 `ForkFromSaveSlot`이 새 회차를 생성하고 활성화한다. 원본 슬롯과 원래 회차 파일을 유지한다. 이어서 활성 회차를 열어 복원한다. |
| 실제 화면 복원 | `LaunchResume`이 `ChapterState.Restore`로 진입 Stat을 복구한다. 백로그를 복구하고 목표 줄을 예약한 뒤 `ProgressionDriver.Start`에 경로를 전달한다. `PlaybackUnit.OpenAsync`는 예약을 한 번만 소비한다. `SceneRunner`가 경로를 따라 선택을 재현하고 줄 시크가 목표 등장 순번에 멈춘다. 전환 요청 완료와 목표 대사 도착은 서로 다른 시점이다. |
| 백로그 이동 | 현재 장면은 롤백 기록을 사용한다. 이전 장면은 사용자 확인 뒤 `PlaybackMemory.ReadPastUnit`으로 물려받을 기록과 목표 위치를 계산하고 `ForkFromScene`으로 새 회차를 만든다. 기록이 잘려 등장 순번을 계산할 수 없으면 장면 루트로 복귀한다. |
| 편집기 | `StartPreviewAsync`의 세워 보기와 `StartAtAsync(previewLine: true)`는 활성 회차를 보존한다. 같은 줄 시간 이동은 `TrySeekPreview`를 사용한다. 일반 `StartAtAsync`는 새 회차를 연다. 플레이어 버튼 노출 조건은 이 경로에 적용하지 않는다. |

## 2. 공통화 계획과 구현 위치

| 단계 | 결과 |
|---|---|
| 4D-1 | 활성 회차, 수동 슬롯, 과거 분기, 편집기 요청의 차이를 위와 같이 추적했다. |
| 4D-2 | `각 템플릿의 Screens/Record/Playback`의 `SaveSlotsState`와 `SaveSlotControls`가 목록 정렬, 페이지, 빈 칸, 확인창, 실패 안내와 중복 입력 방지를 담당한다. Classic이 기록 탭, 팁과 인물 페이지, 화면 닫기 및 빨리 넘기기 중지를 정한다. |
| 4D-3 | `Ked.Presentation.ProgressionHost`가 장면 저장, 줄마다 이어하기 갱신, 슬롯 조작, 과거 분기 및 복원 경로 변환을 맡는다. 슬롯을 읽을 때 콘텐츠 버전, 장면 루트, 연출 및 추가 상태를 먼저 확인한다. 확인창 수락 후 다시 검증한다. |
| 4D-4 | 선택적 `IGameSaveState`가 게임 상태를 제공한다. Cycle이 일정표와 보상 규칙을 사용해 이를 구현했다. Classic에는 구현이 필요 없다. |
| 4D-5 | Classic의 저장 파일 왕복, 시크와 미리보기, 손상된 본문, 슬롯 UI, Cycle의 중간 저장과 결과 확정 직후 재개를 검사한다. |

## 3. 호스트가 구현할 부분

- `IProgressionSaveHost`는 실행 여부, 미리보기 여부, 현재 선택 경로, 열 수 있는 장면과 회차 전환을 제공한다. 정지한 뒤 전달받은 작업을 한 번 실행하고 변경된 회차를 읽는다. Classic은 챕터로 복귀하고 Cycle은 진행 중인 이벤트 또는 다음 일정으로 복귀한다.
- 템플릿이 저장 경로와 콘텐츠 버전을 고른다. 서로 다른 게임이 같은 활성 회차를 공유하지 않도록 별도 저장 경로를 사용한다. `ManualSaveFlow.AllowManualSave`는 수동 저장만 제한한다. UI 버튼을 숨길 때는 탭과 메뉴에서 표시 조건을 정한다.
- `ProgressionSaveBridge`에 추가 상태가 없으면 기존 백로그와 줄 좌표 문자열이 그대로 유지된다. 회차 형식 4와 슬롯 형식 2는 바뀌지 않았다. `Ked.Progression.Save`는 내부 문자열을 해석하지 않는다.

| 저장 위치 | Classic | 추가 상태를 쓰는 템플릿 |
|---|---|---|
| 회차와 슬롯의 `HostState` | 마지막 확정 장면까지의 백로그 | 백로그와 마지막 장면 확정 후의 게임 상태 |
| `PendingLoad.HostState` 또는 슬롯의 `LoadPlan.HostState` | 대사 ID와 등장 순번 | 줄 좌표와 그 줄의 게임 상태. 복원 시 이 상태가 우선한다. |
| `SceneRecord.HostState` | 빈 문자열 | 과거 분기에 필요한 장면 진입 당시의 게임 상태 |

`CaptureAfterCommit`은 실제 상태를 변경하지 않고 확정 이후의 값을 계산한다. Cycle은 복사본에 동일한 일정 규칙을 적용하고 디스크에 먼저 기록한다. 실행 중인 게임은 드라이버 종료 뒤 `Poll`에서 결과를 한 번 소비한다. 이미 완료된 챕터를 다시 읽으면 다음 일정으로 복귀하므로 보상을 중복 지급하지 않는다.

`PrepareRestore`는 상태를 검사하고 적용할 동작을 반환한다. 목록에서 읽을 수 있는지 확인할 때 적용 동작은 호출되지 않는다. 실제 복원에서는 두 상태를 모두 읽은 뒤 적용한다. 저장 후 대본 변경으로 선택 경로나 목표 대사가 사라지는 경우까지 사전 검증하지는 않는다. 그런 변경은 콘텐츠 버전으로 구분한다.

## 4. 검증 범위

- Classic의 `tests/PlayerRuntime`과 `tests/SaveLifecycle`은 각각 UI 대역, 실제 로컬 파일과 재생 대역을 사용한다. Cycle의 `tests/CycleSmoke`는 실제 진행 드라이버와 로컬 파일을 사용하고 무대와 선택 입력을 대체한다.
- Unity에서는 새 슬롯, 덮어쓰기, 타이틀 이어하기와 수동 불러오기, 다른 장면 분기, 줄 미리보기 후 기존 저장 유지 순으로 확인한다. 두 템플릿과 패키지의 체크아웃을 함께 맞춘 뒤 연다.
- Cycle의 일정 화면과 Unity 플레이어 연결은 별도 작업이다. 파일 기록 중 OS 강제 종료나 장치 오류를 재현하는 시험은 포함하지 않는다.

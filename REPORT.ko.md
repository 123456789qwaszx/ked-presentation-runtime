# L08 저장소별 완료 보고

- 저장소는 `ked-presentation-runtime`, 브랜치는 `dev`, 기준 커밋은 `95bca152f5563edda35d7e0ba6ef32261fb8b383`이다. 공통 자료는 2026-12-25 L08-4A~D 규격 1.0을 사용했다.
- 공통 런타임의 단일 작품 실행과 패키지 경로를 전환했다. 두 실물 템플릿은 구형 재생 경로가 남아 있어 통합 검증 전이다.
- 런타임과 테스트는 `e4389b78`에 커밋했다. 패키징과 인계 문서는 이 보고서를 추가한 `feat(packaging): verify L08 template materials in temporary projects` 커밋에 포함했다. 버전 변경과 릴리스는 하지 않았다.

## 변경 파일

- `Assets/Ked.Presentation/Playback/Studio/`의 TemplateLaunch.cs, ScriptIndex.cs 및 .meta, StudioConnection.cs, StudioDisplay.cs, LivePreviewServer.cs와 `Playback/Stand/PlayerRequestFile.cs`에서 작품과 목차, 요청과 기능, 저장 경로, 배포 통신 차단을 담당한다. Yarn은 기존 EpisodeScriptReader와 ScriptBook으로 읽는다.
- `Assets/Ked.Presentation/Tests/EditMode/StandRequestTests.cs`와 `tests/PlayerRuntime/`의 PlayerRuntime.csproj, L08Tests.cs, PlayerTests.cs, LinePlaybackTraceTests.cs, LineTimePreviewTests.cs를 갱신했다.
- `scripts/template_bundle.py`, `scripts/tests/test_template_bundle.py`, [빌드 및 API 안내](scripts/TEMPLATE-BUILD.md), 이 보고서를 작성했다.
- 선택 명세, targetId, Story 선택·복사 폴백, 개별 템플릿 인수, 직접 줄 이동과 trace 실행 별칭, Story 화면 필드, /1 실행 모드를 제거했다. 구형 경로와 인수를 git grep으로 검색했다. scripts/template_bundle.py에 남은 구형 이름은 반입 금지 목록이다. docs/PLAN_player.md, docs/T02-02.md, docs/releases/v0.1.0.md는 과거 설계·릴리스 기록이다. 테스트의 구형 입력은 거부 확인용이다.

## 검증

Windows 11, PowerShell 7.6.9, .NET SDK 10.0.302와 net8.0, Python 3.12.14, Unity 6000.3.16f1에서 확인했다. 명령은 이 저장소 루트 기준이다.

| 검증 항목 | 입력·명령 및 환경 | 기대 결과 | 실제 결과와 증거 | 판정 |
|---|---|---|---|---|
| 공통 자료 검사 | `pwsh -NoProfile -File ../ked-launcher/docs/L08/Test-L08.ps1` | 스키마와 4개 견본 정상 | PASS L08-4C, 종료 0 | 통과 |
| 기존 빌드와 회귀 테스트 | `dotnet test tests/PlayerRuntime -c Release --no-restore` | 런타임 및 새 계약 정상 | 659/659, 건너뜀 0 | 통과 |
| 진행 회귀 | `dotnet test tests/ProgressionCore`, `dotnet run --project tests/ProgressionHost` | 코어와 호스트 정상 | 각각 28/28, 29/29 | 통과 |
| Unity 편집 모드 | `Unity.exe -batchmode -nographics -projectPath <저장소> -runTests -testPlatform EditMode -testResults <xml> -logFile <log>` | 컴파일과 테스트 성공 | 샌드박스 라이선스 초기화 실패 후 일반 환경에서 재실행, 최종 1,031/1,031, 종료 0 | 통과 |
| 담당 저장소의 새 계약 테스트 | L08Tests 13건에 포함된 cli.json 17건과 display.json 9건 | 실제 실행 파서와 일회성 응답 대조 결과 일치 | 17/17, 9/9. CLI의 예시 루트만 한글·공백 임시 경로로 대체했다. 편집 권한과 PID, 중복 교체도 확인했다. | 통과 |
| 원고 없는 재생 데이터 | story 폴더를 복사하지 않고 파일명 순으로 복사 | 목차 순서와 진입점 유지 | classic은 z_depart → a_arrive, z_depart_intro의 demo_001 ‘나는 표를 두 장 샀다.’와 demo_002 검색 성공. dialogue는 letter, demo_001 ‘편지를 보낸 사람은 나였다.’, seek 600000. cycle은 8챕터 로드 | 통과 |
| 손상·실패·복구 | empty, 버전·명세 변경, 잘못된 일정 참조, Yarn 누락, 중복 줄, 목차 밖 파일, 상위 이동 | 거부하고 입력 보존 | 빈 작품 디렉터리 미생성, 손상 목차 불변, 명세 변경 후 기존 실행의 요청 거부와 새 실행의 요청 수락 | 통과 |
| 저장·통신 분리 | 제작 홈, 배포 홈, 미리보기, 저장 세대 변경 | studio와 release 분리, 임시 상태와 배포 통신 차단 | 저장 경로·세대 및 이름 변경 유지 확인. 미리보기 저장 경로 null, 배포 요청 거부, Studio와 실시간 미리보기 연결 null, .ked 미생성 | 통과 |
| 패키징 회귀 | `python -X utf8 -m unittest discover -s scripts/tests -v` | 두 모의 패키지의 v2 스키마, 지문, 압축 해제와 변조 거부 | 5개 테스트 메서드 중 4개 통과, 실물 검사 메서드의 2개 하위 사례는 L08 목차 부재로 건너뜀. 공통 견본에 모의 Player와 리소스를 사용했다. | 통과 / 실물 미실행 |
| 다른 제품과 실물 연동 | `python -X utf8 scripts/template_bundle.py --template <이름> --check` | 두 템플릿 소스 검사 성공 | 로컬 패키지와 UI 검사 후 Classic은 game/story/summer_frequency/summer_frequency_01.progression.json, Cycle은 game/story/cycle/ch_alone.progression.json에서 각각 종료 1 | 실패 |
| 실물 게임 및 배포 | Windows Player, Workbench, Launcher, 감상용 ZIP | 실제 화면·회차·저장 복원, 편집 왕복과 재배포 | 두 템플릿 전환 전이다. 데이터 판독·경로 분리 검증만으로 실물 재생과 저장 복원을 판정하지 않았다. | 미실행 |

## 인계 사항

- 두 템플릿에서 사용할 로컬 UPM은 `com.ked.presentation@0.1.0`이다. [명령과 호출 규약](scripts/TEMPLATE-BUILD.md)에 따라 새 API를 연결한다. 테스트 프로젝트가 소스를 개별 포함하면 ScriptIndex.cs와 Core의 Yarn 판독기도 포함한다. 라이브 미리보기와 Studio 연결은 각각 Open(launch)을 사용한다.
- Classic과 Cycle의 기존 bundleVersion 0.7.2는 변경하지 않았다. 기능은 공통 홈 2종, display, previewLine, seek, stand, replaceText에 Classic previewStart 또는 Cycle schedule을 추가했다. 실제 지원과 minimumLauncher 값은 두 템플릿과 Launcher에서 실물 검증이 필요하다.
- 두 템플릿에서 추적 중인 생성 재료를 story/project.vnproject.json과 game/script/index.json 구조로 갱신하고 고정 명세를 제외한다. 독립 Starter가 없으면 현재 견본과 동일한 생성 재료를 쓴다. 두 재료의 검사용 대사 키가 달라지면 검수 입력도 조정해야 한다.
- 공통 template.schema.json의 files.path는 점 파일을 허용하지 않는다. 원본 .delivered.json과 .composed.json이 있으면 패키징 전 실제 출력과 대조하고 패키지에서는 제외한다. 고지는 Player/Notices.txt에 둔다. Launcher 담당자는 기록을 설치본에도 보존할지와 스키마 변경 여부를 결정해야 한다. 공통 자료는 수정하지 않았다.
- 실제 생성된 Unity 로컬 컴파일 결과 `Library/ScriptAssemblies/Ked.Presentation.Playback.dll`의 SHA-256은 `916756bfcfaa180495ee443771cc49873f9289a0ab39319b735d56e9c60e39d1`이다. 검사 결과 `%TEMP%/ked-l08-runtime-16648.log.xml`은 `74f284eaab2a535f076d042c4a628f522c6f1024aaba43bcb49a5100d535614e`이다. 패키징 스크립트는 `68c308a982ae4c49780720528601f6d30853f58de59ff1865f85b10da8ac2fae`이다. 임시 모의 ZIP은 테스트 종료 후 정리했다. 실물 ZIP과 해당 매니페스트 지문은 생성하지 않았다.
- 다른 저장소와 공통 자료에 쓰지 않았다. 처음 미추적으로 표시된 sample-project/는 직접 수정하거나 커밋하지 않았다. 최종 확인 시 Git이 무시하는 player.log만 보였다. 최초 디렉터리의 파일별 상태는 기록하지 않아 내용 전체의 동일성은 확인할 수 없다.

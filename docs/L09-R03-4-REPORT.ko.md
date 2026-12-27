# R03 검증 결과 · ked-presentation-runtime

2026-12-27 기준 `dev` 브랜치에서 `d8ec2101f272b71c027925a2d57bc63502f34681`을 기준으로 작업했다. 시작할 때 기존 변경은 없었다. 다른 저장소와 공통 견본은 읽기만 했다. Unity가 다시 저장한 설정 4개는 HEAD와 내용이 같은 것을 확인하고 체크아웃 형식으로 복원했다.

- 구현과 테스트 커밋은 `6b2d16fbb8c93f745d09c8f875cac064e19d8758`이며 메시지는 `feat(runtime): resolve R03 asset keys through the shared Unity index`이다. 보고서는 별도 커밋 `docs: record L09-R03-4 runtime verification and handoff`에 포함했다.
- Windows 11, Unity 6000.3.16f1, PowerShell 7.6.9, .NET SDK 10.0.302, Python 3.12.14를 사용했다. 입력은 `../ked-launcher/docs/R03/fixtures/keys.json`이다.
- Tools의 `src/Ked.AssetKeys/bin/Release/netstandard2.1/Ked.AssetKeys.dll`을 `Assets/Ked.Presentation/Core/Ked.AssetKeys.dll`로 복사했다. Tools 원본, 런타임 사본, Windows 테스트 Player의 Managed 폴더에서 확인한 SHA-256은 모두 `dddf8b7461a3942eada58f76d7f54ba0ba4b3ad30d648bf899905b12ffe33d38`이다.

|항목|명령 및 입력|기대 결과|실제 결과와 근거|판정|
|---|---|---|---|---|
|기존 빌드와 테스트|Unity EditMode 전체|컴파일과 회귀 통과|1,033/1,033, 건너뜀 0, 종료 0. 아래 XML에 R03ProjectAssets 포함|통과|
|기존 빌드와 테스트|dotnet test tests/PlayerRuntime -c Release --no-restore, dotnet test tests/ProgressionCore --no-restore, dotnet run --project tests/ProgressionHost --no-restore|회귀 없음|각각 660/660, 28/28, 29/29|통과|
|기존 빌드와 테스트|python -X utf8 -m unittest discover -s scripts/tests -v|패키지 검사 회귀 없음|5/5. 모의 Player를 사용한 패키징 검사 포함|통과|
|공통 검사|Test-R03.ps1에 런타임 DLL 지정|정상 8, 거부 10, 충돌 3, 지시서 10|PASS R03, 기대 수량 일치, 종료 0|통과|
|해당 저장소 작업 조건|EditMode와 StandaloneWindows64에서 R03PlayerTests.VerifyAssets 실행|두 room과 중첩 WAV, 표정 동일성, 한글 키, 종류별 분리|실제 PNG 너비 school 8, night 16. se/bell은 128샘플, summer는 64샘플. 1과 01은 같은 Sprite. 팝업, 이모지, 전투/flash 및 실경로 대조 성공. WindowsPlayer 1/1, 종료 0|통과|
|오류와 복구|잘못된 키 10개, 중복 3쌍, 루트 room 누락, WAV 손상|임의 선택과 오래된 캐시 반환 차단|공통 충돌 3쌍은 메모리 인덱스로 검증했다. 실제 Mina/a/1.png와 01.png 충돌은 두 경로를 기록하고 조회를 중단했다. 1.png 제거 후 너비 24로 복구했다. 손상된 Bell.wav 조회는 null, 복구 후 256샘플로 교체됐다.|통과|
|실제 연동 및 ZIP|Unity Test Framework의 Windows PlayerWithTests.exe|Editor 밖에서 실제 로더와 DLL 실행|테스트 결과에 platform=WindowsPlayer, school=8 night=16 se/bell=128→256 face=1/01 기록|통과|
|실제 연동 및 ZIP|Classic·Cycle 실물, st assets, 편집 세션, Launcher 배포 ZIP 재실행|두 제품의 연출과 배포 자료 일치|2·3차 전환 전이다. 이번 검사는 런타임 로더까지이며 완성 게임의 장면 렌더링, 스피커 출력, ZIP 재실행은 확인하지 않았다.|미실행|

## 재현

저장소 루트에서 아래 명령을 실행한다. Unity 테스트는 공통 견본을 명시하지 않으면 형제 경로를 찾고, 파일이 없으면 건너뛴다. 두 XML의 skipped가 0인지 확인한다. 테스트가 한글과 공백이 있는 고유 임시 경로에 PNG와 PCM WAV를 생성하고 종료할 때 해당 경로만 정리한다.

```powershell
$docs = '../ked-launcher/docs/R03'
$env:KED_R03_KEYS = (Resolve-Path "$docs/fixtures/keys.json").Path
pwsh -NoProfile -File "$docs/Test-R03.ps1" -Dll Assets/Ked.Presentation/Core/Ked.AssetKeys.dll
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.16f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force Builds/R03 | Out-Null
& $unity -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -logFile "$PWD/Builds/R03/EditModeFinal.log" -testResults "$PWD/Builds/R03/EditModeFinal.log.xml" | Out-Null
& $unity -batchmode -nographics -projectPath "$PWD" -buildTarget Win64 -runTests -testPlatform StandaloneWindows64 -testFilter Ked.Presentation.Tests.R03PlayerTests -playerHeartbeatTimeout 120 -logFile "$PWD/Builds/R03/WindowsPlayerFinal.log" -testResults "$PWD/Builds/R03/WindowsPlayerFinal.log.xml" | Out-Null
```

로컬 증거는 Git에 포함하지 않았다. `Builds/R03/EditModeFinal.log.xml`의 SHA-256은 `6ee7fc3b0865660d89017f25e996d487ae25796f1da22cf8adb68e8c9fdac0b4`, `Builds/R03/WindowsPlayerFinal.log.xml`은 `221a309f91ae60cf85e67d99b7127f6589bdc2efda610b03dd4e42c4345c0aa6`이다.

## 인계

- 로컬 패키지 `com.ked.presentation` 버전은 0.1.0 그대로다. Core의 DLL과 .meta를 함께 사용한다. Unity 밖에서 소스를 포함하는 Classic의 tests/PlayerRuntime과 Cycle의 tests/CycleSmoke도 위 DLL을 직접 참조해야 한다. 동일 어셈블리를 Unity 프로젝트에 중복 복사하지 않는다.
- 변경 파일은 `git show --name-only 6b2d16fb`로 확인한다. Stage/ProjectAssetStore.cs, ProjectPictures.cs, ProjectSounds.cs가 인덱스와 캐시를 관리한다. PortraitResolver, PresentationKeyNormalizer, PortraitDimensionsDto, StandRequest, TemplateLaunch, StudioSceneCapture를 공통 키로 연결했다. 역할 앵커·이모지 배치 메타데이터의 기존 공백 처리는 별도로 유지했다. 테스트는 Tests/EditMode, Tests/PlayMode, tests/PlayerRuntime에 있다.
- Classic의 ClassicMusic, KedUIFlow.Title 및 엔딩 음악처럼 audio/를 붙이는 호출부와 대본을 전환한다. `ProjectSounds.Resolve("se/bell")`과 `ProjectSounds.FindPath("se/bell")`을 사용한다. 후자는 `assets/audio/se/Bell.wav`를 반환한다. Cycle의 동적 배경·초상도 `ProjectPictures.FindPath(AssetKind.Background, "school/room")`처럼 종류와 키를 지정한다. 두 FindPath는 누락 또는 잘못된 키에서 null이다. Files 목록은 assets/ 아래의 실제 표기다. 종류가 없는 UI 전용 PNG는 목록에 있는 정확한 상대 경로로 ResolveFile에 전달한다.
- 충돌 시 해당 그림 또는 소리 인덱스 전체를 즉시 무효화한다. 정상 변경은 두 번 연속 같은 스캔 결과일 때 반영한다. 비교 기준은 원래 상대 경로, 크기, UTC 수정 시각이다. 동일 크기와 시각을 보존한 채 같은 경로의 바이트만 교체한 경우는 감지하지 못하므로 이때는 UseFolder로 다시 연다.
- 각 템플릿은 game/template-assets.json의 동적 후보와 별도 UI 참조를 선언하고 실제 스크립트 합성 후 Launcher 배포 검사를 진행해야 한다. 공통 검사의 성공은 해당 제품의 배포 판정을 대신하지 않는다.

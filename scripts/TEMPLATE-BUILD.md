# L08 Windows 템플릿 빌드

같은 부모 폴더에 Classic, Cycle, 공통 런타임과 UIPresentationFlow를 둔다. 로컬 패키지 `com.ked.presentation`은 0.1.0이며 두 템플릿의 Packages/manifest.json에서 `file:../../ked-presentation-runtime/Assets/Ked.Presentation`으로 참조한다. Unity 6000.3.16f1 Windows Build Support, 유효한 라이선스, Python 3.10 이상이 필요하다.

## 템플릿 연결

- 실행 파일에 템플릿 ID, 버전과 기능을 고정한다. 공통 기능은 `studioHome distributionHome display previewLine seek stand replaceText`이며 Classic은 `previewStart`, Cycle은 `schedule`을 더한다. 실제 구현과 `scripts/template_bundle.py`의 SAMPLES 선언을 함께 대조한다.
- `TemplateLaunch.ApplicationArguments(Environment.GetCommandLineArgs())`로 실행 파일명과 검사용 Unity 옵션을 분리한다. 결과를 `TemplateLaunch.Resolve(args, templateId, Application.version, features)`에 전달한다. 콘텐츠와 저장 세대는 각각 기본 1이다. 실패하면 `KED_START_REJECTED`를 기록하고 종료 코드 2를 반환한다.
- `Root`, `ProjectId`, `Intent`, `PreviewLine`, `AtUs`, `Stand`를 사용한다. `Script.Folder`의 진행 파일은 `Script.Chapters`의 ID 순서로 읽는다. 기본 시작은 `Script.StartChapterId`, Cycle은 일정의 ChapterId다. `Script.Book`에 Yarn을 구운 결과가 있다.
- 홈에서만 `SaveRoot(Application.persistentDataPath)`를 사용한다. 미리보기 전환 시 반환값이 null이므로 기존 저장 객체와 앨범·업적 기록을 분리한다. 배포에서 `StudioFolder`는 null이다. 제작에서만 해당 폴더 아래 player.lock과 player-request.json을 관리한다.
- `StudioConnection.Open(launch)`, `LivePreviewServer.Open(launch)`는 미지원 또는 배포이면 null이다. 후속 요청 예시는 `{"studioRequest":"66666666666666666666666666666666","kedLaunch":"seek","previewLine":"line:demo_001","atUs":600000}`이다. 매번 새 GUID를 사용한다. `PlayerRequestFile.TryRead` 후 `launch.Accept(request)`가 성공해야 실행하고 `Display.Begin(request.StudioRequest)`를 호출한다. 재합성 시 기존 세션을 폐기하고 목차를 다시 읽는다.
- `Display.Surface("home")` 또는 `Display.Surface("stand")`로 대사가 없는 화면을 보고한다. `Display.Observe(display, line, mode, editable)`의 mode는 play, previewStart, previewLine, seek 중 하나다. 화면 응답은 version, session, projectId, request, pid, revision, mode, line, editable을 담는다. 교체 요청은 앞 8개 필드에 edit과 text를 더한다. 응답의 scene, design, edit, result 확장은 유지한다.

## 패키지 생성과 검증

런타임 저장소 루트에서 실행한다. 두 Unity 프로젝트를 닫고 로그인된 Windows 데스크톱에서 빌드한다. 아래 명령은 소스 검사에 실패한 템플릿을 빌드하지 않는다.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.16f1\Editor\Unity.exe'
foreach ($name in 'ked-template-classic','ked-template-cycle') {
    python -X utf8 scripts/template_bundle.py --template $name --check --output .\Builds\L08
    if ($LASTEXITCODE) { continue }
    python -X utf8 scripts/template_bundle.py --template $name --unity $unity --output .\Builds\L08
}
```

- Classic은 summer-project, Cycle은 sample-project의 Git 추적 파일을 사용한다. 별도 Starter가 있으면 그 내용을 사용하고, 없으면 같은 재료를 Starter로 패키징한다. 두 재료에 고정 작품 명세를 넣지 않는다. 원고는 story/project.vnproject.json, 재생 목차는 game/script/index.json이다.
- 원본의 출력 기록이 있으면 지문을 대조한다. 패키지 스키마의 경로 제한으로 점 파일은 싣지 않는다. 고지는 Player/Notices.txt다. 패키지 명세는 ked-template/2, 실행 계약은 ked-launch/2다.
- 빌드는 `PlayerPackager.BuildTemplate`을 호출한다. 각 재료를 별도 임시 작품으로 검사하고, 압축을 푼 뒤 작품 ID와 실제 매니페스트 지문을 넣어 제작 홈과 원고 없는 배포 홈을 연다. 제작용 검사는 현재 여름 주파수와 사흘의 책갈피의 대사 키 및 UI를 사용한다. 별도 Starter의 대사와 UI가 다르면 실제 검수 입력을 함께 조정한다.
- 결과는 `Builds/L08/templates/<templateId>/<version>/`의 ZIP, release.json, ked-template.sha256, template/이다. 같은 판을 덮어쓰지 않는다. QA 로그는 Builds/L08/qa 아래에 둔다. 선택 옵션으로 `--checker <TemplateCheck.exe> --ked-start <KedStart.exe>` 또는 별도 화면 검사 빌드용 `--capture`를 사용한다. Cycle 화면 비교는 references/CycleUI/Mockups의 시안 8개가 필요하다.

## 화면 보고 세부 사항

- v2에만 scene과 design을 추가한다. 변경 확인 간격은 약 180ms이며 정지 시 약 1초마다 전체를 보낸다. 송신 한도는 32768바이트, 수신은 4096바이트다. 제한을 넘기면 장면 전체를 생략하고 대사 및 설정 응답을 유지한다.
- 캐릭터는 소속 무대 Mount에서 본 표시 이미지 피벗, 세로 축 배율 및 각도다. 카메라는 본 무대 `stage00`의 Root에서 본 Mount의 합성 변환이다. 위치는 Unity UI 로컬 단위, 각도는 도, 확대는 배수다. 배경은 보이는 본 무대 최상위 그림 한 장, BGM은 크로스페이드 중 음량이 더 큰 재생 음원이다. 촬영용·팝업 리그는 독립 슬롯에 포함하지 않는다.
- 조건 ID는 `visible/스탯/비교/값`, `unlock/스탯/비교/값`, `yarn/에피소드명`이다. 같은 종류의 같은 조건은 통합하며 미확정 선택을 포함한 현행 챕터 상태로 재평가한다. 스탯·조건 각각 256개 또는 슬롯 64개를 넘으면 부분 결과를 내보내지 않는다.

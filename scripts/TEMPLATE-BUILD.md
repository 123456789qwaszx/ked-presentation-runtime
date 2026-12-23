# Windows 템플릿 빌드

작업판은 두 템플릿과 런타임 네 저장소를 같은 부모 폴더에서 읽는다. Unity 6000.3.16f1의 Windows Build Support와 유효한 라이선스, Python 3.10 이상이 필요하다. 실행 창을 표시할 수 있는 로그인 세션에서 두 Unity 프로젝트를 닫고 시작한다. `--check`는 Unity 없이 수행한다.

```powershell
python -X utf8 scripts/template_bundle.py --check
python -X utf8 scripts/template_bundle.py --unity "C:\Program Files\Unity\Hub\Editor\6000.3.16f1\Editor\Unity.exe" --checker ..\tools\TemplateCheck.exe --ked-start ..\tools\KedStart.exe --capture
```

- `--template ked-template-classic` 또는 `--template ked-template-cycle`로 한 제품을 지정한다. 각 프로젝트의 `scripts/build-windows.py`도 같은 입구를 사용한다.
- Git 체크아웃은 추적된 Assets와 견본을 사용한다. 소스 스냅샷은 루트의 `.ked-files.json` 목록을 읽는다. 새 에셋을 추가했다면 목록을 갱신한다.
- 빌드마다 빈 스테이지에서 전용 씬과 UI를 검사한다. Unity 일반 빌드에서 게임, 편집용 견본, 시작 작품, 고지를 조립한다. 샘플과 Starter의 초기 대본과 연출은 같고 작품 이름을 구분한다. Launcher가 복사할 때 서로 다른 ID를 부여한다.
- `ked-template/1` 원문 SHA-256은 ZIP 밖의 `ked-template.sha256`이다. 별도 `ked-player.json`은 /1 호환 확인용이다. 패키지 안에는 선택 파일이나 시작 프로그램을 넣지 않는다. 기존 Classic 메뉴의 릴리스 설명은 유지한다.
- ZIP을 풀고 별도 작품 사본으로 Studio 홈·대사 교체·seek, 인물 그림이 있는 작품의 stand, 배포 홈, 구형 타이틀·이야기 진입을 확인한다. `--checker`를 지정하면 TemplateCheck로 양쪽 사본의 설치와 배포도 확인한다. 파일 검증과 실행 검사 후 새 판을 배치한다. 같은 판이 이미 있으면 멈춘다. 다시 지을 때 `--output`으로 새 검수 폴더를 지정한다.
- Classic 0.7.2는 `SAMPLES`에서 `summer-project` · 여름 주파수 · `summer_frequency`를 선택한다. 설치 경로는 `sample-project/`와 `Starter/`다. LT02를 반영한 Launcher 0.9.1부터 지원한다. 편집기용 그림은 PlayScreen 프리팹의 여름 대화창과 이름판을 사용한다.
- `--capture`는 별도 검수 빌드로 실행한다. Classic은 여름의 수동 저장·복원, 두 선택과 합류, 엔딩·후일담·앨범을 검사한다. 원래 모래 시장은 설치 ZIP 밖의 별도 Studio 사본에서 인물과 신뢰도, 카메라 변화를 검사한다. 창 모드에서 2100×900을 표시할 수 있어야 한다. Cycle은 형제 경로 `references/CycleUI/Mockups`의 8개 시안 PNG와 실제 화면을 비교 페이지에 연결한다. 캡처 단계가 실패하면 최종 경로에 설치 ZIP을 배치하지 않는다.
- Classic은 `distributionHome`과 직접 이야기 실행을 함께 보낸 요청이 종료 코드 2로 거절되는지도 확인한다. 실제 창에서의 키보드·마우스 조작, 오디오, 텍스트 잘림, 저장 이동과 재배포는 수동 검수한다.

## GE03 · 0.7.1

- Launcher dev `b110bb6` 기준으로 검사한다. 종전 인계본의 TemplateCheck는 Classic 편집 세대 1을 거절한다. Classic은 템플릿의 `Editor/dialogue.json`과 Classic UI의 `dialogue_box.png`, `speaker_nameplate.png`를 설치본 Editor에 모아 목록 지문으로 검증한다. Cycle은 편집 세대 0으로 유지한다.
- Studio 검수는 임시 Starter에서만 수행한다. Classic의 `tests/PlayerRuntime/GE03` 네 사례를 순서대로 교체하고 제거한 다음, 동일 대사에서 표시·거절·복원과 본문 교체, 시각 이동, 카메라 변화, 인물 미리보기를 확인한다. `studioHome.reports.json`에 세션과 프로젝트 지문을 뺀 보고를 남긴다. 두 템플릿 모두 장면 보고가 필요하다.
- v2에만 scene과 design을 추가한다. 변경 확인 간격은 약 180ms이며 정지 시 약 1초마다 전체를 보낸다. 송신 한도는 32768바이트, 수신은 4096바이트다. 제한을 넘기면 장면 전체를 생략하고 대사 및 설정 응답을 유지한다.
- 캐릭터는 소속 무대 Mount에서 본 표시 이미지 피벗, 세로 축 배율 및 각도다. 카메라는 본 무대 `stage00`의 Root에서 본 Mount의 합성 변환이다. 위치는 Unity UI 로컬 단위, 각도는 도, 확대는 배수다. 배경은 보이는 본 무대 최상위 그림 한 장, BGM은 크로스페이드 중 음량이 더 큰 재생 음원이다. 촬영용·팝업 리그는 독립 슬롯에 포함하지 않는다.
- 조건 ID는 `visible/스탯/비교/값`, `unlock/스탯/비교/값`, `yarn/에피소드명`이다. 같은 종류의 같은 조건은 통합하며 미확정 선택을 포함한 현행 챕터 상태로 재평가한다. 스탯·조건 각각 256개 또는 슬롯 64개를 넘으면 부분 결과를 내보내지 않는다.

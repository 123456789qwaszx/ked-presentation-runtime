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
- ZIP을 풀고 별도 작품 사본으로 Studio 홈·대사 교체·seek·stand, 배포 홈, 구형 타이틀·이야기 진입을 확인한다. `--checker`를 지정하면 인계본 TemplateCheck로 양쪽 사본의 설치와 배포도 확인한다. 파일 검증과 실행 검사 후 새 판을 배치한다. 같은 판이 이미 있으면 멈춘다. 다시 지을 때 `--output`으로 새 검수 폴더를 지정한다.
- `--capture`는 별도 검수 빌드로 실행한다. Classic은 검수 폴더에 독립 저장을 만들고 모래 시장의 수동 저장·복원, 두 선택과 신뢰도, 후일담과 앨범 해금, PNG 12장을 검사한다. Cycle은 형제 경로 `references/CycleUI/Mockups`의 8개 시안 PNG와 실제 화면을 비교 페이지에 연결한다. 캡처 단계가 실패하면 최종 경로에 설치 ZIP을 배치하지 않는다.
- Classic은 `distributionHome`과 직접 이야기 실행을 함께 보낸 요청이 종료 코드 2로 거절되는지도 확인한다. 실제 창에서의 키보드·마우스 조작, 오디오, 텍스트 잘림, 저장 이동과 재배포는 수동 검수한다.

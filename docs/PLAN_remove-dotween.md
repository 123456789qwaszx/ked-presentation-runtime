# DOTween을 걷는다 — 트윈은 실행기가 직접 돌린다 (2026-12-02)

| | |
|---|---|
| 브랜치 | `ked-presentation-runtime` · `refactor/remove-dotween` — `dev` @ `5367c173` 위 |
| 왜 | 어떤 프로젝트에서든 쓸 수 있는 경량 구조인데, 외부 플러그인 하나가 실행기(`Ked.CommandExecutor`)부터 묶여 있다. 쓰는 기능은 "값 하나를 시간에 걸쳐 옮긴다" 하나뿐이다 |
| 원칙 | 화면은 그대로다. 끝값은 등가 하네스가, 곡선은 굳혀 둔 골든 값이 지킨다 |
| 결정 | 아미야(소유자) 2026-12-02: 걷는다. dev에서 시작한다 |
| 확인 | 아미야(소유자) 2026-12-02: 1~3단계를 Unity에서 확인했다 → dev에 합쳤다. 포크(ked-vn-workspace)도 같은 날 들여 확인했다(`165ca4f`). 분리본 둘은 맞추지 않는다(소유자) |

## 1. DOTween이 맡고 있던 일

| 일 | 어디서 | 걷은 뒤 |
|---|---|---|
| 값 하나를 시간에 걸쳐 옮기기 (`DOAnchorPos` · `DOScale` · `DOLocalRotate` · `DOFade` · `DOTween.To`) | 커맨드 · `IntentTransition` · 슬롯 · 재생기 | `CommandTweens.Play` — 진행도(0→1)를 받아 쓰는 쪽이 보간한다 |
| 같은 대상의 앞 트윈을 끝값으로 확정하기 (`DOKill(true)`) | `ClaimTarget` · `CompleteInFlight` | `CommandTweens.Complete(target)` |
| 확정 없이 끊기 (`DOKill(false)` · `Kill(false)`) | 리그 파괴 · 장면 경계 | `CommandTweens.Stop(target)` · `tween.Stop()` |
| 스텝 경계에서 서두르기 (`timeScale`) | `ClaimTweenCommandBase` · `IntentTransition` | `tween.Speed` |
| 순서대로 잇기 (`Sequence`) | `size` · `face_swap` · 섬광 | 트윈 하나가 구간을 나눠 쓴다 — 시퀀스 타입은 두지 않는다 |
| 이징 곡선 (`SetEase` · `DOVirtual.EasedValue`) | 전부 | 코어 `EaseFunctions.Evaluate(EaseKind, t)` — 이미 있던 것 |
| 느린 배속 (`DOTween.unscaledTimeScale`) | `PlaybackClock` | 호스트가 `CommandTweens.Tick(clock.DeltaTime)`으로 돌린다 — 전역 배율이 없다 |
| 매 프레임 돌리기 (숨은 GameObject) | DOTween 내부 | 호스트의 `Update` 한 줄 (예제는 `SampleBootstrap.Update`) |

## 2. 새로 서는 것 — 둘

```
Ked.CommandExecutor/Tween/
  CommandTween     트윈 하나. 대상 · 길이 · 진행도 콜백 · 끝났을 때 · 배율(Speed). Complete() · Stop()
  CommandTweens    도는 트윈의 목록. Play · Tick · Complete(target) · Stop(target)

Ked.Presentation.Stage/
  EasedTween       CommandTweens.Play에 코어 이징을 입힌 한 줄짜리 입구
```

- 실행기는 이징을 모른다(코어를 참조하지 않는다). 곧은 진행도만 내고, 곡선은 무대 쪽 `EasedTween`이 입힌다.
- **시간은 호스트가 준다.** `CommandTweens.Tick(초)`를 부르지 않으면 아무것도 움직이지 않는다. 예제는 재생의 시계(`PlaybackClock.DeltaTime`)를 넘긴다 — 느린 배속이 재생 안에만 걸린다.
- 목록은 전역(static)이다. 트윈을 만드는 곳이 스무 군데가 넘고 컴포넌트 · 평범한 클래스가 섞여 있어, 재생기를 일일이 건네면 생성자만 늘어난다. 재생을 시작할 때 목록을 비운다(도메인을 다시 읽지 않는 에디터 설정).
- 에디트 모드(빌더 · 테스트)에서 깨울 것이 없다. 테스트는 `Tick`을 직접 불러 시간을 민다.

## 3. 그대로 지키는 규약

1. **`Complete(target)`은 끝값을 쓰고 끝났을 때 콜백을 부른다.** 앞 커맨드의 확정(`Commit`)이 돌아야 나중 쓰기가 이긴다 — "한 노드 = 한 축".
2. **대상은 참조로 가린다.** 페이드는 `CanvasGroup`이, 자리 · 크기 · 회전은 `RectTransform`이 대상이다 — 노드를 잡아도 그 노드의 페이드는 끊기지 않는다(지금과 같다).
3. **만든 프레임에는 쓰지 않는다.** 트윈은 다음 `Tick`에 처음 쓴다(DOTween과 같다). 시작값은 만드는 순간에 읽는다 — DOTween은 처음 도는 프레임에 읽었지만, `ClaimTarget`이 바로 앞에서 그 노드의 트윈을 확정하므로 두 시점의 값이 같다.
4. **회전은 가까운 쪽으로 돈다**(`RotateMode.Fast`와 같은 식 — 축마다 180°를 넘는 변화는 반대로 돈다).
5. **부서진 대상의 트윈은 조용히 내린다.** 콜백이 예외를 던지면 그 트윈만 내리고 오류를 남긴다.

## 4. 바뀌는 것

| | 전 | 후 |
|---|---|---|
| 이징 타입 | `DG.Tweening.Ease` | 코어 `EaseKind` (이름은 일대일) |
| 에셋에 저장된 이징 숫자 | DOTween 순서 (`Linear` = 1) | 코어 순서 (`Linear` = 0) — `ScreenFlashPresetDB` · `StageMaskMotionPresetDB`의 값을 1씩 내린다 |
| 프레임이 오래 멈췄다 돌아올 때 | 멈춘 만큼 한 번에 건너뛴다 | 유니티의 상한(`Time.maximumDeltaTime`)까지만 흐른다 — 글 · 소리와 같은 시계다 |
| 이징의 심판 | DOTween과 직접 견주는 테스트 | 굳혀 둔 `ExportedTuning/ease-golden.json`과 견준다. 내보내기(`EaseGoldenExporter`)는 걷는다 — 이 파일은 이제 고정이다 |
| 다른 호스트 | DOTween이 알아서 돈다 | **`CommandTweens.Tick`을 불러야 한다** — 포크(ked-vn-workspace) · 분리본 둘(ked-command-executor · ked-stage-runtime) |

## 5. 단계

| | 무엇 | 확인 |
|---|---|---|
| 1 | 이징 테스트가 골든 파일을 보게 한다 | EditMode 테스트 |
| 2 | `CommandTween` · `CommandTweens` · `EasedTween`을 세우고, 기반 둘(`ClaimTweenCommandBase` · `IntentTransition`)과 커맨드 · 슬롯 · 재생기를 옮긴다. 이징 타입과 에셋 숫자를 옮긴다. asmdef 참조를 걷는다 | 컴파일 · EditMode 테스트 · 재생해서 눈으로 |
| 3 | 플러그인 폴더(`Assets/Plugins/Demigiant`)를 걷고 문서를 고친다 | 컴파일 |
| 4 | 포크를 맞춘다 — 끝(12-02). 분리본 둘(ked-command-executor · ked-stage-runtime)은 맞추지 않는다(소유자 12-02) | 포크의 Unity |

2는 한 커밋이다 — `CreateTween`의 반환 타입이 바뀌어 기반과 커맨드를 나눠 옮길 수 없다.

## 6. 눈으로 볼 것 (2단계 뒤)

- 자리 · 크기 · 회전 · 페이드 · 뒤집기 · `size`가 전과 같은 곡선으로 가는가
- 줄을 넘길 때 남은 움직임이 서둘러 끝나는가(스텝 경계)
- 느린 배속(D)에서 연출 · 글 · 이모지가 같은 박자인가
- `face_swap` — 덮은 순간에 표정이 바뀌는가
- 섬광 · 카메라 흔들림 · 컷인(튀어나옴 · 흰빛 · 흐려져 닫힘) · 무대 마스크
- 샷(느린 달리 도중에 줌) · 블러 · 덮개 · 비네트 · 노이즈
- 되감기 · 빨리 넘기기 · 지금 줄 다시 재생(T)

## 7. 남는 것

- `ProjectSettings`의 스크립팅 정의 `DOTWEEN`은 그대로 둔다(쓰는 코드가 없어 해가 없다). 지우려면 Player 설정에서 지운다.
- 문서의 옛 기록(계획 문서들)에 남은 "DOTween"은 그때의 기록이라 고치지 않는다.

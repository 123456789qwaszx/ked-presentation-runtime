# 재생의 시계 — 느린 배속(0.5 · 0.25)으로 연출과 대사 전체를 늘여 본다 (2026-11-29)

| | |
|---|---|
| 브랜치 | `ked-presentation-runtime` · `dev` @ `9a051a54` 위 |
| 왜 | 움직임을 다듬을 때(폴리싱)는 같은 줄을 느리게 거듭 봐야 한다. 플레이어에게는 "천천히 보기"다 |
| 원칙 | 연출 · 글 · 줄의 간격 · 이모지가 **같은 배율 하나**를 읽는다 — 하나라도 제 빠르기면 박자가 어긋난다 |
| 결정 | 아미야(소유자) 2026-11-29: 함께 느려지는 것 넷과 본체의 재생 기능으로 둔다는 것을 정했고, 아래 넷은 Claude의 추천에 맡겼다 |

## 정한 것

1. **빠르게 재생(S)과 따로 둔다.** 그쪽은 글을 빨리 내고 연출을 바로 넘기는 장치이고, 이쪽은 모든 것을 같은 비율로 늘이는 장치다. 함께 켜지지 않는다 — 한쪽을 켜면 다른 쪽이 꺼진다.
2. **시계는 `PlaybackClock`(Stage) 하나다.** 배율을 바꾸는 곳은 `PlaybackFeatureController` 한 군데. 트윈은 `DOTween.unscaledTimeScale`로 맞춘다. 유니티의 `Time.timeScale`은 쓰지 않는다. 읽는 곳 없던 `PlaybackRuntimeState.TimeScale`은 걷었다.
3. **소리의 빠르기는 건드리지 않는다**(음높이가 함께 내려간다). BGM · 목소리의 페이드 길이만 시계를 따른다.
4. **키는 D**(`AdvanceInputBindings.slowToggle`) — 누를 때마다 보통 → 0.5 → 0.25 → 보통(`PlaybackSettings.slowRateChoices`). 되감기 · 지금 줄 다시 재생 · 작가 자산을 다시 읽은 뒤의 다시 재생은 배율을 지킨다. 에피소드 건너뛰기는 보통으로 돌린다. 저장하지 않는다. 화면의 버튼은 시계를 확인한 뒤에 따로 정한다.

느려지지 않는 것: 자동 진행의 대기(읽는 사람을 기다리는 시간이다) · 입력의 쿨다운과 연타 제한 · UI의 움직임 · 저장.

## 재생의 시간이 닿는 곳

| 시계 | 무엇 | 어디 | 단계 |
|---|---|---|---|
| DOTween(`SetUpdate(true)`) | 자리 · 크기 · 회전 · 페이드 · 뒤집기 · depth | `ClaimTweenCommandBase`와 그것을 잇는 커맨드 | 1 |
| | 모션 · 표정 넘김 · 기다림(`pause`) | `MotionCommandCharR` · `SetEmotionPortraitWipeCommandCharR` · `WaitCommand` | 1 |
| | 카메라 · 블러 · 초점 · 덮개 · 비네트 · 노이즈 세기 | `IntentTransition` | 1 |
| | 섬광 · 카메라 흔들림 · 컷인 · 마스크 | `ScreenFlashEffectController` · `CameraShakePlayer` · `StageCutInSlot` · `StageMaskSlot` | 1 |
| `Time.unscaled…` | 줄 안의 간격(`<<gap>>`) | `InlineCommandTrack` | 2 |
| | `#auto=길이`의 머무름 | `LineDisplayState` | 2 |
| | BGM · 목소리의 페이드 | `BgmPlayer` · `VoicePlayer` | 3 |
| `Time.time` · `deltaTime` | 타자기의 글자 사이 기다림 | `EllipsisBreathTypewriter` | 2 |
| | 이모지 | 조립 루트 → `EmojiPlaybackSystem.Tick` | 2 |
| | 대사창 페이드(0.25 · 0.1초) | 예제 `KedDialogueBoxView` → Yarn `Effects.FadeAlphaAsync` | 잇지 않는다 — 거슬리면 그때 |
| | 노이즈가 흐르는 빠르기 | `SG_UIScreenNoise`의 Time 노드 | 잇지 않는다 |

- 프로젝트의 DOTween은 전부 무대 연출이다 — UI(`Samples/UI` · `UIPresentationFlow`)는 DOTween을 쓰지 않는다.
- 스텝 끝의 서두르기는 트윈마다 배율을 곱한다(30 · 20 · 1.5배). 전체 배율과 곱해져 함께 느려진다 — 그대로 둔다.
- 시크(되감기 · 다시 재생이 표적 줄까지 가는 길)와 빨리 넘기기는 시간을 줄이지 않고 커맨드를 끝 상태로 바로 보낸다(`CommandBase.Execute` — 압축). 배율과 무관하다.

## 단계

| 단계 | 만드는 것 | 확인 |
|---|---|---|
| 1 | 시계를 세우고 트윈을 잇는다 — `PlaybackClock` · D 키 · 빠르게 재생과 서로 끄기 | D를 누르면 움직임이 느려진다. 글 · 간격 · 이모지는 아직 제 빠르기다 |
| 2 | 글 · 줄의 간격 · 머무름 · 이모지가 시계를 읽는다 | 느린 배속에서 박자가 보통 배속과 같은 비율이다 |
| 3 | 소리의 페이드가 시계를 읽는다 | 화면이 닫히는 길이와 BGM이 잦아드는 길이가 함께 간다 |

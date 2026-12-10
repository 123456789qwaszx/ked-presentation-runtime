# 작가 자산 다시 읽기 — 저작 툴이 저장한 모션 · 이모지를 재생을 멈추지 않고 본다 (2026-11-29)

| | |
|---|---|
| 브랜치 | `ked-presentation-runtime` · `dev` @ `08779889` 위 |
| 왜 | 연출은 두 단계다 — ked-story-tools에서 어디서 · 언제 · 어떤 의도를 놓고(블로킹), ked-motion-tool-characterRig에서 캐릭터의 움직임을 곡선으로 다듬는다(폴리싱). 폴리싱은 그 장면의 화면을 보며 같은 구간을 여러 번 다시 보는 일인데, 모션 툴이 저장한 것은 재생을 껐다 켜야 보였다 |
| 원칙 | 유니티는 두 툴이 함께 보는 화면이다. 저작 툴이 저장한 것은 어느 툴의 것이든 재시작 없이 보인다 — 대사(Yarn)는 이미 그렇다 |
| 결정 | 아미야(소유자) 2026-11-29: 목적과 차례를 확인했고, 구조(받는 곳마다 함수 하나)는 Claude의 추천에 맡겼다 |

> **2026-12-10에 바뀐 것**(`docs/PLAN_player.md` §7.1의 1 · 3번) — 아래 글은 쓴 때의 것 그대로 둔다.
> - 프로젝트 폴더를 읽는 길에서는 빌드한 플레이어도 다시 읽는다. 살피기(`WatchAuthorAssets`)와 지금 줄 다시 틀기는 `#if UNITY_EDITOR` 밖으로 나왔고, 유니티 에셋을 다시 들이는 몫만 에디터 전용으로 남았다(`ReloadChangedAssets`).
> - 프로젝트 설정의 Run In Background를 켰다. 에디터 재생 동안만 켜던 코드(2단계의 `KeepPlayingBehindOtherWindows` · `RestoreRunInBackground`)는 걷었다.

## 목표 한 문장

> 에디터 재생 중에 인스펙터에 꽂힌 모션 · 이모지 파일이 디스크에서 바뀌면, 조립 루트가 다시 읽어 목록을 받아 쥔 곳에 넘긴다.

## 흐름

```
SampleBootstrap.Update → WatchAuthorAssets            (에디터에서만 · 0.5초마다)
    꽂힌 파일(motionsJson · moreMotionsJson · emojisJson)의 고친 시각을 본다
        │ 바뀌었다 → AssetDatabase.ImportAsset(그 파일)
        ▼
    TryLoadMotions / TryLoadEmojis                    (시작할 때와 같은 함수)
        ├─ 못 읽은 파일이 있다 → 옛 목록 그대로 + 오류 한 줄 (파일이 다시 바뀌면 다시 읽는다)
        ▼ 다 읽었다
    ReloadMotions → YarnCommandBridge.UseMotions · StageEquivalenceHarness.UseAuthorAssets
    ReloadEmojis  → EmojiRigCommandFactory.UseLibrary · StageEquivalenceHarness.UseAuthorAssets
        │ 콘솔: "[작가 자산] 모션을 다시 읽었다 — 17개"
        ▼
    이 뒤에 오는 motion · shot_shake · emoji부터 새 것
```

## 모양

| 파일 | 하는 일 |
|---|---|
| `Samples/…/SampleBootstrap.Presentation.cs` | 읽기 함수가 "다 읽었는가"를 돌려준다(`TryLoadMotions` · `TryLoadEmojis`). 끝의 `#if UNITY_EDITOR` 구역 "작가 자산 다시 읽기" — `WatchAuthorAssets` · `HasChangedOnDisk` · `ReloadMotions` · `ReloadEmojis` |
| `Samples/…/SampleBootstrap.cs` | `Update`가 에디터에서 `WatchAuthorAssets`를 부른다 |
| `Stage/…/MotionLibrary.cs` · `EmojiLibrary.cs` | `TryParse` — 못 읽은 문서(깨진 JSON · 빈 문서)를 0개인 문서와 가려 알린다. `Parse`는 그것을 부르고 전과 같이 동작한다 |
| `Playback/YarnBridge/CommandBridge.cs` | `UseMotions` — 모션 목록을 바꿔 든다 |
| `Stage/Emoji/Commands/EmojiRigCommandFactory.cs` | `UseLibrary` — 이모지 목록을 바꿔 든다 |
| `Playback/Host/StageEquivalenceHarness.cs` | `UseAuthorAssets` — 폴드가 보는 목록(`_tuning.Motions` · `Emojis`)을 재생과 같게 맞춘다 |

## 정한 것과 까닭

- **자리는 조립 루트다.** 파일을 읽는 곳, 목록을 처음 넘기는 곳이 이미 거기다 — 읽는 곳과 다시 읽는 곳이 한 파일이다. 재생 도구 훅(`PLAN_playback-tool-hook.md`)은 읽기 전용 묶음만 내준다는 결정 그대로다.
- **받는 곳마다 함수 하나.** 목록 클래스는 한 번 만들면 안 바뀌는 값으로 둔다. 견준 다른 길은 목록의 내용을 바꿔 넣는 것이었는데, 모두가 나눠 쓰는 `Empty`가 있고 `readonly`인 칸의 내용이 달라져 흐름을 읽기 어렵다. 바뀌는 순간은 `ReloadMotions` · `ReloadEmojis`에 적혀 있다.
- **알아채는 것도 조립 루트가 한다**(고친 시각). 에디터 쪽 감시 파일을 따로 두지 않는다 — 유니티 창이 뒤에 있어 유니티가 스스로 파일을 들이지 않을 때에도 같은 길이 쓰인다.
- **못 읽으면 옛 목록.** 툴이 쓰는 도중의 파일을 읽을 수 있다. 시작할 때의 규칙(못 읽은 파일은 0개로 두고 돈다)은 그대로다.
- **모션과 이모지를 함께.** 모션 툴은 둘 다 쓴다.
- **빌드는 바뀌지 않는다.** 다시 읽기는 `#if UNITY_EDITOR` 안에만 있다. 본체의 함수 셋(`UseMotions` · `UseLibrary` · `UseAuthorAssets`)은 빌드에서 아무도 부르지 않는다.

## 알아 둘 것

- 새 목록은 **그 뒤에 오는 커맨드**부터 쓰인다. 이미 도는 모션 · 떠 있는 이모지는 제 것으로 끝까지 돈다. 고친 것을 보려면 되감아 그 줄을 다시 튼다.
- 목록을 받아 쥐는 곳을 더하면 `ReloadMotions` · `ReloadEmojis`에도 더한다 — 빠뜨리면 그곳만 옛 목록을 쓴다.
- 인스펙터에 꽂지 않고 옛 경로(`Assets/Dialogue/motions.json`)로 읽는 길은 살피지 않는다.
- 프로젝트 설정의 `runInBackground`는 꺼져 있다. 에디터 재생 동안만 조립 루트가 켠다(2단계 — 아래).

## 하지 않은 것 · 남은 것

이 문서는 다섯 단계의 첫째다. 나머지는 하나씩 정하고 짓는다.

1. **재생 중 다시 읽기** — 이 문서.
2. **유니티 창이 뒤에 있어도 에디터 재생이 돈다** — 지었다(아래 "2단계").
3. **지금 줄 다시 재생** — 지었다(아래 "3단계").
4. **다시 읽은 뒤 지금 줄을 알아서 다시 튼다** — 지었다(아래 "4단계").
5. 느린 배속(0.25 · 0.5) — 연출과 대사 전체.

## 2단계 — 유니티 창이 뒤에 있어도 에디터 재생이 돈다 (2026-11-29)

모션 툴을 만지는 동안 유니티 창은 뒤에 있다. 프로젝트 설정의 "Run In Background"가 꺼져 있어 그때 재생과 파일 살피기가 함께 멈췄고, 저장한 뒤 유니티 창을 눌러야 다시 읽었다.

- 조립 루트가 조립을 마치면 `Application.runInBackground`를 켜고(`KeepPlayingBehindOtherWindows`), 재생이 끝나면(`OnDestroy`) 재생을 시작할 때의 값으로 되돌린다(`RestoreRunInBackground`). 둘 다 `#if UNITY_EDITOR` 안이다.
- **프로젝트 설정은 바꾸지 않는다**(소유자 2026-11-29). 빌드된 게임이 창 뒤에서 도는지는 제품의 결정이다.
- 살피기는 1단계의 것 그대로다 — 창이 뒤에 있어도 0.5초마다 돌고, 바뀐 파일은 조립 루트가 유니티에 들이게 한다.

확인 (아미야)

- [ ] 재생 중에 다른 창을 앞에 두어도 유니티의 재생이 멈추지 않는다.
- [ ] 모션 툴에서 저장하면 유니티 창을 누르지 않아도 콘솔에 `[작가 자산] 모션을 다시 읽었다`가 뜬다.
- [ ] 재생을 끝낸 뒤 `git status`에 `ProjectSettings/ProjectSettings.asset`이 뜨지 않는다.

## 3단계 — 지금 줄 다시 재생 (2026-11-29)

되감기(R)는 앞 줄로 간다 — 고친 줄을 다시 보려면 되감고 한 번 넘겨야 했다. 폴리싱은 같은 줄을 여러 번 다시 보는 일이다.

- **되감기와 같은 길이고 표적만 지금 줄이다.** 표적을 정하고 → 호스트가 장면을 처음부터 다시 돌고 → 시크가 표적 줄까지 데려간다(`IPlaybackHost`의 주석). 새 장치는 없다.
- `RollbackHistory.GetCurrentPoint` — 마지막 포인트. `PlaybackFeatureController.RequestReplayCurrentLine` — `RequestRollbackOneStep` 곁에 같은 꼴로.
- 키는 `AdvanceInputBindings.replayLine`(기본 T — R 곁). `AdvanceInputPoller`가 되감기와 같은 자리에서 본다. 쓰지 않으려면 인스펙터에서 None.
- **본체에 둔다**(소유자 2026-11-29 — 추천에 맡김). 빌드된 게임에서도 키가 동작한다 — 플레이어에게는 "이 줄 다시 보기"다.
- 누르면 무대가 이 줄 직전의 상태로 서고, 이 줄이 처음부터(대사창이 열리기 전의 연출부터) 다시 돈다. 앞 줄의 움직임이 도는 **도중에** 이 줄로 넘어가는 모습은 보이지 않는다 — 그것은 R로 앞 줄에 갔다가 넘겨서 본다.
- 기록은 그대로다 — 지금 줄 뒤에는 걷을 것이 없다(백로그 0줄, 진행의 선택 · 시청 기록은 표적 뒤만 자른다). 리플레이는 백로그를 다시 적지 않는다(`LineRecordPolicy`).

확인 (아미야)

- [ ] 컴파일 · EditMode 시험 — 새 시험 `RollbackHistoryTests` 넷.
- [ ] 줄에 머문 채 T를 누르면 그 줄이 처음부터 다시 돈다(몸짓 · 표정 · 이모지 · 대사).
- [ ] 여러 번 눌러도 백로그에 그 줄이 겹쳐 쌓이지 않는다.
- [ ] 장면의 첫 줄에서도 된다(R은 첫 줄에서 갈 곳이 없다).
- [ ] 선택지가 떠 있을 때 T를 누르면 마지막 줄이 다시 돌고 선택지가 다시 뜬다.
- [ ] R(한 줄 되감기)은 전과 같다.
- [ ] 재생 중에 모션 파일을 고쳐 저장한 뒤 T — 고친 움직임이 바로 나온다.

## 4단계 — 다시 읽은 뒤 지금 줄을 알아서 다시 튼다 (2026-11-29)

폴리싱의 한 바퀴는 "모션 툴에서 고쳐 저장한다 → 유니티가 그 줄을 새 움직임으로 다시 튼다"이다. 손은 모션 툴의 곡선에, 눈은 유니티 화면에 머문다.
3단계까지는 저장한 뒤 유니티 창을 눌러 T를 눌러야 했다.

- `WatchAuthorAssets`가 다시 읽어 넘긴 뒤 `ReplayCurrentLine`을 부른다 — T 키와 같은 길이다(표적을 지금 줄로 → 호스트가 장면을 다시 돈다).
- 모션과 이모지가 함께 바뀌었으면 둘 다 넘긴 뒤 한 번만 다시 튼다.
- 못 읽어서 옛 목록을 지킨 때에는 다시 틀지 않는다.
- 재생 중이 아니거나(타이틀 · 메뉴) 이미 되감는 중이면 아무 일도 하지 않는다.
- 인스펙터의 칸 `Replay Line When Author Assets Change`(작가 자산 묶음, 기본 켬)로 끈다 — 끄면 다시 읽기만 한다.
- 에디터에서만이다. 칸은 빌드에도 있지만 읽는 코드가 `#if UNITY_EDITOR` 안이다.

확인 (아미야)

- [ ] 줄에 머문 채, 유니티 창을 누르지 않고 모션 파일을 고쳐 저장하면 그 줄이 새 움직임으로 다시 돈다.
- [ ] 이어서 여러 번 고쳐 저장해도 매번 다시 돈다.
- [ ] 칸을 끄면 콘솔에 다시 읽었다는 줄만 뜨고 다시 돌지 않는다.
- [ ] 타이틀 화면에서 파일을 고쳐도 오류가 나지 않는다.

## Unity 확인 목록 — 1단계 (아미야)

- [ ] 컴파일이 된다.
- [ ] EditMode 시험이 통과한다 — 새 시험 셋: `MotionLibraryTests.TryParse는_못_읽은_문서와_모션이_0개인_문서를_가린다`, `EmojiCommandTests.TryParse는_못_읽은_문서와_읽은_문서를_가린다` · `Parse는_못_읽은_문서에_오류를_내고_빈_저장소를_준다`.
- [ ] 재생을 시작하면 전과 같이 돈다(모션 · 이모지가 나온다).
- [ ] 재생 중에 모션 툴에서 몸짓을 고쳐 저장하고 유니티로 돌아오면 콘솔에 `[작가 자산] 모션을 다시 읽었다 — N개`가 뜬다. 되감아 그 줄을 넘기면 고친 움직임이 나온다.
- [ ] 이모지를 고쳐 저장하면 `[작가 자산] 이모지를 다시 읽었다 — N개`가 뜨고, 다음 `emoji`부터 고친 것이 나온다.
- [ ] 재생 중에 모션 파일을 메모장으로 열어 깨뜨려 저장하면(괄호 하나를 지운다) 오류 두 줄이 뜨고 몸짓은 전과 같이 돈다. 되돌려 저장하면 다시 읽었다는 줄이 뜬다.
- [ ] 등가성 하네스를 켠 채로 같은 일을 해도 새로 어긋난 줄이 생기지 않는다.

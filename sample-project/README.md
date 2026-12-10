# sample-project — 시험용 프로젝트 폴더

플레이어(빌드한 실행 파일)와 유니티 에디터의 재생이 **유니티 바깥의 폴더**를 읽는 길을 확인하려고 둔 작은 프로젝트 폴더다
(`docs/PLAN_player.md` §4 · §7.1).

```
sample-project/
  game/                              플레이어가 읽는 자리
    motions.json · emojis.json       어휘 몸짓 · 이모지
    story/realtest/
      *.progression.json             챕터 넷(카드 넷)
      *.yarn                         대본 넷
      realtest.motions.json          더 읽을 모션 — 몸짓 hop 하나
```

- 내용은 `Assets/Dialogue`의 견본을 옮긴 것이다(2026-12-10). **두 벌이다 — 한쪽만 고치면 갈린다.**
- `hop`은 `motions.json`에서 떼어 `story/realtest/realtest.motions.json`에 두었다 — `*.motions.json`을 모두 읽는지 보려는 것이다
  (실영상 시험의 중간에 `motion s3 hop`이 있다).
- 그림 · 소리는 아직 플레이어 안에 구운 것을 쓴다(P4 · P5).
- 재생하면 이 폴더에 `player.log`(플레이어의 기록 — 정보 · 경고 · 오류)가 생긴다. 켤 때마다 새로 쓴다. Git에는 올리지 않는다(`*.log`).
- 프로젝트 파일(`ked-project.json`) · `stories/` · `assets/`는 아직 없다(P2부터).
- 재생하는 동안 0.5초마다 `game/`을 다시 훑는다 — 파일을 고치거나, 넣거나, 빼면 따라온다. 진행 JSON은 내용이 바뀌었을 때만 다시 싣는다.

## 줄로 가기

플레이어가 이 폴더를 읽고 있을 때, 이 폴더 바로 아래에 `player-request.json`을 쓰면 그 줄로 간다(0.5초 안쪽).

```json
{ "line": "line:Mirage_Tavern:6" }
```

- 실영상 시험의 대본에는 `#line:` 태그가 없어 줄 ID가 `line:<에피소드 이름>:<차례 — 0부터>`다. 넘침 시험(`overflow_test.yarn`)에는 태그가 있다.
- `{ "story": "realtest" }`는 그 이야기의 첫 챕터를 처음부터 튼다.
- 켤 때는 `--line <줄 ID>` · `--story <이야기>`로 같은 일을 한다.

## 읽히는 법

| | |
|---|---|
| 유니티 에디터 | 씬 `PresentationSample`의 `[VNAppBootstrap]` → **Project Folder** 칸에 `sample-project`를 적고 재생한다. 칸을 비우면 전과 같다(`Assets/Dialogue`) |
| 빌드한 플레이어 | `KedPlayer.exe --project <이 폴더의 절대 경로>` — PowerShell에서는 `.\KedPlayer.exe --project "<절대 경로>"`. 플레이어를 지을 때는 씬의 Project Folder 칸을 비운다 |

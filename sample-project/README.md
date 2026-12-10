# sample-project — 시험용 프로젝트 폴더

플레이어(빌드한 실행 파일)와 유니티 에디터의 재생이 **유니티 바깥의 폴더**를 읽는 길을 확인하려고 둔 작은 프로젝트 폴더다
(`docs/PLAN_player.md` §4 · §7.1).

```
sample-project/
  ked-project.json                   프로젝트 파일 — 이 폴더가 프로젝트임을 알린다
  .gitignore                         player.log · player-request.json · player.lock
  stories/dune_bazaar/               예제 「모래 시장」의 이야기 폴더 — 아래 절
    dune_bazaar.vnproject.json · story/   Story Director의 원고
    exported/                        Director가 저장할 때마다 다시 쓴다(진행 JSON · 대사 층 yarn/)
    staging/                         Story Tools의 연출 층 · compose.json
    runtime.target.json              Director가 진행 JSON을 보낼 곳(game/story/dune_bazaar)
  game/                              플레이어가 읽는 자리 — 툴이 쓴다
    motions.json · emojis.json       어휘 몸짓 · 이모지
    gestures.motions.json            몸짓 g01 ~ g16(예제가 쓴다)
    story/dune_bazaar/               예제의 진행 JSON · 게임용 Yarn(대사 + 연출)
    story/realtest/                  시험 대본 넷(원고 없음) · realtest.motions.json(몸짓 hop 하나)
  art-src/make_shapes.py             예제의 그림(도형)을 내는 스크립트
```

- 내용은 `Assets/Dialogue`의 견본을 옮긴 것이다(2026-12-10). **두 벌이다 — 한쪽만 고치면 갈린다.**
- `hop`은 `motions.json`에서 떼어 `story/realtest/realtest.motions.json`에 두었다 — `*.motions.json`을 모두 읽는지 보려는 것이다
  (실영상 시험의 중간에 `motion s3 hop`이 있다).
- 그림 · 소리는 아직 플레이어 안에 구운 것을 쓴다(P4 · P5). 예제의 그림을 고치면 플레이어를 다시 짓는다.
- 재생하면 이 폴더에 `player.log`(플레이어의 기록 — 정보 · 경고 · 오류)가 생긴다. 켤 때마다 새로 쓴다. Git에는 올리지 않는다(`*.log`).
- `assets/`는 아직 없다(그림 · 소리는 P4 · P5부터 프로젝트 폴더에서 읽는다).
- 재생하는 동안 0.5초마다 `game/`을 다시 훑는다 — 파일을 고치거나, 넣거나, 빼면 따라온다. 진행 JSON은 내용이 바뀌었을 때만 다시 싣는다.

## 줄로 가기

플레이어가 이 폴더를 읽고 있을 때, 이 폴더 바로 아래에 `player-request.json`을 쓰면 그 줄로 간다(0.5초 안쪽).

```json
{ "line": "line:Mirage_Tavern:6" }
```

- 실영상 시험의 대본에는 `#line:` 태그가 없어 줄 ID가 `line:<에피소드 이름>:<차례 — 0부터>`다. 넘침 시험(`overflow_test.yarn`)에는 태그가 있다.
- `{ "story": "realtest" }`는 그 이야기의 첫 챕터를 처음부터 튼다.
- 켤 때는 `--line <줄 ID>` · `--story <이야기>`로 같은 일을 한다.

## 예제 — 모래 시장 (`game/story/dune_bazaar`)

실제로 연출을 붙여 본 이야기 한 편을 재구성한 것이다(2026-12-10 — `docs/PLAN_player.md` D11). 글은 새로 썼고, 연출(몸짓 · 카메라 · 컷인 · 덮는 화면)은 붙여 본 그대로이며, 그림은 간단한 도형이다.

| | |
|---|---|
| 챕터 | `dune_bazaar_01` 「모래 시장 1편」 — 장면 넷(`bazaar` · `camp` · `tunnel` · `camp_2`), 에피소드 여덟, 대사 88줄 + 들름 4줄 |
| 갈림 | `camp_02` 끝의 선택지 둘(첫째가 스탯 `trust` +1) → 둘 다 `camp_03`으로 |
| 들름 | `tunnel_01` 가운데의 `dune_bazaar_01_tunnel_aside`(조건 없음) · `camp_2_02` 끝의 `dune_bazaar_01_camp_2_tip`(`trust >= 1`일 때만) |
| 몸짓 | `game/gestures.motions.json`(g01 ~ g16) — `*.motions.json`은 모두 읽는다 |
| 그림 | 인물 일곱(`maru` · `dain` · `seori` · `guard_white` · `raider_f` · `raider_m` · `traveler`) · 배경 다섯 · 컷인 판 넷 — `art-src/make_shapes.py`가 `Assets/Samples/Content`에 낸다. 그림은 아직 플레이어 안에 굽는다(P4 전) — 초상 DB와 역할 앵커에 항목이 들어 있다 |

- **이모지는 일부만 붙어 있다.** 견본의 이모지 정의는 셋(`star` · `question` · `twinkle`)뿐이라, 나머지 이모지 줄은 대본에 주석으로 남겼다(`// 이모지(정의가 생기면 되살린다): …` — 26곳). 정의가 생기면 주석을 푼다.
- 화면 번쩍임은 견본에 있는 프리셋으로 바꿔 적었다(`hit` · `soft`).
- 줄 ID는 `line:db01_001` ~ `line:db01_088`(차례대로), 들름은 `line:db01_a01` · `a02` · `b01` · `b02`.

줄로 가기를 확인하는 줄(`--line <줄 ID>` 또는 요청 파일):

| 줄 | 닿는 길 | 기대 |
|---|---|---|
| `line:db01_008` | 장면의 첫 에피소드 가운데 | 시장 거리, 다인의 긴 대사에 선다 |
| `line:db01_018` | 장면 안의 자동 간선 하나를 지난다(`bazaar_01` → `bazaar_02`) | 마루의 「아하!」에 선다 |
| `line:db01_044` | 자동 간선과 선택지 간선을 지난다(`camp_01` → `camp_02` → `camp_03`) | 선택지를 묻지 않고 서리의 「그 설마야」에 선다 |
| `line:db01_a02` | 조건 없는 들름 안 | 굴, 다인의 「수레는 못 지나가겠군요」에 선다 |
| `line:db01_058` | 들름을 지난 뒤의 줄 | 굴, 약탈자 둘이 선 서리의 대사에 선다 |
| `line:db01_b02` | 조건이 붙은 들름 안(`trust >= 1`) | 줄로 가기는 새 회차(스탯 초기값)라 조건이 맞지 않는다 — 그 줄에 서지 못하고 챕터의 끝까지 가서 「챕터 끝」 카드가 뜬다(12-10 확인 — `docs/PLAN_player.md` §7.4) |

### 이야기 폴더 — 툴로 여는 법 (`stories/dune_bazaar`)

`game/story/dune_bazaar`의 대본은 **대사 층(`exported/yarn`)과 연출 층(`staging`)을 합친 것**이다. 손으로 고치지 않는다.

| 툴 | 여는 것 | 하는 일 |
|---|---|---|
| Story Director | `stories/dune_bazaar/dune_bazaar.vnproject.json` | 대사 · 갈림을 고친다. 저장하면 `exported/`를 다시 쓰고, 진행 JSON을 `game/story/dune_bazaar`로 보낸다(`runtime.target.json`) |
| Story Tools | `stories/dune_bazaar/staging`(폴더) | 연출을 고친다. 고칠 때마다 대사 층과 합쳐 `game/story/dune_bazaar`에 쓴다(`staging/compose.json`) |
| 명령줄 | `st compose sample-project/stories/dune_bazaar/staging` | 합치기만 한 번 돌린다 |

- 자리는 모두 프로젝트 안의 상대 경로다 — PC마다 정할 것이 없다. `runtime.target.json`은 보통 PC마다의 파일이지만 여기서는 상대 경로라 함께 올렸다(툴이 프로젝트를 스스로 알게 되면 걷는다 — `docs/PLAN_player.md` §7.4의 4).
- 원고의 짜임: 에피소드 여덟 · 선택지 간선 둘(`camp_02` → `camp_03`) · 스탯 `trust` · 조건 「trust 1 이상」 · 분기 카드 둘(`dune_bazaar_01_tunnel_aside` — 조건 없음, `dune_bazaar_01_camp_2_tip` — 조건 있음).
- 들름(`<<detour>>`)은 대사 층에서 그 줄 바로 앞에 선다. 연출 층에서는 들름과 그 줄 사이에 그 줄의 명령이 있다.
- 원고 · `exported/` · 지문(`exported/.delivered.json` · `staging/.composed.json`)은 툴이 적은 그대로 올린다(12-10에 Director와 Story Tools로 열어 저장한 것이다). 스탯의 표시 이름은 Director에 없어 키(`trust`)가 그대로 보인다.
- 몸짓의 저작본(Character Rig)은 이 프로젝트에 없다 — `game/gestures.motions.json`은 게임 파일만 실었다.

## 읽히는 법

| | |
|---|---|
| 유니티 에디터 | 씬 `PresentationSample`의 `[VNAppBootstrap]` → **Project Folder** 칸에 `sample-project`를 적고 재생한다. 칸을 비우면 전과 같다(`Assets/Dialogue`) |
| 빌드한 플레이어 | `KedPlayer.exe --project <이 폴더의 절대 경로>` — PowerShell에서는 `.\KedPlayer.exe --project "<절대 경로>"`. 플레이어를 지을 때는 씬의 Project Folder 칸을 비운다 |

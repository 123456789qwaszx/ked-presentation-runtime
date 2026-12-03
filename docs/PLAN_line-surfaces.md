# 글이 서는 방식 — 표면과 덩이

2026-12-03 · 상태: 본체(4a)까지. 예제 화면(쌓이는 글 · 메신저)은 이어서 넣는다.

## 1. 왜

줄의 글이 서는 방식은 하나가 아니다 — 대사창, 화면에 쌓이는 글, 메신저의 말풍선. 거의 모든 비주얼 노벨이 쓴다.
이것을 대사창의 "종류"마다 본체의 `if`로 가르면, 방식 하나를 더할 때마다 컨트롤러 · 뷰 계약 · 줄 흐름을 여러 곳 고치게 된다.
그래서 방식마다 **표면** 하나를 두고, 본체는 표면의 계약만 안다.

## 2. 표면과 덩이

- **표면**(`IPresentationLineSurface`) — 글이 서는 곳 하나. 그 종류의 줄을 다루는 법을 답하고(`TraitsOf` — 타자기를 쓰는가 · 줄을 모으는가 · 화자 이름까지 글인가), 줄을 얹는다(`ShowLine`). 보이기 · 감추기 · 페이드는 모든 표면이 같다(`IPresentationLineSurfaceView`).
- **표**(`LineSurfaceTable`) — 종류 → 표면. 조립이 채운다: 기본 표면(대사창) 하나와, 종류마다 따로 서는 표면. 올리지 않은 종류의 줄은 대사창에 선다.
- **덩이** — 같은 종류의 줄이 이어지는 동안 모이는 줄들(`SurfaceRunLine` — 화자 · 글 · 줄 태그). 본체의 대사창 상태(`DialogueSurfaceState`)가 쥔다: 그리는 줄도, 되감기 · 로드가 그리지 않고 지나가는 줄도 적는다. 그래서 표적 줄에서 덩이가 일반 재생과 같다. 다른 종류의 줄이 오거나 장면이 바뀌면 끝난다.
- 덩이의 줄을 어떻게 읽는가는 표면이 정한다 — 쌓이는 글은 이름까지 든 글만 쓰고, 메신저는 화자와 태그에서 말풍선을 푼다(`MessengerRun`).

컨트롤러(`DialogueBoxPresentationController`)가 하는 일: 종류를 푼다 → 표에서 표면을 찾는다 → 성질을 묻는다 → 덩이에 적는다 → 전환을 돌린다 → `ShowLine`.

## 3. 고르는 법 — 줄 태그

모든 줄이 제 표면을 줄 태그로 든다. 태그가 없으면 대사창이다. 구간을 여닫는 명령은 없다 — 같은 종류의 줄이 이어지는 동안이 구간이다.

| 표면 | 태그 | 표면 · 화면의 계약 |
|---|---|---|
| 대사창 | (없음) · `#portrait` · `#thought` … — 배치는 배치 DB | `DialogueBoxSurface` · `IPresentationDialogueBoxView` |
| 쌓이는 글 | `#stack` | `StackSurface` · `IPresentationStackView` |
| 메신저 | `#msg`로 시작하는 태그 | `MessengerSurface` · `IPresentationMessengerView` |

메신저의 태그:

```
#msg                     말풍선
#msg=system              시스템 안내 글
#msg=sticker:<그림 키>    이모티콘
#msg=photo:<그림 키>      사진
#msg_now                 입력 표시 · 드러남 없이 바로
#msg_typing=<초>         이 줄 앞 입력 표시의 길이

대화의 첫 줄에만 — 방의 설정:
#msg_me=<화자 이름>       "나" — 이 화자의 말풍선이 오른쪽에 선다
#msg_room=<이름>          머리글의 방 · 상대 이름
#msg_status=<글>          이름 아래 상태 글
#msg_avatar=<키>          머리글 초상
#msg_back=<바탕>          dim · dim:<밝기 비> · black · keep
```

줄의 꼬리표는 `#`에서만 끊긴다 — 값에 빈칸을 써도 된다(`#msg_room=늦은 밤의 방`).

## 4. 새 표면을 더하려면

1. 종류를 `DialogueBoxKind`에 더한다(줄 태그는 종류 이름 그대로 — 파서를 고치지 않는다).
2. 화면의 계약(`IPresentationLineSurfaceView`를 잇는 인터페이스)과 표면(`IPresentationLineSurface`)을 쓴다.
3. 조립에서 표에 올린다(`LineSurfaceTable.Register`).

컨트롤러 · 줄 흐름은 고치지 않는다.

## 5. 단계

| | 무엇 | 상태 |
|---|---|---|
| 4a | 본체 — 표면의 계약 · 표 · 덩이 · 대사창 / 쌓이는 글 / 메신저의 표면. 조립은 대사창만 올린다(화면이 아직 없다) | 구현(2026-12-03) — 화면은 그대로 |
| 4b | 쌓이는 글의 예제 화면(`PlayStackPanel` · `KedStackView`) — 조립이 `Stack`에 올린다 | 구현(2026-12-03) |
| 4c | 메신저의 예제 화면(`PlayMessengerPanel` · `PlayMessengerRow` · `PlayMessengerAvatar` · `KedMessengerView`) — 조립이 `Messenger`에 올린다 | 구현(2026-12-03) |

예제 화면 둘은 다른 화면처럼 **빌더가 프리팹에 굽는다**(`PlaySpec.BuildStack` · `BuildMessenger` — Tools/Ked UI/Build Sample UI).
화면 코드는 프리팹의 칸을 `PlayScreen.Refs`로 받는다. 프리팹에 그 칸이 없으면(다시 굽기 전) 화면이 없는 것으로 보고, 그 줄은 대사창에 선다.

- 그림은 새로 만들지 않았다 — 예제 UI의 둥근 면 · 단색(`surface_white` · `pixel_white`)에 `KedColors`의 색만 칠한다. 원은 둥근 면의 반지름을 크기의 절반으로 준 것이다.
- 메신저의 자리 · 크기는 틀(1920×886 px)의 숫자다. 틀을 화면 높이에 맞춰 통째로 늘인다.
- 초상 그림(`Resources/Messenger/Avatars/<화자 이름>`) · 이모티콘과 사진(`Resources/Messenger/Images/<그림 키>`)은 예제에 없다 — 없으면 이름의 첫 글자와 글 말풍선이 선다.

## 6. 손으로 보는 시험 대본

공개 저장소에는 대본을 두지 않는다. 아래를 대본 폴더(`Assets/Dialogue`)에 `.yarn`으로 두고 재생해 본다 — 지어낸 글이다.

```yarn
title: Surface_Test
---
<<at in shot_reset 0fr>>
안내: [beat=in/]쌓이는 글 앞의 대사창 줄.
기록: 쌓이는 글의 첫째 줄 #stack
담당: 둘째 줄이 오면 첫째 줄이 흐려진다 #stack
셋째 줄까지 쌓인 뒤 되감아도 앞 줄이 남아야 한다. #stack
안내: 쌓이는 글 뒤의 대사창 줄 — 쌓인 글은 사라진다.
하루: 첫 말풍선은 위에서부터 찬다 #msg #msg_me=하루 #msg_room=늦은 밤의 방 #msg_status=자리 비움 #msg_avatar=group
하루: 이어 보내면 초상이 아래로 내려간다 #msg
미도: 받은 말풍선은 왼쪽에 선다 #msg
미도: (이모티콘) #msg=sticker:sample_joy
소라: 이 줄은 길어서 두 줄로 넘어가야 한다. 말풍선 폭은 정해진 데까지 넓어지고 그 뒤로는 줄을 바꾼다 #msg
하루: 그게 아니라 #msg
하루: 여기서부터 넘쳐서 위가 잘린다 #msg
소라: 응 #msg
시스템 안내 글은 말풍선 없이 가운데에 선다. #msg=system
하루: 바로 뜨는 말풍선 #msg_now
미도: 마지막 줄 #msg
안내: 메신저 뒤의 대사창 줄.
???: 검은 바탕 · 익명 머리글 #msg #msg_me=??? #msg_room=익명 #msg_avatar=anonymous #msg_back=black
누군가: 상태 글이 없는 방 #msg
넷째 줄 — 바로 뒤에 메신저가 온다. #stack
미도: 쌓이는 글 바로 뒤의 첫 말풍선 #msg #msg_me=하루 #msg_room=이어지는 시험
하루: 앞의 쌓인 글은 대화에 섞이지 않는다 #msg
안내: 시험 끝.
===
```

볼 것:

- 쌓이는 글 — 앞 줄이 흐리게 남는가 · 지금 줄이 그 아래에서 타자로 열리는가 · 대사창 줄로 돌아오면 사라지는가.
- 메신저 — 머리글(초상의 글자 · 방 이름 · 상태 글)과 구분선 · 좌우 말풍선 · 초상이 묶음의 마지막에만 서는가 · 입력 표시(점 셋) 뒤에 말풍선이 서는가 ·
  두 줄 말풍선 · 시스템 글 · 위에서부터 차다가 넘치면 위로 밀리는가 · 닫으면 대사창으로 돌아오는가 · 검은 바탕.
- 둘 다 — 되감기와 백로그 점프로 도중 줄에 닿아도 앞의 것이 서는가 · 조작 버튼이 가려지지 않는가.

## 7. 대사창의 틀 — 자막과 판 없는 대사 (2026-12-03)

위아래의 검은 띠를 글의 모양에서 떼어 화면 연출로 옮기면서(`screen_bars` — docs/PLAN_screen-cover.md §8), 띠에 묶여 있던 글의 모양을 둘로 나눴다.
둘 다 **대사창 표면에 서는 종류**이고, 모양은 그 배치 항목(`DialogueSurfaceLayoutPresetDBSO.Entry`)의 값이다 — 코드가 종류 이름으로 가르지 않는다.

| 줄 태그 | 종류 | 모양 | 배치 항목의 값 |
|---|---|---|---|
| `#caption` | `Caption = 2`(옛 `LetterBox` — 이름만 바꿨다) | 대사창 그림 없이 아래 가운데에 「화자 : 글」. 화자가 없으면 글만. 한 번에 선다 | `frame = None` · `nameInLine` |
| `#bare` | `Bare = 9` | 대사창 그림 · 이름표 판 없이 왼쪽 아래에 이름, 가는 선, 글. 글 뒤에 그늘. 타자기 · 넘김은 보통 대사와 같다 | `frame = Rule` |

- `frame`(`DialogueBoxFrame`) — `Box`(대사창 그림과 이름표 판 — 기본) · `None`(글만) · `Rule`(가는 선과 그늘). 그림은 화면(뷰)이 정한다.
- `nameInLine` — 이름표 대신 글 앞에 「화자 : 」를 붙인다(`DialogueBoxSurface`). 그 줄은 타자기 없이 한 번에 선다 — 타자기는 줄의 글을 다시 써 넣어 붙인 이름을 지운다.
- `#letterbox`는 걷었다. 띠가 필요하면 `screen_bars`를 따로 쓴다.
- 예제 화면: 빌더(`PlaySpec.BuildDialogue`)가 가는 선(`DialogueRule`)과 그늘(`DialogueShade`)을 프리팹에 굽고, `PlayDialogueBox`가 틀에 따라 켜고 끈다. 프리팹을 다시 구워야 한다.
- 자리 · 크기는 원본에서 잰 값을 예제 판(1600×900)으로 옮긴 것이다(`KedSurfaceLayoutPresetDB`의 `caption_bottom` · `bare_bottom`).

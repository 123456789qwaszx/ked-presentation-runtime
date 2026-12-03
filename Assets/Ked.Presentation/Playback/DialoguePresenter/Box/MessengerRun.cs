using System;
using System.Collections.Generic;
using System.Globalization;

public enum MessengerSide
{
    Left = 0,   // 내가 아닌 화자
    Right = 1,  // 나
}

// 말풍선 자리에 서는 것의 종류. 줄 태그가 정한다(MessengerLineTag) — 태그가 없으면 글이다.
public enum MessengerEntryKind
{
    Text = 0,     // 말풍선
    System = 1,   // 시스템 안내 글 — 말풍선 없이 가운데 (#msg=system)
    Sticker = 2,  // 이모티콘 그림 (#msg=sticker:<그림 키>)
    Photo = 3,    // 사진 첨부 (#msg=photo:<그림 키>)
}

public readonly struct MessengerEntry
{
    // 대본의 화자 이름(없으면 빈 문자열). 아바타 · 묶음의 키.
    public readonly string Speaker;
    public readonly string Text;
    public readonly MessengerSide Side;
    public readonly MessengerEntryKind Kind;

    // 이모티콘 · 사진의 그림 키(대소문자 그대로). 그 밖에는 빈 문자열.
    public readonly string ImageKey;

    // 입력 표시('…')와 드러남 없이 바로 선다 (#msg_now) — 열 때 이미 떠 있는 말풍선.
    public readonly bool Instant;

    // 이 줄 앞의 입력 표시 길이(초). 음수면 뷰의 기본값 (#msg_typing=<초>).
    public readonly float TypingSeconds;

    public MessengerEntry(string speaker, string text, MessengerSide side)
        : this(speaker, text, side, MessengerEntryKind.Text, string.Empty, false, -1f)
    {
    }

    public MessengerEntry(
        string speaker,
        string text,
        MessengerSide side,
        MessengerEntryKind kind,
        string imageKey,
        bool instant,
        float typingSeconds)
    {
        Speaker = speaker;
        Text = text;
        Side = side;
        Kind = kind;
        ImageKey = imageKey ?? string.Empty;
        Instant = instant;
        TypingSeconds = typingSeconds;
    }
}

// 메신저 화면의 바탕 — 무대를 어떻게 두나.
public enum MessengerBackdrop
{
    Dim = 0,    // 무대를 둔 채 어둡게 (dim · dim:<밝기 비>)
    Black = 1,  // 검은 화면 (black)
    Keep = 2,   // 무대 그대로 (keep)
}

// 대화 하나의 머리글과 바탕. 대화 첫 줄의 태그에서 온다(MessengerLineTag.ParseRoom).
public readonly struct MessengerHeader
{
    public static readonly MessengerHeader Empty =
        new(string.Empty, string.Empty, string.Empty, MessengerBackdrop.Dim, -1f);

    public readonly string Title;    // 방 · 상대 이름
    public readonly string Status;   // 이름 아래 상태 글(없으면 빈 문자열)
    public readonly string Avatar;   // 머리글 초상의 키 — 인물 이름 · anonymous · group(없으면 빈 문자열)
    public readonly MessengerBackdrop Backdrop;

    // Dim일 때 무대의 밝기 비(0~1). 음수면 뷰의 기본값.
    public readonly float DimLevel;

    public MessengerHeader(string title, string status, string avatar, MessengerBackdrop backdrop, float dimLevel)
    {
        Title = title ?? string.Empty;
        Status = status ?? string.Empty;
        Avatar = avatar ?? string.Empty;
        Backdrop = backdrop;
        DimLevel = dimLevel;
    }

    // 태그의 값 → 머리글. 적지 않은 것은 빈 문자열이다("-"도 빈 칸으로 읽는다).
    //   back: dim · dim:0.84 · black · keep. 모르는 값은 dim으로 가고 false를 돌려준다(부른 쪽이 경고).
    public static bool TryParse(string title, string status, string avatar, string back, out MessengerHeader header)
    {
        bool ok = TryParseBackdrop(back, out MessengerBackdrop backdrop, out float dimLevel);
        header = new MessengerHeader(Blank(title), Blank(status), Blank(avatar), backdrop, dimLevel);
        return ok;
    }

    private static bool TryParseBackdrop(string raw, out MessengerBackdrop backdrop, out float dimLevel)
    {
        backdrop = MessengerBackdrop.Dim;
        dimLevel = -1f;

        string token = Blank(raw).ToLowerInvariant();

        if (token.Length == 0 || token == "dim")
            return true;

        if (token == "black")
        {
            backdrop = MessengerBackdrop.Black;
            return true;
        }

        if (token == "keep")
        {
            backdrop = MessengerBackdrop.Keep;
            return true;
        }

        if (token.StartsWith("dim:", StringComparison.Ordinal) || token.StartsWith("dim=", StringComparison.Ordinal))
        {
            if (float.TryParse(token.Substring(4), NumberStyles.Float, CultureInfo.InvariantCulture, out float level)
                && level >= 0f && level <= 1f)
            {
                dimLevel = level;
                return true;
            }
        }

        return false;
    }

    private static string Blank(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        string trimmed = raw.Trim();
        return trimmed == "-" ? string.Empty : trimmed;
    }
}

// 메신저 줄의 태그 — #msg로 시작하는 태그가 있는 줄이 메신저 줄이다(DialogueBoxKindParser). 이어지는 동안이 한 대화다.
//
//   #msg                     말풍선
//   #msg=system              시스템 안내 글
//   #msg=sticker:<그림 키>    이모티콘
//   #msg=photo:<그림 키>      사진
//   #msg_now                 입력 표시 · 드러남 없이 바로
//   #msg_typing=<초>         이 줄 앞 입력 표시의 길이
//
// 대화의 첫 줄에만 — 방의 설정(적지 않은 것은 빈 값 · 바탕 dim):
//   #msg_me=<화자 이름>       "나" — 이 화자의 말풍선이 오른쪽에 선다
//   #msg_room=<이름>          머리글의 방 · 상대 이름
//   #msg_status=<글>          이름 아래 상태 글
//   #msg_avatar=<키>          머리글 초상
//   #msg_back=<바탕>          dim · dim:<밝기 비> · black · keep
// 줄의 꼬리표는 '#'에서만 끊긴다(굽기 — YarnCommandTextExtractor.StripTags) — 값에 빈칸을 써도 된다(#msg_room=늦은 밤의 방).
//
// 박스 태그의 정규화(DialogueBoxTagNormalizer)를 쓰지 않는다 — 그림 키는 대소문자를 지켜야 한다.
// 앞머리(msg…)만 대소문자를 가리지 않는다. '='와 ':'는 첫 구분자에서 같다.
public static class MessengerLineTag
{
    public static void Parse(
        string[] metadata,
        out MessengerEntryKind kind,
        out string imageKey,
        out bool instant,
        out float typingSeconds)
    {
        kind = MessengerEntryKind.Text;
        imageKey = string.Empty;
        instant = false;
        typingSeconds = -1f;

        if (metadata == null)
            return;

        for (int i = 0; i < metadata.Length; i++)
        {
            string tag = metadata[i];

            if (string.IsNullOrWhiteSpace(tag))
                continue;

            tag = tag.Trim().TrimStart('#');

            if (tag.Equals("msg_now", StringComparison.OrdinalIgnoreCase))
            {
                instant = true;
                continue;
            }

            if (TryValue(tag, "msg_typing", out string seconds))
            {
                if (float.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f)
                    typingSeconds = value;

                continue;
            }

            if (!TryValue(tag, "msg", out string body))
                continue;

            if (body.Equals("system", StringComparison.OrdinalIgnoreCase))
            {
                kind = MessengerEntryKind.System;
            }
            else if (TryValue(body, "sticker", out string sticker) && sticker.Length > 0)
            {
                kind = MessengerEntryKind.Sticker;
                imageKey = sticker;
            }
            else if (TryValue(body, "photo", out string photo) && photo.Length > 0)
            {
                kind = MessengerEntryKind.Photo;
                imageKey = photo;
            }
        }
    }

    /// <summary>
    /// 대화 첫 줄의 태그에서 방의 설정을 읽는다 — "나"와 머리글 · 바탕. 적지 않은 것은 빈 값이다.
    /// 바탕의 값을 모르면 dim으로 가고 false를 돌려준다.
    /// </summary>
    public static bool ParseRoom(string[] metadata, out string me, out MessengerHeader header)
    {
        me = string.Empty;
        string room = null, status = null, avatar = null, back = null;

        if (metadata != null)
        {
            for (int i = 0; i < metadata.Length; i++)
            {
                string tag = metadata[i];

                if (string.IsNullOrWhiteSpace(tag))
                    continue;

                tag = tag.Trim().TrimStart('#');

                if (TryValue(tag, "msg_me", out string value))
                    me = value;
                else if (TryValue(tag, "msg_room", out value))
                    room = value;
                else if (TryValue(tag, "msg_status", out value))
                    status = value;
                else if (TryValue(tag, "msg_avatar", out value))
                    avatar = value;
                else if (TryValue(tag, "msg_back", out value))
                    back = value;
            }
        }

        return MessengerHeader.TryParse(room, status, avatar, back, out header);
    }

    // "이름=값" · "이름:값" → 값. 이름은 대소문자를 가리지 않는다.
    private static bool TryValue(string tag, string name, out string value)
    {
        value = string.Empty;

        if (tag.Length <= name.Length || !tag.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            return false;

        char separator = tag[name.Length];

        if (separator != '=' && separator != ':')
            return false;

        value = tag.Substring(name.Length + 1).Trim();
        return true;
    }
}

// 메신저 대화 하나 — 덩이(이어지는 메신저 줄)를 말풍선 목록과 머리글로 푼다.
//
// 화면이 아니라 데이터다. 메신저 뷰는 이 목록을 그리기만 한다.
// 덩이는 대사창 상태(DialogueSurfaceState)가 쥔다 — 그리는 줄 · 시크가 지나가는 줄 모두 적으므로,
// 되감기 · 로드로 닿은 줄에서도 대화가 일반 재생과 같다. 저장하지 않는다. 장면 경계에서 비워진다.
public static class MessengerRun
{
    /// <summary>
    /// 덩이의 줄들을 말풍선으로 푼다 — before(앞 줄들, 오래된 것부터) 뒤에 current(지금 줄).
    /// 방의 설정("나" · 머리글 · 바탕)은 대화의 첫 줄의 태그에서 읽는다(MessengerLineTag.ParseRoom).
    /// entries는 비우고 채운다. 바탕의 값을 모르면 false(dim으로 간다 — 부른 쪽이 경고한다).
    /// </summary>
    public static bool Build(
        IReadOnlyList<SurfaceRunLine> before,
        in SurfaceRunLine current,
        List<MessengerEntry> entries,
        out MessengerHeader header)
    {
        entries.Clear();

        bool hasBefore = before != null && before.Count > 0;
        SurfaceRunLine first = hasBefore ? before[0] : current;

        bool ok = MessengerLineTag.ParseRoom(first.Tags, out string me, out header);

        if (hasBefore)
        {
            for (int i = 0; i < before.Count; i++)
                entries.Add(EntryOf(before[i], me));
        }

        entries.Add(EntryOf(current, me));

        return ok;
    }

    // 줄 하나 → 말풍선. 화자가 "나"와 같으면 오른쪽이다. 종류와 뜨는 방식은 줄 태그에서 읽는다.
    private static MessengerEntry EntryOf(in SurfaceRunLine line, string me)
    {
        string name = Normalize(line.Speaker);

        MessengerSide side = name.Length > 0 && string.Equals(name, me, StringComparison.Ordinal)
            ? MessengerSide.Right
            : MessengerSide.Left;

        MessengerLineTag.Parse(
            line.Tags,
            out MessengerEntryKind kind,
            out string imageKey,
            out bool instant,
            out float typingSeconds);

        return new MessengerEntry(name, line.Text ?? string.Empty, side, kind, imageKey, instant, typingSeconds);
    }

    private static string Normalize(string name)
        => string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
}

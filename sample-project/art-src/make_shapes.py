"""견본 예제 「모래 시장」의 그림을 간단한 도형으로 만든다.

  python3 sample-project/art-src/make_shapes.py        (저장소 뿌리에서)

내는 곳은 유니티 프로젝트의 견본 폴더다 — 그림은 아직 플레이어 안에 굽는다(docs/PLAN_player.md P4 전).
  Assets/Samples/Content/Portraits/<인물>/<옷>/<표정>.png     인물 — 몸 도형 + 표정 기호
  Assets/Samples/Content/Resources/Backgrounds/<키>.png        배경
  Assets/Samples/Content/Resources/CutInPanels/<키>.png        컷인 판
.meta는 같은 폴더의 견본 그림 것을 본떠 낸다(GUID는 경로에서 만든다 — 다시 내도 같다).
그림을 낸 뒤 유니티에서 초상 DB를 다시 굽는다.
"""
import hashlib, math, os, re
from PIL import Image, ImageDraw

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
CONTENT = os.path.join(ROOT, 'Assets', 'Samples', 'Content')
SS = 2  # 크게 그려 줄인다(가장자리를 부드럽게)

# 인물: 키 → (폭, 높이, 몸 색, 몸 모양, 옷마다 표정 번호)
CHARACTERS = {
    'maru':        (1660, 1845, (240, 150, 60),  'round',   {'a': range(2, 32), 'b': range(2, 17)}),
    'dain':        (780,  1845, (60, 80, 150),   'box',     {'a': range(2, 17)}),
    'seori':       (1512, 2022, (40, 160, 160),  'tri',     {'a': range(2, 16)}),
    'guard_white': (944,  1845, (235, 235, 240), 'round',   {'a': range(2, 9)}),
    'raider_f':    (1352, 1845, (200, 60, 60),   'diamond', {'a': range(2, 9)}),
    'raider_m':    (972,  1845, (160, 40, 50),   'diamond', {'a': range(2, 9)}),
    'traveler':    (944,  1845, (240, 150, 190), 'round',   {'a': range(2, 9)}),
}
INK = (40, 36, 48, 255)


def guid(path):
    return hashlib.md5(path.replace('\\', '/').encode('utf-8')).hexdigest()


def write_meta(path, template):
    rel = os.path.relpath(path, ROOT)
    text = open(template, encoding='utf-8', newline='').read()
    text = re.sub(r'(?m)^guid: \w+', 'guid: ' + guid(rel), text, count=1)
    text = re.sub(r'spriteID: \w+', 'spriteID: ' + guid(rel + '#sprite'), text)
    open(path + '.meta', 'w', encoding='utf-8', newline='').write(text)


def ensure_folder(path, template):
    if not os.path.isdir(path):
        os.makedirs(path)
    if not os.path.exists(path + '.meta'):
        write_meta(path, template)


def shade(color, k):
    return tuple(max(0, min(255, int(c * k))) for c in color) + (255,)


def draw_face(d, cx, cy, r, n):
    """표정 번호마다 눈 · 눈썹 · 입이 다르다 — 번호가 곧 표정이다."""
    w = int(max(6, r // 9))
    ex, ey, er = r * 0.42, -r * 0.12, r * 0.13
    eye, mouth, brow = n % 5, n % 7, n % 3
    for side in (-1, 1):
        x, y = cx + side * ex, cy + ey
        if eye == 0:    # 점
            d.ellipse([x - er, y - er, x + er, y + er], fill=INK)
        elif eye == 1:  # 웃는 눈
            d.arc([x - er * 1.4, y - er, x + er * 1.4, y + er * 1.6], 200, 340, fill=INK, width=w)
        elif eye == 2:  # 크게 뜬 눈
            d.ellipse([x - er * 1.5, y - er * 1.5, x + er * 1.5, y + er * 1.5], fill=(255, 255, 255, 255), outline=INK, width=w)
            d.ellipse([x - er * 0.6, y - er * 0.6, x + er * 0.6, y + er * 0.6], fill=INK)
        elif eye == 3:  # 반쯤 감은 눈
            d.line([x - er * 1.4, y, x + er * 1.4, y], fill=INK, width=w)
        else:           # 질끈
            d.line([x - side * er * 1.3, y - er, x + side * er * 0.9, y, x - side * er * 1.3, y + er], fill=INK, width=w, joint='curve')
        by = y - er * 2.6
        if brow == 1:   # 치켜든 눈썹
            d.line([x - er * 1.3, by - side * er * 0.7, x + er * 1.3, by + side * er * 0.7], fill=INK, width=w)
        elif brow == 2: # 찌푸린 눈썹
            d.line([x - er * 1.3, by + side * er * 0.7, x + er * 1.3, by - side * er * 0.7], fill=INK, width=w)
    mx, my, mw = cx, cy + r * 0.38, r * 0.34
    if mouth == 0:
        d.arc([mx - mw, my - mw, mx + mw, my + mw * 0.6], 20, 160, fill=INK, width=w)
    elif mouth == 1:
        d.line([mx - mw * 0.8, my, mx + mw * 0.8, my], fill=INK, width=w)
    elif mouth == 2:
        d.ellipse([mx - mw * 0.4, my - mw * 0.5, mx + mw * 0.4, my + mw * 0.5], fill=INK)
    elif mouth == 3:
        d.arc([mx - mw, my, mx + mw, my + mw * 1.4], 200, 340, fill=INK, width=w)
    elif mouth == 4:
        d.chord([mx - mw, my - mw * 0.9, mx + mw, my + mw * 0.9], 0, 180, fill=INK)
    elif mouth == 5:
        pts = [(mx - mw + i * mw * 0.5, my + (mw * 0.25 if i % 2 else -mw * 0.25)) for i in range(5)]
        d.line(pts, fill=INK, width=w, joint='curve')
    else:
        d.ellipse([mx - mw * 0.2, my - mw * 0.2, mx + mw * 0.2, my + mw * 0.2], fill=INK)


def draw_character(key, outfit, n):
    w, h, color, shape, _ = CHARACTERS[key]
    W, H = w * SS, h * SS
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    line = int(max(8, W // 90))
    cx = W / 2
    r = min(W * 0.36, H * 0.17)          # 머리
    head_y = H * 0.06 + r
    top, bottom = head_y + r * 0.7, H * 0.995
    bw = min(W * 0.46, r * 1.9)          # 몸의 반 폭
    body, edge = color + (255,), shade(color, 0.6)
    if shape == 'round':
        d.rounded_rectangle([cx - bw, top, cx + bw, bottom + bw], radius=bw, fill=body, outline=edge, width=line)
    elif shape == 'box':
        d.rounded_rectangle([cx - bw * 0.8, top, cx + bw * 0.8, bottom + line], radius=bw * 0.15, fill=body, outline=edge, width=line)
    elif shape == 'tri':
        d.polygon([(cx, top - r * 0.2), (cx + bw, bottom), (cx - bw, bottom)], fill=body, outline=edge, width=line)
    else:
        mid = (top + bottom) / 2
        d.polygon([(cx, top - r * 0.2), (cx + bw, mid), (cx + bw * 0.55, bottom), (cx - bw * 0.55, bottom), (cx - bw, mid)], fill=body, outline=edge, width=line)
    if outfit == 'b':                    # 둘째 옷 — 목에 띠를 두른다
        d.rounded_rectangle([cx - bw * 0.75, top + r * 0.25, cx + bw * 0.75, top + r * 0.7], radius=r * 0.2, fill=(250, 240, 200, 255), outline=edge, width=line)
    if key == 'maru':                    # 뾰족한 귀 둘
        for side in (-1, 1):
            d.polygon([(cx + side * r * 0.95, head_y - r * 0.35), (cx + side * r * 0.75, head_y - r * 1.35), (cx + side * r * 0.2, head_y - r * 0.9)], fill=body, outline=edge, width=line)
    if key.startswith('raider'):         # 두건
        d.pieslice([cx - r * 1.08, head_y - r * 1.08, cx + r * 1.08, head_y + r * 1.08], 180, 360, fill=shade(color, 0.45))
    d.ellipse([cx - r, head_y - r, cx + r, head_y + r], fill=shade(color, 1.12), outline=edge, width=line)
    if key.startswith('raider'):
        d.pieslice([cx - r, head_y - r, cx + r, head_y + r], 200, 340, fill=shade(color, 0.45))
    draw_face(d, cx, head_y + r * 0.1, r, n)
    # 색이 몇 안 되는 그림이다 — 팔레트 PNG로 줄여 저장소를 가볍게 둔다(투명도는 지킨다).
    return img.resize((w, h), Image.LANCZOS).quantize(colors=64, method=Image.Quantize.FASTOCTREE)


def gradient(w, h, top, bottom):
    img = Image.new('RGB', (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / (h - 1)
        d.line([0, y, w, y], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
    return img


def draw_background(key):
    w, h = 1920, 1080
    if key == 'dune_day':
        img = gradient(w, h, (120, 190, 240), (250, 230, 190)); d = ImageDraw.Draw(img)
        d.ellipse([1450, 120, 1650, 320], fill=(255, 245, 200))
        d.polygon([(0, 760), (500, 600), (1000, 760), (1500, 640), (1920, 740), (1920, 1080), (0, 1080)], fill=(230, 190, 120))
        d.polygon([(0, 900), (700, 800), (1400, 920), (1920, 840), (1920, 1080), (0, 1080)], fill=(210, 165, 100))
    elif key == 'dune_dusk':
        img = gradient(w, h, (70, 50, 110), (250, 150, 90)); d = ImageDraw.Draw(img)
        d.ellipse([860, 520, 1060, 720], fill=(255, 210, 140))
        d.polygon([(0, 720), (600, 620), (1200, 740), (1920, 640), (1920, 1080), (0, 1080)], fill=(120, 80, 90))
        d.polygon([(0, 900), (800, 820), (1920, 900), (1920, 1080), (0, 1080)], fill=(80, 55, 75))
    elif key == 'bazaar_street_day':
        img = gradient(w, h, (150, 205, 240), (245, 225, 185)); d = ImageDraw.Draw(img)
        d.rectangle([0, 780, w, h], fill=(215, 180, 125))
        for i, c in enumerate([(210, 80, 70), (70, 130, 190), (230, 180, 60), (90, 160, 110), (180, 100, 170)]):
            x = 60 + i * 380
            d.polygon([(x, 520), (x + 150, 360), (x + 300, 520)], fill=c)
            d.rectangle([x + 20, 520, x + 280, 800], fill=tuple(int(v * 0.8) for v in c))
            d.rectangle([x + 90, 620, x + 210, 800], fill=(60, 45, 50))
    elif key == 'tent_inside_day':
        img = gradient(w, h, (150, 90, 60), (215, 160, 110)); d = ImageDraw.Draw(img)
        for i in range(-2, 12):
            d.polygon([(960, -200), (i * 200, 1080), (i * 200 + 100, 1080)], fill=(170, 105, 70))
        d.rectangle([0, 860, w, h], fill=(120, 80, 60))
        d.rectangle([840, 0, 1080, 860], fill=(245, 225, 185))   # 걷힌 문
        d.rectangle([150, 700, 520, 860], fill=(95, 65, 50))     # 궤짝
        d.ellipse([1400, 640, 1640, 880], fill=(200, 140, 70))   # 항아리
    else:  # tunnel_inside
        img = gradient(w, h, (30, 32, 50), (70, 62, 80)); d = ImageDraw.Draw(img)
        d.ellipse([360, 120, 1560, 1320], fill=(22, 22, 34))
        d.ellipse([760, 420, 1160, 820], fill=(150, 140, 120))   # 굴 끝의 빛
        d.rectangle([0, 900, w, h], fill=(48, 44, 58))
        d.line([300, 880, 1620, 800], fill=(190, 150, 90), width=22)  # 걸쳐 놓은 막대
    return img


def star(d, cx, cy, r, fill):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.42
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    d.polygon(pts, fill=fill)


def draw_panel(key):
    w, h = 1100, 602
    if key == 'panel_sparkle':
        img = gradient(w, h, (255, 200, 215), (255, 235, 200)); d = ImageDraw.Draw(img)
        for i, (x, y, r) in enumerate([(160, 140, 60), (420, 430, 44), (640, 150, 80), (900, 380, 56), (1000, 120, 36), (260, 500, 30)]):
            star(d, x, y, r, (255, 255, 255) if i % 2 else (255, 240, 150))
    elif key == 'panel_rain':
        img = gradient(w, h, (70, 90, 130), (120, 140, 170)); d = ImageDraw.Draw(img)
        for i in range(40):
            x, y = (i * 137) % w, (i * 251) % h
            d.line([x, y, x - 24, y + 70], fill=(190, 210, 235), width=6)
    elif key == 'panel_question':
        img = gradient(w, h, (90, 140, 210), (150, 200, 240)); d = ImageDraw.Draw(img)
        for x, y, r in [(220, 220, 90), (560, 330, 120), (880, 220, 80)]:
            d.arc([x - r, y - r, x + r, y + r], 200, 90, fill=(255, 255, 255), width=int(r // 4))
            d.line([x, y + r, x, y + r * 1.25], fill=(255, 255, 255), width=int(r // 4))
            d.ellipse([x - r // 7, y + r * 1.5, x + r // 7, y + r * 1.5 + r // 3.5], fill=(255, 255, 255))
    else:  # panel_lightning
        img = gradient(w, h, (40, 40, 70), (90, 80, 130)); d = ImageDraw.Draw(img)
        for ox in (180, 520, 860):
            d.polygon([(ox + 60, 40), (ox - 40, 320), (ox + 30, 320), (ox - 30, 560), (ox + 110, 250), (ox + 40, 250), (ox + 120, 40)], fill=(255, 235, 120))
    return img


def main():
    portraits = os.path.join(CONTENT, 'Portraits')
    portrait_meta = os.path.join(portraits, 'harin', 'a', '01.png.meta')
    folder_meta = os.path.join(portraits, 'harin.meta')
    count = 0
    for key, (_, _, _, _, outfits) in CHARACTERS.items():
        ensure_folder(os.path.join(portraits, key), folder_meta)
        for outfit, faces in outfits.items():
            folder = os.path.join(portraits, key, outfit)
            ensure_folder(folder, folder_meta)
            for n in faces:
                path = os.path.join(folder, f'{n:02d}.png')
                draw_character(key, outfit, n).save(path, optimize=True)
                write_meta(path, portrait_meta)
                count += 1
    backgrounds = os.path.join(CONTENT, 'Resources', 'Backgrounds')
    for key in ['dune_day', 'dune_dusk', 'bazaar_street_day', 'tent_inside_day', 'tunnel_inside']:
        path = os.path.join(backgrounds, key + '.png')
        draw_background(key).save(path, optimize=True)
        write_meta(path, os.path.join(backgrounds, 'class_day.png.meta'))
        count += 1
    panels = os.path.join(CONTENT, 'Resources', 'CutInPanels')
    for key in ['panel_sparkle', 'panel_rain', 'panel_question', 'panel_lightning']:
        path = os.path.join(panels, key + '.png')
        draw_panel(key).save(path, optimize=True)
        write_meta(path, os.path.join(panels, 'pink_stars.png.meta'))
        count += 1
    print(f'그림 {count}장을 냈다 — 유니티에서 초상 DB를 다시 굽는다.')


if __name__ == '__main__':
    main()

# 창 · 망치 자리 잡기용 그림 (임시). 칼(Sword.png)과 같은 축척 · 외곽선 · 색감. 손잡이 → 끝 방향 = 오른쪽
import sys
from PIL import Image, ImageDraw
SS = 4
OUT = (40, 32, 28, 255)
WOOD = (92, 58, 36, 255); WOOD_D = (62, 38, 24, 255)
STEEL = (201, 198, 189, 255); STEEL_D = (138, 134, 126, 255)
BRONZE = (214, 156, 84, 255); BRONZE_D = (150, 100, 50, 255)
IRON = (86, 80, 76, 255); IRON_D = (58, 54, 52, 255)
FIRE = (232, 120, 40, 255); ELEC = (110, 210, 240, 255)

def canvas(w, h):
    return Image.new('RGBA', (w * SS, h * SS)), (lambda v: int(round(v * SS)))

def poly(d, pts, fill, s, width=6):
    d.polygon([(s(x), s(y)) for x, y in pts], fill=fill, outline=OUT, width=s(width))

def rect(d, x0, y0, x1, y1, fill, s, width=6, r=0):
    d.rounded_rectangle([s(x0), s(y0), s(x1), s(y1)], radius=s(r), fill=fill, outline=OUT, width=s(width))

def spear(path):
    W, H = 640, 96
    im, s = canvas(W, H); d = ImageDraw.Draw(im)
    cy = 48
    rect(d, 6, cy - 11, 520, cy + 11, WOOD, s, r=6)                     # 자루
    d.rectangle([s(12), s(cy + 2), s(514), s(cy + 8)], fill=WOOD_D)      # 자루 그림자
    for x in (188, 236, 470):                                            # 손잡이 · 목 고리
        rect(d, x, cy - 15, x + 16, cy + 15, BRONZE, s, r=3)
    rect(d, 2, cy - 14, 22, cy + 14, BRONZE, s, r=5)                     # 물미
    poly(d, [(488, cy - 16), (520, cy - 20), (520, cy + 20), (488, cy + 16)], BRONZE_D, s)  # 창 목
    poly(d, [(518, cy), (548, cy - 30), (600, cy - 18), (636, cy), (600, cy + 18), (548, cy + 30)], STEEL, s)  # 창날
    poly(d, [(524, cy), (600, cy - 4), (632, cy), (600, cy + 4)], STEEL_D, s, width=0)  # 날 가운데 선
    poly(d, [(492, cy + 14), (504, cy + 14), (498, cy + 44), (486, cy + 40)], FIRE, s, width=4)  # 불 장식 끈
    im = im.resize((W, H), Image.LANCZOS)
    im.save(path)
    return dict(size=(W, H), pivot=(212, cy))

def hammer(path):
    W, H = 420, 200
    im, s = canvas(W, H); d = ImageDraw.Draw(im)
    cy = 100
    rect(d, 8, cy - 12, 320, cy + 12, WOOD, s, r=6)                      # 자루
    d.rectangle([s(14), s(cy + 2), s(314), s(cy + 9)], fill=WOOD_D)
    rect(d, 4, cy - 15, 26, cy + 15, BRONZE, s, r=5)                     # 끝 마개
    for x in (44, 84):                                                   # 손잡이 감개
        rect(d, x, cy - 14, x + 14, cy + 14, BRONZE_D, s, r=3)
    rect(d, 300, 18, 404, 182, IRON, s, r=10)                            # 머리
    d.rectangle([s(306), s(110), s(398), s(176)], fill=IRON_D)           # 머리 그림자
    rect(d, 296, 40, 408, 58, BRONZE, s, r=4)                            # 머리 띠
    rect(d, 296, 142, 408, 160, BRONZE, s, r=4)
    poly(d, [(340, 70), (362, 70), (350, 96), (366, 96), (338, 132), (346, 104), (332, 104)], ELEC, s, width=4)  # 전기 문양
    im = im.resize((W, H), Image.LANCZOS)
    im.save(path)
    return dict(size=(W, H), pivot=(64, cy))

if __name__ == '__main__':
    out = sys.argv[1]
    print('Spear', spear(f'{out}/Spear.png'))
    print('Hammer', hammer(f'{out}/Hammer.png'))

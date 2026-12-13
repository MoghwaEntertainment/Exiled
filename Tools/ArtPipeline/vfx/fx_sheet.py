# 검토용: 이펙트 프레임을 줄마다 (어두운 배경 + 박스 노란 선)
import json, sys, os
from PIL import Image, ImageDraw
d, out = sys.argv[1], sys.argv[2]
names = sys.argv[3:]
man = {}
for f in os.listdir(d):
    if f.endswith('_vfx.json'):
        for e in json.load(open(os.path.join(d, f)))['effects']: man[e['name']] = e
rows = []
for n in names:
    e = man[n]; sh = Image.open(os.path.join(d, n + '.png')).convert('RGBA')
    cells = []
    for k in range(e['frames']):
        r, c = divmod(k, e['cols'])
        cell = sh.crop((c * e['cellW'], r * e['cellH'], (c + 1) * e['cellW'], (r + 1) * e['cellH']))
        bg = Image.new('RGBA', cell.size, (18, 20, 28, 255))
        x, y, w, h = e['cover']
        ImageDraw.Draw(bg).rectangle([x, y, x + w, y + h], outline=(255, 214, 0, 255), width=1)
        bg.alpha_composite(cell); cells.append(bg.convert('RGB'))
    rows.append((n, cells))
H = max(c[0].height for _, c in rows); 
W = max(sum(x.width for x in c) for _, c in rows)
img = Image.new('RGB', (W, sum(c[0].height + 14 for _, c in rows)), (0, 0, 0))
y = 0; dr = ImageDraw.Draw(img)
for n, cells in rows:
    dr.text((4, y), n, fill=(220, 220, 220)); x = 0
    for c in cells: img.paste(c, (x, y + 14)); x += c.width
    y += cells[0].height + 14
s = min(1.0, 2400 / img.width)
img.resize((int(img.width * s), int(img.height * s)), Image.LANCZOS).save(out)

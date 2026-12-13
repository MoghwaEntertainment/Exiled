# 검토용 GIF: 묶음 이펙트를 격자로 (이름표, 0.5배속)
#   python fx_gallery_gif.py <묶음폴더> <출력.gif> [열]
import json, sys, os
from PIL import Image, ImageDraw
d, out = sys.argv[1], sys.argv[2]
cols = int(sys.argv[3]) if len(sys.argv) > 3 else 5
man = {}
for f in os.listdir(d):
    if f.endswith('_vfx.json'):
        for e in json.load(open(os.path.join(d, f)))['effects']: man[e['name']] = e
names = sorted(man)
C = 260
sheets = {n: Image.open(os.path.join(d, n + '.png')).convert('RGBA') for n in names}
T = 18
rows = (len(names) + cols - 1) // cols
frames = []
for t in range(T):
    img = Image.new('RGBA', (C * cols, (C + 18) * rows), (18, 20, 28, 255))
    dr = ImageDraw.Draw(img)
    for i, n in enumerate(names):
        e = man[n]; k = t % e['frames'] if e['loop'] else t
        r, c = divmod(i, cols); x0, y0 = c * C, r * (C + 18)
        if k < e['frames']:
            rr, cc = divmod(k, e['cols'])
            cell = sheets[n].crop((cc * e['cellW'], rr * e['cellH'], (cc + 1) * e['cellW'], (rr + 1) * e['cellH']))
            s = min((C - 20) / cell.width, (C - 20) / cell.height, 0.9)
            cell = cell.resize((max(1, int(cell.width * s)), max(1, int(cell.height * s))), Image.LANCZOS)
            img.alpha_composite(cell, (x0 + (C - cell.width) // 2, y0 + (C - cell.height) // 2))
        if e.get('ground'):
            gy = y0 + (C - int(e['cellH'] * min((C - 20) / e['cellW'], (C - 20) / e['cellH'], 0.9))) // 2 + int((e['cover'][1] + e['cover'][3]) * min((C - 20) / e['cellW'], (C - 20) / e['cellH'], 0.9))
            dr.line([(x0 + 10, gy), (x0 + C - 10, gy)], fill=(70, 74, 90, 255), width=2)
        dr.text((x0 + 6, y0 + C + 2), n.replace('Enemy_', '').replace('Move_', '') + (' (loop)' if e['loop'] else ''), fill=(215, 215, 215, 255))
    frames.append(img.convert('RGB'))
pal = [f.quantize(colors=220, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in frames]
pal[0].save(out, save_all=True, append_images=pal[1:], duration=66, loop=0)
print(out)

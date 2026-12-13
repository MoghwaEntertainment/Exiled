# 검토용: 이펙트 하나를 프레임 격자로 (캐릭터 + 판정 박스)
import json, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vfx_preview as vp
from PIL import Image
vdir, out = sys.argv[1], sys.argv[2]
names = sys.argv[3:]
man = {e['name']: e for e in json.load(open(os.path.join(vdir, 'attack_vfx.json')))['effects']}
rows = []
for n in names:
    e = man[n]
    W, H = e['box']
    feet = (220, 640) if 'Pierce' not in n and 'Wave' not in n else (160, 640)
    if 'AirDown' in n: feet = (300, 260)
    cw = 1400 if ('Pierce' in n or 'Wave' in n) else 760
    fr = vp.frames_for(n, vdir, man, canvas=(cw, 760), feet=feet)[:min(e['frames'], 7)]
    rows.append(fr)
cw, ch = rows[0][0].size
cols = max(len(r) for r in rows)
sc = 0.42
sw, sh = int(cw * sc), int(ch * sc)
img = Image.new('RGB', (sw * cols, sh * len(rows)), (0, 0, 0))
for r, fr in enumerate(rows):
    for c, f in enumerate(fr):
        img.paste(f.convert('RGB').resize((sw, sh), Image.LANCZOS), (c * sw, r * sh))
img.save(out)

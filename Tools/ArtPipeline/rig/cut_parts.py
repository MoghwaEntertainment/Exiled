# 덩어리를 파츠 이름별 PNG 로 자름. 사용: python cut_parts.py <keyed.png> <labels.npy> <comps.json> <출력폴더>  (names 표의 덩어리 번호는 2026-12-10 시트 기준 — 새 시트면 comps.json 을 보고 고침)
import sys, json
import numpy as np
from PIL import Image
keyed, labels, comps, outdir = sys.argv[1:5]
import os
os.makedirs(outdir, exist_ok=True)
im = np.asarray(Image.open(keyed))
lab = np.load(labels)
cs = json.load(open(comps))
names = {3: 'Helmet', 6: 'ScarfWrap', 4: 'ScarfTail_Upper', 5: 'ScarfTail_Lower',
         7: 'Torso', 10: 'ShoulderCape', 8: 'Tabard_Front', 9: 'Tabard_Back',
         11: 'UpperArm_Front', 13: 'Forearm_Front', 15: 'Hand_Front',
         12: 'UpperArm_Back', 14: 'Forearm_Back', 16: 'Hand_Back',
         17: 'Thigh_Front', 18: 'Shin_Front', 21: 'Boot_Front',
         19: 'Thigh_Back', 20: 'Shin_Back', 22: 'Boot_Back', 23: 'Sword'}
meta = {}
pad = 4
for c in cs:
    n = names[c['id']]
    m = lab == c['id']
    part = im.copy(); part[~m] = 0
    a = part[..., 3]
    ys, xs = np.where(a > 0)
    x0, x1, y0, y1 = xs.min() - pad, xs.max() + pad + 1, ys.min() - pad, ys.max() + pad + 1
    x0, y0 = max(0, x0), max(0, y0)
    crop = part[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(f'{outdir}/{n}.png')
    meta[n] = dict(sheetX=int(x0), sheetY=int(y0), w=int(crop.shape[1]), h=int(crop.shape[0]))
json.dump(meta, open(f'{outdir}/parts.json', 'w'), indent=1)
for k, v in meta.items(): print(k, v)

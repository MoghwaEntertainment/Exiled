# 리그 파츠 시트 배경 제거(마젠타) + 덩어리 찾기. 사용: python key_parts.py <시트.png> <작업폴더>  → keyed.png, labels.npy, comps.json
import sys, json
import numpy as np
from PIL import Image
import cv2

src, outdir = sys.argv[1], sys.argv[2]
im = np.asarray(Image.open(src).convert('RGB')).astype(np.float32)
H, W, _ = im.shape
bg = im[:20, :20].reshape(-1, 3).mean(0)
mag = np.minimum(im[..., 0], im[..., 2]) - im[..., 1]
bgmag = np.minimum(bg[0], bg[2]) - bg[1]
lo = 20.0
a = np.clip((bgmag - mag) / (bgmag - lo), 0, 1)
# unpremultiply against background
aa = np.maximum(a, 1e-3)[..., None]
F = (im - (1 - a)[..., None] * bg[None, None, :]) / aa
F = np.clip(F, 0, 255)
# despill residual magenta on edge pixels
opaque = (a > 0.06).astype(np.uint8)
dist = cv2.distanceTransform(opaque, cv2.DIST_L2, 3)
edge = (a < 0.999) | (dist <= 7)
m2 = np.maximum(0, np.minimum(F[..., 0], F[..., 2]) - F[..., 1])
F[..., 0] = np.where(edge, F[..., 0] - m2, F[..., 0])
F[..., 2] = np.where(edge, F[..., 2] - m2, F[..., 2])
A = (a * 255).round()
A[-1, :] = 0  # 1px border line at the bottom of the generated image
A[A < 16] = 0
A[A >= 236] = 255
rgba = np.dstack([F, A]).astype(np.uint8)
rgba[A == 0, :3] = 0
Image.fromarray(rgba, 'RGBA').save(f'{outdir}/keyed.png')

# components
mask = (A > 0).astype(np.uint8)
k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
md = cv2.dilate(mask, k)
n, lab, stats, cent = cv2.connectedComponentsWithStats(md, 8)
comps = []
for i in range(1, n):
    x, y, w, h, area = stats[i]
    if area < 400:
        continue
    comps.append(dict(id=i, x=int(x), y=int(y), w=int(w), h=int(h), cx=float(cent[i][0]), cy=float(cent[i][1]), area=int(area)))
print(len(comps))
for c in sorted(comps, key=lambda c: (c['cy'], c['cx'])):
    print(c)
np.save(f'{outdir}/labels.npy', lab)
json.dump(comps, open(f'{outdir}/comps.json', 'w'))

# 파츠 밝기를 기준 그림(1단계 전신)에 맞춤. 사용: python lumamatch.py <keyed.png> <기준그림.png> <출력.png>  (기준그림 잘라 쓰는 범위 · 배경색은 2026-12-10 스크린샷 기준이라 바꿔야 할 수 있음)
import sys
import numpy as np
from PIL import Image
keyed, ref, out = sys.argv[1:4]
k = np.asarray(Image.open(keyed)).astype(np.float32)
r = np.asarray(Image.open(ref).convert('RGB')).astype(np.float32)[60:560, 20:430]
d = np.abs(r - np.array([24, 26, 30])).sum(-1)
rp = r[d > 40]
Y = lambda p: p[..., 0]*0.299 + p[..., 1]*0.587 + p[..., 2]*0.114
m = k[..., 3] == 255
ys = Y(k[m]); yr = Y(rp)
qs = np.percentile(ys, np.linspace(0, 100, 101)); qr = np.percentile(yr, np.linspace(0, 100, 101))
lut = np.interp(np.arange(256), qs, qr)
yk = Y(k)
ynew = np.interp(yk, np.arange(256), lut)
scale = (ynew + 1) / (yk + 1)
rgb = np.clip(k[..., :3] * scale[..., None], 0, 255)
o = np.dstack([rgb, k[..., 3]]).astype(np.uint8)
Image.fromarray(o, 'RGBA').save(out)
print('lut 60,100,124,180,230 ->', [round(float(lut[v])) for v in (60,100,124,180,230)])

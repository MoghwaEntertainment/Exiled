# 바깥 반투명 픽셀을 외곽선색(어둡게)으로. 사용: python edge_dark.py <입력.png> <출력.png>
import sys
import numpy as np
from PIL import Image
k = np.asarray(Image.open(sys.argv[1])).copy()
semi = (k[..., 3] > 0) & (k[..., 3] < 255)
for c in range(3):
    ch = k[..., c]; ch[semi] = np.minimum(ch[semi], 38)
Image.fromarray(k, 'RGBA').save(sys.argv[2])

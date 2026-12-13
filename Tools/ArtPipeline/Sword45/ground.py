"""땅 검사: 동작별로 그림이 땅(루트) 아래로 내려가는 깊이와 가장 높은 점(원화 px)을 찍는다.
  python ground.py <rig.json> <Parts폴더> 동작 ...      (모든 프레임 중 최대 · 최소)
"""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from render import Rig, hidden_for

rig = Rig(sys.argv[1], sys.argv[2])
size, origin = (1400, 1400), (600, 1100)
for name in sys.argv[3:]:
    below, worst = 0, -1
    for i in range(0, rig.frames(name), int(os.environ.get('STEP', 1))):
        im = np.array(rig.render(rig.pose_at(name, i), size=size, origin=origin, hide=hidden_for(rig, name)))[..., 3]
        ys = np.where((im > 128).any(1))[0]
        b = ys.max() - origin[1]
        if b > below: below, worst = b, i
    last = np.array(rig.render(rig.pose_at(name, rig.frames(name) - 1), size=size, origin=origin, hide=hidden_for(rig, name)))[..., 3]
    ys = np.where((last > 128).any(1))[0]
    print(f'{name:28s} 땅 아래 최대 {below:4d}px (프레임 {worst}) · 마지막 프레임 바닥 {ys.max() - origin[1]:4d} 꼭대기 {origin[1] - ys.min():4d}')

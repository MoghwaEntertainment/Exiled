# 리그 미리보기 렌더러 (Unity 리그와 같은 표 rig_table.json · 피벗 · 반전 · 기본 회전 · 그리기 순서, Squash = 발 기준 크기). motions.py 가 씀
# FK renderer that mirrors the Unity rig (same table, same pivots, same flip/tint/order, coat follow)
import json, math, os
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
TAB = json.load(open(os.environ.get('RIG_TABLE', os.path.join(HERE, 'rig_table.json'))))
PD = os.environ.get('PARTS_DIR', os.path.normpath(os.path.join(HERE, '..', '..', '..', 'ArtSource', 'Player', 'Rig', 'Parts')))
REORDER = {'Hand_Front': 23, 'Forearm_Front': 21, 'Sword': 22, 'Spear': 22, 'Hammer': 22, 'ScarfWrap': 19, 'Helmet': 20}
NODES = {n['name']: dict(n) for n in TAB['nodes']}
for k, v in REORDER.items(): NODES[k]['order'] = v
ROOT = tuple(TAB['root'])
ORDERED = [n['name'] for n in TAB['nodes']]
WORLD0 = {'PlayerRig': ROOT}
for n in TAB['nodes']: WORLD0[n['name']] = tuple(n['world'])
LOCAL = {n: (WORLD0[n][0] - WORLD0[NODES[n]['parent']][0], WORLD0[n][1] - WORLD0[NODES[n]['parent']][1]) for n in ORDERED}
_cache = {}
def sprite(name):
    if name not in _cache:
        n = NODES[name]
        im = Image.open(f'{PD}/{name}.png').convert('RGBA')
        px, py = n['pivot']
        if n['flip']:
            im = im.transpose(Image.FLIP_LEFT_RIGHT); px = n['size'][0] - px
        if n['tint'] != 1.0:
            a = np.asarray(im).astype(np.float32); a[..., :3] *= n['tint']
            im = Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA')
        R = int(math.hypot(max(px, im.width - px), max(py, im.height - py))) + 2
        big = Image.new('RGBA', (2 * R, 2 * R)); big.alpha_composite(im, (int(round(R - px)), int(round(R - py))))
        _cache[name] = (big, R)
    return _cache[name]
def rotv(v, deg):  # visual CCW in screen coords (y down)
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    return (v[0] * c + v[1] * s, -v[0] * s + v[1] * c)
def solve(pose):
    """pose: {node: {'rot': deg, 'dy': px_up}} local values. returns world pos/rot"""
    rot = {n: NODES[n].get('rot', 0.0) + pose.get(n, {}).get('rot', 0.0) for n in ORDERED}
    W = {'PlayerRig': (ROOT, 0.0)}
    for n in ORDERED:
        (pp, pr) = W[NODES[n]['parent']]
        lx, ly = LOCAL[n]
        lx += pose.get(n, {}).get('dx', 0.0)
        ly -= pose.get(n, {}).get('dy', 0.0)
        ox, oy = rotv((lx, ly), pr)
        W[n] = ((pp[0] + ox, pp[1] + oy), pr + rot[n])
    return W
def render(pose, size=(700, 960), hidden=('Sword', 'WeaponSlot')):
    W = solve(pose)
    cv = Image.new('RGBA', size)
    sq = pose.get('Squash', {})
    sx, sy = sq.get('sx', 1.0), sq.get('sy', 1.0)
    for n in sorted([k for k in ORDERED if NODES[k]['sprite'] and k not in hidden], key=lambda k: NODES[k]['order']):
        big, R = sprite(n)
        (x, y), r = W[n]
        im = big.rotate(r, resample=Image.BICUBIC, center=(R, R)) if abs(r) > 0.01 else big
        cv.alpha_composite(im, (int(round(x - R)), int(round(y - R))))
    if abs(sx - 1) > 1e-4 or abs(sy - 1) > 1e-4:
        rx, ry = ROOT
        # x' = rx + (x - rx) * sx  → inverse map for PIL affine
        cv = cv.transform(cv.size, Image.AFFINE, (1 / sx, 0, rx - rx / sx, 0, 1 / sy, ry - ry / sy), resample=Image.BICUBIC)
    return cv

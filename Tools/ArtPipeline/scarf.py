"""목도리 꼬리 줄이기 — 몸 실루엣 밖으로 나온 목도리(베이지) 꼬리를 뿌리 기준으로 점점 줄인다.
뿌리 쪽은 그대로(배율 1), 끝으로 갈수록 --s 배율에 가까워져 이음매가 생기지 않는다. 몸 위에 겹친 부분은 건드리지 않음.
정렬된 프레임(sprite_sheet.py export 결과, 원래 해상도)에 먼저 적용하고 그다음 enhance 로 확대한다.

  measure <png...>                       꼬리 길이 · 넓이 측정 (기준 클립과 비교해 --s 를 정함)
  shrink  <in_dir> <out_dir> --s 0.72 --r0 20
      --s  : 꼬리 끝 쪽 배율 (2026-12-10 파고베기 → 대기 크기 맞춤에 0.72 사용)
      --r0 : 배율이 1에서 --s 로 바뀌는 거리(px)
"""
import sys, glob, os, argparse
import numpy as np
import cv2
from PIL import Image
from scipy import ndimage as ndi


def masks(arr):
    a = arr[..., 3].astype(np.int32)
    r, g, b = [arr[..., i].astype(np.int32) for i in range(3)]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    H, W = a.shape
    fill = (a > 100) & (r > 150) & (g > 130) & (b > 90) & (r - b > 12)
    # body core: dark solid area without thin outlines
    dark = (a > 128) & (lum < 110)
    core = ndi.binary_opening(dark, structure=np.ones((3, 3)), iterations=2)
    hull = ndi.binary_closing(core, structure=np.ones((3, 3)), iterations=4)
    hull = ndi.binary_fill_holes(hull)
    # keep only the big body blob(s)
    lab, n = ndi.label(hull)
    if n:
        sz = ndi.sum(hull, lab, range(1, n + 1))
        hull = np.isin(lab, [i + 1 for i, s in enumerate(sz) if s > 0.15 * sz.max()])
    # scarf = fill components that hang at mid height on the back (left) side; trail arcs excluded
    lab, n = ndi.label(fill, structure=np.ones((3, 3)))
    scarf = np.zeros_like(fill)
    for i in range(1, n + 1):
        comp = lab == i
        ys, xs = np.where(comp)
        if len(ys) < 15:
            continue
        if xs.mean() < W / 2 and ys.max() > 0.45 * H:
            scarf |= comp
    tails = scarf & ~hull
    return a, fill, scarf, hull, tails


def tail_components(tails, hull):
    lab, n = ndi.label(tails, structure=np.ones((3, 3)))
    dist = ndi.distance_transform_edt(~hull)
    comps = []
    for i in range(1, n + 1):
        comp = lab == i
        if comp.sum() < 20:
            continue
        ys, xs = np.where(comp)
        d = dist[ys, xs]
        near = d <= d.min() + 1.5
        anchor = np.array([xs[near].mean(), ys[near].mean()])
        L = np.hypot(xs - anchor[0], ys - anchor[1]).max()
        comps.append((comp, anchor, L))
    return comps


def g(r, s, r0):
    return s * r + (1 - s) * r0 * (1 - np.exp(-r / r0))


def shrink(arr, s, r0):
    a, fill, scarf, hull, tails = masks(arr)
    H, W = a.shape
    comps = tail_components(tails, hull)
    out = arr.copy()
    # tail layer = tail fill + its outline (outside hull)
    layer_mask = np.zeros_like(tails)
    for comp, anchor, L in comps:
        layer_mask |= ndi.binary_dilation(comp, iterations=3) & ~hull & (a > 0)
    # remove original tails from base
    out[layer_mask] = 0
    prem = arr.astype(np.float32)
    prem[..., :3] *= prem[..., 3:4] / 255.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    table_r = np.linspace(0, 400, 4001)
    table_g = g(table_r, s, r0)
    acc = np.zeros((H, W, 4), np.float32)
    for comp, anchor, L in comps:
        m = ndi.binary_dilation(comp, iterations=3) & ~hull & (a > 0)
        src = prem * m[..., None]
        dx, dy = xx - anchor[0], yy - anchor[1]
        ro = np.hypot(dx, dy)
        rs = np.interp(ro, table_g, table_r)          # inverse of g
        k = np.where(ro > 1e-3, rs / np.maximum(ro, 1e-3), 1.0)
        mapx = (anchor[0] + dx * k).astype(np.float32)
        mapy = (anchor[1] + dy * k).astype(np.float32)
        w = cv2.remap(src, mapx, mapy, interpolation=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
        acc = acc + w * (1 - acc[..., 3:4] / 255.0)
    # composite: base over warped tails
    base = out.astype(np.float32)
    base[..., :3] *= base[..., 3:4] / 255.0
    res = base + acc * (1 - base[..., 3:4] / 255.0)
    alpha = np.clip(res[..., 3], 0, 255)
    rgb = np.where(alpha[..., None] > 0, res[..., :3] / np.maximum(alpha[..., None], 1e-3) * 255.0, 0)
    final = np.dstack([np.clip(rgb, 0, 255), alpha]).astype(np.uint8)
    final[final[..., 3] < 16] = 0
    # leftover specks of the old tail tips
    lab, n = ndi.label(final[..., 3] > 0, structure=np.ones((3, 3)))
    if n:
        sz = ndi.sum(final[..., 3] > 0, lab, range(1, n + 1))
        for i, v in enumerate(sz):
            if v < 30:
                final[lab == i + 1] = 0
    return final, comps, hull


def main():
    ap = argparse.ArgumentParser()
    sp = ap.add_subparsers(dest='cmd', required=True)
    p = sp.add_parser('measure'); p.add_argument('files', nargs='+')
    p = sp.add_parser('shrink'); p.add_argument('inp'); p.add_argument('out')
    p.add_argument('--s', type=float, default=0.6); p.add_argument('--r0', type=float, default=20)
    a = ap.parse_args()
    if a.cmd == 'measure':
        for f in a.files:
            arr = np.array(Image.open(f).convert('RGBA'))
            _, fill, scarf, hull, tails = masks(arr)
            comps = tail_components(tails, hull)
            print(os.path.basename(f), 'tails', len(comps), 'len', [round(L, 1) for _, _, L in comps],
                  'area', int(tails.sum()), 'scarf', int(scarf.sum()))
    else:
        os.makedirs(a.out, exist_ok=True)
        for f in sorted(glob.glob(os.path.join(a.inp, '*.png'))):
            arr = np.array(Image.open(f).convert('RGBA'))
            res, comps, hull = shrink(arr, a.s, a.r0)
            Image.fromarray(res).save(os.path.join(a.out, os.path.basename(f)))


if __name__ == '__main__':
    main()

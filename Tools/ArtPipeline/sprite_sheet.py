#!/usr/bin/env python3
"""Exiled 스프라이트 시트 정리 도구 (임시 리소스용).

필요: Python 3 + numpy, Pillow, scipy
  analyze  <sheet.png> <work_dir> [--flip]
      알파 정리 + 프레임 검출 + 발 위치 측정 -> work_dir/frames.npy, work_dir/report.txt
      --flip : 캐릭터가 왼쪽을 보는 시트면 좌우 반전해서 오른쪽 보기로 맞춤
  export   <work_dir> <out_root> <Clip> --keys R1C1,R1C2,...|all --ref <KEY> [--height 270] [--anchor mid|front] [--scale S]
      정렬된 프레임 PNG -> out_root/<Clip>/<Clip>_<NN>_<KEY>.png
      피벗 = 이미지 아래 가운데 (발 바닥 = 맨 아래 줄, 몸 중심 = 가로 가운데)
      --ref    : 서 있는 자세 프레임. 이 프레임의 키가 --height(px)이 되도록 전체 배율을 정함
      --anchor : mid = 두 발 가운데 고정(제자리 동작), front = 앞발 고정(공격 등 발을 벌리는 동작)
  sheet    <work_dir> <out.png> --ref <KEY> [--height 270] [--anchor mid|front] [--cols 10]
      전체 프레임을 같은 칸 크기로 정렬한 시트 (나중에 프레임을 다시 고를 때 참고용)
  enhance  <in_dir> <out_dir> [--scale S]
      정렬된 프레임을 S배 확대(Lanczos, 알파 곱셈 상태) + 선명화 + 외곽 알파 또렷하게. 피벗(아래 가운데) 유지
      새 디테일이 생기지는 않음 — 화면에서 늘어날 때 덜 흐려지게 하는 용도
  preview  <out.gif> <png_dir>:<fps> [<png_dir>:<fps> ...] [--scale 2]
      폴더별 PNG 를 이어 붙인 미리보기 GIF (바닥선 포함)
"""
import argparse, glob, json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi

ALPHA_FLOOR = 16      # 이 값 미만 알파 = 노이즈로 보고 제거
STAND_HEIGHT = 270    # 서 있는 키(px) = 1.5m, PPU 180 (4K 기준)
ALPHA_SOLID = 236     # 이 값 이상 = 완전 불투명으로
BIG_COMPONENT = 1500  # 프레임 본체로 볼 최소 픽셀 수


# ───────────────────────── analyze ─────────────────────────

def clean_alpha(a):
    a = a.copy()
    near = ndi.binary_dilation(a > 24, iterations=3)
    a[~near] = 0
    lab, n = ndi.label(a > 0, structure=np.ones((3, 3)))
    if n:
        strong = ndi.sum(a > 64, lab, range(1, n + 1))
        for i, s in enumerate(strong):
            if s < 12:
                a[lab == i + 1] = 0
    a[a >= ALPHA_SOLID] = 255
    a[a < ALPHA_FLOOR] = 0
    return a


def analyze(sheet, work, flip=False):
    os.makedirs(work, exist_ok=True)
    src = Image.open(sheet).convert('RGBA')
    if flip:
        src = src.transpose(Image.FLIP_LEFT_RIGHT)
    im = np.array(src).astype(np.int32)
    a0 = im[..., 3]
    rgb = im[..., :3]
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    a = clean_alpha(a0)

    lab, n = ndi.label(a > ALPHA_FLOOR, structure=np.ones((3, 3)))
    sizes = ndi.sum(a > ALPHA_FLOOR, lab, range(1, n + 1))
    objs = ndi.find_objects(lab)
    big = [i for i in range(n) if sizes[i] >= BIG_COMPONENT]
    if not big:
        sys.exit('프레임을 찾지 못함 (배경이 투명한지 확인)')
    # 행 묶기: 세로 중심이 가까운 것끼리
    centers = sorted(((objs[i][0].start + objs[i][0].stop) / 2, i) for i in big)
    bands = []
    for cy, i in centers:
        if bands and cy - np.mean([c for c, _ in bands[-1]]) < 0.5 * (objs[i][0].stop - objs[i][0].start):
            bands[-1].append((cy, i))
        else:
            bands.append([(cy, i)])
    band_c = [np.mean([c for c, _ in b]) for b in bands]
    frames = []
    for r, b in enumerate(bands):
        row = sorted((objs[i][1].start, i) for _, i in b)
        for c, (_, i) in enumerate(row):
            frames.append(dict(r=r, c=c, comp=i + 1, x0=objs[i][1].start, x1=objs[i][1].stop, extra=[]))
    for i in range(n):
        if i in big or sizes[i] == 0:
            continue
        sl = objs[i]
        cy = (sl[0].start + sl[0].stop) / 2
        cx = (sl[1].start + sl[1].stop) / 2
        r = int(np.argmin([abs(cy - c) for c in band_c]))
        row = [f for f in frames if f['r'] == r]
        best = min(row, key=lambda f: 0 if f['x0'] <= cx <= f['x1'] else min(abs(cx - f['x0']), abs(cx - f['x1'])))
        best['extra'].append(i + 1)

    out, lines = {}, []
    for f in frames:
        core = np.isin(lab, [f['comp']] + f['extra'])
        ys, xs = np.where(core)
        pad = 3
        Y0, Y1 = max(ys.min() - pad, 0), min(ys.max() + pad + 1, a.shape[0])
        X0, X1 = max(xs.min() - pad, 0), min(xs.max() + pad + 1, a.shape[1])
        m = ndi.binary_dilation(core, iterations=2)[Y0:Y1, X0:X1]
        alpha = np.where(m, a[Y0:Y1, X0:X1], 0)
        crop = np.dstack([rgb[Y0:Y1, X0:X1], alpha]).astype(np.uint8)
        solid = alpha > 128
        rows_solid = np.where(solid.any(1))[0]
        feet_y = rows_solid.max()
        band = solid & (lum[Y0:Y1, X0:X1] < 90)
        band[:feet_y - 5, :] = False
        bx = np.where(band.sum(0) >= 4)[0]       # 발은 두꺼움, 칼날은 얇음
        if len(bx) == 0:
            bx = np.where(band.any(0))[0]
        if len(bx) == 0:
            bx = np.where(solid[feet_y])[0]
        key = f"R{f['r'] + 1}C{f['c'] + 1}"
        height = int(feet_y + 1 - rows_solid.min())
        out[key] = dict(img=crop, X0=int(X0), Y0=int(Y0), feet_y=int(feet_y),
                        feetL=float(bx.min()), feetR=float(bx.max()), height=height)
        lines.append(f"{key}: 키 {height}px, 발 바닥 y={Y0 + feet_y}, 두 발 x={X0 + bx.min()}~{X0 + bx.max()}")

    np.save(os.path.join(work, 'frames.npy'), out, allow_pickle=True)
    keys = list(out.keys())
    rows = sorted({k.split('C')[0] for k in keys}, key=lambda s: int(s[1:]))
    per_row = [sum(1 for k in keys if k.split('C')[0] == r) for r in rows]
    # 원본 격자 기준 흔들림: 행별 발 바닥 y 차이, 행 안 발 간격
    base = {}
    for k in keys:
        r = k.split('C')[0]
        base.setdefault(r, set()).add(out[k]['Y0'] + out[k]['feet_y'])
    # 연속 프레임 차이 (발 가운데 기준 정렬)
    def placed(k, W=400, H=400):
        f = out[k]
        c = np.zeros((H, W), np.float32)
        px = int(round((f['feetL'] + f['feetR']) / 2)); py = f['feet_y']
        img = f['img'][..., 3].astype(np.float32)
        x, y = W // 2 - px, H - 10 - py
        h, w = img.shape
        c[max(y, 0):y + h, max(x, 0):x + w] = img[max(-y, 0):H - y, max(-x, 0):W - x]
        return c
    P = [placed(k) for k in keys]
    diff = [float(np.abs(P[i] - P[i + 1]).mean()) for i in range(len(P) - 1)]
    loop = float(np.abs(P[-1] - P[0]).mean()) if len(P) > 1 else 0.0
    rep = [
        f"시트: {sheet}  크기 {src.size[0]}x{src.size[1]}  좌우반전 {flip}",
        f"프레임 {len(keys)}개, 행별 {per_row}",
        f"알파: 원본 1~15 노이즈 {int(((a0 > 0) & (a0 < ALPHA_FLOOR)).sum())}px, 불투명 아닌 몸(236~254) {int(((a0 >= ALPHA_SOLID) & (a0 < 255)).sum())}px -> 정리함",
        "행별 발 바닥 y: " + ", ".join(f"{r}={sorted(v)}" for r, v in base.items()),
        f"키(px) 최소~최대: {min(out[k]['height'] for k in keys)}~{max(out[k]['height'] for k in keys)}",
        f"연속 프레임 차이(알파 평균) 최소 {min(diff):.2f} / 최대 {max(diff):.2f}" if diff else "",
        f"마지막->첫 프레임 차이 {loop:.2f} (연속 프레임 평균 {np.mean(diff) if diff else 0:.2f}과 비슷하면 반복 재생 가능)",
        "",
    ] + lines
    open(os.path.join(work, 'report.txt'), 'w', encoding='utf-8').write("\n".join(rep))
    print("\n".join(rep[:8]))


# ───────────────────────── export ─────────────────────────

def load(work):
    return np.load(os.path.join(work, 'frames.npy'), allow_pickle=True).item()


def layout(frames, keys, ref, height, anchor, scale=None):
    r = frames[ref]
    if scale is None:
        scale = height / r['height'] if height else 1.0
        if abs(scale - 1.0) < 0.01:
            scale = 1.0
    k = r['feetR'] - (r['feetL'] + r['feetR']) / 2   # 앞발 -> 몸 중심 거리 (ref 기준)
    items = []
    for key in keys:
        f = frames[key]
        px = f['feetR'] - k if anchor == 'front' else (f['feetL'] + f['feetR']) / 2
        py = f['feet_y'] + 1
        img = Image.fromarray(f['img'])
        if scale != 1.0:
            w, h = img.size
            img = img.convert('RGBa').resize((max(1, round(w * scale)), max(1, round(h * scale))), Image.LANCZOS).convert('RGBA')
        items.append((key, img, px * scale, py * scale))
    half = int(np.ceil(max(max(px, im.width - px) for _, im, px, py in items))) + 2
    top = int(np.ceil(max(py for _, im, px, py in items))) + 2
    return items, half * 2, top, scale


def render(img, px, py, W, H):
    can = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    can.paste(img, (int(round(W / 2 - px)), int(round(H - py))))
    arr = np.array(can)
    arr[arr[..., 3] < ALPHA_FLOOR] = 0
    return Image.fromarray(arr)


def parse_keys(frames, s):
    if s == 'all':
        return sorted(frames.keys(), key=lambda k: (int(k[1:].split('C')[0]), int(k.split('C')[1])))
    keys = s.split(',')
    missing = [k for k in keys if k not in frames]
    if missing:
        sys.exit(f'없는 프레임: {missing}')
    return keys


def export(work, out_root, clip, keys, ref, height, anchor, scale):
    frames = load(work)
    keys = parse_keys(frames, keys)
    items, W, H, s = layout(frames, keys, ref, height, anchor, scale)
    d = os.path.join(out_root, clip)
    os.makedirs(d, exist_ok=True)
    for i, (key, img, px, py) in enumerate(items):
        render(img, px, py, W, H).save(os.path.join(d, f"{clip}_{i:02d}_{key}.png"))
    print(json.dumps(dict(clip=clip, frames=len(items), canvas=[W, H], scale=round(s, 4), anchor=anchor, ref=ref), ensure_ascii=False))


def sheet(work, out, ref, height, anchor, cols):
    frames = load(work)
    keys = parse_keys(frames, 'all')
    items, W, H, s = layout(frames, keys, ref, height, anchor)
    rows = (len(items) + cols - 1) // cols
    big = Image.new('RGBA', (W * cols, H * rows), (0, 0, 0, 0))
    for i, (key, img, px, py) in enumerate(items):
        big.paste(render(img, px, py, W, H), ((i % cols) * W, (i // cols) * H))
    big.save(out)
    print(json.dumps(dict(sheet=out, cell=[W, H], scale=round(s, 4)), ensure_ascii=False))


# ───────────────────────── enhance ─────────────────────────

def enhance_image(im, scale):
    im = im.convert('RGBA')
    if scale != 1.0:
        W, H = im.size
        nw = max(2, int(round(W * scale / 2)) * 2)   # 짝수 폭 = 가운데 피벗 유지
        nh = max(1, int(round(H * scale)))
        im = im.convert('RGBa').resize((nw, nh), Image.LANCZOS).convert('RGBA')
    arr = np.array(im).astype(np.float32)
    rgb = Image.fromarray(arr[..., :3].astype(np.uint8)).filter(ImageFilter.UnsharpMask(radius=1.4, percent=70, threshold=2))
    al = arr[..., 3] / 255.0
    al = np.clip((al - 0.5) * 1.6 + 0.5, 0, 1) * 255
    out = np.dstack([np.array(rgb).astype(np.float32), al]).astype(np.uint8)
    out[out[..., 3] < ALPHA_FLOOR] = 0
    return Image.fromarray(out)


def enhance(inp, out, scale):
    os.makedirs(out, exist_ok=True)
    files = sorted(glob.glob(os.path.join(inp, '*.png')))
    for f in files:
        enhance_image(Image.open(f), scale).save(os.path.join(out, os.path.basename(f)))
    print(json.dumps(dict(enhanced=len(files), scale=scale, size=list(Image.open(os.path.join(out, os.path.basename(files[0]))).size))))


# ───────────────────────── preview ─────────────────────────

def preview(out, segs, zoom):
    clips = []
    for seg in segs:
        d, fps = seg.rsplit(':', 1)
        ims = [Image.open(p).convert('RGBA') for p in sorted(glob.glob(os.path.join(d, '*.png')))]
        clips.append((ims, int(round(1000 / float(fps)))))
    W = max(im.width for ims, _ in clips for im in ims) + 40
    H = max(im.height for ims, _ in clips for im in ims) + 16
    frames, durs = [], []
    for ims, dur in clips:
        for im in ims:
            c = Image.new('RGBA', (W, H), (238, 236, 232, 255))
            gy = H - 8
            c.alpha_composite(im, (W // 2 - im.width // 2, gy - im.height))
            ImageDraw.Draw(c).line([(0, gy), (W, gy)], fill=(150, 150, 150, 255))
            frames.append(c.resize((W * zoom, H * zoom), Image.LANCZOS).convert('P', palette=Image.ADAPTIVE, colors=255))
            durs.append(dur)
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=durs, loop=0, disposal=2)
    print(out, len(frames), 'frames')


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sp = ap.add_subparsers(dest='cmd', required=True)
    p = sp.add_parser('analyze'); p.add_argument('sheet'); p.add_argument('work'); p.add_argument('--flip', action='store_true')
    p = sp.add_parser('export'); p.add_argument('work'); p.add_argument('out_root'); p.add_argument('clip')
    p.add_argument('--keys', required=True); p.add_argument('--ref', required=True)
    p.add_argument('--height', type=float, default=STAND_HEIGHT); p.add_argument('--anchor', choices=['mid', 'front'], default='mid')
    p.add_argument('--scale', type=float, default=None)
    p = sp.add_parser('sheet'); p.add_argument('work'); p.add_argument('out'); p.add_argument('--ref', required=True)
    p.add_argument('--height', type=float, default=STAND_HEIGHT); p.add_argument('--anchor', choices=['mid', 'front'], default='mid')
    p.add_argument('--cols', type=int, default=10)
    p = sp.add_parser('enhance'); p.add_argument('inp'); p.add_argument('out'); p.add_argument('--scale', type=float, default=1.0)
    p = sp.add_parser('preview'); p.add_argument('out'); p.add_argument('segs', nargs='+'); p.add_argument('--scale', type=int, default=2)
    a = ap.parse_args()
    if a.cmd == 'analyze':
        analyze(a.sheet, a.work, a.flip)
    elif a.cmd == 'export':
        export(a.work, a.out_root, a.clip, a.keys, a.ref, a.height, a.anchor, a.scale)
    elif a.cmd == 'sheet':
        sheet(a.work, a.out, a.ref, a.height, a.anchor, a.cols)
    elif a.cmd == 'enhance':
        enhance(a.inp, a.out, a.scale)
    else:
        preview(a.out, a.segs, a.scale)


if __name__ == '__main__':
    main()

# 파이썬 미리보기 조립 (Unity 표와 같은 수치). PARTS_DIR 환경변수 = 파츠 폴더
import sys, json, math
import numpy as np
from PIL import Image
import os
PD = os.environ.get('PARTS_DIR', 'Parts')
parts = {}
def load(n, flip=False):
    key = (n, flip)
    if key not in parts:
        im = Image.open(f'{PD}/{n}.png').convert('RGBA')
        if flip: im = im.transpose(Image.FLIP_LEFT_RIGHT)
        parts[key] = im
    return parts[key]

def place(canvas, n, pivot, world, ang=0.0, flip=False, tint=1.0):
    im = load(n, flip)
    px, py = pivot
    if flip: px = im.width - 1 - px
    if tint != 1.0:
        a = np.asarray(im).astype(np.float32); a[..., :3] *= tint
        im = Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA')
    # rotate around pivot: expand canvas so pivot is center
    R = int(math.hypot(max(px, im.width - px), max(py, im.height - py))) + 2
    big = Image.new('RGBA', (2 * R, 2 * R))
    big.alpha_composite(im, (R - px, R - py))
    if ang: big = big.rotate(ang, resample=Image.BICUBIC, center=(R, R))
    canvas.alpha_composite(big, (int(round(world[0] - R)), int(round(world[1] - R))))

def rot(p, c, ang):
    a = math.radians(-ang)  # PIL rotate is counter-clockwise for positive ang (screen y down)
    x, y = p[0] - c[0], p[1] - c[1]
    return (c[0] + x * math.cos(a) - y * math.sin(a), c[1] + x * math.sin(a) + y * math.cos(a))

# local joints (unflipped part coords)
J = dict(
    Torso=dict(neck=(85, 35), sh_L=(40, 64), sh_R=(140, 64), hip_L=(70, 215), hip_R=(116, 215), waist=(91, 176)),
    UpperArm=dict(top=(60, 20), bot=(38, 108)),
    Forearm=dict(top=(37, 18), bot=(35, 104)),
    Hand=dict(top=(39, 16)),
    Thigh=dict(top=(60, 16), bot=(38, 134)),
    Shin=dict(top=(55, 20), bot=(40, 134)),
    Boot=dict(top=(38, 14)),
)
WID = dict(UpperArm_Back=105, Thigh_Back=109, Forearm_Back=70, Shin_Back=93, Hand_Back=83)

def flipx(n, p):
    w = load(n).width
    return (w - 1 - p[0], p[1])

def chain(canvas, side, T, pose, arm=True, only=(0, 1, 2)):
    # side 'L' = near (front parts, unflipped), 'R' = far (back parts, flipped)
    far = side == 'R'
    suf = '_Back' if far else '_Front'
    tint = 0.78 if far else 1.0
    segs = [('UpperArm', 'Forearm', 'Hand')] if arm else [('Thigh', 'Shin', 'Boot')]
    a, b, c = segs[0]
    root = T['sh_' + side] if arm else T['hip_' + side]
    angs = pose.get(('arm' if arm else 'leg') + side, (0, 0, 0))
    # far limbs are mirrored, so mirror their angles too
    sgn = -1 if far else 1
    flipC = far and arm  # boots keep toe forward; hands flipped with arm
    def P(n, key):
        p = J[n][key]
        nm = n + suf
        return flipx(nm, p) if (far and not (n == 'Boot')) else p
    # segment 1
    A1 = angs[0] * sgn
    if 0 in only: place(canvas, a + suf, J[a]['top'], root, A1, flip=far, tint=tint)
    top1 = P(a, 'top'); bot1 = P(a, 'bot')
    j1 = rot((root[0] + bot1[0] - top1[0], root[1] + bot1[1] - top1[1]), root, A1)
    A2 = A1 + angs[1] * sgn
    if 1 in only: place(canvas, b + suf, J[b]['top'], j1, A2, flip=far, tint=tint)
    top2 = P(b, 'top'); bot2 = P(b, 'bot')
    j2 = rot((j1[0] + bot2[0] - top2[0], j1[1] + bot2[1] - top2[1]), j1, A2)
    A3 = A2 + angs[2] * sgn
    if 2 in only: place(canvas, c + suf, J[c]['top'], j2, A3, flip=(far and c != 'Boot'), tint=tint)
    return j2

def render(pose, size=(700, 960)):
    cv = Image.new('RGBA', size)
    tx, ty = pose.get('torso', (260, 330))
    bob = pose.get('bob', 0)
    Tleg = {k: (tx + v[0], ty + v[1]) for k, v in J['Torso'].items()}
    ty = ty + bob
    Tl = {k: (tx + v[0], ty + v[1]) for k, v in J['Torso'].items()}
    hb = pose.get('headBob', 0)
    neck = Tl['neck']
    # back layer
    st = pose.get('scarf', (0, 0))
    place(cv, 'ScarfTail_Upper', (218, 8), (neck[0] - 58, neck[1] + 22 + hb), st[0])
    place(cv, 'ScarfTail_Lower', (148, 6), (neck[0] - 52, neck[1] + 34 + hb), st[1])
    chain(cv, 'R', Tl, pose, arm=True)
    K = pose.get('coatFollow', 0.85)
    # far leg, then back coat panel following the far thigh (pivot = far hip)
    chain(cv, 'R', Tleg, pose, arm=False)
    aR = -pose.get('legR', (0, 0, 0))[0]
    wB = (Tleg['waist'][0] + 6, Tleg['waist'][1] - 4)
    hipR = Tleg['hip_R']
    place(cv, 'Tabard_Back', (105 + hipR[0] - wB[0], 8 + hipR[1] - wB[1]), hipR, K * aR, tint=0.8)
    # near leg, then front coat panel following the near thigh (pivot = near hip)
    chain(cv, 'L', Tleg, pose, arm=False)
    aL = pose.get('legL', (0, 0, 0))[0]
    wF = Tleg['waist']; hipL = Tleg['hip_L']
    place(cv, 'Tabard_Front', (105 + hipL[0] - wF[0], 6 + hipL[1] - wF[1]), hipL, K * aL)
    # upper body over the coat
    place(cv, 'Torso', (0, 0), (tx, ty))
    chain(cv, 'L', Tl, pose, arm=True, only=(0,))
    place(cv, 'ShoulderCape', (125, 18), (neck[0] + 4, neck[1] + 8))
    chain(cv, 'L', Tl, pose, arm=True, only=(1, 2))
    place(cv, 'ScarfWrap', (85, 48), (neck[0] + 2, neck[1] + 26 + hb))
    place(cv, 'Helmet', (145, 262), (neck[0], neck[1] + 6 + hb), pose.get('head', 0))
    return cv

if __name__ == '__main__':
    out = sys.argv[2]
    pose = dict(armL=(0, 0, 0), armR=(0, 0, 0), legL=(0, 0, 0), legR=(0, 0, 0))
    cv = render(pose)
    bg = Image.new('RGBA', cv.size, (150, 150, 150, 255)); bg.alpha_composite(cv)
    bg.convert('RGB').save(out)

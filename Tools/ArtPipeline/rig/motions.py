# 리그 동작 생성 v2 (Idle / Walk / Run / Dash / Jump / Fall / Land) → rig_motions.json + 미리보기 GIF
# 기본 동작 (이동 · 검 스킬). 전체 JSON 은 gen_motions.py 로 만듦 (motions_extra.py 와 합침)
# 방향: 할로우 나이트 기사식 — 다리는 코트 밑에서 짧고 빠르게, 몸을 진행 방향으로 숙임, 팔은 몸 옆에 붙임,
#       코트 · 목도리 · 머리는 몸보다 늦게 따라옴, 점프 · 착지는 늘어남 · 눌림(Squash 노드 = 발 기준 크기)
# 단위: rot = 도(반시계 +, Unity z 와 같음), dy = 위로 + 픽셀(파츠 시트 기준), sx · sy = 배율
import json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rigfk
from PIL import Image, ImageDraw

PPU = 728 / 1.5
W0 = rigfk.WORLD0
ANKLE_Y = W0['Boot_Front'][1]
TAU = 2 * math.pi

def _leg(front):
    t, s, b = ('Thigh_Front', 'Shin_Front', 'Boot_Front') if front else ('Thigh_Back', 'Shin_Back', 'Boot_Back')
    return dict(hip=W0[t], r1=(W0[s][0] - W0[t][0], W0[s][1] - W0[t][1]), r2=(W0[b][0] - W0[s][0], W0[b][1] - W0[s][1]), names=(t, s, b))
LEGS = {'F': _leg(True), 'B': _leg(False)}
def L(v): return math.hypot(*v)
def ang(v): return math.degrees(math.atan2(-v[1], v[0]))
def wrap(a): return (a + 180) % 360 - 180
def smooth(u): u = max(0.0, min(1.0, u)); return u * u * (3 - 2 * u)

def ik(leg, hip_dy, target, boot_abs=0.0):
    g = LEGS[leg]
    H = (g['hip'][0], g['hip'][1] - hip_dy)
    L1, L2 = L(g['r1']), L(g['r2'])
    D = (target[0] - H[0], target[1] - H[1]); d = L(D)
    dmax = (L1 + L2) * 0.995
    if d > dmax: D = (D[0] * dmax / d, D[1] * dmax / d); d = dmax
    a = math.degrees(math.acos(max(-1, min(1, (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d)))))
    knee = None
    for sgn in (1, -1):
        u = rigfk.rotv((D[0] / d, D[1] / d), sgn * a)
        k = (H[0] + L1 * u[0], H[1] + L1 * u[1])
        if knee is None or k[0] > knee[0]: knee = k
    A = (H[0] + D[0], H[1] + D[1])
    t1 = wrap(ang((knee[0] - H[0], knee[1] - H[1])) - ang(g['r1']))
    t2 = wrap(ang((A[0] - knee[0], A[1] - knee[1])) - ang(g['r2']))
    return {g['names'][0]: t1, g['names'][1]: wrap(t2 - t1), g['names'][2]: wrap(boot_abs - t2)}

def foot(p, sf, S, h, cx):
    """디딤(sf): 앞→뒤 직선. 공중: 빨리 들었다가 앞으로 내딛음"""
    if p < sf:
        u = p / sf
        return cx + S - 2 * S * u, ANKLE_Y, -14 * smooth((u - 0.7) / 0.3)
    u = (p - sf) / (1 - sf)
    x = cx - S + 2 * S * smooth(u)
    y = ANKLE_Y - h * math.sin(math.pi * min(1, u * 1.15)) ** 0.8 if u < 0.87 else ANKLE_Y - h * 0.0
    return x, y, -14 + 22 * smooth(u)

def put(pose, node, **kw):
    pose.setdefault(node, {}).update(kw)

def legs_ik(pose, p, sf, S, h, hip_dy):
    cxF = W0['Thigh_Front'][0] - 4
    cxB = W0['Thigh_Back'][0] + 4
    th = {}
    for leg, ph, cx in (('F', p, cxF), ('B', (p + 0.5) % 1, cxB)):
        x, y, boot = foot(ph, sf, S, h, cx)
        for k, v in ik(leg, hip_dy, (x, y), boot).items():
            put(pose, k, rot=v)
        th[leg] = pose[LEGS[leg]['names'][0]]['rot']
    return th

# ── 이동 반복 ──
def locomotion(name, frames, sf, S, h, d0, bob, lean, leanBob, armBase, armA, fore, coatBase, coatFollow, coatA, scarfBase, scarfA, helmBase, helmA, runBob):
    out = []
    for i in range(frames + 1):
        p = (i % frames) / frames
        q = TAU * 2 * (p - (sf / 2 if runBob else 0))  # 걸음마다 한 번
        # 걷기: 발 디딜 때 낮음 / 달리기: 디딤 가운데 낮고 떠 있을 때 높음
        hip = -d0 - bob * math.cos(q)
        pose = {}
        put(pose, 'Hip', dy=hip)
        th = legs_ik(pose, p, sf, S, h, hip)
        put(pose, 'Torso', rot=lean + leanBob * math.cos(q))
        put(pose, 'Neck', dy=-1.5 * math.cos(q - 0.9))
        put(pose, 'Helmet', rot=helmBase + helmA * math.sin(q - 1.3))
        sw = math.cos(TAU * p)
        put(pose, 'UpperArm_Front', rot=armBase - armA * sw)
        put(pose, 'UpperArm_Back', rot=armBase + armA * sw)
        put(pose, 'Forearm_Front', rot=fore + 0.3 * armA * math.sin(TAU * p))
        put(pose, 'Forearm_Back', rot=fore - 0.3 * armA * math.sin(TAU * p))
        put(pose, 'Tabard_Front', rot=coatBase + coatFollow * th['F'] + coatA * math.sin(q - 1.4))
        put(pose, 'Tabard_Back', rot=coatBase + coatFollow * th['B'] + coatA * math.sin(q - 1.9))
        put(pose, 'ScarfTail_Upper', rot=scarfBase + scarfA * math.sin(q - 1.0))
        put(pose, 'ScarfTail_Lower', rot=scarfBase + 3 + scarfA * math.sin(q - 1.8))
        out.append(pose)
    return dict(name=name, fps=30, loop=True, poses=out)

def idle():
    fps, n = 30, 72  # 2.4초
    out = []
    for i in range(n + 1):
        t = TAU * (i % n) / n
        pose = {}
        put(pose, 'Torso', dy=1.6 * math.sin(t))
        put(pose, 'Neck', dy=1.0 * math.sin(t - 0.7))
        put(pose, 'Helmet', rot=0.7 * math.sin(t - 1.1))
        put(pose, 'UpperArm_Front', rot=0.8 * math.sin(t - 0.9)); put(pose, 'UpperArm_Back', rot=-0.8 * math.sin(t - 0.9))
        put(pose, 'Tabard_Front', rot=0.6 * math.sin(t - 1.4)); put(pose, 'Tabard_Back', rot=-0.6 * math.sin(t - 1.6))
        put(pose, 'ScarfTail_Upper', rot=3 * math.sin(t - 1.2)); put(pose, 'ScarfTail_Lower', rot=3.5 * math.sin(t - 1.9))
        out.append(pose)
    return dict(name='Idle', fps=fps, loop=True, poses=out)

# ── 자세 사이를 이어 붙이는 동작 ──
def blend(a, b, u):
    out = {}
    for k in set(a) | set(b):
        out[k] = {}
        for f in set(a.get(k, {})) | set(b.get(k, {})):
            dv = 1.0 if f in ('sx', 'sy') else 0.0
            va = a.get(k, {}).get(f, dv); vb = b.get(k, {}).get(f, dv)
            out[k][f] = va + (vb - va) * u
    return out

def keyed(name, keys, frames, loop=False, extra=None, fps=30):
    """keys: [(frame, pose)] 사이를 부드럽게(smoothstep) 잇는다. extra(i, pose) 로 흔들림 추가"""
    out = []
    for i in range(frames + 1):
        j = 0
        while j + 1 < len(keys) and keys[j + 1][0] <= i: j += 1
        if j + 1 < len(keys):
            (fa, pa), (fb, pb) = keys[j], keys[j + 1]
            pose = blend(pa, pb, smooth((i - fa) / (fb - fa)))
        else:
            pose = blend(keys[-1][1], keys[-1][1], 0)
        if extra: extra(i, pose)
        out.append(pose)
    return dict(name=name, fps=fps, loop=loop, poses=out)

def P(**nodes):
    """P(Torso=dict(rot=..), ...) 자세 만들기"""
    return {k: dict(v) for k, v in nodes.items()}

DASH = P(Hip=dict(dy=-30), Squash=dict(sx=1.06, sy=0.95), Torso=dict(rot=-22), Neck=dict(dy=-3), Helmet=dict(rot=12),
         Thigh_Front=dict(rot=22), Shin_Front=dict(rot=-48), Boot_Front=dict(rot=-4),
         Thigh_Back=dict(rot=-22), Shin_Back=dict(rot=-46), Boot_Back=dict(rot=-12),
         UpperArm_Front=dict(rot=-38), Forearm_Front=dict(rot=20), UpperArm_Back=dict(rot=-32), Forearm_Back=dict(rot=16),
         Tabard_Front=dict(rot=-16), Tabard_Back=dict(rot=-26), ScarfTail_Upper=dict(rot=-22), ScarfTail_Lower=dict(rot=-18))

def dash():
    def flutter(i, p):
        hip = p['Hip']['dy']
        for leg, tgt, boot in (('F', (W0['Thigh_Front'][0] + 46, ANKLE_Y), 0), ('B', (W0['Thigh_Back'][0] - 78, ANKLE_Y - 34), -28)):
            for k, v in ik(leg, hip, tgt, boot).items(): put(p, k, rot=v)
        t = TAU * i / 6
        p['Tabard_Front']['rot'] += 3 * math.sin(t); p['Tabard_Back']['rot'] += 3 * math.sin(t - 1)
        p['ScarfTail_Upper']['rot'] += 5 * math.sin(t); p['ScarfTail_Lower']['rot'] += 5 * math.sin(t - 1.2)
    return keyed('Dash', [(0, DASH), (6, DASH)], 6, loop=True, extra=flutter)

TAKEOFF = P(Squash=dict(sx=0.94, sy=1.08), Hip=dict(dy=4),
            Thigh_Front=dict(rot=4), Shin_Front=dict(rot=-4), Boot_Front=dict(rot=-28),
            Thigh_Back=dict(rot=-4), Shin_Back=dict(rot=-6), Boot_Back=dict(rot=-30),
            UpperArm_Front=dict(rot=-16), UpperArm_Back=dict(rot=-20), Forearm_Front=dict(rot=8), Forearm_Back=dict(rot=6),
            Torso=dict(rot=-2), Helmet=dict(rot=2), Tabard_Front=dict(rot=2), Tabard_Back=dict(rot=-2),
            ScarfTail_Upper=dict(rot=10), ScarfTail_Lower=dict(rot=12))
TUCK = P(Squash=dict(sx=1.0, sy=1.0),
         Thigh_Front=dict(rot=48), Shin_Front=dict(rot=-88), Boot_Front=dict(rot=-8),
         Thigh_Back=dict(rot=22), Shin_Back=dict(rot=-92), Boot_Back=dict(rot=-14),
         UpperArm_Front=dict(rot=-10), UpperArm_Back=dict(rot=-16), Forearm_Front=dict(rot=24), Forearm_Back=dict(rot=20),
         Torso=dict(rot=-3), Helmet=dict(rot=3), Tabard_Front=dict(rot=24), Tabard_Back=dict(rot=8),
         ScarfTail_Upper=dict(rot=14), ScarfTail_Lower=dict(rot=16))
FALL = P(Thigh_Front=dict(rot=10), Shin_Front=dict(rot=-18), Boot_Front=dict(rot=-22),
         Thigh_Back=dict(rot=-10), Shin_Back=dict(rot=-26), Boot_Back=dict(rot=-24),
         UpperArm_Front=dict(rot=-14), Forearm_Front=dict(rot=34), UpperArm_Back=dict(rot=-20), Forearm_Back=dict(rot=28),
         Torso=dict(rot=2), Helmet=dict(rot=3), Neck=dict(dy=2), Tabard_Front=dict(rot=12), Tabard_Back=dict(rot=-14),
         ScarfTail_Upper=dict(rot=-48), ScarfTail_Lower=dict(rot=-44))

def jump():
    return keyed('Jump', [(0, {}), (2, TAKEOFF), (7, TUCK), (10, TUCK)], 10)

def fall():
    def flutter(i, p):
        t = TAU * i / 12
        p['Tabard_Front']['rot'] += 3 * math.sin(2 * t); p['Tabard_Back']['rot'] += 3 * math.sin(2 * t - 1)
        p['ScarfTail_Upper']['rot'] += 7 * math.sin(2 * t); p['ScarfTail_Lower']['rot'] += 7 * math.sin(2 * t - 1.3)
        p['UpperArm_Front']['rot'] += 2 * math.sin(t); p['UpperArm_Back']['rot'] += 2 * math.sin(t - 0.8)
    return keyed('Fall', [(0, FALL), (12, FALL)], 12, loop=True, extra=flutter)

def land():
    def legs(i, p):
        hip = p.get('Hip', {}).get('dy', 0.0)
        for leg, tgt in (('F', W0['Boot_Front']), ('B', W0['Boot_Back'])):
            for k, v in ik(leg, hip, tgt, 0).items(): put(p, k, rot=v)
    hit = P(Squash=dict(sx=1.08, sy=0.9), Hip=dict(dy=-10), Torso=dict(rot=-6), Helmet=dict(rot=-4), Neck=dict(dy=-3),
            UpperArm_Front=dict(rot=14), UpperArm_Back=dict(rot=10), Forearm_Front=dict(rot=14),
            Tabard_Front=dict(rot=10), Tabard_Back=dict(rot=-10), ScarfTail_Upper=dict(rot=-30), ScarfTail_Lower=dict(rot=-26))
    low = P(Squash=dict(sx=1.03, sy=0.97), Hip=dict(dy=-22), Torso=dict(rot=-4), Helmet=dict(rot=-2),
            UpperArm_Front=dict(rot=8), UpperArm_Back=dict(rot=6), Forearm_Front=dict(rot=10),
            Tabard_Front=dict(rot=-3), Tabard_Back=dict(rot=3), ScarfTail_Upper=dict(rot=6), ScarfTail_Lower=dict(rot=8))
    over = P(Squash=dict(sx=0.99, sy=1.02), Hip=dict(dy=-2), Helmet=dict(rot=1), ScarfTail_Upper=dict(rot=-3))
    return keyed('Land', [(0, hit), (3, low), (6, over), (8, {})], 8, extra=legs)


# ── 검 스킬 ──
# 칼 방향은 화면 기준 각도(0 = 앞, 90 = 위)로 정하고 WeaponSlot 회전을 거꾸로 계산한다
def arm(pose, upper, fore, sword=None, hand=0.0, back=(-18, 22)):
    put(pose, 'UpperArm_Front', rot=upper); put(pose, 'Forearm_Front', rot=fore); put(pose, 'Hand_Front', rot=hand)
    put(pose, 'UpperArm_Back', rot=back[0]); put(pose, 'Forearm_Back', rot=back[1])
    if sword is not None:
        torso = pose.get('Torso', {}).get('rot', 0.0)
        put(pose, 'WeaponSlot', rot=wrap(sword - (torso + upper + fore + hand)))
    return pose

def stance(pose, hip, front_dx=0.0, back_dx=0.0, back_lift=0.0, front_boot=0.0, back_boot=0.0):
    """발 위치(가만히 선 자리 기준 앞뒤 px)로 다리를 IK. hip = Hip 위아래(+ 위)"""
    put(pose, 'Hip', dy=hip)
    for leg, dx, lift, boot in (('F', front_dx, 0.0, front_boot), ('B', back_dx, back_lift, back_boot)):
        base = W0['Boot_Front'] if leg == 'F' else W0['Boot_Back']
        for k, v in ik(leg, hip, (base[0] + dx, base[1] - lift), boot).items(): put(pose, k, rot=v)
    return pose

def S_(torso=0.0, helm=0.0, coatF=0.0, coatB=0.0, scarf=0.0, sx=1.0, sy=1.0, neck=0.0):
    p = {}
    put(p, 'Torso', rot=torso); put(p, 'Helmet', rot=helm); put(p, 'Neck', dy=neck)
    put(p, 'Tabard_Front', rot=coatF); put(p, 'Tabard_Back', rot=coatB)
    put(p, 'ScarfTail_Upper', rot=scarf); put(p, 'ScarfTail_Lower', rot=scarf + 3)
    if sx != 1.0 or sy != 1.0: put(p, 'Squash', sx=sx, sy=sy)
    return p

def NEUTRAL():
    return stance(arm(S_(), 0, 0, 0), 0)

def READY():  # 연환참 사이 자세: 칼을 앞으로 들고 살짝 낮춤
    return stance(arm(S_(torso=-6, helm=-2, coatF=-3, coatB=-4, scarf=-8), 45, 35, 25), -10, 14, -12)

def lunge():
    wind = stance(arm(S_(torso=2, helm=3, coatF=2, coatB=-2, scarf=4, sx=0.97, sy=1.03), 150, 25, 165), -6, -6, -4)
    hit = stance(arm(S_(torso=-20, helm=-4, coatF=-14, coatB=-20, scarf=-26, sx=1.05, sy=0.96, neck=-3), 78, 6, -8),
                 -30, 72, -64, 0, 0, -22)
    follow = stance(arm(S_(torso=-18, helm=-3, coatF=-8, coatB=-14, scarf=-18, neck=-2), 42, 0, -42), -26, 72, -64, 0, 0, -22)
    settle = stance(arm(S_(torso=-8, helm=-1, coatF=-2, coatB=-4, scarf=-6), 24, 14, 0), -10, 30, -26)
    return keyed('Skill_SwordLunge', [(0, NEUTRAL()), (2, wind), (4, hit), (6, follow), (9, settle), (12, NEUTRAL())], 12)

def chain1():
    wind = stance(arm(S_(torso=2, helm=2, scarf=2), 128, 20, 150), -4, 6, -6)
    hit = stance(arm(S_(torso=-12, helm=-3, coatF=-8, coatB=-10, scarf=-16, sx=1.03, sy=0.98), 86, 4, 8), -14, 24, -20)
    follow = stance(arm(S_(torso=-12, helm=-2, coatF=-6, coatB=-8, scarf=-12), 52, 0, -38), -14, 24, -20)
    return keyed('Skill_SwordChain_1', [(0, NEUTRAL()), (1, wind), (3, hit), (5, follow), (8, READY())], 8)

def chain2():
    wind = stance(arm(S_(torso=-10, helm=-2, coatF=-5, coatB=-7, scarf=-10), 30, 10, -55), -16, 22, -18)
    hit = stance(arm(S_(torso=-4, helm=2, coatF=-6, coatB=-10, scarf=-16, sx=0.98, sy=1.03), 122, 10, 70), -8, 22, -18)
    follow = stance(arm(S_(torso=0, helm=3, coatF=-2, coatB=-4, scarf=-8), 150, 18, 115), -6, 22, -18)
    return keyed('Skill_SwordChain_2', [(0, READY()), (1, wind), (3, hit), (5, follow), (8, READY())], 8)

def chain3():
    wind = stance(arm(S_(torso=6, helm=5, coatF=3, coatB=-2, scarf=6, sx=0.96, sy=1.05), 172, 28, 125, back=(-30, 30)), 2, 10, -10)
    hit = stance(arm(S_(torso=-22, helm=-6, coatF=-16, coatB=-22, scarf=-30, sx=1.07, sy=0.93, neck=-4), 72, 0, -52),
                 -32, 60, -50, 0, 0, -16)
    hold = stance(arm(S_(torso=-22, helm=-6, coatF=-10, coatB=-16, scarf=-22, sx=1.04, sy=0.96, neck=-4), 70, 0, -56),
                  -32, 60, -50, 0, 0, -16)
    return keyed('Skill_SwordChain_3', [(0, READY()), (3, wind), (5, hit), (8, hold), (13, NEUTRAL())], 13)

def GUARD():  # 흘려베기 자세: 칼을 비스듬히 세워 앞을 막음, 뒷손으로 받침
    return stance(arm(S_(torso=-4, helm=-2, coatF=-2, coatB=-3, scarf=-6), 62, 62, 72, back=(48, 70)), -12, 16, -14)

def parry():
    return keyed('Skill_SwordParry', [(0, NEUTRAL()), (2, GUARD()), (6, GUARD())], 6)

def parry_counter():
    deflect = stance(arm(S_(torso=4, helm=3, scarf=2), 96, 50, 112, back=(20, 40)), -8, 12, -12)
    hit = stance(arm(S_(torso=-22, helm=-5, coatF=-16, coatB=-22, scarf=-30, sx=1.06, sy=0.95, neck=-3), 84, 0, -12),
                 -30, 70, -60, 0, 0, -20)
    follow = stance(arm(S_(torso=-20, helm=-4, coatF=-10, coatB=-16, scarf=-22, neck=-2), 46, 0, -48), -28, 70, -60, 0, 0, -20)
    return keyed('Skill_SwordParry_Counter', [(0, GUARD()), (1, deflect), (3, hit), (6, follow), (11, NEUTRAL())], 11)

def parry_fail():
    recoil = stance(arm(S_(torso=10, helm=8, coatF=6, coatB=4, scarf=10, sx=0.97, sy=1.02, neck=2), 30, 40, 10, back=(-30, 10)), -6, -6, -26)
    slump = stance(arm(S_(torso=-6, helm=-6, coatF=2, coatB=-2, scarf=4, sx=1.03, sy=0.96, neck=-3), 12, 10, -62), -20, 4, -22)
    return keyed('Skill_SwordParry_Fail', [(0, GUARD()), (2, recoil), (5, slump), (9, NEUTRAL())], 9)

SKILLS = [lunge(), chain1(), chain2(), chain3(), parry(), parry_counter(), parry_fail()]

MOTIONS = [
    idle(),
    locomotion('Walk', 18, sf=0.6, S=62, h=11, d0=17, bob=2.5, lean=-4, leanBob=1.0, armBase=-4, armA=9, fore=12,
               coatBase=-3, coatFollow=0.25, coatA=2.5, scarfBase=-12, scarfA=4, helmBase=-1, helmA=1.2, runBob=False),
    locomotion('Run', 12, sf=0.4, S=62, h=42, d0=24, bob=5, lean=-13, leanBob=2.0, armBase=-20, armA=11, fore=28,
               coatBase=-12, coatFollow=0.2, coatA=4, scarfBase=-34, scarfA=7, helmBase=-4, helmA=2, runBob=True),
    dash(), jump(), fall(), land(),
] + SKILLS

def to_json(motions):
    out = []
    for m in motions:
        chans = set()
        for p in m['poses']:
            for k, v in p.items():
                for f in v: chans.add((k, f))
        curves = []
        for (k, f) in sorted(chans):
            dv = 1.0 if f in ('sx', 'sy') else 0.0
            vals = [round(p.get(k, {}).get(f, dv), 4) for p in m['poses']]
            kind = {'rot': 'rot', 'dy': 'posY', 'dx': 'posX', 'sx': 'scaleX', 'sy': 'scaleY'}[f]
            curves.append(dict(node=k, kind=kind, values=vals))
        out.append(dict(name=m['name'], fps=m['fps'], loop=m['loop'], curves=curves))
    return dict(ppu=PPU, motions=out)

def frame_img(p, i, speed, fps, label=None, scale=0.5, sword=True, weapon='Sword'):
    hidden = tuple(w for w in ('Sword', 'Spear', 'Hammer') if w != weapon) if sword else ('Sword', 'Spear', 'Hammer', 'WeaponSlot')
    im = rigfk.render(p, hidden=hidden)
    bg = Image.new('RGBA', im.size, (150, 150, 150, 255)); d = ImageDraw.Draw(bg)
    gy = int(rigfk.ROOT[1]) + 2; d.line([(0, gy), (im.width, gy)], fill=(90, 90, 90, 255), width=3)
    off = (i * speed * PPU / fps) % 120
    for x in range(-120, im.width + 120, 120):
        xx = int(x - off); d.line([(xx, gy), (xx, gy + 25)], fill=(60, 60, 60, 255), width=4)
    bg.alpha_composite(im)
    fr = bg.convert('RGB').crop((40, 60, 680, 900)).resize((int(640 * scale), int(840 * scale)), Image.LANCZOS)
    if label: ImageDraw.Draw(fr).text((8, 8), label, fill=(255, 255, 255))
    return fr

if __name__ == '__main__':
    outdir = sys.argv[1]
    os.makedirs(outdir, exist_ok=True)
    json.dump(to_json(MOTIONS), open(f'{outdir}/rig_motions.json', 'w'))
    print('ok', [m['name'] + ':' + str(len(m['poses'])) for m in MOTIONS])

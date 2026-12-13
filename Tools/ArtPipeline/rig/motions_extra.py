# 리그 동작 추가분: 이단 점프 · 벽 · 갈고리 · 피격 · 사망 · 교체 스킬 · 무기별 기본 공격 · 창/망치 전투 스킬
# motions.py 의 도구(put · ik · stance · arm · S_ · keyed · P …)를 씀. gen_motions.py 가 합쳐서 JSON 으로 냄
import math
import rigfk
from motions import (put, ik, stance, S_, keyed, blend, P, NEUTRAL, W0, ANKLE_Y, TAU, wrap, smooth, LEGS, TUCK, FALL)

def over(a, b):
    """a 자세를 복사하고 b 에 있는 값만 덮어씀"""
    out = {k: dict(v) for k, v in a.items()}
    for k, v in b.items(): out.setdefault(k, {}).update(v)
    return out

# 무기 그림의 기본 각도 (rig_table 의 rot). 칼은 앞, 창은 15° 위, 망치는 머리가 아래 앞(-75°)
WEAPON_ROT = {'Sword': 0.0, 'Spear': 15.0, 'Hammer': -75.0}

def warm(pose, upper, fore, ang, weapon='Sword', hand=0.0, back=(-18, 22)):
    """arm() 과 같지만 무기 기본 각도를 빼서 WeaponSlot 회전을 정함. ang = 무기 끝 방향(화면 각도)"""
    put(pose, 'UpperArm_Front', rot=upper); put(pose, 'Forearm_Front', rot=fore); put(pose, 'Hand_Front', rot=hand)
    put(pose, 'UpperArm_Back', rot=back[0]); put(pose, 'Forearm_Back', rot=back[1])
    torso = pose.get('Torso', {}).get('rot', 0.0)
    put(pose, 'WeaponSlot', rot=wrap(ang - WEAPON_ROT[weapon] - (torso + upper + fore + hand)))
    return pose

def rest_angle(weapon, torso=0.0):
    return WEAPON_ROT[weapon] + torso

# ───────── 이동 추가 ─────────
def double_jump():
    """앞으로 한 바퀴 돌며 무릎 접기 (Hip 을 허리 기준으로 -360°)"""
    def spin(i, p):
        u = smooth(min(1.0, i / 9))
        put(p, 'Hip', rot=-360 * u)
    tuck = over(TUCK, P(Thigh_Front=dict(rot=60), Shin_Front=dict(rot=-110), Thigh_Back=dict(rot=40), Shin_Back=dict(rot=-110),
                         UpperArm_Front=dict(rot=30), Forearm_Front=dict(rot=60), UpperArm_Back=dict(rot=24), Forearm_Back=dict(rot=60)))
    return keyed('DoubleJump', [(0, TUCK), (3, tuck), (9, tuck), (11, TUCK)], 11, extra=spin)

def wall_brace(phase):
    # Facing right, the wall is at x ~= 103 in the 728 px reference pose.
    # The hip is near the wall; the chest and visor lean out into open space.
    wave = math.sin(phase)
    lift = -2 + 3 * wave
    shift = -106
    p = S_(torso=-25, helm=15 + 2 * wave, coatF=0, coatB=-7, scarf=66)
    warm(p, 120 + 2 * wave, -66, 43 + 2 * wave, back=(-102, -42))
    # Open the shoulders in three-quarter view. Wall forearm runs up beside the visor.
    put(p, 'UpperArm_Back', dx=-105, dy=-14)
    put(p, 'Hand_Back', rot=8)
    put(p, 'UpperArm_Front', dx=86, dy=-4)
    put(p, 'Hip', dx=shift, dy=lift)
    # Long supporting leg, heel on the wall. The other knee leads the jump.
    for leg, x, y, angle in [('F', 153, 765, -30), ('B', 316, 706 - 5 * wave, -53)]:
        for name, rot in ik(leg, lift, (x - shift, y), angle).items():
            put(p, name, rot=rot)
    put(p, 'ScarfTail_Upper', rot=67 + 5 * math.sin(phase * 2))
    put(p, 'ScarfTail_Lower', rot=77 + 6 * math.sin(phase * 2 - .9))
    put(p, 'Tabard_Back', rot=-7 + 3 * math.sin(phase * 2 - .5))
    return p

def wall_slide():
    return dict(name='WallSlide', fps=30, loop=True,
                poses=[wall_brace(TAU * i / 24) for i in range(25)])

def wall_jump():
    # Keep the wall-side leg long through release. The leading knee stays in front
    # while the raised arm peels away and the sword settles into the air pose.
    push = warm(S_(torso=-26, helm=17, coatF=-4, coatB=-10, scarf=50),
                116, -56, 38, back=(-95, -39))
    put(push, 'UpperArm_Back', dx=-88, dy=-16)
    put(push, 'UpperArm_Front', dx=76, dy=-3)
    put(push, 'Hand_Back', rot=3)
    put(push, 'Hip', dx=-78, dy=11)
    for k, v in dict(Thigh_Front=-24, Shin_Front=-13, Boot_Front=-8,
                     Thigh_Back=56, Shin_Back=-98, Boot_Back=0).items():
        put(push, k, rot=v)
    launch = warm(S_(torso=-25, helm=21, coatF=-10, coatB=-14, scarf=11),
                  103, -31, 31, back=(-64, -14))
    put(launch, 'UpperArm_Back', dx=-53, dy=-17)
    put(launch, 'UpperArm_Front', dx=57)
    put(launch, 'Hip', dx=-24, dy=15)
    for k, v in dict(Thigh_Front=-34, Shin_Front=-13, Boot_Front=-4,
                     Thigh_Back=57, Shin_Back=-102, Boot_Back=8).items():
        put(launch, k, rot=v)
    recover = warm(S_(torso=-15, helm=12, coatF=-3, coatB=-18, scarf=-20),
                   75, 1, 21, back=(-38, 4))
    put(recover, 'UpperArm_Back', dx=-21)
    put(recover, 'UpperArm_Front', dx=22)
    for k, v in dict(Thigh_Front=1, Shin_Front=-55, Boot_Front=-6,
                     Thigh_Back=50, Shin_Back=-95, Boot_Back=6).items():
        put(recover, k, rot=v)
    return keyed('WallJump', [(0, wall_brace(0)), (1, push), (3, launch),
                              (6, recover), (10, TUCK)], 10)

def grapple():
    """갈고리에 끌려감: 앞팔을 위 앞으로 뻗고 몸은 늘어남, 다리 · 코트 · 목도리는 뒤로"""
    p = S_(torso=-12, helm=-4, coatF=-18, coatB=-26, scarf=-40, sx=0.96, sy=1.04)
    p = warm(p, 135, -5, 40, back=(-40, 20))
    for k, v in dict(Thigh_Front=-10, Shin_Front=-30, Boot_Front=-25, Thigh_Back=-30, Shin_Back=-40, Boot_Back=-30).items(): put(p, k, rot=v)
    def flutter(i, q):
        t = TAU * i / 8
        q['ScarfTail_Upper']['rot'] += 6 * math.sin(t); q['ScarfTail_Lower']['rot'] += 6 * math.sin(t - 1.2)
        q['Tabard_Front']['rot'] += 3 * math.sin(t); q['Tabard_Back']['rot'] += 3 * math.sin(t - 1)
    return keyed('Grapple', [(0, p), (8, p)], 8, loop=True, extra=flutter)

def hurt():
    hit = stance(warm(S_(torso=14, helm=12, coatF=8, coatB=6, scarf=12, sx=0.95, sy=1.04, neck=2), -40, 30, -40, back=(40, 20)), -10, -10, -24)
    hold = stance(warm(S_(torso=8, helm=6, coatF=4, coatB=2, scarf=6), -20, 20, -30, back=(20, 20)), -14, -8, -20)
    return keyed('Hurt', [(0, NEUTRAL()), (1, hit), (5, hold), (11, NEUTRAL())], 11)

def death():
    """맞고 젖혀짐 → 무릎 꿇음 → 앞으로 쓰러짐 (Squash 를 발 기준으로 돌림) → 누운 채 유지"""
    hit = stance(warm(S_(torso=14, helm=12, coatF=8, coatB=6, scarf=12, neck=2), -40, 30, -40, back=(40, 20)), -10, -10, -24)
    kneel = stance(warm(S_(torso=-14, helm=-16, coatF=4, coatB=-4, scarf=10, neck=-4), 10, 10, -80, back=(10, 10)), -78, 10, -40, 0, 0, -40)
    down = over(kneel, P(Squash=dict(rot=-78), Torso=dict(rot=-6), Helmet=dict(rot=-6),
                         ScarfTail_Upper=dict(rot=30), ScarfTail_Lower=dict(rot=34)))
    return keyed('Death', [(0, NEUTRAL()), (2, hit), (10, kneel), (16, kneel), (22, down), (30, down)], 30)

# ───────── 교체 스킬 ─────────
def super_jump():
    crouch = stance(warm(S_(torso=-6, helm=-4, coatF=-2, coatB=-4, scarf=-4, sx=1.06, sy=0.9), 40, 80, 90), -40, 6, -8)
    rise = warm(S_(torso=2, helm=4, coatF=2, coatB=-2, scarf=28, sx=0.92, sy=1.1, neck=2), 178, 0, 90, back=(-10, 10))
    for k, v in dict(Thigh_Front=4, Shin_Front=-6, Boot_Front=-36, Thigh_Back=-6, Shin_Back=-8, Boot_Back=-38).items(): put(rise, k, rot=v)
    rise2 = over(rise, P(Squash=dict(sx=0.97, sy=1.04)))
    return [keyed('Swap_SuperJump_Windup', [(0, NEUTRAL()), (3, crouch), (4, crouch)], 4),
            keyed('Swap_SuperJump', [(0, rise), (8, rise2), (12, rise2)], 12)]

def spear_rush():
    p = stance(warm(S_(torso=-20, helm=-4, coatF=-24, coatB=-34, scarf=-30, sx=1.05, sy=0.96), 86, 2, 0, 'Spear', back=(62, 34)),
               -26, 40, -80, 0, 30, -26)
    def flutter(i, q):
        t = TAU * i / 6
        q['ScarfTail_Upper']['rot'] += 5 * math.sin(t); q['ScarfTail_Lower']['rot'] += 5 * math.sin(t - 1.2)
        q['Tabard_Front']['rot'] += 3 * math.sin(t); q['Tabard_Back']['rot'] += 3 * math.sin(t - 1)
    return keyed('Swap_SpearRush', [(0, p), (6, p)], 6, loop=True, extra=flutter)

def HAMMER_UP(torso=6):
    return stance(warm(S_(torso=torso, helm=4, coatF=2, coatB=-2, scarf=4, sx=1.02, sy=0.97), 165, 30, 150, 'Hammer', back=(150, 34)), -12, 18, -18)

def hammer_smash(name, heavy):
    k = 1.0 if heavy else 0.7
    hit = stance(warm(S_(torso=-26 * k, helm=-8 * k, coatF=-14, coatB=-20, scarf=-26, sx=1 + 0.09 * k, sy=1 - 0.11 * k, neck=-4),
                      70, 0, -50, 'Hammer', back=(58, 12)), -36 * k, 50, -40, 0, 0, -16)
    hold = over(hit, P(Squash=dict(sx=1 + 0.04 * k, sy=1 - 0.05 * k)))
    end = 16 if heavy else 12
    return keyed(name, [(0, HAMMER_UP()), (2 if heavy else 1, HAMMER_UP(9)), (4 if heavy else 3, hit), (8 if heavy else 6, hold), (end, NEUTRAL())], end)

def hammer_charge():
    def tremble(i, p):
        p['Torso']['rot'] += 1.2 * math.sin(i * 2.6); p['Helmet']['rot'] += 1.0 * math.sin(i * 3.1 + 1)
        p['WeaponSlot']['rot'] += 1.5 * math.sin(i * 2.2 + 0.5)
    loop = keyed('Swap_HammerCharge_Loop', [(0, HAMMER_UP()), (8, HAMMER_UP())], 8, loop=True, extra=tremble)
    return [loop, hammer_smash('Swap_HammerCharge_End', True), hammer_smash('Swap_HammerCharge_Weak', False)]

# ───────── 기본 공격 (윗몸 레이어: 몸통 · 헬멧 · 팔 · 무기만) ─────────
def U(torso, upper, fore, ang, weapon, back=None, helm=None):
    p = {}
    put(p, 'Torso', rot=torso); put(p, 'Helmet', rot=helm if helm is not None else torso * 0.3)
    return warm(p, upper, fore, ang, weapon, back=back if back else ((-18, 22) if weapon == 'Sword' else (upper * 0.75, fore + 25)))

def U_REST(weapon):
    return U(0, 0, 0, rest_angle(weapon), weapon, back=(0, 0), helm=0)

ATTACKS = {
    # 무기: { 방향: [(프레임, torso, upper, fore, 무기 각도), ...] }  처음 = 쉬는 자세, 끝 = 쉬는 자세
    'Sword': {
        'Fwd_1':   [(1, 3, 130, 20, 150), (3, -10, 85, 5, 5), (5, -10, 50, 0, -40)],
        'Fwd_2':   [(1, -6, 25, 10, -50), (3, -6, 105, 10, 45), (5, -2, 140, 15, 100)],
        'Up':      [(1, 0, 40, 60, 10), (3, 4, 150, 10, 95), (5, 6, 175, -10, 150)],
        'Down':    [(1, 0, 120, 20, 120), (3, -22, 50, -10, -60), (5, -22, 30, -10, -80)],
        'Dash':    [(1, -18, 60, 60, 10), (3, -24, 85, -5, 0), (5, -22, 80, 0, -5)],
        'Air':     [(1, 0, 130, 20, 150), (3, -6, 85, 5, 0), (5, -6, 50, 0, -40)],
        'AirUp':   [(1, 0, 40, 60, 10), (3, 4, 150, 10, 95), (5, 6, 175, -10, 150)],
        'AirDown': [(1, 0, 100, 40, 60), (3, -6, 10, -10, -90), (5, -6, 0, -5, -95)],
    },
    'Spear': {
        'Fwd_1':   [(1, 4, 45, 60, 0), (3, -12, 88, 0, 0), (5, -12, 85, 0, 0)],
        'Fwd_2':   [(1, 4, 40, 60, 10), (3, -14, 95, 0, 10), (5, -14, 92, 0, 10)],
        'Up':      [(1, 0, 40, 80, 60), (3, 4, 160, 0, 85), (5, 4, 158, 0, 85)],
        'Down':    [(1, 0, 60, 40, -10), (3, -20, 50, -5, -40), (5, -20, 48, -5, -42)],
        'Dash':    [(1, -16, 50, 50, 0), (3, -24, 88, 0, -3), (5, -24, 86, 0, -3)],
        'Air':     [(1, 2, 45, 60, 0), (3, -8, 88, 0, 0), (5, -8, 86, 0, 0)],
        'AirUp':   [(1, 0, 40, 80, 60), (3, 4, 160, 0, 85), (5, 4, 158, 0, 85)],
        'AirDown': [(1, 0, 120, 40, 60), (3, -4, 5, 0, -90), (5, -4, 4, 0, -90)],
    },
    'Hammer': {
        'Fwd_1':   [(1, 8, 165, 30, 150), (4, -22, 75, 0, -45), (6, -22, 60, 0, -60)],
        'Fwd_2':   [(1, 5, -20, 40, 175), (4, -15, 85, 0, 0), (6, -8, 130, 10, 60)],
        'Up':      [(1, -10, 20, 20, -60), (4, 6, 155, 0, 100), (6, 8, 175, 0, 140)],
        'Down':    [(1, 8, 165, 30, 150), (4, -28, 40, -10, -75), (6, -28, 36, -10, -80)],
        'Dash':    [(1, -16, -20, 40, 175), (4, -24, 85, 0, 0), (6, -20, 130, 10, 60)],
        'Air':     [(1, 6, 165, 30, 150), (4, -14, 75, 0, -45), (6, -14, 60, 0, -60)],
        'AirUp':   [(1, -10, 20, 20, -60), (4, 6, 155, 0, 100), (6, 8, 175, 0, 140)],
        'AirDown': [(1, 6, 150, 30, 140), (4, -8, 5, 0, -90), (6, -8, 4, 0, -92)],
    },
}

def attacks():
    out = []
    for weapon, table in ATTACKS.items():
        end = 12 if weapon == 'Hammer' else 9
        for d, keys in table.items():
            ks = [(0, U_REST(weapon))]
            for (f, torso, upper, fore, ang) in keys:
                ks.append((f, U(torso, upper, fore, ang, weapon)))
            ks.append((end, U_REST(weapon)))
            out.append(keyed(f'Attack_{weapon}_{d}', ks, end))
    return out

# ───────── 창 · 망치 전투 스킬 (몸 전체) ─────────
def spear_skills():
    pull = stance(warm(S_(torso=-8, helm=-2, coatF=-4, coatB=-6, scarf=-10), 55, 50, 0, 'Spear', back=(40, 60)), -18, 40, -40)
    thrust = stance(warm(S_(torso=-12, helm=-3, coatF=-6, coatB=-8, scarf=-14, sx=1.02, sy=0.98), 90, 0, 0, 'Spear', back=(66, 26)), -18, 40, -40)
    focus = keyed('Skill_SpearFocus', [(0, pull), (1, thrust), (3, pull), (4, thrust), (6, pull)], 6, loop=True)
    back = stance(warm(S_(torso=8, helm=4, coatF=4, coatB=-4, scarf=4), 20, 90, 0, 'Spear', back=(10, 80)), -16, 10, -60, 0, 0, -10)
    pierce_w = keyed('Skill_SpearPierce_Windup', [(0, NEUTRAL()), (4, back), (6, back)], 6)
    long = stance(warm(S_(torso=-24, helm=-5, coatF=-18, coatB=-26, scarf=-30, sx=1.08, sy=0.94, neck=-3), 92, -5, 0, 'Spear', back=(70, 20)),
                  -32, 80, -70, 0, 0, -22)
    pierce_e = keyed('Skill_SpearPierce_End', [(0, back), (2, long), (7, long), (12, NEUTRAL())], 12)
    hop = stance(warm(S_(torso=8, helm=4, coatF=12, coatB=4, scarf=10, sx=0.98, sy=1.02), 88, 0, 0, 'Spear', back=(66, 26)), -10, 30, -40, 0, 26, -30)
    retreat = keyed('Skill_SpearRetreat', [(0, NEUTRAL()), (2, hop), (6, hop), (10, NEUTRAL())], 10)
    return [focus, pierce_w, pierce_e, retreat]

def hammer_skills():
    def tremble(i, p):
        p['Torso']['rot'] += 1.0 * math.sin(i * 2.6); p['WeaponSlot']['rot'] += 1.4 * math.sin(i * 2.2 + 0.5)
    high = stance(warm(S_(torso=10, helm=6, coatF=2, coatB=-2, scarf=6, sx=1.03, sy=0.96), 172, 24, 140, 'Hammer', back=(160, 30)), -22, 20, -22)
    crush_w = keyed('Skill_HammerCrush_Windup', [(0, NEUTRAL()), (5, high), (16, high)], 16, extra=tremble)
    crush_e = hammer_smash('Skill_HammerCrush_End', True)
    low = stance(warm(S_(torso=-12, helm=-4, coatF=-4, coatB=-6, scarf=-8), 10, 20, -70, 'Hammer', back=(10, 30)), -24, 30, -30)
    up = stance(warm(S_(torso=6, helm=6, coatF=6, coatB=-6, scarf=14, sx=0.94, sy=1.07, neck=2), 160, 0, 110, 'Hammer', back=(150, 10)), 8, 10, -16, 0, 0, -30)
    upper = keyed('Skill_HammerUpper', [(0, NEUTRAL()), (2, low), (5, up), (9, up), (15, NEUTRAL())], 15)
    slam_hit = stance(warm(S_(torso=-30, helm=-10, coatF=-10, coatB=-16, scarf=-20, sx=1.1, sy=0.88, neck=-5), 40, -10, -80, 'Hammer', back=(36, 0)),
                      -44, 40, -40, 0, 0, -10)
    slam = keyed('Skill_HammerSlam', [(0, NEUTRAL()), (2, HAMMER_UP(10)), (4, slam_hit), (10, slam_hit), (18, NEUTRAL())], 18)
    return [crush_w, crush_e, upper, slam]

def build():
    out = [double_jump(), wall_slide(), wall_jump(), grapple(), hurt(), death()]
    out += super_jump() + [spear_rush()] + hammer_charge()
    out += attacks()
    out += spear_skills() + hammer_skills()
    return out

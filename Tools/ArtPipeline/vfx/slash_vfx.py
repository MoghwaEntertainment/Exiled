# 공격 이펙트(바람 궤적) 시트 생성기 — 판정 박스에 맞춰 그림
#   python slash_vfx.py <출력폴더> [이름 ...]
#   출력: <이름>.png (프레임을 가로로 이어 붙인 시트) + attack_vfx.json (프레임 수 · 칸 크기 · 판정 박스 위치 · fps · 반복)
# 판정 박스(가로 W × 세로 H m)가 칸 가운데 cover 사각형에 정확히 들어가게 그린다. Unity 는 실제 판정 크기에 맞춰 늘린다.
# 오른쪽을 보는 기준. 좌표: 박스 정규화 (-1 ~ 1, x 앞 · y 위)
import os, sys, json, math, zlib
import numpy as np, cv2

PPU = 200            # 이펙트 해상도 (px / m)
MARGIN = 0.22        # 박스 밖 여유 (m) — 바람 꼬리 · 퍼짐
FPS = 30

# ───────────── 판정 박스 (PlayerCombatStats 기본값) ─────────────
BOX = {
    'Fwd': (2.0, 1.1), 'Up': (1.3, 1.3), 'Down': (1.6, 0.7), 'Air': (2.0, 1.1), 'AirUp': (1.3, 1.3),
    'AirDown': (1.2, 1.95), 'Dash': (2.2, 1.0),
    'SuperJumpHead': (1.3, 1.2), 'SpearRush': (1.4, 1.0), 'HammerSmash': (1.6, 1.6), 'HammerCharged': (2.2, 2.0),
    'SwordLunge': (1.8, 1.1), 'SwordChain1': (2.0, 1.1), 'SwordChain2': (2.0, 1.1), 'SwordChain3': (2.3, 1.2),
    'SwordCounter': (2.2, 1.2), 'HammerCrush': (2.0, 1.8), 'HammerUpper': (1.8, 2.4), 'HammerSlam': (1.4, 1.0),
    'HammerShockwave': (2.4, 0.5), 'SpearFocus': (2.4, 0.8), 'SpearPierce': (5.0, 0.5), 'SpearRetreat': (2.2, 0.7),
}

# ───────────── 색 (core = 날 끝, tint = 안쪽, fill = 휩쓴 자리, streak = 바람 줄, accent = 불티 · 전기) ─────────────
COL = {
    'Sword': dict(core=(255, 255, 255), tint=(178, 200, 232), fill=(150, 176, 218), streak=(225, 238, 255), accent=(255, 255, 255)),
    'Spear': dict(core=(255, 251, 238), tint=(255, 168, 78), fill=(255, 128, 48), streak=(255, 212, 150), accent=(255, 196, 92)),
    'Hammer': dict(core=(244, 255, 255), tint=(120, 214, 255), fill=(92, 178, 255), streak=(192, 236, 255), accent=(176, 242, 255)),
}
GOLD = (255, 226, 128)

def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)

class Canvas:
    def __init__(self, w, h):
        self.rgb = np.zeros((h, w, 3), np.float32)  # 미리 곱한 색
        self.a = np.zeros((h, w), np.float32)
    def over(self, color, alpha):
        alpha = np.nan_to_num(np.clip(alpha, 0.0, 1.0)).astype(np.float32)
        c = np.asarray(color, np.float32) / 255.0
        if c.ndim == 1: c = c[None, None, :]
        self.rgb = c * alpha[..., None] + self.rgb * (1 - alpha[..., None])
        self.a = alpha + self.a * (1 - alpha)
    def image(self):
        a = np.clip(self.a, 0, 1)
        rgb = np.where(a[..., None] > 1e-4, self.rgb / np.maximum(a[..., None], 1e-4), 0)
        out = np.dstack([np.clip(rgb, 0, 1) * 255, a * 255]).round().astype(np.uint8)
        return out

class Grid:
    """한 칸의 좌표. X, Y = 박스 정규화, sx · sy = 픽셀 하나가 정규화 좌표로 얼마인지"""
    def __init__(self, W, H):
        self.W, self.H = W, H
        self.cw = int(math.ceil((W + 2 * MARGIN) * PPU / 4.0)) * 4
        self.ch = int(math.ceil((H + 2 * MARGIN) * PPU / 4.0)) * 4
        px = (np.arange(self.cw, dtype=np.float32) + 0.5 - self.cw / 2) / PPU
        py = (self.ch / 2 - np.arange(self.ch, dtype=np.float32) - 0.5) / PPU
        xm, ym = np.meshgrid(px, py)
        self.X, self.Y = xm / (W / 2), ym / (H / 2)
        self.sx, self.sy = 1.0 / (PPU * W / 2), 1.0 / (PPU * H / 2)
    def to_px(self, nx, ny):
        return (self.cw / 2 + nx * self.W / 2 * PPU, self.ch / 2 - ny * self.H / 2 * PPU)
    def cover(self):
        w, h = self.W * PPU, self.H * PPU
        return [round((self.cw - w) / 2, 2), round((self.ch - h) / 2, 2), round(w, 2), round(h, 2)]

def noise(g, seed, cell=22):
    rng = np.random.default_rng(seed)
    n = rng.random((g.ch // cell + 2, g.cw // cell + 2)).astype(np.float32)
    n = cv2.resize(n, (g.cw, g.ch), interpolation=cv2.INTER_CUBIC)
    n = (n - n.min()) / max(1e-4, n.max() - n.min())
    return n

# ───────────── 초승달 (베기) ─────────────
def arc_fields(g, c, rad, a0, a1, grow=1.0):
    ex = (g.X - c[0]) / (rad[0] * grow)
    ey = (g.Y - c[1]) / (rad[1] * grow)
    r = np.sqrt(ex * ex + ey * ey) + 1e-6
    gr = np.sqrt((ex / (r * rad[0] * grow) * g.sx) ** 2 + (ey / (r * rad[1] * grow) * g.sy) ** 2) + 1e-7
    th = np.degrees(np.arctan2(ey, ex))
    sgn = 1.0 if a1 > a0 else -1.0
    u = (((th - a0) * sgn) % 360.0) / abs(a1 - a0)
    return r, gr, u

def profile(u, pk, tip0=0.6, tip1=0.8):
    p = np.where(u < pk, np.clip(u / pk, 0, 1) ** tip0, np.clip((1 - u) / (1 - pk), 0, 1) ** tip1)
    return np.where((u >= 0) & (u <= 1), p, 0.0)

def window(u, head, tail, fade=0.28):
    v = np.ones_like(u)
    if head < 1.0: v = v * (1 - sstep(head - 0.07, head, u))
    if tail > 0.0: v = v * sstep(tail - 0.02, tail + fade, u)
    return v * (u <= 1.0)

def draw_arc(cv, g, col, A, f, nz):
    """A = 초승달 설정, f = 이 프레임 상태"""
    r, gr, u = arc_fields(g, A['c'], A['rad'], A['a0'], A['a1'], f['grow'])
    vis = window(u, f['head'], f['tail']) * f['am']
    if f['dis'] > 0: vis = vis * sstep(f['dis'] - 0.25, f['dis'] + 0.2, nz * 0.7 + 0.3 * np.clip(u, 0, 1))
    prof = profile(u, A.get('pk', 0.55))
    T = A['thick'] * f['tk']
    inner = 1.0 - T * prof
    # 휩쓴 자리 (반투명, 판정 범위를 채움)
    fi = A.get('fill_in', 0.42)
    if A.get('fill', 0) > 0 and f['fill'] > 0:
        span = np.maximum(np.sin(np.pi * np.clip(u, 0, 1)), 0) ** 0.6 * (u <= 1)
        q = np.clip((r - fi) / np.maximum(inner - fi, 1e-3), 0, 1) ** 1.7 * (r < inner)
        cv.over(col['fill'], A['fill'] * f['fill'] * q * span * window(u, f['head'], f['tail'] * 0.8, 0.4))
    # 바람 줄
    for (rk, s0, s1, w, a) in A.get('streaks', []):
        if f['streak'] <= 0: continue
        sh = f['shift']
        uu = (u - (s0 + sh)) / (s1 - s0)
        taper = np.maximum(np.sin(np.pi * np.clip(uu, 0, 1)), 0) ** 0.8 * ((uu > 0) & (uu < 1))
        d = np.abs(r - rk * f['spread']) / gr
        cv.over(col['streak'], np.exp(-(d / w) ** 2) * taper * a * f['streak'] * (u <= 1.25))
    # 몸통
    d_out = (1.0 - r) / gr
    d_in = (r - inner) / gr
    a_out = np.clip(d_out + 0.5, 0, 1)
    q = np.clip((r - inner) / np.maximum(1 - inner, 1e-4), 0, 1)
    body = a_out * np.clip(d_in + 0.5, 0, 1) * (0.22 + 0.78 * q ** 1.25) * (prof > 0.004)
    t3 = (q ** 1.4)[..., None]
    color = np.asarray(col['tint'], np.float32) * (1 - t3) + np.asarray(col['core'], np.float32) * t3
    cv.over(color, body * vis)
    hl = np.exp(-np.maximum(d_out, 0) / 2.0) * a_out * np.clip(prof * 6, 0, 1) * np.clip(d_in + 0.5, 0, 1)
    cv.over(col['core'], hl * 0.9 * vis)

# 프레임 일정 — 베기
def arc_schedule(n):
    # head, tail, tk, am, grow, dis, fill, streak, shift, spread
    base = [
        (0.55, 0.00, 0.72, 0.92, 1.000, 0.00, 0.55, 0.0, 0.00, 1.00),
        (1.00, 0.00, 1.00, 1.00, 1.000, 0.00, 1.00, 0.7, 0.00, 1.00),
        (1.00, 0.10, 0.92, 0.96, 1.020, 0.04, 0.75, 1.0, 0.06, 1.02),
        (1.00, 0.32, 0.72, 0.82, 1.038, 0.22, 0.42, 0.8, 0.12, 1.04),
        (1.00, 0.56, 0.48, 0.62, 1.052, 0.45, 0.18, 0.5, 0.18, 1.06),
        (1.00, 0.78, 0.28, 0.42, 1.062, 0.66, 0.00, 0.25, 0.24, 1.08),
    ]
    if n == 7: base.insert(2, (1.00, 0.04, 1.00, 1.00, 1.010, 0.00, 0.9, 0.9, 0.03, 1.01))
    keys = ('head', 'tail', 'tk', 'am', 'grow', 'dis', 'fill', 'streak', 'shift', 'spread')
    return [dict(zip(keys, b)) for b in base]

# ───────────── 찌르기 (바람 송곳 + 압력 앞면 + 속도선) ─────────────
def thrust_fields(g, phi):
    c, s = math.cos(math.radians(phi)), math.sin(math.radians(phi))
    a = g.X * c + g.Y * s
    b = -g.X * s + g.Y * c
    ga = math.hypot(c * g.sx, s * g.sy)
    gb = math.hypot(s * g.sx, c * g.sy)
    return a, b, ga, gb

def draw_thrust(cv, g, col, T, f, nz, boff=0.0, core_only=False):
    a, b, ga, gb = thrust_fields(g, T['phi'])
    b = b - boff
    s0, s1 = T['s0'], T['s1']
    s = (a - s0) / (s1 - s0)
    inside = (s > 0) & (s <= 1.0)
    vis = f['am'] * (1 - sstep(f['head'] - 0.08, f['head'], s) if f['head'] < 1 else 1.0)
    if f['tail'] > 0: vis = vis * sstep(f['tail'] - 0.02, f['tail'] + 0.3, s)
    visc = vis * sstep(f['dis'] - 0.25, f['dis'] + 0.2, nz) if f['dis'] > 0 else vis
    hw = T['hw']
    if not core_only:
        # 원뿔 바람
        wf = hw * (0.18 + 0.82 * np.clip(s, 0, 1) ** 1.1)
        cone = T['cone'] * f['fill'] * np.clip(s, 0, 1) ** 1.25 * np.clip(1 - np.abs(b) / wf, 0, 1) ** 0.85 * inside
        cv.over(col['fill'], cone * visc)
        # 속도선
        for (bi, st, ln, w, al) in T.get('lines', []):
            if f['streak'] <= 0: continue
            st2 = st + f['shift']
            v = (s - st2) / ln
            taper = np.clip(v, 0, 1) ** 0.6 * np.clip(1 - v, 0, 1) ** 0.4 * ((v > 0) & (v < 1))
            d = np.abs(b - bi * f['spread']) / gb
            cv.over(col['streak'], np.exp(-(d / w) ** 2) * taper * al * f['streak'] * f['am'])
        # 압력 앞면 (앞쪽 둥근 띠 = 사거리 끝)
        if T.get('front', 0) > 0 and f['front'] > 0:
            fa = s1 + f['push'] - T.get('kf', 0.22) * (b / hw) ** 2
            d = (fa - a) / ga
            band = np.clip(d + 0.5, 0, 1) * np.exp(-np.maximum(d, 0) / (T.get('front_px', 9.0)))
            lat = np.clip(1 - (np.abs(b) / (hw * 1.02)) ** 2.4, 0, 1)
            cv.over(col['tint'], band * lat * T['front'] * f['front'] * f['am'] * 0.85)
            cv.over(col['core'], np.clip(d + 0.5, 0, 1) * np.exp(-np.maximum(d, 0) / 2.0) * lat ** 1.5 * T['front'] * f['front'] * f['am'] * 0.8)
    # 송곳 (가운데 밝은 바람)
    if T['wc'] * f['tk'] < 1e-3: return  # 송곳 없음 (속도선 · 앞면만)
    sp = T.get('sp', 0.8)
    wc = T['wc'] * f['tk'] * np.where(s < sp, np.clip(s / sp, 0, 1) ** 0.75, np.clip((1 - s) / (1 - sp), 0, 1) ** 0.55)
    d = (wc - np.abs(b)) / gb
    core = np.clip(d + 0.5, 0, 1) * inside
    q = np.clip(1 - np.abs(b) / np.maximum(wc, 1e-4), 0, 1)
    t3 = (q ** 0.8)[..., None]
    color = np.asarray(col['tint'], np.float32) * (1 - t3) + np.asarray(col['core'], np.float32) * t3
    cv.over(color, core * (0.5 + 0.5 * np.clip(s, 0, 1)) * vis)

def thrust_schedule(n, loop=False):
    keys = ('head', 'tail', 'tk', 'am', 'fill', 'front', 'push', 'streak', 'shift', 'spread', 'dis')
    base = [
        (0.62, 0.00, 0.80, 0.95, 0.5, 0.0, 0.00, 0.5, 0.00, 1.00, 0.00),
        (1.00, 0.00, 1.00, 1.00, 1.0, 1.0, 0.00, 1.0, 0.00, 1.00, 0.00),
        (1.00, 0.08, 0.85, 0.95, 0.8, 0.9, 0.03, 1.0, 0.07, 1.05, 0.05),
        (1.00, 0.28, 0.60, 0.78, 0.5, 0.6, 0.06, 0.8, 0.14, 1.10, 0.22),
        (1.00, 0.50, 0.38, 0.58, 0.25, 0.3, 0.08, 0.5, 0.21, 1.14, 0.45),
        (1.00, 0.70, 0.22, 0.38, 0.1, 0.1, 0.10, 0.25, 0.28, 1.18, 0.65),
    ]
    if n == 7: base.insert(2, (1.00, 0.03, 0.95, 1.00, 0.95, 1.0, 0.015, 1.0, 0.035, 1.02, 0.0))
    return [dict(zip(keys, b)) for b in base]

# ───────────── 덧붙임: 전기 스파크 · 불티 · 착지 충격 · 먼지 ─────────────
def draw_sparks(cv, g, col, pts, rng, strength=1.0, length=(9, 18), segs=(4, 7), width=2):
    layer = np.zeros((g.ch, g.cw), np.float32)
    for (x, y, ang) in pts:
        p = [(x, y)]
        a = ang
        for _ in range(rng.integers(*segs)):
            a += rng.uniform(-55, 55)
            ln = rng.uniform(*length) * PPU / 200
            x += math.cos(math.radians(a)) * ln; y -= math.sin(math.radians(a)) * ln
            p.append((x, y))
            a = 0.6 * a + 0.4 * ang
        pp = np.array([[int(round(px * 4)), int(round(py * 4))] for px, py in p], np.int32)
        cv2.polylines(layer, [pp], False, 1.0, width, cv2.LINE_AA, shift=2)
    glow = cv2.GaussianBlur(layer, (0, 0), 3.0) * 1.6
    cv.over(col['tint'], np.clip(glow, 0, 1) * 0.7 * strength)
    cv.over(col['accent'], layer * strength)

def draw_embers(cv, g, col, pts, strength=1.0):
    layer = np.zeros((g.ch, g.cw), np.float32)
    for (x, y, rr) in pts:
        cv2.circle(layer, (int(round(x * 4)), int(round(y * 4))), int(round(rr * 4)), 1.0, -1, cv2.LINE_AA, shift=2)
    glow = cv2.GaussianBlur(layer, (0, 0), 2.5) * 1.5
    cv.over(col['tint'], np.clip(glow, 0, 1) * 0.6 * strength)
    cv.over(col['accent'], layer * strength)

def draw_impact(cv, g, col, nx, k, t, strength=1.0, sparks_rng=None, dust=(196, 204, 218)):
    """땅 (박스 아래 = 바닥) 에 부딪친 충격. t = 0 ~ 1 진행"""
    cx, cy = g.to_px(nx, -1.0)
    R = (0.25 + 0.75 * t ** 0.6) * k * PPU   # 고리 반지름 (px)
    ex = (np.arange(g.cw)[None, :] - cx) / R
    ey = (np.arange(g.ch)[:, None] - cy) / (R * 0.22)
    rr = np.sqrt(ex * ex + ey * ey)
    band = np.exp(-((rr - 1.0) / (0.10 + 0.12 * t)) ** 2) * (1 - t) ** 1.2
    cv.over(col['tint'], band * 0.75 * strength)
    cv.over(col['core'], np.exp(-((rr - 1.0) / 0.05) ** 2) * (1 - t) ** 2 * 0.8 * strength)
    # 먼지 덩어리
    rng = np.random.default_rng(7)
    layer = np.zeros((g.ch, g.cw), np.float32)
    for i in range(9):
        side = -1 if i % 2 else 1
        dx = side * rng.uniform(0.2, 1.0) * k * PPU * (0.35 + 0.65 * t)
        dy = -rng.uniform(0.05, 0.35) * k * PPU * t
        rad = rng.uniform(0.06, 0.13) * k * PPU * (0.6 + 0.6 * t)
        cv2.circle(layer, (int(cx + dx), int(cy + dy)), max(1, int(rad)), 1.0, -1, cv2.LINE_AA)
    layer = cv2.GaussianBlur(layer, (0, 0), 0.06 * k * PPU) * (1 - t) ** 1.1
    cv.over(dust, np.clip(layer, 0, 1) * 0.55 * strength)
    if sparks_rng is not None and t < 0.7:
        pts = [(cx + sparks_rng.uniform(-0.5, 0.5) * k * PPU, cy - 2, sparks_rng.uniform(25, 155)) for _ in range(4)]
        draw_sparks(cv, g, col, pts, sparks_rng, strength * (1 - t), length=(10, 22))

def ground_scuff(cv, g, col, x0, x1, t, strength=1.0):
    """칼끝이 땅을 스친 자리 (얇은 빛 줄)"""
    a0, b0 = g.to_px(x0, -1.0)
    a1, _ = g.to_px(x1, -1.0)
    X = np.arange(g.cw)[None, :]; Y = np.arange(g.ch)[:, None]
    v = np.clip((X - a0) / max(1, a1 - a0), 0, 1)
    line = np.exp(-((Y - b0 + 2) / 2.5) ** 2) * np.maximum(np.sin(np.pi * v), 0) ** 0.7 * ((X > a0) & (X < a1))
    cv.over(col['streak'], line * (1 - t) * 0.8 * strength)

# ───────────── 이펙트 목록 ─────────────
def arcspec(c, rad, a0, a1, thick, pk=0.55, fill=0.22, fill_in=0.42, streaks=None):
    return dict(c=c, rad=rad, a0=a0, a1=a1, thick=thick, pk=pk, fill=fill, fill_in=fill_in, streaks=streaks or [])

SW_STREAKS = [(1.08, 0.18, 0.62, 2.2, 0.55), (0.88, 0.35, 0.95, 1.6, 0.45), (0.74, 0.10, 0.45, 1.4, 0.35)]
HM_STREAKS = [(1.1, 0.12, 0.6, 3.0, 0.55), (0.92, 0.3, 0.92, 2.4, 0.5), (0.68, 0.15, 0.55, 2.0, 0.4), (1.2, 0.45, 0.85, 1.8, 0.35)]

def shapes_sword():
    S = SW_STREAKS
    return {
        'Fwd_1': [arcspec((-0.85, 0.0), (1.8, 1.0), 82, -82, 0.33, 0.55, streaks=S)],
        'Fwd_2': [arcspec((-0.82, 0.02), (1.77, 0.99), -84, 80, 0.31, 0.58, streaks=S)],
        'Air': [arcspec((-0.85, 0.06), (1.8, 0.95), 70, -88, 0.33, 0.5, streaks=S)],
        'Up': [arcspec((0.0, -0.85), (1.0, 1.8), 170, 8, 0.33, 0.55, streaks=S)],
        'AirUp': [arcspec((0.0, -0.85), (1.0, 1.8), 12, 172, 0.31, 0.55, streaks=S)],
        'Down': [arcspec((-0.72, 0.6), (1.67, 1.6), 14, -100, 0.36, 0.42, streaks=S)],
        'AirDown': [arcspec((0.0, 0.85), (1.0, 1.8), -8, -172, 0.33, 0.55, streaks=S)],
        'Dash': [arcspec((-1.35, 0.2), (2.3, 1.18), 58, -52, 0.27, 0.62, fill=0.18, streaks=S)],
    }

def shapes_hammer():
    S = HM_STREAKS
    return {
        'Fwd_1': [arcspec((-0.75, -0.12), (1.72, 1.12), 100, -62, 0.5, 0.62, fill=0.34, fill_in=0.3, streaks=S)],
        'Fwd_2': [arcspec((-0.8, 0.04), (1.75, 0.97), -95, 70, 0.48, 0.55, fill=0.32, fill_in=0.3, streaks=S)],
        'Air': [arcspec((-0.78, -0.05), (1.75, 1.05), 95, -75, 0.5, 0.58, fill=0.32, fill_in=0.3, streaks=S)],
        'Up': [arcspec((0.0, -0.85), (1.0, 1.8), -12, 172, 0.5, 0.5, fill=0.32, fill_in=0.3, streaks=S)],
        'AirUp': [arcspec((0.0, -0.85), (1.0, 1.8), 10, 172, 0.48, 0.55, fill=0.32, fill_in=0.3, streaks=S)],
        'Down': [arcspec((-0.72, 0.6), (1.67, 1.6), 18, -98, 0.52, 0.45, fill=0.34, fill_in=0.3, streaks=S)],
        'AirDown': [arcspec((0.0, 0.85), (1.0, 1.8), -10, -170, 0.5, 0.5, fill=0.34, fill_in=0.3, streaks=S)],
        'Dash': [arcspec((-1.3, 0.12), (2.25, 1.12), 64, -58, 0.42, 0.6, fill=0.28, fill_in=0.35, streaks=S)],
    }

def tspec(phi, s0=-0.95, s1=0.97, hw=0.95, wc=0.16, cone=0.3, front=1.0, lines=None, sp=0.8, kf=0.22, front_px=9.0):
    if lines is None:
        lines = [(0.0, 0.15, 0.7, 1.7, 0.7), (0.42, 0.05, 0.55, 1.5, 0.6), (-0.4, 0.22, 0.6, 1.5, 0.6),
                 (0.7, 0.3, 0.45, 1.3, 0.5), (-0.72, 0.0, 0.5, 1.3, 0.5)]
    return dict(phi=phi, s0=s0, s1=s1, hw=hw, wc=wc, cone=cone, front=front, lines=lines, sp=sp, kf=kf, front_px=front_px)

def shapes_spear():
    return {
        'Fwd_1': [tspec(0)], 'Fwd_2': [tspec(7, wc=0.15)], 'Air': [tspec(-6)],
        'Up': [tspec(90, wc=0.13)], 'AirUp': [tspec(90, wc=0.13)],
        'Down': [tspec(-6, wc=0.2, hw=0.95)], 'AirDown': [tspec(-90, wc=0.15, s0=-0.95, s1=0.97)],
        'Dash': [tspec(0, wc=0.2, cone=0.34, lines=[(0.0, 0.0, 0.8, 1.8, 0.65), (0.45, -0.1, 0.7, 1.5, 0.5), (-0.45, 0.05, 0.65, 1.5, 0.5),
                                                  (0.75, 0.1, 0.5, 1.2, 0.4), (-0.75, -0.05, 0.55, 1.2, 0.4), (0.2, 0.3, 0.5, 1.0, 0.35)])],
    }

# 이펙트 = (무기, 종류, 박스, 프레임 수, 반복, 설정, 덧붙임)
def build_specs():
    E = {}
    sw, hm, spr = shapes_sword(), shapes_hammer(), shapes_spear()
    dirs = ('Fwd_1', 'Fwd_2', 'Up', 'Down', 'Dash', 'Air', 'AirUp', 'AirDown')
    boxof = {'Fwd_1': 'Fwd', 'Fwd_2': 'Fwd', 'Up': 'Up', 'Down': 'Down', 'Dash': 'Dash', 'Air': 'Air', 'AirUp': 'AirUp', 'AirDown': 'AirDown'}
    for d in dirs:
        extra = {}
        if d == 'Down': extra = dict(scuff=(-0.4, 1.0))
        E[f'Attack_Sword_{d}'] = dict(weapon='Sword', kind='arc', box=BOX[boxof[d]], frames=6, arcs=sw[d], **extra)
        hx = {}
        if d in ('Down',): hx = dict(impact=(0.25, 0.6, 1))
        if d == 'AirDown': hx = dict(sparks_bottom=True)
        E[f'Attack_Hammer_{d}'] = dict(weapon='Hammer', kind='arc', box=BOX[boxof[d]], frames=7, arcs=hm[d], sparks=3, **hx)
        E[f'Attack_Spear_{d}'] = dict(weapon='Spear', kind='thrust', box=BOX[boxof[d]], frames=6, thrusts=spr[d], embers=True)
    # 큰 변형 (범위 증가 어빌리티용)
    for k in list(E.keys()):
        L = json.loads(json.dumps(E[k]))
        L['big'] = True
        L['frames'] = E[k]['frames'] + 1 if E[k]['frames'] < 7 else 7
        E[k + '_L'] = L
    # 교체 스킬
    E['Swap_SuperJump'] = dict(weapon='Sword', kind='thrust', box=BOX['SuperJumpHead'], frames=4, loop=True, fps=20,
                               thrusts=[tspec(90, s0=-1.0, s1=0.95, wc=0.2, cone=0.35, kf=0.3,
                                              lines=[(0.0, -0.3, 0.8, 1.8, 0.6), (0.5, -0.4, 0.7, 1.5, 0.5), (-0.5, -0.2, 0.7, 1.5, 0.5),
                                                     (0.8, -0.1, 0.5, 1.2, 0.4), (-0.8, -0.5, 0.6, 1.2, 0.4)])])
    E['Swap_SpearRush'] = dict(weapon='Spear', kind='thrust', box=BOX['SpearRush'], frames=4, loop=True, fps=20, embers=True,
                               thrusts=[tspec(0, s0=-1.0, s1=0.95, wc=0.22, cone=0.38, kf=0.3,
                                              lines=[(0.0, -0.3, 0.8, 1.8, 0.6), (0.5, -0.4, 0.7, 1.5, 0.5), (-0.5, -0.2, 0.7, 1.5, 0.5),
                                                     (0.8, -0.1, 0.5, 1.2, 0.4), (-0.8, -0.5, 0.6, 1.2, 0.4)])])
    E['Swap_HammerCharge_Weak'] = dict(weapon='Hammer', kind='arc', box=BOX['HammerSmash'], frames=7, sparks=3, impact=(0.3, 0.55, 2),
                                       arcs=[arcspec((-0.6, -0.1), (1.55, 1.05), 105, -60, 0.5, 0.62, fill=0.3, fill_in=0.3, streaks=HM_STREAKS)])
    E['Swap_HammerCharge_End'] = dict(weapon='Hammer', kind='arc', box=BOX['HammerCharged'], frames=7, sparks=7, impact=(0.3, 0.85, 2), gold=True,
                                      arcs=[arcspec((-0.6, -0.1), (1.55, 1.05), 105, -60, 0.55, 0.62, fill=0.32, fill_in=0.25, streaks=HM_STREAKS),
                                            arcspec((-0.6, -0.1), (1.22, 0.83), 100, -62, 0.4, 0.6, fill=0.0, streaks=[])])
    # 검 전투 스킬
    E['Skill_SwordLunge'] = dict(weapon='Sword', kind='arc', box=BOX['SwordLunge'], frames=6,
                                 arcs=[arcspec((-1.3, 0.15), (2.25, 1.12), 55, -55, 0.3, 0.6, fill=0.2, streaks=SW_STREAKS)],
                                 hlines=True)
    E['Skill_SwordChain_1'] = dict(weapon='Sword', kind='arc', box=BOX['SwordChain1'], frames=6, arcs=sw['Fwd_1'])
    E['Skill_SwordChain_2'] = dict(weapon='Sword', kind='arc', box=BOX['SwordChain2'], frames=6, arcs=sw['Fwd_2'])
    E['Skill_SwordChain_3'] = dict(weapon='Sword', kind='arc', box=BOX['SwordChain3'], frames=7, gold=True,
                                   arcs=[arcspec((-0.85, 0.0), (1.8, 1.0), 85, -85, 0.4, 0.55, fill=0.26, streaks=SW_STREAKS),
                                         arcspec((-0.85, 0.0), (1.45, 0.8), 80, -80, 0.28, 0.6, fill=0.0, streaks=[])])
    E['Skill_SwordParry_Counter'] = dict(weapon='Sword', kind='arc', box=BOX['SwordCounter'], frames=7, gold=True, flash=True,
                                         arcs=[arcspec((-0.85, 0.05), (1.8, 0.98), 80, -82, 0.33, 0.5, fill=0.18, streaks=SW_STREAKS),
                                               arcspec((-0.8, -0.05), (1.75, 0.98), -80, 82, 0.3, 0.55, fill=0.12, streaks=[])])
    # 망치 전투 스킬
    E['Skill_HammerCrush_End'] = dict(weapon='Hammer', kind='arc', box=BOX['HammerCrush'], frames=7, sparks=6, impact=(0.3, 0.8, 2), gold=True,
                                      arcs=[arcspec((-0.6, -0.1), (1.55, 1.05), 105, -60, 0.54, 0.62, fill=0.32, fill_in=0.25, streaks=HM_STREAKS)])
    E['Skill_HammerUpper'] = dict(weapon='Hammer', kind='arc', box=BOX['HammerUpper'], frames=7, sparks=5,
                                  arcs=[arcspec((-0.9, -0.6), (1.85, 1.55), -15, 95, 0.5, 0.6, fill=0.3, fill_in=0.28, streaks=HM_STREAKS)])
    E['Skill_HammerSlam'] = dict(weapon='Hammer', kind='arc', box=BOX['HammerSlam'], frames=7, sparks=3, impact=(0.25, 0.5, 2),
                                 arcs=[arcspec((-0.6, -0.1), (1.55, 1.05), 105, -60, 0.52, 0.62, fill=0.3, fill_in=0.28, streaks=HM_STREAKS)])
    E['Skill_HammerSlam_Wave'] = dict(weapon='Hammer', kind='wave', box=BOX['HammerShockwave'], frames=7, sparks=4)
    # 창 전투 스킬
    E['Skill_SpearFocus'] = dict(weapon='Spear', kind='flurry', box=BOX['SpearFocus'], frames=6, loop=True, embers=True)
    E['Skill_SpearPierce_End'] = dict(weapon='Spear', kind='thrust', box=BOX['SpearPierce'], frames=7, embers=True,
                                      thrusts=[tspec(0, s0=-0.98, s1=0.985, hw=0.95, wc=0.32, cone=0.32, kf=0.03, front_px=7,
                                                     lines=[(0.0, 0.0, 0.85, 1.6, 0.6), (0.55, 0.1, 0.6, 1.3, 0.45), (-0.55, -0.05, 0.7, 1.3, 0.45),
                                                            (0.8, 0.3, 0.5, 1.0, 0.35), (-0.8, 0.2, 0.55, 1.0, 0.35)])])
    E['Skill_SpearRetreat'] = dict(weapon='Spear', kind='thrust', box=BOX['SpearRetreat'], frames=6, embers=True,
                                   thrusts=[tspec(0, wc=0.2)])
    return E

# ───────────── 그리기 ─────────────
def gold_cols(col):
    c = dict(col); c['core'] = (255, 250, 228); c['streak'] = GOLD; c['accent'] = (255, 238, 170); return c

def render_effect(name, E):
    W, H = E['box']
    g = Grid(W, H)
    col = COL[E['weapon']]
    big = E.get('big', False)
    n = E['frames']
    seed = zlib.crc32(name.encode()) % (2 ** 31)
    rng0 = np.random.default_rng(seed)
    nz = noise(g, seed)
    frames = []
    kind = E['kind']
    if kind == 'arc':
        sched = arc_schedule(7 if n >= 7 else 6)
        if big and n == 7 and len(sched) == 7: pass
        for i in range(n):
            f = dict(sched[min(i, len(sched) - 1)])
            if i >= len(sched): f['am'] *= 0.6
            cv = Canvas(g.cw, g.ch)
            arcs = E['arcs']
            if big:
                a0 = dict(arcs[0]); a0['thick'] *= 1.18; a0['fill'] = a0.get('fill', 0.2) * 1.3
                a0['streaks'] = list(a0['streaks']) + [(1.16, 0.05, 0.5, 1.6, 0.5), (0.8, 0.5, 0.98, 1.4, 0.4)]
                echo = dict(arcs[0]); echo['rad'] = (arcs[0]['rad'][0] * 0.8, arcs[0]['rad'][1] * 0.8)
                echo['thick'] *= 0.7; echo['fill'] = 0; echo['streaks'] = []
                arcs = [a0, echo]
            for j, A in enumerate(arcs):
                fj = f
                if j > 0:  # 두 번째 초승달은 한 프레임 늦게
                    k = max(0, i - 1)
                    fj = dict(sched[min(k, len(sched) - 1)]); fj['am'] *= 0.75 if i > 0 else 0.0
                    if i == 0: continue
                c = gold_cols(col) if (E.get('gold') and j > 0) else col
                draw_arc(cv, g, c, A, fj, nz)
            if E.get('scuff'):
                t = max(0, i - 1) / max(1, n - 2)
                if i >= 1: ground_scuff(cv, g, col, E['scuff'][0], E['scuff'][1], t)
            if E.get('impact'):
                nx, k, start = E['impact']
                if i >= start:
                    t = (i - start) / max(1, n - start)
                    draw_impact(cv, g, gold_cols(col) if E.get('gold') else col, nx, k * (1.15 if big else 1.0), t,
                                1.0, np.random.default_rng(seed + i) if E['weapon'] == 'Hammer' else None)
            if E.get('sparks') and 1 <= i <= 3:
                rr = np.random.default_rng(seed * 7 + i)
                A = arcs[0]
                pts = []
                for _ in range(E['sparks'] + (2 if big else 0)):
                    u = rr.uniform(0.15, 0.95)
                    ang = A['a0'] + (A['a1'] - A['a0']) * u
                    ex, ey = math.cos(math.radians(ang)), math.sin(math.radians(ang))
                    nx = A['c'][0] + A['rad'][0] * ex * f['grow']; ny = A['c'][1] + A['rad'][1] * ey * f['grow']
                    px, py = g.to_px(nx, ny)
                    out = math.degrees(math.atan2(ey * g.H / A['rad'][1], ex * g.W / A['rad'][0]))
                    pts.append((px, py, out + rr.uniform(-40, 40)))
                draw_sparks(cv, g, gold_cols(col) if E.get('gold') else col, pts, rr, 1.0 - 0.25 * (i - 1))
            if E.get('sparks_bottom') and 1 <= i <= 3:
                rr = np.random.default_rng(seed * 3 + i)
                pts = [(g.to_px(rr.uniform(-0.6, 0.6), -0.85)[0], g.to_px(0, -0.85)[1], rr.uniform(-160, -20)) for _ in range(4)]
                draw_sparks(cv, g, col, pts, rr, 1.0 - 0.25 * (i - 1))
            if E.get('hlines') and i >= 1:
                T = tspec(0, wc=0.0, cone=0.0, front=0.0)
                ft = dict(thrust_schedule(6)[min(i, 5)])
                draw_thrust(cv, g, col, dict(T, wc=0.001), ft, nz)
            if E.get('flash') and 1 <= i <= 3:
                cx, cy = g.to_px(0.1, 0.0)
                X = np.arange(g.cw)[None, :] - cx; Y = np.arange(g.ch)[:, None] - cy
                R = (0.12 + 0.12 * i) * PPU
                star = np.exp(-(np.abs(X) / R) ** 1.2 - (np.abs(Y) / (R * 0.06)) ** 2) + np.exp(-(np.abs(Y) / (R * 0.8)) ** 1.2 - (np.abs(X) / (R * 0.06)) ** 2)
                cv.over((255, 245, 205), np.clip(star, 0, 1) * (1.1 - 0.3 * i))
            frames.append(cv.image())
    elif kind == 'thrust':
        loop = E.get('loop', False)
        sched = thrust_schedule(7 if n >= 7 else 6)
        for i in range(n):
            if loop:
                f = dict(sched[1]); f['shift'] = (i / n) * 0.5 - 0.25; f['push'] = 0.02 * math.sin(i / n * 2 * math.pi)
                f['tk'] = 0.92 + 0.08 * math.cos(i / n * 2 * math.pi)
            else:
                f = dict(sched[min(i, len(sched) - 1)])
            cv = Canvas(g.cw, g.ch)
            for T in E['thrusts']:
                T = dict(T)
                if loop:  # 속도선이 뒤로 흐름
                    T['lines'] = [(bi, (st - (i / n) * 0.9) % 1.0 - 0.5, ln, w, al) for (bi, st, ln, w, al) in T['lines']] + \
                                 [(bi * 0.7, (st - (i / n) * 0.9 + 0.5) % 1.0 - 0.5, ln * 0.8, w, al * 0.8) for (bi, st, ln, w, al) in T['lines']]
                if big:
                    T['wc'] *= 1.2; T['cone'] *= 1.3
                    T['lines'] = list(T['lines']) + [(0.25, -0.05, 0.6, 1.2, 0.45), (-0.25, 0.1, 0.6, 1.2, 0.45), (0.9, 0.2, 0.4, 1.0, 0.3), (-0.9, 0.15, 0.4, 1.0, 0.3)]
                draw_thrust(cv, g, col, T, f, nz)
                if big and i >= 1:  # 두 번째 송곳 (짧게, 한 프레임 늦게)
                    f2 = dict(sched[min(i - 1, len(sched) - 1)]); f2['am'] *= 0.7
                    T2 = dict(T); T2['s1'] = T['s1'] - 0.15; T2['wc'] *= 0.6
                    for off in (0.35, -0.35):
                        draw_thrust(cv, g, col, T2, f2, nz, boff=off, core_only=True)
            if E.get('embers') and (loop or 1 <= i <= n - 2):
                rr = np.random.default_rng(seed * 11 + i)
                T = E['thrusts'][0]
                pts = []
                for _ in range(6 if not big else 9):
                    s = rr.uniform(0.55, 1.05); b = rr.normal(0, 0.35)
                    a = T['s0'] + (T['s1'] - T['s0']) * s
                    c, sn = math.cos(math.radians(T['phi'])), math.sin(math.radians(T['phi']))
                    nx, ny = a * c - b * sn, a * sn + b * c
                    px, py = g.to_px(nx, ny)
                    pts.append((px, py, rr.uniform(1.2, 2.6)))
                draw_embers(cv, g, col, pts, 1.0 if loop else 1.0 - (i - 1) / max(1, n - 2) * 0.7)
            frames.append(cv.image())
    elif kind == 'flurry':
        # 0.1초(3프레임)마다 한 번 찌름, 6프레임 반복 = 2번. 찌를 때마다 위아래 자리가 바뀜
        lanes = [(0.05, 0.0), (-0.35, 0.08), (0.4, -0.06), (-0.12, 0.05)]
        sched = thrust_schedule(6)
        for i in range(n):
            cv = Canvas(g.cw, g.ch)
            # 배경 원뿔 · 속도선 (계속)
            T = tspec(0, s0=-0.95, s1=0.97, hw=0.95, wc=0.0, cone=0.18, front=0.55, kf=0.25)
            fb = dict(sched[1]); fb['tk'] = 0.0; fb['shift'] = (i / n) * 0.3; fb['front'] = 0.6 + 0.4 * ((i % 3) == 0)
            draw_thrust(cv, g, col, dict(T, wc=0.001), fb, nz)
            for st in range(2):
                age = (i - st * 3) % 6
                if age > 2: continue
                lane = lanes[(st * 2 + (i // 6)) % len(lanes)]
                f = dict(sched[[1, 2, 4][age]])
                Tn = tspec(0, s0=-0.6, s1=0.97, wc=0.2, cone=0, front=0)
                draw_thrust(cv, g, col, Tn, f, nz, boff=lane[0], core_only=True)
                Tn2 = tspec(0, s0=-0.2, s1=0.9, wc=0.12, cone=0, front=0)
                draw_thrust(cv, g, col, Tn2, f, nz, boff=lane[0] + 0.45 * (1 if st else -1), core_only=True)
            rr = np.random.default_rng(seed + i)
            pts = [(g.to_px(rr.uniform(0.4, 1.0), rr.normal(0, 0.4))[0], g.to_px(0, rr.normal(0, 0.4))[1], rr.uniform(1.2, 2.4)) for _ in range(5)]
            draw_embers(cv, g, col, pts, 0.9)
            frames.append(cv.image())
    elif kind == 'wave':
        # 땅을 타고 앞으로 굴러가는 충격파 (전기)
        for i in range(n):
            cv = Canvas(g.cw, g.ch)
            p = (i + 1) / n
            xf = -1.0 + 2.05 * min(1.0, p * 1.25)
            fade = 1.0 if p < 0.7 else max(0.0, (1 - p) / 0.3)
            # 바닥 빛 띠
            X, Y = g.X, g.Y
            trail = np.clip((X + 1.0) / np.maximum(xf + 1.0, 1e-3), 0, 1) ** 1.5 * (X <= xf)
            band = np.exp(-((Y + 1.0) / 0.45) ** 2) * trail
            cv.over(col['fill'], band * 0.55 * fade)
            # 둥근 물결 (앞면)
            A = arcspec((xf - 0.42, -1.05), (0.42, 1.9), 172, 8, 0.45, 0.6, fill=0.25, fill_in=0.2, streaks=[])
            f = dict(arc_schedule(6)[1]); f['am'] = fade
            draw_arc(cv, g, col, A, f, nz)
            A2 = arcspec((xf - 0.85, -1.05), (0.32, 1.3), 172, 8, 0.35, 0.6, fill=0.0, streaks=[])
            f2 = dict(arc_schedule(6)[3]); f2['am'] = fade * 0.7
            draw_arc(cv, g, col, A2, f2, nz)
            rr = np.random.default_rng(seed + i)
            if fade > 0.05:
                pts = [(g.to_px(xf - rr.uniform(0.0, 0.5), -0.9)[0], g.to_px(0, -0.9)[1], rr.uniform(40, 140)) for _ in range(E.get('sparks', 3))]
                draw_sparks(cv, g, col, pts, rr, fade, length=(6, 12))
            frames.append(cv.image())
    return g, frames

MAX_TEX = 4096  # 시트 가로 최대 (넘으면 여러 줄)

def sheet_layout(n, cw):
    cols = max(1, min(n, MAX_TEX // cw))
    rows = (n + cols - 1) // cols
    return cols, rows

def save_sheet(path, frames):
    h, w = frames[0].shape[:2]
    cols, rows = sheet_layout(len(frames), w)
    sheet = np.zeros((h * rows, w * cols, 4), np.uint8)
    for i, f in enumerate(frames):
        r, c = divmod(i, cols)
        sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = f
    cv2.imwrite(path, cv2.cvtColor(sheet, cv2.COLOR_RGBA2BGRA))
    return cols, rows

def main():
    out = sys.argv[1]
    only = set(sys.argv[2:])
    os.makedirs(out, exist_ok=True)
    specs = build_specs()
    man_path = os.path.join(out, 'attack_vfx.json')
    manifest = {}
    if only and os.path.exists(man_path):
        for e in json.load(open(man_path))['effects']: manifest[e['name']] = e
    for name, E in specs.items():
        if only and name not in only: continue
        g, frames = render_effect(name, E)
        cols, rows = save_sheet(os.path.join(out, name + '.png'), frames)
        manifest[name] = dict(name=name, weapon=E['weapon'], frames=len(frames), cols=cols, cellW=g.cw, cellH=g.ch, ppu=PPU,
                              cover=g.cover(), box=[E['box'][0], E['box'][1]], fps=E.get('fps', FPS), loop=bool(E.get('loop', False)))
        print(name, len(frames), g.cw, g.ch)
    json.dump(dict(version=1, effects=[manifest[k] for k in sorted(manifest)]), open(man_path, 'w'), indent=1, ensure_ascii=False)

if __name__ == '__main__':
    main()

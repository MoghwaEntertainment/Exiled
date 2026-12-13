# 이동(대시 · 이단 점프) 바람 이펙트 + 적 공격 형태별 이펙트 — slash_vfx.py 의 그리기 도구를 씀
#   python extra_vfx.py <Vfx폴더> [Move|Enemy] [이름 ...]
#   출력: <Vfx폴더>/Move/<이름>.png + move_vfx.json, <Vfx폴더>/Enemy/<이름>.png + enemy_vfx.json
# 박스(가로 × 세로 m) = 이펙트가 덮는 자리. Unity 에서 크기를 안 주면 이 크기 그대로, 주면 그 크기에 맞춤.
# 땅 이펙트(ground=True)는 박스 아래 = 땅. 오른쪽(+x)을 보는 / 날아가는 기준.
import os, sys, json, math, zlib
import numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import slash_vfx as sv
from slash_vfx import Canvas, Grid, PPU, sstep, arcspec, tspec, draw_arc, draw_thrust, arc_schedule, thrust_schedule

WIND = dict(core=(255, 255, 255), tint=(200, 218, 240), fill=(176, 196, 226), streak=(232, 242, 255), accent=(255, 255, 255))
ENEMY = dict(core=(255, 226, 222), tint=(230, 56, 66), fill=(150, 26, 48), streak=(255, 168, 168), accent=(255, 128, 112))
GRAB = dict(core=(246, 232, 255), tint=(172, 92, 255), fill=(88, 30, 150), streak=(212, 172, 255), accent=(224, 186, 255))
FIRE = dict(core=(255, 248, 222), tint=(255, 150, 60), fill=(200, 62, 30), streak=(255, 200, 120), accent=(255, 222, 140))
GOLD = dict(core=(255, 252, 232), tint=(255, 214, 110), fill=(200, 150, 40), streak=(255, 236, 170), accent=(255, 240, 190))
DUST = (190, 186, 196)

def pix(g):
    return np.arange(g.cw, dtype=np.float32)[None, :], np.arange(g.ch, dtype=np.float32)[:, None]

def mpx(m):  # 미터 → 픽셀
    return m * PPU

def glow(cv, g, col, nx, ny, r_m, alpha, power=2.0):
    X, Y = pix(g); cx, cy = g.to_px(nx, ny)
    d = np.sqrt((X - cx) ** 2 + (Y - cy) ** 2) / max(1.0, mpx(r_m))
    cv.over(col, np.exp(-d ** power) * alpha)

def ring(cv, g, col, nx, ny, rx_m, ry_m, width_px, alpha, core=None):
    X, Y = pix(g); cx, cy = g.to_px(nx, ny)
    rx, ry = max(1.0, mpx(rx_m)), max(1.0, mpx(ry_m))
    e = np.sqrt(((X - cx) / rx) ** 2 + ((Y - cy) / ry) ** 2)
    gpx = 1.0 / min(rx, ry)
    d = np.abs(e - 1.0) / gpx
    cv.over(col, np.exp(-(d / width_px) ** 2) * alpha)
    if core is not None:
        cv.over(core, np.exp(-(d / max(1.0, width_px * 0.35)) ** 2) * alpha * 0.9)

def rays(cv, g, col, nx, ny, n, r0_m, r1_m, w_px, alpha, rng, ang0=0.0, jitter=0.35, core=None):
    layer = np.zeros((g.ch, g.cw), np.float32)
    cx, cy = g.to_px(nx, ny)
    for i in range(n):
        a = math.radians(ang0 + 360.0 * i / n + rng.uniform(-1, 1) * jitter * 180 / n)
        r1 = mpx(r1_m) * rng.uniform(0.65, 1.0)
        r0 = mpx(r0_m)
        ca, sa = math.cos(a), -math.sin(a)
        px, py = -sa, ca
        w = w_px * rng.uniform(0.7, 1.2)
        pts = np.array([[cx + ca * r0 + px * w, cy + sa * r0 + py * w], [cx + ca * r1, cy + sa * r1],
                        [cx + ca * r0 - px * w, cy + sa * r0 - py * w]], np.float32)
        cv2.fillPoly(layer, [np.round(pts * 4).astype(np.int32)], 1.0, cv2.LINE_AA, shift=2)
    cv.over(col, np.clip(cv2.GaussianBlur(layer, (0, 0), 2.5) * 1.4, 0, 1) * alpha * 0.7)
    cv.over(core if core else col, layer * alpha)

def blobs(cv, g, col, pts, alpha, blur_m=0.05):
    layer = np.zeros((g.ch, g.cw), np.float32)
    for (x, y, r) in pts:
        cv2.circle(layer, (int(round(x * 4)), int(round(y * 4))), max(4, int(round(r * 4))), 1.0, -1, cv2.LINE_AA, shift=2)
    layer = cv2.GaussianBlur(layer, (0, 0), max(0.8, mpx(blur_m)))
    cv.over(col, np.clip(layer * 1.3, 0, 1) * alpha)

def lines_px(cv, col, layer_shape, segs, alpha, width=2, blur=1.5):
    layer = np.zeros(layer_shape, np.float32)
    for (x0, y0, x1, y1) in segs:
        cv2.line(layer, (int(x0 * 4), int(y0 * 4)), (int(x1 * 4), int(y1 * 4)), 1.0, width, cv2.LINE_AA, shift=2)
    if blur > 0:
        cv.over(col, np.clip(cv2.GaussianBlur(layer, (0, 0), blur * 2) * 1.5, 0, 1) * alpha * 0.6)
    cv.over(col, layer * alpha)

def chips(cv, g, col, cx, cy, n, t, seed, ang=(0, 360), speed_m=0.7, length_m=0.12, gravity=0.6, alpha=1.0, width=2):
    """부서진 조각 · 불똥: 한 점에서 튀어 나가는 짧은 줄 (cx, cy = 픽셀)"""
    if t >= 1.0: return
    rr = np.random.default_rng(seed)
    segs = []
    for _ in range(n):
        a = math.radians(rr.uniform(*ang)); v = speed_m * rr.uniform(0.5, 1.0); l = length_m * rr.uniform(0.6, 1.2)
        r = v * t
        x0, y0 = math.cos(a) * r, math.sin(a) * r - gravity * t * t
        dx, dy = math.cos(a) * v, math.sin(a) * v - 2 * gravity * t
        k = l * (1 - 0.5 * t) / max(1e-4, math.hypot(dx, dy))
        x1, y1 = x0 - dx * k, y0 - dy * k
        segs.append((cx + mpx(x0), cy - mpx(y0), cx + mpx(x1), cy - mpx(y1)))
    lines_px(cv, col, (g.ch, g.cw), segs, alpha * (1 - t) ** 0.8, width, 1.2)

def fade_in_out(i, n, fin=1, fout=3):
    a = 1.0
    if i < fin: a = (i + 1) / (fin + 1)
    if i >= n - fout: a = min(a, (n - i) / (fout + 1))
    return a

def F(**kw):
    base = dict(head=1.0, tail=0.0, tk=1.0, am=1.0, grow=1.0, dis=0.0, fill=1.0, streak=1.0, shift=0.0, spread=1.0, front=1.0, push=0.0)
    base.update(kw); return base

# ───────────────────────── 이동 ─────────────────────────
def move_dash_start(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        am = fade_in_out(i, n, 0, 4)
        A = arcspec((1.0, 0.0), (1.72, 1.0), 128, 232, 0.24, 0.5, fill=0.14, fill_in=0.55,
                    streaks=[(1.08, 0.15, 0.6, 1.6, 0.5), (0.9, 0.4, 0.9, 1.4, 0.4)])
        draw_arc(cv, g, WIND, A, F(grow=1.0 + 0.14 * t ** 0.7, tk=1.0 - 0.6 * t, am=am, tail=max(0, t - 0.2) * 0.6, dis=max(0, t - 0.4) * 0.9, shift=0.08 * t), nz)
        T = tspec(180, s0=-0.6, s1=0.95, hw=0.8, wc=0.0, cone=0.0, front=0.0,
                  lines=[(0.0, 0.1, 0.55, 1.6, 0.7), (0.4, 0.0, 0.5, 1.3, 0.55), (-0.45, 0.15, 0.5, 1.3, 0.55), (0.75, 0.2, 0.35, 1.1, 0.4), (-0.75, 0.05, 0.4, 1.1, 0.4)])
        draw_thrust(cv, g, WIND, dict(T, wc=0.001), F(shift=0.25 * t, am=am, spread=1 + 0.15 * t, tk=0), nz)
        out.append(cv.image())
    return out

def move_dash_dust(g, n, rng, nz):
    out = []
    base = [(rng.uniform(-0.3, 0.6), rng.uniform(0.05, 0.25), rng.uniform(0.07, 0.13)) for _ in range(9)]
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = (i + 1) / n
        pts = []
        for (x, h, r) in base:
            px, py = g.to_px((x - 0.55 * t) / (g.W / 2), -1.0 + (h * t * 1.6) / (g.H / 2))
            pts.append((px, py, mpx(r * (0.6 + 0.8 * t))))
        blobs(cv, g, DUST, pts, 0.6 * (1 - t) ** 1.2, 0.04)
        X, Y = pix(g); _, gy = g.to_px(0, -1.0)
        x0, _ = g.to_px(0.8 - 1.2 * t, 0); x1, _ = g.to_px(1.0, 0)
        streak = np.exp(-((Y - gy + 2) / 2.0) ** 2) * ((X > x0) & (X < x1)) * np.clip((X - x0) / max(1, x1 - x0), 0, 1)
        cv.over(WIND['streak'], streak * 0.6 * (1 - t))
        out.append(cv.image())
    return out

def wind_sheath(g, n, col, phi, s1, kf, lines, loop=True, embers=False, rng=None, strength=1.0):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch)
        T = tspec(phi, s0=-1.0, s1=s1, hw=0.85, wc=0.001, cone=0.12 * strength, front=0.85 * strength, kf=kf, front_px=6.0,
                  lines=[(bi, (st - (i / n) * 0.9) % 1.0 - 0.45, ln, w, al * strength) for (bi, st, ln, w, al) in lines] +
                        [(bi * 0.6 + 0.2, (st - (i / n) * 0.9 + 0.5) % 1.0 - 0.45, ln * 0.7, w * 0.8, al * 0.7 * strength) for (bi, st, ln, w, al) in lines])
        f = F(shift=0.0, push=0.015 * math.sin(i / n * 2 * math.pi), tk=0.0, fill=0.8 + 0.2 * math.cos(i / n * 2 * math.pi))
        draw_thrust(cv, g, col, T, f, np.ones((g.ch, g.cw), np.float32))
        if embers and rng is not None:
            pts = []
            for _ in range(6):
                s = rng.uniform(0.1, 0.9); b = rng.normal(0, 0.4)
                a = -1.0 + (s1 + 1.0) * s
                c, sn = math.cos(math.radians(phi)), math.sin(math.radians(phi))
                px, py = g.to_px(a * c - b * sn, a * sn + b * c)
                pts.append((px, py, rng.uniform(1.2, 2.4)))
            sv.draw_embers(cv, g, col, pts, 0.9)
        out.append(cv.image())
    return out

DASH_LINES = [(0.0, 0.15, 0.5, 1.5, 0.6), (0.45, 0.0, 0.45, 1.3, 0.5), (-0.45, 0.3, 0.45, 1.3, 0.5),
              (0.75, 0.2, 0.35, 1.1, 0.4), (-0.75, 0.05, 0.4, 1.1, 0.4)]

def move_dash_trail(g, n, rng, nz):
    return wind_sheath(g, n, WIND, 0, 0.82, 0.55, DASH_LINES)

def move_double_jump(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        am = fade_in_out(i, n, 0, 4)
        # 발밑 바람 고리 (납작하게 퍼짐)
        ring(cv, g, WIND['tint'], 0.0, 0.3, 0.18 + 0.72 * t ** 0.6, (0.18 + 0.72 * t ** 0.6) * 0.2, 2.5 + 3 * t, 0.85 * am, core=WIND['core'])
        # 양쪽 날개 (아래로 밀어낸 바람)
        for sgn in (1, -1):
            a0, a1 = (-80, -12) if sgn > 0 else (-100, -168)
            A = arcspec((0.0, 0.75), (0.95, 1.55), a0, a1, 0.24, 0.6, fill=0.12, fill_in=0.6, streaks=[(1.08, 0.2, 0.7, 1.4, 0.45)])
            draw_arc(cv, g, WIND, A, F(head=min(1.0, 0.55 + t * 1.6), grow=1.0 + 0.12 * t, tk=1.0 - 0.6 * t, am=am, tail=max(0, t - 0.3) * 0.8, dis=max(0, t - 0.45), shift=0.1 * t), nz)
        # 아래로 흐르는 줄
        T = tspec(-90, s0=-0.4, s1=0.95, hw=0.7, wc=0.0, cone=0.0, front=0.0,
                  lines=[(0.0, 0.0, 0.5, 1.4, 0.6), (0.35, 0.1, 0.45, 1.2, 0.45), (-0.35, 0.05, 0.45, 1.2, 0.45), (0.65, 0.2, 0.3, 1.0, 0.35), (-0.65, 0.15, 0.3, 1.0, 0.35)])
        draw_thrust(cv, g, WIND, dict(T, wc=0.001), F(shift=0.35 * t, am=am, tk=0), nz)
        out.append(cv.image())
    return out

def move_double_jump_swirl(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        am = fade_in_out(i, n, 1, 4)
        start = 150 - 330 * t ** 0.85   # 앞으로 도는 방향 (오른쪽을 볼 때 시계 방향)
        for k, off in enumerate((0, 180)):
            A = arcspec((0.0, 0.0), (0.92, 0.92), start + off, start + off - 120, 0.16, 0.75, fill=0.1, fill_in=0.6,
                        streaks=[(1.08, 0.3, 0.9, 1.3, 0.4)])
            draw_arc(cv, g, WIND, A, F(tail=0.25, am=am * (1.0 if k == 0 else 0.75), grow=1.0 + 0.05 * t, tk=1.0 - 0.4 * t), nz)
        out.append(cv.image())
    return out

# ───────────────────────── 적: 근접 ─────────────────────────
def arc_effect(arcs, col, n=6, impact=None, rng=None, nz=None, g=None, sparks=0, dust=False):
    sched = arc_schedule(7 if n >= 7 else 6)
    out = []
    for i in range(n):
        f = dict(sched[min(i, len(sched) - 1)])
        if i >= len(sched): f['am'] *= 0.5
        cv = Canvas(g.cw, g.ch)
        for j, A in enumerate(arcs):
            if j == 0: draw_arc(cv, g, col, A, f, nz)
            elif i >= 1:
                fj = dict(sched[min(i - 1, len(sched) - 1)]); fj['am'] *= 0.75
                draw_arc(cv, g, col, A, fj, nz)
        if impact and i >= impact[2]:
            t = (i - impact[2]) / max(1, n - impact[2])
            sv.draw_impact(cv, g, col, impact[0], impact[1], t, 1.0, None, dust=DUST)
            cx, cy = g.to_px(impact[0], -1.0)
            chips(cv, g, col['accent'], cx, cy - 2, 8, t, 11, ang=(20, 160), speed_m=0.9 * impact[1], length_m=0.1)
        out.append(cv.image())
    return out

SW = sv.SW_STREAKS; HM = sv.HM_STREAKS

def enemy_slash(g, n, rng, nz):
    return arc_effect([arcspec((-0.85, 0.0), (1.8, 1.0), 82, -82, 0.3, 0.55, fill=0.2, streaks=SW)], ENEMY, n, g=g, nz=nz)

def enemy_slash_heavy(g, n, rng, nz):
    return arc_effect([arcspec((-0.6, -0.1), (1.55, 1.05), 105, -60, 0.52, 0.62, fill=0.3, fill_in=0.28, streaks=HM)], ENEMY, n,
                      impact=(0.3, 0.75, 3), g=g, nz=nz, sparks=3)

def enemy_slash_combo(g, n, rng, nz):
    s = arc_schedule(6)
    A1 = arcspec((-0.85, 0.0), (1.8, 1.0), 82, -82, 0.3, 0.55, fill=0.18, streaks=SW)
    A2 = arcspec((-0.82, 0.02), (1.77, 0.99), -84, 80, 0.28, 0.58, fill=0.18, streaks=SW)
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch)
        cur, prev = (A1, A2) if i < n // 2 else (A2, A1)
        k = i % (n // 2)
        draw_arc(cv, g, ENEMY, prev, s[min(5, k + 3)], nz)      # 앞 타격이 사라지는 중
        draw_arc(cv, g, ENEMY, cur, s[[0, 1, 2][min(k, 2)]], nz)
        out.append(cv.image())
    return out

def enemy_thrust(g, n, rng, nz):
    out = []
    sched = thrust_schedule(6)
    for i in range(n):
        cv = Canvas(g.cw, g.ch)
        draw_thrust(cv, g, ENEMY, tspec(0, wc=0.24, cone=0.28), sched[min(i, 5)], nz)
        out.append(cv.image())
    return out

def enemy_smash(g, n, rng, nz):
    return arc_effect([arcspec((-0.55, -0.1), (1.5, 1.05), 105, -55, 0.48, 0.62, fill=0.28, fill_in=0.3, streaks=HM)], ENEMY, n,
                      impact=(0.35, 0.85, 2), g=g, nz=nz, sparks=2)

def enemy_grab(g, n, rng, nz):
    out = []
    sched = arc_schedule(7)
    for i in range(n):
        cv = Canvas(g.cw, g.ch)
        f = dict(sched[min(i, 6)])
        top = arcspec((-1.0, -0.95), (1.85, 1.85), 80, 22, 0.3, 0.7, fill=0.22, fill_in=0.5, streaks=[(1.08, 0.2, 0.8, 1.6, 0.5)])
        bot = arcspec((-1.0, 0.95), (1.85, 1.85), -80, -22, 0.3, 0.7, fill=0.22, fill_in=0.5, streaks=[(1.08, 0.2, 0.8, 1.6, 0.5)])
        draw_arc(cv, g, GRAB, top, f, nz); draw_arc(cv, g, GRAB, bot, f, nz)
        if 2 <= i <= 4:  # 닫히는 순간
            glow(cv, g, GRAB['tint'], 0.7, 0.0, 0.22, 0.8 * (1 - (i - 2) * 0.3))
            rays(cv, g, GRAB['core'], 0.7, 0.0, 6, 0.05, 0.4, 3, 1.0 - (i - 2) * 0.3, np.random.default_rng(i), core=GRAB['core'])
        out.append(cv.image())
    return out

def enemy_counter(g, n, rng, nz):
    out = arc_effect([arcspec((-1.3, 0.12), (2.25, 1.12), 62, -56, 0.32, 0.6, fill=0.2, fill_in=0.4, streaks=SW)], ENEMY, n, g=g, nz=nz)
    res = []
    for i, im in enumerate(out):
        cv = Canvas(g.cw, g.ch)
        cv.rgb = im[..., :3].astype(np.float32) / 255 * (im[..., 3:4].astype(np.float32) / 255)
        cv.a = im[..., 3].astype(np.float32) / 255
        if i <= 2:
            rays(cv, g, GOLD['tint'], -0.75, 0.1, 4, 0.02, 0.55 - 0.1 * i, 4, 1.0 - 0.3 * i, np.random.default_rng(3), ang0=45, jitter=0, core=GOLD['core'])
            glow(cv, g, GOLD['core'], -0.75, 0.1, 0.15, 0.9 - 0.3 * i)
        res.append(cv.image())
    return res

def enemy_bite(g, n, rng, nz):
    out = []
    sched = arc_schedule(6)
    for i in range(n):
        cv = Canvas(g.cw, g.ch)
        f = dict(sched[[0, 1, 2, 4, 5][min(i, 4)]])
        top = arcspec((-1.0, -0.9), (1.85, 1.8), 82, 24, 0.32, 0.7, fill=0.2, fill_in=0.5, streaks=[])
        bot = arcspec((-1.0, 0.9), (1.85, 1.8), -82, -24, 0.32, 0.7, fill=0.2, fill_in=0.5, streaks=[])
        draw_arc(cv, g, ENEMY, top, f, nz); draw_arc(cv, g, ENEMY, bot, f, nz)
        out.append(cv.image())
    return out

# ───────────────────────── 적: 돌진 · 급강하 ─────────────────────────
CHARGE_LINES = [(0.0, 0.1, 0.55, 1.8, 0.7), (0.45, 0.0, 0.5, 1.5, 0.6), (-0.45, 0.25, 0.5, 1.5, 0.6),
                (0.75, 0.2, 0.4, 1.2, 0.5), (-0.75, 0.05, 0.45, 1.2, 0.5)]

def enemy_charge_trail(g, n, rng, nz):
    return wind_sheath(g, n, ENEMY, 0, 0.85, 0.5, CHARGE_LINES, embers=True, rng=rng, strength=1.2)

def enemy_dive_trail(g, n, rng, nz):
    return wind_sheath(g, n, ENEMY, -90, 0.85, 0.5, CHARGE_LINES, embers=True, rng=rng, strength=1.2)

def enemy_charge_stop(g, n, rng, nz):
    out = []
    base = [(rng.uniform(-0.6, 0.2), rng.uniform(0.05, 0.3), rng.uniform(0.07, 0.14)) for _ in range(10)]
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = (i + 1) / n
        pts = []
        for (x, h, r) in base:
            px, py = g.to_px((x + 0.9 * t) / (g.W / 2), -1.0 + (h * t * 1.5) / (g.H / 2))
            pts.append((px, py, mpx(r * (0.6 + 0.8 * t))))
        blobs(cv, g, DUST, pts, 0.45 * (1 - t) ** 1.1, 0.04)
        X, Y = pix(g); _, gy = g.to_px(0, -1.0)
        x0, _ = g.to_px(-1.0, 0); x1, _ = g.to_px(-0.3 + 1.2 * t, 0)
        sk = np.exp(-((Y - gy + 2) / 2.2) ** 2) * ((X > x0) & (X < x1)) * np.clip((X - x0) / max(1, x1 - x0), 0, 1) ** 2
        cv.over(ENEMY['tint'], sk * 0.8 * (1 - t))
        cx, cy = g.to_px(-0.1, -1.0)
        chips(cv, g, ENEMY['accent'], cx, cy - 2, 9, t, 21, ang=(15, 70), speed_m=0.9, length_m=0.08, gravity=0.5)
        out.append(cv.image())
    return out

def enemy_dive_impact(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        sv.draw_impact(cv, g, ENEMY, 0.0, 1.15, t, 1.0, None, dust=DUST)
        # 양옆으로 튀는 충격 초승달
        for sgn in (1, -1):
            a0, a1 = (-10, 70) if sgn > 0 else (190, 110)
            A = arcspec((0.0, -1.0), (0.55 + 0.4 * t, 1.5 + 0.4 * t), a0, a1, 0.3, 0.45, fill=0.15, fill_in=0.5, streaks=[])
            draw_arc(cv, g, ENEMY, A, F(am=fade_in_out(i, n, 0, 4), tk=1.0 - 0.6 * t, tail=max(0, t - 0.25), dis=max(0, t - 0.4)), nz)
        rr = np.random.default_rng(31)
        pts = []
        for k in range(10):
            vx = rr.uniform(-1.0, 1.0); vy = rr.uniform(0.6, 1.3)
            x = vx * t * 1.1; y = -1.0 + (vy * t - 1.1 * t * t) * 1.6
            if y > -1.0:
                px, py = g.to_px(x, y); pts.append((px, py, rr.uniform(1.6, 3.0)))
        sv.draw_embers(cv, g, dict(ENEMY, accent=(230, 210, 210)), pts, 1.0 - t)
        if i <= 2: glow(cv, g, ENEMY['core'], 0.0, -0.9, 0.35, 0.8 - 0.25 * i)
        out.append(cv.image())
    return out

# ───────────────────────── 적: 원거리 ─────────────────────────
def enemy_shot(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch)
        T = tspec(0, s0=-1.0, s1=0.9, hw=0.8, wc=0.5, cone=0.15, front=0.0, sp=0.86,
                  lines=[(0.35, (0.2 - i / n * 0.8) % 1 - 0.3, 0.5, 1.2, 0.5), (-0.35, (0.6 - i / n * 0.8) % 1 - 0.3, 0.45, 1.2, 0.5),
                         (0.0, (0.4 - i / n * 0.8) % 1 - 0.3, 0.6, 1.4, 0.5)])
        f = F(tk=0.92 + 0.08 * math.cos(i / n * 2 * math.pi), shift=0)
        draw_thrust(cv, g, ENEMY, T, f, nz)
        glow(cv, g, ENEMY['tint'], 0.62, 0.0, 0.16, 0.8)
        glow(cv, g, ENEMY['core'], 0.62, 0.0, 0.07, 1.0, 1.5)
        out.append(cv.image())
    return out

def enemy_shot_muzzle(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        glow(cv, g, ENEMY['tint'], -0.3, 0.0, 0.2 + 0.1 * t, 0.9 * (1 - t))
        rays(cv, g, ENEMY['tint'], -0.3, 0.0, 7, 0.03, 0.3 + 0.15 * t, 3, 1 - t, np.random.default_rng(i), core=ENEMY['core'])
        T = tspec(0, s0=-0.3, s1=0.95, hw=0.75, wc=0.25, cone=0.35, front=0.6)
        draw_thrust(cv, g, ENEMY, T, dict(thrust_schedule(6)[min(i + 1, 5)]), nz)
        out.append(cv.image())
    return out

def burst(g, n, col, r_m, nrays, sparks=4, ring_k=1.0, smoke=False):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        if smoke:
            rr = np.random.default_rng(17)
            pts = []
            for k in range(8):
                a = rr.uniform(0, 2 * math.pi); d = rr.uniform(0.2, 0.6) * r_m * (0.3 + t)
                px, py = g.to_px(math.cos(a) * d / (g.W / 2), math.sin(a) * d / (g.H / 2) + 0.15 * t)
                pts.append((px, py, mpx(r_m * rr.uniform(0.2, 0.3) * (0.6 + t))))
            blobs(cv, g, (90, 70, 78), pts, 0.55 * (1 - t) ** 0.8, 0.05)
        glow(cv, g, col['tint'], 0.0, 0.0, r_m * (0.35 + 0.3 * t), 0.95 * (1 - t) ** 1.3)
        glow(cv, g, col['core'], 0.0, 0.0, r_m * 0.18 * (1 - 0.6 * t), (1 - t) ** 1.5)
        R = r_m * (0.3 + 0.75 * t ** 0.6) * ring_k
        ring(cv, g, col['tint'], 0.0, 0.0, R, R, 3 + 4 * t, 0.9 * (1 - t), core=col['core'])
        rays(cv, g, col['tint'], 0.0, 0.0, nrays, r_m * 0.1, r_m * (0.3 + 0.35 * t), 4.5 * (1 - 0.5 * t), 0.7 * (1 - t) ** 1.6, np.random.default_rng(5), core=col['core'])
        if sparks:
            cx, cy = g.to_px(0, 0)
            chips(cv, g, col['accent'], cx, cy, sparks * 2, t, 41, speed_m=r_m * 1.1, length_m=r_m * 0.25, gravity=0.3)
        out.append(cv.image())
    return out

def enemy_shot_hit(g, n, rng, nz):
    return burst(g, n, ENEMY, 0.4, 6, sparks=3)

def enemy_orb(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / n
        # 뒤로 끌리는 꼬리
        T = tspec(0, s0=-1.0, s1=0.35, hw=0.6, wc=0.24, cone=0.22, front=0.0, sp=0.85,
                  lines=[(0.3, (0.1 - t) % 1 - 0.2, 0.6, 1.6, 0.5), (-0.3, (0.55 - t) % 1 - 0.2, 0.6, 1.6, 0.5), (0.0, (0.35 - t) % 1 - 0.2, 0.7, 1.8, 0.5)])
        draw_thrust(cv, g, ENEMY, T, F(tk=0.9, fill=0.9, am=0.75), nz)
        glow(cv, g, ENEMY['fill'], 0.2, 0.0, 0.42, 0.85)
        glow(cv, g, ENEMY['tint'], 0.2, 0.0, 0.28, 0.95)
        glow(cv, g, ENEMY['core'], 0.2, 0.0, 0.13, 1.0, 1.6)
        # 테두리를 도는 초승달
        st = -t * 360
        for off in (0, 120, 240):
            A = arcspec((0.2, 0.0), (0.62, 0.62), st + off, st + off - 80, 0.18, 0.7, fill=0.0, streaks=[])
            draw_arc(cv, g, ENEMY, A, F(tail=0.2, am=0.85), nz)
        out.append(cv.image())
    return out

def enemy_orb_burst(g, n, rng, nz):
    return burst(g, n, ENEMY, 1.0, 7, sparks=6, smoke=True)

# ───────────────────────── 적: 지형 ─────────────────────────
def enemy_mark(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / n
        pulse = 0.5 + 0.5 * math.cos(t * 2 * math.pi)
        X, Y = pix(g); cx, cy = g.to_px(0, -0.55)
        rx, ry = mpx(g.W / 2 * 0.92), mpx(g.W / 2 * 0.92 * 0.18)
        e = np.sqrt(((X - cx) / rx) ** 2 + ((Y - cy) / ry) ** 2)
        cv.over(ENEMY['fill'], np.clip(1 - e, 0, 1) ** 0.5 * (0.25 + 0.2 * pulse))
        ring(cv, g, ENEMY['tint'], 0, -0.55, g.W / 2 * 0.92, g.W / 2 * 0.92 * 0.18, 3, 0.9, core=ENEMY['core'])
        k = (t * 2) % 1.0
        ring(cv, g, ENEMY['tint'], 0, -0.55, g.W / 2 * 0.92 * (1 - k), g.W / 2 * 0.92 * 0.18 * (1 - k), 2.5, 0.8 * k)
        rr = np.random.default_rng(9)
        pts = []
        for j in range(8):
            x0 = rr.uniform(-0.8, 0.8); ph = rr.uniform(0, 1)
            h = ((t + ph) % 1.0)
            px, py = g.to_px(x0, -0.6 + h * 1.5)
            pts.append((px, py, 1.6 * (1 - h) + 0.6))
        sv.draw_embers(cv, g, ENEMY, pts, 0.8)
        out.append(cv.image())
    return out

def enemy_explosion(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        rr = np.random.default_rng(23)
        pts = []
        for k in range(10):
            x = rr.uniform(-0.5, 0.5) * (0.5 + t); y = -0.6 + rr.uniform(0.0, 0.9) * (0.4 + t)
            px, py = g.to_px(x, y); pts.append((px, py, mpx(rr.uniform(0.18, 0.3) * (0.6 + 0.7 * t))))
        blobs(cv, g, (80, 62, 70), pts, 0.6 * (1 - t) ** 0.7, 0.06)
        glow(cv, g, FIRE['fill'], 0.0, -0.45, 0.9 * (0.5 + 0.5 * t), 0.8 * (1 - t) ** 1.2)
        glow(cv, g, FIRE['tint'], 0.0, -0.45, 0.6 * (0.6 + 0.4 * t), 0.95 * (1 - t) ** 1.4)
        glow(cv, g, FIRE['core'], 0.0, -0.5, 0.3 * (1 - 0.5 * t), (1 - t) ** 1.8)
        if t < 0.5: rays(cv, g, FIRE['tint'], 0.0, -0.5, 7, 0.1, 0.9 * (0.4 + 0.6 * t), 6, 0.8 * (1 - 2 * t), np.random.default_rng(4), ang0=10, core=FIRE['core'])
        rf = np.random.default_rng(29); fp = []
        for k in range(9):
            a = rf.uniform(10, 170); v = rf.uniform(0.3, 0.8)
            x = math.cos(math.radians(a)) * v * (0.3 + t); y = -0.6 + math.sin(math.radians(a)) * v * (0.3 + t)
            px, py = g.to_px(x, y); fp.append((px, py, mpx(rf.uniform(0.12, 0.2) * (1.1 - 0.6 * t))))
        blobs(cv, g, FIRE['tint'], fp, 0.85 * (1 - t) ** 1.3, 0.05)
        blobs(cv, g, FIRE['core'], [(x, y, r * 0.5) for (x, y, r) in fp], 0.8 * (1 - t) ** 2, 0.03)
        cx, cy = g.to_px(0.0, -0.5)
        chips(cv, g, FIRE['accent'], cx, cy, 12, t, 61, ang=(10, 170), speed_m=1.3, length_m=0.14, gravity=0.9)
        sv.draw_impact(cv, g, FIRE, 0.0, 1.1, t, 0.9, None, dust=DUST)
        out.append(cv.image())
    return out

def enemy_area(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / n
        X, Y = pix(g); cx, cy = g.to_px(0, -0.7)
        rx, ry = mpx(g.W / 2 * 0.95), mpx(0.16)
        e = np.sqrt(((X - cx) / rx) ** 2 + ((Y - cy) / ry) ** 2)
        wob = 0.08 * np.sin(X / 23.0 + t * 2 * math.pi)
        cv.over(ENEMY['fill'], np.clip(1 - e + wob, 0, 1) ** 0.4 * 0.7)
        cv.over(ENEMY['tint'], np.clip(1 - e * 1.4 + wob, 0, 1) ** 0.6 * 0.6)
        rr = np.random.default_rng(12)
        segs = []
        for j in range(12):
            x0 = rr.uniform(-0.9, 0.9); ph = rr.uniform(0, 1); h = (t + ph) % 1.0
            px, py0 = g.to_px(x0, -0.65 + h * 1.2); _, py1 = g.to_px(x0, -0.65 + h * 1.2 + 0.25)
            a = math.sin(math.pi * h)
            if a > 0.05: segs.append((px, py0, px + 2 * math.sin(h * 9), py1))
        lines_px(cv, ENEMY['streak'], (g.ch, g.cw), segs, 0.55, 2, 1.2)
        out.append(cv.image())
    return out

# ───────────────────────── 적: 예고 · 방어 · 준비 ─────────────────────────
def star(cv, g, col, nx, ny, r_m, alpha, thin=0.06, n=4, rot=0.0):
    X, Y = pix(g); cx, cy = g.to_px(nx, ny)
    R = max(1.0, mpx(r_m))
    dx, dy = (X - cx) / R, (Y - cy) / R
    acc = np.zeros_like(dx + dy)
    for k in range(n // 2):
        a = math.radians(rot + 180.0 * k / (n // 2))
        u = dx * math.cos(a) + dy * math.sin(a); v = -dx * math.sin(a) + dy * math.cos(a)
        acc = np.maximum(acc, np.exp(-np.abs(u) ** 1.1 * 1.6 - (v / thin) ** 2) * np.clip(1 - np.abs(u) * 0.95, 0, 1))
    cv.over(col, np.clip(acc, 0, 1) * alpha)

def enemy_tell(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        s = math.sin(math.pi * min(1.0, t * 1.2)) ** 0.7
        glow(cv, g, GOLD['tint'], 0, 0, 0.18 * s + 0.02, 0.8 * s)
        star(cv, g, GOLD['tint'], 0, 0, 0.42 * s + 0.02, 0.9 * s, 0.08)
        star(cv, g, GOLD['core'], 0, 0, 0.36 * s + 0.02, 1.0 * s, 0.035)
        star(cv, g, GOLD['core'], 0, 0, 0.2 * s + 0.01, 0.7 * s, 0.04, rot=45)
        out.append(cv.image())
    return out

def enemy_tell_unblockable(g, n, rng, nz):
    out = []
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        s = math.sin(math.pi * min(1.0, t * 1.15)) ** 0.7
        glow(cv, g, ENEMY['tint'], 0, 0, 0.25 * s + 0.02, 0.9 * s)
        star(cv, g, ENEMY['tint'], 0, 0, 0.5 * s + 0.02, 1.0 * s, 0.09)
        star(cv, g, ENEMY['core'], 0, 0, 0.42 * s + 0.02, 1.0 * s, 0.035)
        for k, d in enumerate((0.0, 0.25)):
            tt = min(1.0, max(0.0, t * 1.3 - d))
            if 0 < tt < 1:
                R = 0.12 + 0.38 * tt ** 0.7
                ring(cv, g, ENEMY['tint'], 0, 0, R, R, 3.0, (1 - tt) * 0.9, core=ENEMY['core'])
        out.append(cv.image())
    return out

def enemy_charge_up(g, n, rng, nz):
    out = []
    rr = np.random.default_rng(77)
    parts = [(rr.uniform(0, 360), rr.uniform(0, 1), rr.uniform(0.6, 1.0)) for _ in range(16)]
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / n
        pulse = 0.5 + 0.5 * math.sin(t * 2 * math.pi)
        glow(cv, g, ENEMY['fill'], 0, 0, 0.45, 0.5 + 0.2 * pulse)
        glow(cv, g, ENEMY['tint'], 0, 0, 0.22 + 0.05 * pulse, 0.8)
        glow(cv, g, ENEMY['core'], 0, 0, 0.09 + 0.03 * pulse, 1.0, 1.5)
        segs = []; pts = []
        for (a0, ph, rmax) in parts:
            k = (t + ph) % 1.0               # 0 = 바깥 → 1 = 가운데
            r = rmax * (1 - k) ** 1.3 * 0.95
            a = math.radians(a0 + 90 * k)     # 소용돌이
            x, y = r * math.cos(a), r * math.sin(a)
            r2 = min(rmax * 0.95, r + 0.14)
            x2, y2 = r2 * math.cos(a - math.radians(14)), r2 * math.sin(a - math.radians(14))
            p1 = g.to_px(x, y); p2 = g.to_px(x2, y2)
            segs.append((p1[0], p1[1], p2[0], p2[1])); pts.append((p1[0], p1[1], 1.8))
        lines_px(cv, ENEMY['streak'], (g.ch, g.cw), segs, 0.7, 2, 1.0)
        sv.draw_embers(cv, g, ENEMY, pts, 0.9)
        out.append(cv.image())
    return out

def enemy_guard(g, n, rng, nz):
    out = []
    sched = arc_schedule(6)
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        A = arcspec((-1.2, 0.0), (1.9, 1.05), 62, -62, 0.25, 0.5, fill=0.15, fill_in=0.6, streaks=[])
        f = dict(sched[[1, 1, 2, 3, 4, 5][min(i, 5)]]); f['grow'] = 1.0 + 0.05 * t
        draw_arc(cv, g, GOLD, A, f, nz)
        if i <= 2:
            glow(cv, g, GOLD['core'], 0.55, 0.0, 0.2, 0.9 - 0.3 * i)
            cx, cy = g.to_px(0.55, 0.0)
            chips(cv, g, GOLD['accent'], cx, cy, 8, (i + 1) / 4, 7, ang=(-70, 70), speed_m=0.5, length_m=0.1, gravity=0.4)
        out.append(cv.image())
    return out

def enemy_armor_hit(g, n, rng, nz):
    out = []
    rr = np.random.default_rng(55)
    sp = [(rr.uniform(0, 360), rr.uniform(0.5, 1.0)) for _ in range(9)]
    for i in range(n):
        cv = Canvas(g.cw, g.ch); t = i / (n - 1)
        glow(cv, g, (255, 240, 200), 0, 0, 0.14 * (1 - 0.5 * t), (1 - t) ** 1.5)
        cx, cy = g.to_px(0, 0)
        segs = []
        for (a, v) in sp:
            r0 = mpx(0.05 + 0.3 * v * t); r1 = r0 + mpx(0.1 * v * (1 - 0.5 * t))
            ar = math.radians(a)
            segs.append((cx + math.cos(ar) * r0, cy - math.sin(ar) * r0, cx + math.cos(ar) * r1, cy - math.sin(ar) * r1))
        lines_px(cv, (255, 236, 170), (g.ch, g.cw), segs, (1 - t) ** 0.8, 2, 1.0)
        if i <= 1: star(cv, g, (255, 255, 240), 0, 0, 0.3, 1.0 - 0.4 * i, 0.04, rot=20)
        out.append(cv.image())
    return out

# ───────────────────────── 목록 ─────────────────────────
# 이름: (그리기, 박스 W×H, 프레임, fps, 반복, 땅)
MOVE = {
    'Move_Dash_Start': (move_dash_start, (1.4, 1.6), 7, 30, False, False),
    'Move_Dash_Dust': (move_dash_dust, (1.6, 0.6), 8, 30, False, True),
    'Move_Dash_Trail': (move_dash_trail, (2.2, 1.5), 4, 24, True, False),
    'Move_DoubleJump': (move_double_jump, (1.8, 1.0), 8, 30, False, False),
    'Move_DoubleJump_Swirl': (move_double_jump_swirl, (1.9, 1.9), 9, 30, False, False),
}
ENEMY_FX = {
    'Enemy_Slash': (enemy_slash, (1.6, 1.0), 6, 30, False, False),
    'Enemy_Slash_Heavy': (enemy_slash_heavy, (2.4, 1.8), 7, 30, False, True),
    'Enemy_Slash_Combo': (enemy_slash_combo, (2.0, 1.2), 6, 30, True, False),
    'Enemy_Thrust': (enemy_thrust, (2.0, 0.6), 6, 30, False, False),
    'Enemy_Smash': (enemy_smash, (2.0, 1.2), 8, 30, False, True),
    'Enemy_Grab': (enemy_grab, (1.6, 1.2), 7, 30, False, False),
    'Enemy_Counter': (enemy_counter, (2.0, 1.2), 6, 30, False, False),
    'Enemy_Bite': (enemy_bite, (0.8, 0.6), 5, 30, False, False),
    'Enemy_Charge_Trail': (enemy_charge_trail, (2.4, 1.6), 4, 24, True, False),
    'Enemy_Charge_Stop': (enemy_charge_stop, (1.8, 0.8), 8, 30, False, True),
    'Enemy_Dive_Trail': (enemy_dive_trail, (1.6, 2.4), 4, 24, True, False),
    'Enemy_Dive_Impact': (enemy_dive_impact, (2.6, 1.2), 9, 30, False, True),
    'Enemy_Shot': (enemy_shot, (1.0, 0.4), 4, 20, True, False),
    'Enemy_Shot_Muzzle': (enemy_shot_muzzle, (0.7, 0.6), 5, 30, False, False),
    'Enemy_Shot_Hit': (enemy_shot_hit, (0.8, 0.8), 6, 30, False, False),
    'Enemy_Orb': (enemy_orb, (1.4, 1.4), 8, 20, True, False),
    'Enemy_Orb_Burst': (enemy_orb_burst, (2.4, 2.4), 9, 30, False, False),
    'Enemy_Mark': (enemy_mark, (2.0, 0.8), 8, 15, True, True),
    'Enemy_Explosion': (enemy_explosion, (2.4, 2.4), 9, 30, False, True),
    'Enemy_Area': (enemy_area, (3.0, 0.8), 8, 12, True, True),
    'Enemy_Tell': (enemy_tell, (0.9, 0.9), 7, 30, False, False),
    'Enemy_Tell_Unblockable': (enemy_tell_unblockable, (1.1, 1.1), 8, 30, False, False),
    'Enemy_ChargeUp': (enemy_charge_up, (1.6, 1.6), 8, 20, True, False),
    'Enemy_Guard': (enemy_guard, (1.0, 1.4), 6, 30, False, False),
    'Enemy_Armor_Hit': (enemy_armor_hit, (0.9, 0.9), 5, 30, False, False),
}
GROUPS = {'Move': MOVE, 'Enemy': ENEMY_FX}

def edge_fade(img, px=10):
    """칸 가장자리에서 잘린 자국이 안 보이게 알파를 서서히 줄임"""
    h, w = img.shape[:2]
    fx = np.clip(np.minimum(np.arange(w), w - 1 - np.arange(w)) / px, 0, 1)
    fy = np.clip(np.minimum(np.arange(h), h - 1 - np.arange(h)) / px, 0, 1)
    m = (fy[:, None] * fx[None, :]) ** 1.5
    out = img.copy(); out[..., 3] = np.round(img[..., 3] * m).astype(np.uint8)
    return out

def build(root, group, only=()):
    table = GROUPS[group]
    out = os.path.join(root, group)
    os.makedirs(out, exist_ok=True)
    man_path = os.path.join(out, group.lower() + '_vfx.json')
    manifest = {}
    if only and os.path.exists(man_path):
        for e in json.load(open(man_path))['effects']: manifest[e['name']] = e
    for name, (fn, box, n, fps, loop, ground) in table.items():
        if only and name not in only: continue
        g = Grid(*box)
        seed = zlib.crc32(name.encode()) % (2 ** 31)
        frames = [edge_fade(f) for f in fn(g, n, np.random.default_rng(seed), sv.noise(g, seed))]
        cols, rows = sv.save_sheet(os.path.join(out, name + '.png'), frames)
        manifest[name] = dict(name=name, weapon='', frames=len(frames), cols=cols, cellW=g.cw, cellH=g.ch, ppu=PPU,
                              cover=g.cover(), box=list(box), fps=fps, loop=loop, ground=ground)
        print(name, len(frames), g.cw, g.ch)
    json.dump(dict(version=1, effects=[manifest[k] for k in sorted(manifest)]), open(man_path, 'w'), indent=1, ensure_ascii=False)

if __name__ == '__main__':
    root = sys.argv[1]
    groups = [a for a in sys.argv[2:] if a in GROUPS] or list(GROUPS)
    only = [a for a in sys.argv[2:] if a not in GROUPS]
    for gname in groups: build(root, gname, only)

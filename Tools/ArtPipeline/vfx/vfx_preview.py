# 공격 이펙트 검토용 미리보기 — 캐릭터 동작 + 판정 박스(노란 선) + 이펙트
#   python vfx_preview.py <이펙트폴더> <출력폴더>
import os, sys, json
import numpy as np
from PIL import Image, ImageDraw
_here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _here)
sys.path.insert(0, os.path.join(_here, '..', 'rig'))  # 리그 도구 (motions, rigfk)
import motions, motions_extra, gen_motions, rigfk

PPU = 200
CHAR_PPU = 728 / 1.5
OFF = {  # 판정 오프셋 (발 기준, m)
    'Fwd': (1.05, 0.95), 'Up': (0, 2.15), 'Down': (1.0, 0.35), 'Air': (1.05, 0.95), 'AirUp': (0, 2.15), 'AirDown': (0, -0.825),
    'Dash': (1.3, 0.9), 'SuperJumpHead': (0, 2.4), 'SpearRush': (0.9, 0.9), 'HammerSmash': (1.1, 0.8), 'HammerCharged': (1.3, 0.9),
    'SwordLunge': (1.0, 0.95), 'SwordChain1': (1.05, 0.95), 'SwordChain2': (1.05, 0.95), 'SwordChain3': (1.15, 0.95),
    'SwordCounter': (1.1, 0.95), 'HammerCrush': (1.2, 0.8), 'HammerUpper': (0.9, 1.5), 'HammerSlam': (0.9, 0.5),
    'HammerShockwave': (2.8, 0.25), 'SpearFocus': (1.3, 0.95), 'SpearPierce': (2.75, 0.95), 'SpearRetreat': (1.4, 0.95),
}
BOXKEY = {'Swap_SuperJump': 'SuperJumpHead', 'Swap_SpearRush': 'SpearRush', 'Swap_HammerCharge_Weak': 'HammerSmash',
          'Swap_HammerCharge_End': 'HammerCharged', 'Skill_SwordLunge': 'SwordLunge', 'Skill_SwordChain_1': 'SwordChain1',
          'Skill_SwordChain_2': 'SwordChain2', 'Skill_SwordChain_3': 'SwordChain3', 'Skill_SwordParry_Counter': 'SwordCounter',
          'Skill_HammerCrush_End': 'HammerCrush', 'Skill_HammerUpper': 'HammerUpper', 'Skill_HammerSlam': 'HammerSlam',
          'Skill_HammerSlam_Wave': 'HammerShockwave', 'Skill_SpearFocus': 'SpearFocus', 'Skill_SpearPierce_End': 'SpearPierce',
          'Skill_SpearRetreat': 'SpearRetreat'}
DIRBOX = {'Fwd_1': 'Fwd', 'Fwd_2': 'Fwd', 'Up': 'Up', 'Down': 'Down', 'Dash': 'Dash', 'Air': 'Air', 'AirUp': 'AirUp', 'AirDown': 'AirDown'}
M = {m['name']: m for m in gen_motions.ALL}

def boxkey(name):
    n = name[:-2] if name.endswith('_L') else name
    if n.startswith('Attack_'): return DIRBOX[n.split('_', 2)[2]]
    return BOXKEY[n]

def motion_of(name):
    n = name[:-2] if name.endswith('_L') else name
    if n == 'Skill_HammerSlam_Wave': n = 'Skill_HammerSlam'
    return n if n in M else 'Idle'

def weapon_of(name):
    for w in ('Spear', 'Hammer'):
        if w in name: return w
    return 'Sword'

_cache = {}
def char_img(name, i):
    mn = motion_of(name)
    m = M[mn]
    ps = m['poses']
    p = ps[min(i, len(ps) - 1)]
    if '_Air' in name and mn.startswith('Attack_'):
        q = {k: dict(v) for k, v in motions.FALL.items()}
        for k, v in p.items(): q[k] = dict(v)
        p = q
    w = weapon_of(name)
    hidden = tuple(x for x in ('Sword', 'Spear', 'Hammer') if x != w)
    im = rigfk.render(p, hidden=hidden)
    s = PPU / CHAR_PPU
    im = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)
    return im, (rigfk.ROOT[0] * s, rigfk.ROOT[1] * s)

def frames_for(name, vdir, man, box_line=True, canvas=(1500, 1100), feet=(420, 760), scale=1.0, count=None, label=None):
    """scale = 범위 배율 (판정 · 이펙트를 허리 높이 기준으로 늘림, Unity 와 같은 계산)"""
    e = man[name]
    sheet = Image.open(os.path.join(vdir, name + '.png')).convert('RGBA')
    ox, oy = OFF[boxkey(name)]
    ay = 0.75
    ox, oy = ox * scale, ay + (oy - ay) * scale
    W, H = e['box'][0] * scale, e['box'][1] * scale
    out = []
    n = count if count else e['frames'] * (2 if e['loop'] else 1) + 3
    for i in range(n):
        bg = Image.new('RGBA', canvas, (18, 20, 28, 255)); d = ImageDraw.Draw(bg)
        gy = feet[1]
        d.rectangle([0, gy, canvas[0], canvas[1]], fill=(34, 37, 48, 255))
        ch, root = char_img(name, i)
        bg.alpha_composite(ch, (int(feet[0] - root[0]), int(feet[1] - root[1])))
        cx, cy = feet[0] + ox * PPU, feet[1] - oy * PPU
        if box_line:
            d.rectangle([cx - W / 2 * PPU, cy - H / 2 * PPU, cx + W / 2 * PPU, cy + H / 2 * PPU], outline=(255, 214, 0, 255), width=2)
        k = i % e['frames'] if e['loop'] else i
        if k < e['frames']:
            r, c = divmod(k, e['cols'])
            cell = sheet.crop((c * e['cellW'], r * e['cellH'], (c + 1) * e['cellW'], (r + 1) * e['cellH']))
            cvx, cvy, cw, chh = e['cover']
            if abs(scale - 1) > 1e-3:
                cell = cell.resize((int(round(cell.width * scale)), int(round(cell.height * scale))), Image.LANCZOS)
                cvx, cvy, cw, chh = cvx * scale, cvy * scale, cw * scale, chh * scale
            # 박스 가운데 = 칸의 cover 가운데
            px = int(round(cx - (cvx + cw / 2))); py = int(round(cy - (cvy + chh / 2)))
            bg.alpha_composite(cell, (px, py))
        d.text((10, 10), label or f'{name}  f{i}', fill=(230, 230, 230, 255))
        out.append(bg)
    return out

def strip(name, vdir, man, scale=0.45, **kw):
    fr = frames_for(name, vdir, man, **kw)
    fr = fr[:man[name]['frames'] + 1]
    w, h = fr[0].size
    sw, sh = int(w * scale), int(h * scale)
    out = Image.new('RGB', (sw * len(fr), sh))
    for i, f in enumerate(fr): out.paste(f.convert('RGB').resize((sw, sh), Image.LANCZOS), (i * sw, 0))
    return out

if __name__ == '__main__':
    vdir, odir = sys.argv[1], sys.argv[2]
    names = sys.argv[3:]
    man = {e['name']: e for e in json.load(open(os.path.join(vdir, 'attack_vfx.json')))['effects']}
    os.makedirs(odir, exist_ok=True)
    for n in names:
        strip(n, vdir, man).save(os.path.join(odir, f'strip_{n}.png'))
    print('ok')

# 동작별 프레임을 한 줄씩 늘어놓은 검토용 시트
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import motions, motions_extra, gen_motions
from PIL import Image, ImageDraw
M = {m['name']: m for m in gen_motions.ALL}
FALLP = motions.FALL

def weapon_of(name):
    for w in ('Spear', 'Hammer'):
        if w in name: return w
    if name in ('Swap_SpearRush',) or name.startswith('Skill_Spear'): return 'Spear'
    if name.startswith('Swap_Hammer') or name.startswith('Skill_Hammer'): return 'Hammer'
    return 'Sword'

def sheet(names, path, step=1, scale=0.2, base_for=None):
    rows = []
    for n in names:
        m = M[n]
        ps = m['poses'][:-1] if m['loop'] else m['poses']
        ps = ps[::step]
        w = weapon_of(n)
        cells = []
        for i, p in enumerate(ps):
            if base_for and base_for(n):
                q = {k: dict(v) for k, v in base_for(n).items()}
                for k, v in p.items(): q[k] = dict(v)
                p = q
            cells.append(motions.frame_img(p, i, 0, 30, scale=scale, weapon=w))
        rows.append((n, cells))
    cw, ch = rows[0][1][0].size
    W = 150 + cw * max(len(c) for _, c in rows); H = ch * len(rows)
    out = Image.new('RGB', (W, H), (255, 255, 255)); d = ImageDraw.Draw(out)
    for r, (n, cells) in enumerate(rows):
        d.text((4, r * ch + ch // 2), n, fill=(0, 0, 0))
        for c, im in enumerate(cells): out.paste(im, (150 + c * cw, r * ch))
    out.save(path)

if __name__ == '__main__':
    o = sys.argv[1]
    sheet(['DoubleJump', 'WallSlide', 'WallJump', 'Grapple', 'Hurt', 'Death'], f'{o}/rev_move.png', step=1)
    sheet(['Swap_SuperJump_Windup', 'Swap_SuperJump', 'Swap_SpearRush', 'Swap_HammerCharge_Loop', 'Swap_HammerCharge_End', 'Swap_HammerCharge_Weak'], f'{o}/rev_swap.png')
    air = lambda n: FALLP if '_Air' in n else None
    for w in ('Sword', 'Spear', 'Hammer'):
        sheet([f'Attack_{w}_{d}' for d in ('Fwd_1', 'Fwd_2', 'Up', 'Down', 'Dash', 'Air', 'AirUp', 'AirDown')], f'{o}/rev_atk_{w}.png', base_for=air)
    sheet(['Skill_SpearFocus', 'Skill_SpearPierce_Windup', 'Skill_SpearPierce_End', 'Skill_SpearRetreat',
           'Skill_HammerCrush_Windup', 'Skill_HammerCrush_End', 'Skill_HammerUpper', 'Skill_HammerSlam'], f'{o}/rev_skill.png', step=1)
    print('ok')

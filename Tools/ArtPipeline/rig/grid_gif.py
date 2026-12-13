# 여러 동작을 격자로 동시에 재생하는 미리보기 GIF
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import motions, gen_motions
from review_sheet import weapon_of
from PIL import Image, ImageDraw
M = {m['name']: m for m in gen_motions.ALL}

def frames_of(n):
    m = M[n]
    ps = m['poses'][:-1] if m['loop'] else m['poses']
    if n.startswith('Attack_') and '_Air' in n:
        out = []
        for p in ps:
            q = {k: dict(v) for k, v in motions.FALL.items()}
            for k, v in p.items(): q[k] = dict(v)
            out.append(q)
        return out
    return ps

def grid(names, path, cols, cell=(170, 223), pad_hold=10):
    seqs = {n: frames_of(n) for n in names}
    L = max(len(s) for s in seqs.values()) + pad_hold
    rows = (len(names) + cols - 1) // cols
    cache = {}
    out = []
    for f in range(L):
        img = Image.new('RGB', (cols * cell[0], rows * cell[1]), (255, 255, 255))
        d = ImageDraw.Draw(img)
        for k, n in enumerate(names):
            s = seqs[n]
            i = f % len(s) if M[n]['loop'] else min(f, len(s) - 1)
            key = (n, i)
            if key not in cache:
                cache[key] = motions.frame_img(s[i], i, 0, 30, scale=cell[0] / 640, weapon=weapon_of(n))
            x, y = (k % cols) * cell[0], (k // cols) * cell[1]
            img.paste(cache[key].resize(cell), (x, y))
            d.text((x + 4, y + 4), n.replace('Attack_', '').replace('Skill_', ''), fill=(255, 255, 255))
        out.append(img)
    out[0].save(path, save_all=True, append_images=out[1:], duration=33, loop=0)

if __name__ == '__main__':
    o = sys.argv[1]
    grid(['DoubleJump', 'WallSlide', 'WallJump', 'Grapple', 'Hurt', 'Death',
          'Swap_SuperJump_Windup', 'Swap_SuperJump', 'Swap_SpearRush', 'Swap_HammerCharge_Loop', 'Swap_HammerCharge_End', 'Swap_HammerCharge_Weak'],
         f'{o}/preview_move_swap_20261210.gif', 6)
    for w in ('Sword', 'Spear', 'Hammer'):
        names = [f'Attack_{w}_{d}' for d in ('Fwd_1', 'Fwd_2', 'Up', 'Down', 'Dash', 'Air', 'AirUp', 'AirDown')]
        if w == 'Spear': names += ['Skill_SpearFocus', 'Skill_SpearPierce_Windup', 'Skill_SpearPierce_End', 'Skill_SpearRetreat']
        if w == 'Hammer': names += ['Skill_HammerCrush_Windup', 'Skill_HammerCrush_End', 'Skill_HammerUpper', 'Skill_HammerSlam']
        grid(names, f'{o}/preview_{w.lower()}_20261210.gif', 4)
    print('ok')

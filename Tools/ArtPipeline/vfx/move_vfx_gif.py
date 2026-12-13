# 검토용 GIF: 대시 · 이단 점프 + 이동 바람 이펙트 (캐릭터 리그, 0.5배속). Unity PlayerMoveVfx 와 같은 자리에 놓음
#   python move_vfx_gif.py <Move폴더> <출력.gif>
import json, sys, os
_here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _here); sys.path.insert(0, os.path.join(_here, '..', 'rig'))
from PIL import Image, ImageDraw
import motions, motions_extra, gen_motions, rigfk
PPU = 200; CH = 728 / 1.5
d, out = sys.argv[1], sys.argv[2]
man = {e['name']: e for e in json.load(open(os.path.join(d, 'move_vfx.json')))['effects']}
sheets = {n: Image.open(os.path.join(d, n + '.png')).convert('RGBA') for n in man}
M = {m['name']: m for m in gen_motions.ALL}

def cell(n, k):
    e = man[n]; r, c = divmod(k, e['cols'])
    return sheets[n].crop((c * e['cellW'], r * e['cellH'], (c + 1) * e['cellW'], (r + 1) * e['cellH']))

def put(bg, n, k, wx, wy, origin, ground=False, flip=False, alpha=0.9):
    e = man[n]
    if not e['loop'] and k >= e['frames']: return
    im = cell(n, k % e['frames'])
    if flip: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if alpha < 1:
        a = im.getchannel('A').point(lambda v: int(v * alpha)); im.putalpha(a)
    x, y, w, h = e['cover']
    if flip: x = im.width - x - w
    if ground: wy += h / PPU / 2
    px = origin[0] + wx * PPU - (x + w / 2); py = origin[1] - wy * PPU - (y + h / 2)
    bg.alpha_composite(im, (int(round(px)), int(round(py))))

def char(pose):
    im = rigfk.render(pose, hidden=('Spear', 'Hammer'))
    s = PPU / CH
    im = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)
    return im, (rigfk.ROOT[0] * s, rigfk.ROOT[1] * s)

W, H = 1500, 940
origin = (330, 800)   # 월드 (0,0) = 땅 위 시작 위치
frames = []
# 대시: 4m / 0.2초 = 6프레임, 이후 조금 미끄러짐
dash = M['Dash']['poses']; idle = M['Idle']['poses']
xs = [0, 0.4, 1.1, 1.9, 2.7, 3.4, 4.0, 4.0, 4.0, 4.0, 4.0, 4.0]
for i, x in enumerate(xs):
    bg = Image.new('RGBA', (W, H), (18, 20, 28, 255)); dr = ImageDraw.Draw(bg)
    dr.rectangle([0, origin[1], W, H], fill=(34, 37, 48, 255))
    put(bg, 'Move_Dash_Start', i, -0.35, 0.8, origin)
    put(bg, 'Move_Dash_Dust', i, -0.1, 0.0, origin, ground=True)
    dashing = i < 6
    if dashing: put(bg, 'Move_Dash_Trail', i, x - 0.35, 0.75, origin)
    pose = dash[i % (len(dash) - 1)] if dashing else idle[0]
    im, root = char(pose)
    bg.alpha_composite(im, (int(origin[0] + x * PPU - root[0]), int(origin[1] - root[1])))
    if not dashing and i < 8: put(bg, 'Move_Dash_Trail', 3, x - 0.35, 0.75, origin, alpha=0.9 * (1 - (i - 5) / 3))
    dr.text((10, 10), 'Dash (ground) 0.5x', fill=(220, 220, 220, 255))
    frames.append(bg)
# 이단 점프
dj = M['DoubleJump']['poses']
y0 = 0.5
for i in range(14):
    bg = Image.new('RGBA', (W, H), (18, 20, 28, 255)); dr = ImageDraw.Draw(bg)
    dr.rectangle([0, origin[1], W, H], fill=(34, 37, 48, 255))
    t = i / 30.0
    y = y0 + 9.0 * t - 0.5 * 30 * t * t
    x = 2.6 + 3.0 * t
    put(bg, "Move_DoubleJump", i, 2.6, y0 - 0.15, origin)
    im, root = char(dj[min(i, len(dj) - 1)])
    bg.alpha_composite(im, (int(origin[0] + x * PPU - root[0]), int(origin[1] - y * PPU - root[1])))
    put(bg, 'Move_DoubleJump_Swirl', i, x, y + 0.75, origin)
    dr.text((10, 10), 'DoubleJump 0.5x', fill=(220, 220, 220, 255))
    frames.append(bg)
fr = [f.convert('RGB').resize((W * 2 // 3, H * 2 // 3), Image.LANCZOS) for f in frames]
pal = [f.quantize(colors=220, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in fr]
pal[0].save(out, save_all=True, append_images=pal[1:], duration=66, loop=0)
print(out, len(fr))

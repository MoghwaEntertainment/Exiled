# 공격 이펙트 미리보기 GIF (격자, 0.5배속) — 캐릭터 동작 + 판정 박스(노란 선) + 이펙트
#   python vfx_gif.py <이펙트폴더> <출력.gif> 이름 ...      (이름 뒤에 @1.3 을 붙이면 범위 배율 1.3 으로, _L 이면 큰 이펙트)
import os, sys, json
_here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _here)
import vfx_preview as vp
from PIL import Image, ImageDraw

def cell_frames(vdir, man, spec, T, cell=(400, 400)):
    name, scale = (spec.split('@') + ['1'])[:2]
    scale = float(scale)
    e = man[name]
    W = e['box'][0] * scale
    wide = W > 3.0 or 'Wave' in name
    canvas = (1500, 820) if wide else (820, 820)
    feet = (170, 650) if wide else (230, 650)
    if 'AirDown' in name: feet = (canvas[0] // 2 - 60, 300)
    if name.startswith('Attack_') and '_Up' in name or 'AirUp' in name or 'SuperJump' in name: feet = (feet[0] + 120, 760)
    lab = name + (f'  x{scale:g}' if scale != 1 else '')
    fr = vp.frames_for(name, vdir, man, canvas=canvas, feet=feet, scale=scale, count=T, label=lab)
    out = []
    for f in fr:
        f = f.convert('RGB')
        k = min(cell[0] / f.width, cell[1] / f.height)
        im = f.resize((int(f.width * k), int(f.height * k)), Image.LANCZOS)
        c = Image.new('RGB', cell, (18, 20, 28)); c.paste(im, ((cell[0] - im.width) // 2, (cell[1] - im.height) // 2))
        out.append(c)
    return out

def main():
    vdir, out = sys.argv[1], sys.argv[2]
    specs = sys.argv[3:]
    man = {e['name']: e for e in json.load(open(os.path.join(vdir, 'attack_vfx.json')))['effects']}
    T = max(max(man[s.split('@')[0]]['frames'] * (3 if man[s.split('@')[0]]['loop'] else 1) for s in specs) + 5, 12)
    cols = 4 if len(specs) > 3 else len(specs)
    rows = (len(specs) + cols - 1) // cols
    cells = [cell_frames(vdir, man, s, T) for s in specs]
    frames = []
    for t in range(T):
        img = Image.new('RGB', (400 * cols, 400 * rows), (0, 0, 0))
        for i, c in enumerate(cells):
            img.paste(c[t], ((i % cols) * 400, (i // cols) * 400))
        ImageDraw.Draw(img).text((img.width - 70, img.height - 16), '0.5x', fill=(150, 150, 150))
        frames.append(img)
    pal = [f.quantize(colors=200, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in frames]
    pal[0].save(out, save_all=True, append_images=pal[1:], duration=66, loop=0, disposal=1)
    print(out, T)

if __name__ == '__main__':
    main()

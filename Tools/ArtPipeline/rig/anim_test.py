# 시험 조립 GIF (대기 2회 + 관절 굽히기). 사용: PARTS_DIR=<파츠폴더> python anim_test.py <출력.gif>  (assemble.py 와 같은 폴더에서)
import sys, math
sys.path.insert(0, __import__('os').path.dirname(__import__('os').path.abspath(__file__)))
from assemble import render
from PIL import Image
out = sys.argv[1]
frames = []
def frame(pose):
    cv = render(pose)
    bg = Image.new('RGBA', cv.size, (150, 150, 150, 255)); bg.alpha_composite(cv)
    return bg.convert('RGB').crop((40, 80, 680, 900)).resize((320, 410), Image.LANCZOS)
for i in range(48):  # idle x2
    t = (i % 24) / 24 * 2 * math.pi; s = math.sin(t)
    frames.append(frame(dict(bob=2.5 * s, headBob=1.5 * math.sin(t - 0.6),
        armL=(1.5 * math.sin(t - 0.8), 2 * math.sin(t - 1.2), 0), armR=(-1.5 * math.sin(t - 0.8), -2 * math.sin(t - 1.2), 0),
        scarf=(4 * math.sin(t - 1.0), 5 * math.sin(t - 1.6)), tabF=0.6 * s)))
tests = [lambda u: dict(armL=(80 * u, 20 * u, 0)),
         lambda u: dict(armL=(10 * u, 95 * u, 0)),
         lambda u: dict(legL=(55 * u, -100 * u, 45 * u), legR=(-15 * u, 10 * u, 5 * u)),
         lambda u: dict(legL=(-35 * u, -30 * u, 0), legR=(30 * u, -10 * u, 0), armL=(25 * u, 10 * u, 0), armR=(25 * u, 10 * u, 0))]
for f in tests:
    for i in range(25):
        frames.append(frame(f(math.sin(i / 24 * math.pi))))
frames[0].save(out, save_all=True, append_images=frames[1:], duration=42, loop=0)
print(len(frames))

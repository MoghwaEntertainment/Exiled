"""검 45도 리그 미리보기 렌더러 (Unity 조립과 같은 계산). Python 3 + numpy · Pillow · opencv-python.

  python render.py sheet <rig.json> <Parts폴더> <출력.png> 동작[:프레임수] ...   동작별 프레임 줄 (발 기준선 · 루트 표시)
  python render.py gif   <rig.json> <Parts폴더> <출력.gif> 동작 ...           동작을 이어 붙인 GIF (60fps 원본을 30fps로)

좌표: 노드 x · y = 부모 기준 원화 px (아래가 +), posX · posY 커브 = px (위가 +), rot = Unity Z도(반시계), scaleX · scaleY = 1 에서 바뀐 양.
스프라이트 피벗 = PNG 왼쪽 위 기준 (px, py). 그리기 순서 = order (Unity SortingGroup 안 sortingOrder).
"""
import json, sys, os, math
import numpy as np
import cv2
from PIL import Image, ImageDraw


class Rig:
    def __init__(self, rig_path, parts_dir):
        self.rig = json.load(open(rig_path, encoding='utf-8'))
        self.nodes = self.rig['nodes']
        self.by = {n['name']: n for n in self.nodes}
        self.motions = {m['name']: m for m in self.rig['motions']}
        self.sprites = {}
        for n in self.nodes:
            if n['sprite']:
                im = np.array(Image.open(os.path.join(parts_dir, n['name'] + '.png')).convert('RGBA')).astype(np.float32)
                im[..., :3] *= n.get('tint', 1)
                im[..., :3] *= im[..., 3:4] / 255.0          # premultiplied
                self.sprites[n['name']] = im

    def frames(self, motion):
        m = self.motions[motion]
        return max(len(c['values']) for c in m['curves'])

    def pose_at(self, motion, i):
        m = self.motions[motion]
        p = {}
        for c in m['curves']:
            v = c['values'][min(i, len(c['values']) - 1)]
            p.setdefault(c['node'], {})[c['kind']] = v
        return p

    def world(self, pose):
        W = {'PlayerRig': np.eye(3)}
        for n in self.nodes:
            q = pose.get(n['name'], {})
            lx = n['x'] + q.get('posX', 0.0)
            ly = -n['y'] + q.get('posY', 0.0)
            a = math.radians(q.get('rot', 0.0) + n.get('rot', 0.0))
            sx, sy = 1.0 + q.get('scaleX', 0.0), 1.0 + q.get('scaleY', 0.0)  # Unity 와 같이 1 + 값
            M = np.array([[math.cos(a) * sx, -math.sin(a) * sy, lx],
                          [math.sin(a) * sx, math.cos(a) * sy, ly],
                          [0, 0, 1]])
            W[n['name']] = W[n['parent']] @ M
        return W

    def render(self, pose, size=(760, 560), origin=(300, 500), hide=()):
        Wd = self.world(pose)
        cx, cy = origin
        F = np.array([[1, 0, cx], [0, -1, cy], [0, 0, 1]], dtype=np.float64)
        acc = np.zeros((size[1], size[0], 4), np.float32)
        for n in sorted([n for n in self.nodes if n['sprite'] and n['name'] not in hide], key=lambda n: n['order']):
            spr = self.sprites[n['name']]
            L = np.array([[1, 0, -n['px']], [0, -1, n['py']], [0, 0, 1]], dtype=np.float64)
            A = (F @ Wd[n['name']] @ L)[:2]
            warped = cv2.warpAffine(spr, A, size, flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
            acc = warped + acc * (1 - warped[..., 3:4] / 255.0)
        alpha = acc[..., 3:4]
        rgb = np.where(alpha > 0, acc[..., :3] / np.maximum(alpha, 1e-3) * 255.0, 0)
        return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8))


def visible_weapon(motion):
    if '_Spear' in motion or 'Spear' in motion.split('_')[1:2] or motion.startswith(('Skill_Spear', 'Swap_SpearRush', 'Attack_Spear')):
        return 'Spear'
    if motion.startswith(('Skill_Hammer', 'Swap_HammerCharge', 'Attack_Hammer')):
        return 'Hammer'
    return 'Sword'


def hidden_for(rig, motion):
    w = visible_weapon(motion)
    return tuple(x for x in ('Sword', 'Spear', 'Hammer') if x != w and x in rig.by)


def sheet(rig, out, specs, cell=(1100, 1150), origin=(470, 1060), scale=0.22):
    rows = []
    for spec in specs:
        name, _, count = spec.partition(':')
        total = rig.frames(name)
        count = int(count) if count else min(total, 8)
        idx = [round(k * (total - 1) / max(1, count - 1)) for k in range(count)]
        rows.append((name, idx))
    cols = max(len(i) for _, i in rows)
    W, H = int(cell[0] * scale), int(cell[1] * scale)
    canvas = Image.new('RGBA', (W * cols + 150, H * len(rows)), (214, 220, 226, 255))
    d = ImageDraw.Draw(canvas)
    for r, (name, idx) in enumerate(rows):
        hide = hidden_for(rig, name)
        d.text((4, r * H + 4), name, fill=(0, 0, 0, 255))
        for c, i in enumerate(idx):
            im = rig.render(rig.pose_at(name, i), size=cell, origin=origin, hide=hide)
            im = im.resize((W, H), Image.LANCZOS)
            x0, y0 = 150 + c * W, r * H
            gy = y0 + int(origin[1] * scale)
            d.line([(x0, gy), (x0 + W, gy)], fill=(150, 150, 150, 255))
            d.line([(x0 + int(origin[0] * scale), gy - 4), (x0 + int(origin[0] * scale), gy + 4)], fill=(220, 60, 60, 255))
            canvas.alpha_composite(im, (x0, y0))
            d.text((x0 + 3, y0 + H - 12), str(i), fill=(80, 80, 80, 255))
    canvas.save(out)


def gif(rig, out, names, scale=0.3, size=(1100, 1150), origin=(470, 1060)):
    frames = []
    for name in names:
        hide = hidden_for(rig, name)
        for i in range(0, rig.frames(name), 2):
            im = rig.render(rig.pose_at(name, i), size=size, origin=origin, hide=hide)
            bg = Image.new('RGBA', size, (214, 220, 226, 255))
            d = ImageDraw.Draw(bg)
            d.line([(0, origin[1]), (size[0], origin[1])], fill=(150, 150, 150, 255))
            d.text((8, 8), name, fill=(0, 0, 0, 255))
            bg.alpha_composite(im)
            frames.append(bg.resize((int(size[0] * scale), int(size[1] * scale)), Image.LANCZOS).convert('P', palette=Image.ADAPTIVE, colors=255))
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=33, loop=0, disposal=2)


if __name__ == '__main__':
    cmd, rig_path, parts, out = sys.argv[1:5]
    rig = Rig(rig_path, parts)
    if cmd == 'sheet':
        sheet(rig, out, sys.argv[5:])
    else:
        gif(rig, out, sys.argv[5:])

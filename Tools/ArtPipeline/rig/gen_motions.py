# 리그 동작 전부 → rig_motions.json. 사용: python gen_motions.py <출력폴더>
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import motions, motions_extra
ALL = motions.MOTIONS + motions_extra.build()
if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    json.dump(motions.to_json(ALL), open(f'{out}/rig_motions.json', 'w'))
    print(len(ALL), 'motions:', ', '.join(m['name'] for m in ALL))

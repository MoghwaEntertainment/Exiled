// 검 45도 리그 — 나머지 동작 43개. build.cjs 가 불러 씀 (기존 게임 리그 PlayerRig 의 상태 이름 · 길이와 같음).
// 자세는 사양(spec)으로 적는다. 팔은 2관절 IK:
//   hand: [방향, 거리]  앞손(WeaponSlot) 목표 = 앞 어깨에서 방향(아래 0°, 앞 +, 도) · 거리(팔 길이 비율)
//   w: 무기 각도(오른쪽 0°, 반시계 +). hand · w 는 골반 기준 — spin 이 있으면 몸과 같이 돈다 · grip: 뒷손을 무기 자루 위 (앞손에서 무기 방향으로 px, 뒤는 -) 에 붙임
//   feet: [뒷발, 앞발] 땅에 박힌 발 x (골반이 움직여도 제자리) / near · far: 발목 목표 직접 [x, y(아래 +), 발 각도]
//   spin: 골반 회전 · sx/sy: 발 기준 늘어남 · 눌림 (Squash, 1 = 원래 크기. rig.json 에는 1 을 뺀 값으로 씀)
// 단위 = 원화 px (bodyScale 적용 전), 60fps. 기본 공격은 윗몸 레이어로 재생되므로 다리 값은 쓰이지 않음.
module.exports = function (H) {
  const { pose, at, clamp, idle } = H
  const rad = Math.PI / 180, fps = 60
  const BASE = { Sword: 0, Spear: 15, Hammer: -45 } // 기존 리그는 망치 -75° — 이 캐릭터는 손이 낮아 -45°(쉬는 자세에서 망치 머리가 땅 위)
  const R = (v, d) => { const a = d * rad, c = Math.cos(a), s = Math.sin(a); return [v[0] * c - v[1] * s, v[0] * s + v[1] * c] }
  const add = (...vs) => vs.reduce((a, b) => [a[0] + b[0], a[1] + b[1]])
  const off = n => [at[n].x, -at[n].y]                       // 부모 기준 위치 (위 +)
  const fromDown = v => Math.atan2(v[0], -v[1]) / rad          // 아래 0°, 앞(+x) +
  const dirDown = (deg, len) => [Math.sin(deg * rad) * len, -Math.cos(deg * rad) * len]
  const hyp = v => Math.hypot(v[0], v[1])

  const hipPos = s => [s.x, -at.Hip.y + s.y]
  const shoulder = (s, side) => add(hipPos(s), R(add(off('UpperArm_' + side), side === 'Front' ? s.shiftF : s.shiftB), s.spin - s.lean))
  // 팔꿈치는 아래 · 뒤쪽으로
  const pickElbow = (A, B) => (A[1] + 0.35 * A[0]) - (B[1] + 0.35 * B[0])
  function ik(S, T, L1, L2) {
    const D = [T[0] - S[0], T[1] - S[1]], len = Math.max(hyp(D), 1e-6)
    const d = clamp(len, Math.abs(L1 - L2) + 0.5, L1 + L2 - 0.5)
    const base = Math.atan2(D[1], D[0]), a = Math.acos(clamp((L1 * L1 + d * d - L2 * L2) / (2 * L1 * d), -1, 1))
    const E = [base + a, base - a].map(t => [S[0] + L1 * Math.cos(t), S[1] + L1 * Math.sin(t)]).sort(pickElbow)[0]
    const Tn = [S[0] + D[0] / len * d, S[1] + D[1] / len * d]
    return [fromDown([E[0] - S[0], E[1] - S[1]]), fromDown([Tn[0] - E[0], Tn[1] - E[1]])]
  }
  const L1F = hyp(off('Forearm_Front')), L1B = hyp(off('Forearm_Back'))
  const fistB = add(off('Hand_Back'), [0, -38]), L2B = hyp(fistB), dB = fromDown(fistB)
  const frontEnd = wrist => add(off('Hand_Front'), R(off('WeaponSlot'), wrist))

  // 쉬는 자세 = Idle 첫 프레임 (무기는 손목 각도 그대로 = WeaponSlot -19° 근처)
  const I = idle(0)
  function fkSlot(s, u, v) {
    const V = frontEnd(s.wrist), SF = shoulder(s, 'Front')
    const E = add(SF, dirDown(s.spin + u, L1F))
    return add(E, dirDown(s.spin + v + fromDown(V), hyp(V)))
  }
  const DEF = {
    weapon: 'Sword', x: 0, y: 0, lean: I.lean, head: I.head, spin: 0, sx: 1, sy: 1,
    tail: I.tail, coat: I.coat, flare: I.flare, skirt: 0, lift: 0, wrist: 0,
    shiftF: [0, 0], shiftB: [0, 0], feet: [-78, 88], footN: 0, footF: 0, back: I.back, wristB: -10, grip: null,
  }
  // 쉬는 자세의 앞손 위치를 방향 · 거리로 (IK 가 같은 자리로 돌려놓도록)
  const restHand = (() => {
    const s = { ...DEF }, SF = shoulder(s, 'Front'), P = fkSlot(s, I.arm[0], I.arm[1])
    const V = frontEnd(0), D = [P[0] - SF[0], P[1] - SF[1]]
    return [fromDown(D), hyp(D) / (L1F + hyp(V))]
  })()
  DEF.hand = restHand

  function norm(spec) {
    const s = { ...DEF, w: I.sword + BASE[spec.weapon || 'Sword'], ...spec }
    if (!spec.near) s.near = [s.feet[0] - s.x, -61, s.footN]
    if (!spec.far) s.far = [s.feet[1] - s.x, -81, s.footF]
    return s
  }
  function toParams(s) {
    const V = frontEnd(s.wrist), L2F = hyp(V), SF = shoulder(s, 'Front')
    let arm = s.arm
    if (!arm) {
      const T = add(SF, dirDown(s.hand[0] + s.spin, s.hand[1] * (L1F + L2F)))
      const [b1, b2] = ik(SF, T, L1F, L2F)
      arm = [b1 - s.spin, b2 - s.spin - fromDown(V), s.shiftF[0], s.shiftF[1], s.wrist]
    }
    let back = s.back
    if (s.grip != null) {
      const wd = (s.w + s.spin) * rad, P = fkSlot(s, arm[0], arm[1]), T = add(P, [Math.cos(wd) * s.grip, Math.sin(wd) * s.grip])
      const [c1, c2] = ik(shoulder(s, 'Back'), T, L1B, L2B)
      back = [c1 - s.spin, c2 - s.spin - dB, s.shiftB[0], s.shiftB[1], s.wristB]
    }
    return {
      x: s.x, y: s.y, lean: s.lean, head: s.head, sword: s.w - BASE[s.weapon],
      near: s.near, far: s.far, arm, back, tail: s.tail, coat: s.coat, flare: s.flare, skirt: s.skirt, lift: s.lift,
    }
  }
  function pose2(s, extra) {
    const p = pose(toParams(s))
    if (extra) { p.Hip.rot = s.spin; p.Squash = { scaleX: +(s.sx - 1).toFixed(4), scaleY: +(s.sy - 1).toFixed(4) } } // rig.json 의 scale 은 1 에서 바뀐 양 (Sword45Builder 가 1 + 값)
    return p
  }
  const lerp = (a, b, q) => Array.isArray(a) || Array.isArray(b)
    ? Array.from({ length: Math.max(a?.length || 0, b?.length || 0) }, (_, j) => lerp(a?.[j] ?? b?.[j], b?.[j] ?? a?.[j], q))
    : typeof a === 'number' && typeof b === 'number' ? a * (1 - q) + b * q : (q < 0.5 ? a : b)
  const ease = { smooth: u => u * u * (3 - 2 * u), out: u => 1 - (1 - u) * (1 - u), in: u => u * u, lin: u => u }
  // keys = [[프레임, spec, (이 구간 가속 'smooth'|'out'|'in'|'lin')], ...]
  function seq(name, keys, { loop = false, extra = null } = {}) {
    const ks = keys.map(([f, s, e]) => [f, norm(s), ease[e || 'smooth']])
    const end = ks.at(-1)[0]
    const usesExtra = keys.some(([, s]) => 'spin' in s || 'sx' in s || 'sy' in s) || !!extra
    const at_ = f => {
      const i = ks.findIndex(([k]) => k >= f - 1e-6)
      if (i <= 0) return ks[0][1]
      const [l, a] = ks[i - 1], [r, b, e] = ks[i]
      const q = e(clamp((f - l) / (r - l), 0, 1))
      const out = {}
      for (const k of new Set([...Object.keys(a), ...Object.keys(b)])) out[k] = lerp(a[k], b[k], q)
      return out
    }
    const samples = Array.from({ length: end + 1 }, (_, i) => {
      let s = at_(loop && i === end ? 0 : i)
      if (extra) s = { ...s, ...extra(s, loop && i === end ? 0 : i, end) }
      return pose2(s, usesExtra)
    })
    const curves = []
    for (const node in samples[0]) for (const kind in samples[0][node]) {
      const values = samples.map(p => +p[node][kind].toFixed(4))
      if (values.some(v => !Number.isFinite(v))) throw Error(name + ' ' + node + '/' + kind)
      curves.push({ node, kind, values })
    }
    return { name, fps, loop, curves }
  }
  const S = (weapon, o = {}) => ({ weapon, ...o })
  const twoHand = { Spear: -120, Hammer: -150 }

  // ───────── 공중 · 이동 ─────────
  const air = {
    near: [-40, -150, -20], far: [70, -120, -35], tail: 20, coat: -12, flare: -4, skirt: 8,
  }
  const Jump = seq('Jump', [
    [0, { y: -40, lean: 10, sx: 1.06, sy: 0.9, hand: [30, 0.85], w: -6, tail: -10, coat: -8 }],
    [4, { y: 10, lean: 4, sx: 0.94, sy: 1.08, head: 6, hand: [40, 0.9], near: [-55, -72, -14], far: [80, -96, -24], tail: -30, coat: -18, skirt: 10 }, 'out'],
    [20, { ...air, y: 0, lean: 6, sx: 1, sy: 1, head: 3, hand: [50, 0.85] }],
  ])
  const fallKey = (k) => ({ ...air, y: 0, lean: 8 + 2 * k, head: -2, hand: [55 + 6 * k, 0.85], tail: 34 + 8 * k, coat: -6 + 6 * k, flare: 2 - 6 * k,
    near: [-35, -140 + 10 * k, -25], far: [75, -115 - 8 * k, -40] })
  const Fall = seq('Fall', [[0, fallKey(0)], [12, fallKey(1)], [24, fallKey(0)]], { loop: true })
  const Land = seq('Land', [
    [0, { ...fallKey(0) }],
    [3, { y: -55, lean: 18, head: -6, sx: 1.08, sy: 0.88, hand: [35, 0.8], tail: 30, coat: -20, skirt: 10 }, 'out'],
    [8, { y: -30, lean: 10, sx: 1.02, sy: 0.97, tail: 10, coat: -10 }],
    [16, {}],
  ])
  const DoubleJump = seq('DoubleJump', [
    [0, { ...air, y: 20, lean: 10, hand: [60, 0.8], near: [-20, -190, -40], far: [60, -170, -50], sx: 0.96, sy: 1.05, spin: 0, tail: 30 }],
    [4, { ...air, y: 40, lean: 20, hand: [40, 0.6], near: [10, -230, -60], far: [50, -220, -70], sx: 0.92, sy: 0.92, spin: -60, tail: 50 }, 'in'],
    [16, { ...air, y: 40, lean: 20, hand: [40, 0.6], near: [10, -230, -60], far: [50, -220, -70], sx: 0.92, sy: 0.92, spin: -300, tail: 60 }, 'lin'],
    [22, { ...air, y: 10, lean: 8, hand: [55, 0.85], spin: -360, sx: 1, sy: 1, tail: 30 }, 'out'],
  ])
  const flutter = (s, i) => ({ tail: s.tail + 6 * Math.sin(i / 16 * 2 * Math.PI * 2), flare: s.flare + 5 * Math.sin(i / 16 * 2 * Math.PI * 2 + 1) })
  const grapK = { y: 30, lean: -4, head: 16, sx: 0.96, sy: 1.05, hand: [136, 0.98], w: 48, wrist: -10, back: [-40, -10],
    near: [-70, -130, -30], far: [50, -150, -50], tail: 40, coat: 12, flare: 0, skirt: 10 }
  const Grapple = seq('Grapple', [[0, grapK], [16, grapK]], { loop: true, extra: flutter })
  const Hurt = seq('Hurt', [
    [0, {}],
    [2, { x: -14, y: -10, lean: -22, head: 16, sx: 0.95, sy: 1.04, hand: [-30, 0.8], w: -38, back: [40, 30], tail: 30, coat: 14, skirt: 8 }, 'out'],
    [10, { x: -10, y: -20, lean: -14, head: 10, sx: 0.98, sy: 1.01, hand: [-10, 0.8], w: -30, back: [25, 30], tail: 20, coat: 8 }],
    [22, {}],
  ])
  // 맞고 젖혀짐 → 무릎 꿇고 칼을 앞 바닥에 걸침 → 앞으로 쓰러져 엎드림 (손 · 칼은 몸 기준이라 spin 만큼 더해 바닥과 나란히)
  const kneel = (k) => ({ x: 0, y: -118, lean: 26 + 4 * k, head: -20 - 4 * k, hand: [42, 0.82], w: -16 - 2 * k, back: [-5, 10],
    feet: [-110, 70], footN: 45, footF: 0, tail: 10 - 5 * k, coat: -10, spin: 0 })
  // 엎드림: 다리를 몸 축으로 곧게 뻗고(골반 기준 아래 = 쓰러진 뒤 뒤쪽) 목도리는 등 위로 눕힘
  const DY = -80, leg = 250  // DY = 엎드린 몸이 땅에 닿는 골반 높이 (ground.py 로 맞춤)
  const lying = (k) => ({ x: 30, y: DY - 4 * k, lean: 26, head: -6 - 2 * k, hand: [150 + 2 * k, 0.9], w: 76 + 2 * k, back: [128, 150],
    near: [-30, leg - 293 - (DY - 4 * k), 0], far: [29, leg - 293 - (DY - 4 * k), 0], tail: 70 + 6 * k, flare: -4, coat: -8, skirt: 4,
    spin: -84 - 2 * k })
  const Death = seq('Death', [
    [0, {}],
    [4, { x: -14, y: -10, lean: -22, head: 16, hand: [-30, 0.8], w: -38, back: [40, 30], tail: 30, coat: 14, spin: 0 }, 'out'],
    [20, kneel(0)],
    [32, kneel(1)],
    [40, { x: 14, y: -120, lean: 28, head: -14, hand: [90, 0.85], w: 30, back: [60, 80], near: [-70, -150, 30], far: [50, -160, 20],
      tail: 30, coat: -16, spin: -36 }, 'in'],
    [46, lying(0)],
    [60, lying(1)],
  ])

  // ───────── 교체 스킬 (창 돌진 · 망치 모으기) ─────────
  const rush = (k) => S('Spear', { y: -70 - 6 * k, lean: 34, head: -10, hand: [92, 0.95], w: 2, grip: twoHand.Spear,
    near: [120, -70, -8], far: [-140, -130 - 10 * k, -40], tail: -42 + 6 * k, flare: -10 + 5 * k, coat: -30 + 6 * k, skirt: 4 })
  const SpearRush = seq('Swap_SpearRush', [[0, rush(0)], [6, rush(1)], [12, rush(0)]], { loop: true })
  const hammerUp = (k = 0) => S('Hammer', { y: -24, lean: -6 - k, head: 4, hand: [168, 0.86], w: 150, wrist: -10, grip: twoHand.Hammer, feet: [-96, 110],
    tail: -4, coat: -6, sx: 1.02, sy: 0.97 })
  const tremble = (amp) => (s, i) => ({ w: s.w + amp * Math.sin(i * 1.3), lean: s.lean + amp * 0.5 * Math.sin(i * 1.7 + 0.5) })
  const HammerChargeLoop = seq('Swap_HammerCharge_Loop', [[0, hammerUp()], [16, hammerUp()]], { loop: true, extra: tremble(1.6) })
  const smashHit = (k) => S('Hammer', { x: 20, y: -70 * k, lean: 32 * k, head: -12 * k, hand: [62, 0.95], w: -82, wrist: -10, grip: twoHand.Hammer,
    feet: [-110, 130], sx: 1 + 0.1 * k, sy: 1 - 0.12 * k, tail: -30 * k, coat: -22 * k, skirt: 6 })
  const smash = (name, heavy) => {
    const k = heavy ? 1 : 0.65, t = heavy ? 1 : 0.8
    return seq(name, [
      [0, hammerUp()],
      [Math.round(3 * t), hammerUp(6)],
      [Math.round(8 * t), smashHit(k), 'in'],
      [Math.round(16 * t), { ...smashHit(k), sx: 1 + 0.04 * k, sy: 1 - 0.05 * k }],
      [heavy ? 32 : 24, S('Hammer', { grip: twoHand.Hammer })],
    ])
  }

  // ───────── 기본 공격 (윗몸 레이어) ─────────
  // [프레임, 몸 숙임, 앞손 방향, 앞손 거리, 무기 각도] — 기존 리그 공격 표(30fps)의 프레임 × 2
  const ATT = {
    Sword: {
      Fwd_1: [[2, -3, 130, 0.85, 150], [6, 10, 85, 0.95, 5], [10, 10, 50, 0.9, -40]],
      Fwd_2: [[2, 6, 25, 0.85, -50], [6, 6, 105, 0.95, 45], [10, 2, 140, 0.9, 100]],
      Up: [[2, 0, 40, 0.7, 10], [6, -4, 150, 0.95, 95], [10, -6, 172, 0.92, 150]],
      Down: [[2, 0, 120, 0.85, 120], [6, 22, 50, 0.95, -60], [10, 22, 30, 0.95, -80]],
      Dash: [[2, 18, 60, 0.7, 10], [6, 24, 85, 1, 0], [10, 22, 80, 0.98, -5]],
      Air: [[2, 0, 130, 0.85, 150], [6, 6, 85, 0.95, 0], [10, 6, 50, 0.9, -40]],
      AirUp: [[2, 0, 40, 0.7, 10], [6, -4, 150, 0.95, 95], [10, -6, 172, 0.92, 150]],
      AirDown: [[2, 0, 100, 0.8, 60], [6, 6, 10, 0.95, -90], [10, 6, 2, 0.95, -95]],
    },
    Spear: {
      Fwd_1: [[2, -4, 55, 0.6, 0], [6, 12, 88, 1, 0], [10, 12, 86, 0.98, 0]],
      Fwd_2: [[2, -4, 50, 0.6, 10], [6, 14, 95, 1, 10], [10, 14, 93, 0.98, 10]],
      Up: [[2, 0, 50, 0.6, 60], [6, -4, 158, 1, 85], [10, -4, 156, 0.98, 85]],
      Down: [[2, 0, 70, 0.65, -10], [6, 20, 55, 1, -40], [10, 20, 53, 0.98, -42]],
      Dash: [[2, 16, 60, 0.65, 0], [6, 24, 88, 1, -3], [10, 24, 86, 0.98, -3]],
      Air: [[2, -2, 55, 0.6, 0], [6, 8, 88, 1, 0], [10, 8, 86, 0.98, 0]],
      AirUp: [[2, 0, 50, 0.6, 60], [6, -4, 158, 1, 85], [10, -4, 156, 0.98, 85]],
      AirDown: [[2, 0, 120, 0.7, 60], [6, 4, 8, 0.95, -90], [10, 4, 6, 0.95, -90]],
    },
    Hammer: {
      Fwd_1: [[2, -8, 165, 0.85, 150], [8, 22, 75, 0.95, -45], [12, 22, 60, 0.95, -60]],
      Fwd_2: [[2, -5, -20, 0.8, 175], [8, 15, 85, 0.95, 0], [12, 8, 130, 0.9, 60]],
      Up: [[2, 10, 20, 0.85, -60], [8, -6, 155, 0.95, 100], [12, -8, 172, 0.92, 140]],
      Down: [[2, -8, 165, 0.85, 150], [8, 28, 40, 0.95, -75], [12, 28, 36, 0.95, -80]],
      Dash: [[2, 16, -20, 0.8, 175], [8, 24, 85, 0.95, 0], [12, 20, 130, 0.9, 60]],
      Air: [[2, -6, 165, 0.85, 150], [8, 14, 75, 0.95, -45], [12, 14, 60, 0.95, -60]],
      AirUp: [[2, 10, 20, 0.85, -60], [8, -6, 155, 0.95, 100], [12, -8, 172, 0.92, 140]],
      AirDown: [[2, -6, 150, 0.85, 140], [8, 8, 8, 0.95, -90], [12, 8, 4, 0.95, -92]],
    },
  }
  const attacks = []
  for (const [weapon, table] of Object.entries(ATT)) {
    const end = weapon === 'Hammer' ? 24 : 18, grip = twoHand[weapon] ?? null
    for (const [dir, keys] of Object.entries(table)) {
      const rest = S(weapon, { grip })
      const ks = [[0, rest]]
      keys.forEach(([f, lean, a, r, w], j) => ks.push([f, S(weapon, { lean: I.lean + lean, head: I.head + lean * 0.3, hand: [a, r], w, grip, wrist: -12 }), j === 1 ? 'out' : 'smooth']))
      ks.push([end, rest])
      attacks.push(seq(`Attack_${weapon}_${dir}`, ks))
    }
  }

  // ───────── 창 · 망치 전투 스킬 ─────────
  const sp = (o) => S('Spear', { grip: twoHand.Spear, feet: [-96, 118], ...o })
  const pull = sp({ x: -10, y: -40, lean: 6, head: -2, hand: [55, 0.6], w: 0, tail: -10, coat: -6 })
  const thrust = sp({ x: 6, y: -44, lean: 14, head: -4, hand: [90, 1], w: 0, tail: -16, coat: -10, sx: 1.02, sy: 0.98 })
  const SpearFocus = seq('Skill_SpearFocus', [[0, { ...pull, sx: 1, sy: 1 }], [3, thrust, 'out'], [6, { ...pull, sx: 1, sy: 1 }], [9, thrust, 'out'], [12, { ...pull, sx: 1, sy: 1 }]], { loop: true })
  const drawBack = sp({ x: -24, y: -36, lean: -8, head: 2, hand: [25, 0.7], w: 4, tail: 6, coat: 4 })
  const PierceW = seq('Skill_SpearPierce_Windup', [[0, sp({})], [8, drawBack], [12, drawBack]])
  const longT = sp({ x: 40, y: -80, lean: 26, head: -6, hand: [92, 1], w: 0, feet: [-150, 190], footN: 0, sx: 1.08, sy: 0.94, tail: -40, coat: -26, skirt: 8 })
  const PierceE = seq('Skill_SpearPierce_End', [[0, { ...drawBack, sx: 1, sy: 1 }], [4, longT, 'out'], [14, longT], [24, sp({ sx: 1, sy: 1 })]])
  const hop = sp({ x: -10, y: 26, lean: -6, head: 2, hand: [88, 1], w: 0, near: [-60, -120, -20], far: [110, -90, -10], tail: 20, coat: 12, sx: 0.98, sy: 1.02 })
  const Retreat = seq('Skill_SpearRetreat', [[0, sp({ sx: 1, sy: 1 })], [4, hop, 'out'], [12, hop], [20, sp({ sx: 1, sy: 1 })]])

  const hm = (o) => S('Hammer', { grip: twoHand.Hammer, ...o })
  const crushHigh = hm({ y: -30, lean: -10, head: 6, hand: [172, 0.9], w: 140, wrist: -10, feet: [-100, 116], sx: 1.03, sy: 0.96, tail: 6, coat: -2 })
  const CrushW = seq('Skill_HammerCrush_Windup', [[0, hm({})], [10, crushHigh], [32, crushHigh]], { extra: tremble(1.4) })
  const CrushE = smash('Skill_HammerCrush_End', true)
  const low = hm({ x: 10, y: -56, lean: 14, head: -4, hand: [40, 0.8], w: -28, feet: [-100, 120], tail: -10, coat: -6 })
  const upH = hm({ x: 4, y: 10, lean: -6, head: 8, hand: [162, 0.95], w: 110, feet: [-80, 100], sx: 0.94, sy: 1.07, tail: 20, coat: 8 })
  const Upper = seq('Skill_HammerUpper', [[0, hm({ sx: 1, sy: 1 })], [4, { ...low, sx: 1, sy: 1 }], [10, upH, 'out'], [18, upH], [30, hm({ sx: 1, sy: 1 })]])
  const slamHit = hm({ x: 24, y: -84, lean: 34, head: -12, hand: [50, 0.95], w: -82, feet: [-120, 140], sx: 1.1, sy: 0.88, tail: -32, coat: -24, skirt: 6 })
  const Slam = seq('Skill_HammerSlam', [[0, hm({ sx: 1, sy: 1 })], [4, { ...hammerUp(8), sx: 1, sy: 1 }], [8, slamHit, 'in'], [20, slamHit], [36, hm({ sx: 1, sy: 1 })]])

  return [Jump, Fall, Land, DoubleJump, Grapple, Hurt, Death,
    SpearRush, HammerChargeLoop, smash('Swap_HammerCharge_End', true), smash('Swap_HammerCharge_Weak', false),
    ...attacks, SpearFocus, PierceW, PierceE, Retreat, CrushW, CrushE, Upper, Slam]
}

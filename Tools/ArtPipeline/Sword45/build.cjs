// 45도 검 리그. 저장소 루트에서 Node + sharp로 실행. 좌표는 원화 px, 아래가 +.
const fs=require('node:fs'), sharp=require('sharp')
const out='Assets/Art/Player/Sword45', nodes=[], jobs=[]
const source='ArtSource/Player/Rig/Sword45/original_20261213_parts_sun.png'
const bodyScale=1.16
// 투구 원화(바이저 시트 1210 × 920)는 비율을 그대로 둔다 (2026-12-13 Claude: 예전 210 × 198 칸에 늘려 넣어 가로가 73%로 눌려 있던 것을 고침).
// helmetScale = 높이 198px 기준 배율, helmetWide = 가로만 줄이는 배율 (원본 비율이면 몸통보다 넓어 보임) → 192 × 178px
const helmetCrop={left:15,top:156,width:1210,height:920}, helmetScale=.9, helmetWide=.82
const helmetH=198, helmetW=Math.round(helmetH*helmetCrop.width/helmetCrop.height)
function bone(name,parent,x,y,order=0,rect,tint=1){
 const n={name,parent,x,y,order,sprite:!!rect,tint,px:0,py:0}
 nodes.push(n)
 if(!rect)return
 const [left,top,r,b,a,c,size]=rect, width=r-left,height=b-top
 const scale=name==='Helmet'?helmetScale:name==='ScarfWrap'?1.03:name==='Sword'?1.04:bodyScale
 const sx=name==='ScarfWrap'?1.35:name==='Helmet'?helmetWide:1
 const sy=name==='ScarfWrap'?.72:1
 const w=Math.round(width*size*scale*sx),h=Math.round(height*size*scale*sy)
 n.px=(a-left)*w/width;n.py=(c-top)*h/height
 jobs.push((async()=>{
 // 새 바이저의 두 눈구멍과 옆 경첩을 포함해 전용 캔버스에 맞춘다.
 const src=name==='Helmet'
  ?sharp('ArtSource/Player/Rig/Sword45/original_20261213_visor.png').extract(helmetCrop).resize(width,height)
  :sharp(source).extract({left,top,width,height})
 const {data,info}=await src.ensureAlpha().raw().toBuffer({resolveWithObject:true})
 // 같은 사각형에 걸친 옆 칸은 피벗에 연결된 알파 영역으로 분리한다.
 const seen=new Uint8Array(width*height), stack=[(c-top)*width+a-left]
 while(stack.length){
   const i=stack.pop()
   if(seen[i]||data[4*i+3]<12)continue
   seen[i]=1
   if(i%width)stack.push(i-1)
   if(i%width<width-1)stack.push(i+1)
   if(i>=width)stack.push(i-width)
   if(i<seen.length-width)stack.push(i+width)
 }
 if(seen.reduce((s,v)=>s+v,0)<2000)throw Error('pivot '+name)
 for(let i=0;i<seen.length;i++){
   if(!seen[i])data[i*4+3]=0
   else if(data[i*4+3]>=244)data[i*4+3]=255
   if(seen[i]&&(i%width===0||i%width===width-1||i<width||i>=seen.length-width))throw Error('border '+name+' '+i)
 }
 // 앞쪽 천만 턱 위에 놓는다. 앞주름의 안쪽 곡선을 따라 목 구멍과 뒷단을 제외한다.
 if(name==='ScarfWrap'){
  for(let x=0;x<width;x++){
   const u=(x-97)/54, edge=30+16*Math.sqrt(Math.max(0,1-u*u))
   for(let y=0;y<edge;y++)data[4*(y*width+x)+3]*=Math.max(0,1+y-edge)
  }
 }
 await sharp(data,{raw:info}).resize(w,h,{fit:'fill'}).png().toFile(out+'/Parts/'+name+'.png')
 })())
}
bone('Squash','PlayerRig',0,0)
bone('Hip','Squash',0,-315)
bone('Torso','Hip',0,0,13,[218,292,415,560,316,497,.86])
bone('Neck','Torso',1,-161)
// 피벗(목) = 원화 가로 43.8% · 세로 87.4% (예전 210 × 198 칸의 (92, 173)과 같은 자리)
bone('Helmet','Neck',4,0,18,[0,0,helmetW,helmetH,Math.round(helmetW*92/210),173,1])
bone('ScarfWrap','Neck',9,6,19,[533,144,714,271,624,209,.92])
bone('ScarfTail_Upper','Neck',-49,14,0,[732,61,1043,282,1021,91,1.04])
bone('ScarfTail_Lower','Neck',-44,22,1,[972,90,1243,284,1217,112,.97])
bone('ShoulderCape','Neck',0,11,15,[436,320,761,540,601,363,.76])
for(const front of [true,false]){
 const q=front?'Front':'Back',d=front?1:.78
 bone('UpperArm_'+q,'Torso',front?-55:55,-110,front?14:2,front?[234,555,366,704,313,598,1.12]:[802,554,938,706,851,598,1.06],d)
 bone('Forearm_'+q,'UpperArm_'+q,front?-39:41,front?78:75,front?21:3,front?[433,560,530,705,481,594,1]:[990,560,1120,705,1056,594,.97],d)
 bone('Hand_'+q,'Forearm_'+q,0,front?90:87,front?23:4,front?[592,578,707,703,638,610,.88]:[1170,582,1290,702,1212,614,.86],d)
 bone('Thigh_'+q,'Hip',front?-30:29,22,front?9:5,front?[228,702,358,892,294,750,1.17]:[802,702,937,893,872,750,1.11],d)
 bone('Shin_'+q,'Thigh_'+q,front?-21:-28,front?126:118,front?10:6,front?[411,704,532,888,473,746,1.11]:[988,704,1109,889,1049,746,1.06],d)
 bone('Boot_'+q,'Shin_'+q,-9,front?123:117,front?11:7,front?[565,774,714,881,609,807,.95]:[1140,773,1296,881,1185,806,.90],d)
 bone('Tabard_'+q,'Hip',front?-10:11,-4,front?12:8,front?[778,312,1024,561,899,345,.85]:[1045,311,1313,561,1180,346,.88],front?1:.79)
}
bone('WeaponSlot','Hand_Front',10,40)
bone('Sword','WeaponSlot',0,0,22,[435,875,1007,1024,543,952,.82])
// 창 · 망치: 기존 리그의 임시 그림(손잡이 → 끝이 오른쪽). 칼과의 길이 비율을 유지(새 칼 488px ÷ 기존 칼 426px).
// rot = 무기 기본 각도 (창 15° = 기존 리그와 같음, 망치 -45° = 기존 -75°보다 덜 숙임). 실제 무기 각도 = sword(WeaponSlot) + rot.
// 망치는 손잡이 위쪽(머리 쪽 2/3)을 앞손으로 쥠 — 뒷손은 손잡이 끝 (more.cjs grip -150)
function weapon(name,file,pivot,rot){
 const k=488/426,n={name,parent:'WeaponSlot',x:0,y:0,order:22,sprite:true,tint:1,px:pivot[0]*k,py:pivot[1]*k,rot}
 nodes.push(n)
 jobs.push((async()=>{
  const meta=await sharp(file).metadata(),w=Math.round(meta.width*k),h=Math.round(meta.height*k)
  const {data,info}=await sharp(file).resize(w,h).ensureAlpha().raw().toBuffer({resolveWithObject:true})
  for(let i=3;i<data.length;i+=4)if(data[i]>=244)data[i]=255
  await sharp(data,{raw:info}).png().toFile(out+'/Parts/'+name+'.png')
 })())
}
weapon('Spear','ArtSource/Player/Rig/Sword45/temp_20261210_spear.png',[212,48],15)
weapon('Hammer','ArtSource/Player/Rig/Sword45/temp_20261210_hammer.png',[200,100],-45)
const ready=Promise.all(jobs)

// 480 px/m. 관절은 각자의 원화 축을 빼서 회전. 말단 각도는 화면 기준.
const rad=Math.PI/180, sine=x=>Math.sin(x*rad), cosine=x=>Math.cos(x*rad)
const at=Object.fromEntries(nodes.map(n=>[n.name,n]))
const length=n=>Math.hypot(at[n].x,at[n].y)
const axis=n=>Math.atan2(at[n].x,at[n].y)/rad
const clamp=(v,a,b)=>Math.min(b,Math.max(a,v))
function pose(a){
 const p={}
 function set(n,k,v){(p[n]??={})[k]=v}
 function turn(n,r){set(n,'rot',r)}
 const {x=0,y=0,lean=0,head=0,sword=0,near,far,tail,coat,arm,back}=a
 set('Hip','posX',x);set('Hip','posY',y)
 turn('Torso',-lean);turn('Helmet',head+lean);turn('ScarfWrap',.72*(head+lean))
 turn('ScarfTail_Upper',tail+lean)
 const lift=a.lift||0
 set('ShoulderCape','posY',lift);set('ShoulderCape','posX',-lift*.8);turn('ShoulderCape',-lift*.55)
 turn('ScarfTail_Lower',tail+lean+(a.flare??-12))
 turn('Tabard_Front',coat);turn('Tabard_Back',coat-10+(a.skirt??0))
 for(const side of ['Front','Back']){
  const f=side==='Front',name=t=>t+'_'+side
  const h=name('Thigh'),k=name('Shin'),b=name('Boot')
  const [ax,ay,foot]=f?near:far
  const dx=ax-at[h].x,dy=ay+293+y
  const l=length(k),m=length(b),d=clamp(Math.hypot(dx,dy),Math.abs(l-m)+.1,l+m-.12)
  const dir=Math.atan2(dx,dy)/rad
  const leg=dir+Math.acos(clamp((l*l+d*d-m*m)/(2*l*d),-1,1))/rad-axis(k)
  const calf=dir-Math.acos(clamp((m*m+d*d-l*l)/(2*m*d),-1,1))/rad-axis(b)
  turn(h,leg);turn(k,calf-leg);turn(b,foot-calf)
  const [u,v,shift=0,up=0,wrist=0]=f?arm:back
  const upper=name('UpperArm'),lower=name('Forearm'),hand=name('Hand')
  set(upper,'posX',shift);set(upper,'posY',up)
  turn(upper,u-axis(lower)+lean);turn(lower,v-u+axis(lower));turn(hand,wrist)
  if(f)turn('WeaponSlot',sword-v-wrist)
 }
 return p
}
const wave=t=>Math.sin(t*2*Math.PI),cos=t=>Math.cos(t*2*Math.PI)
function idle(t){
 const w=wave(t)
 return {y:3*w,lean:3+w,head:1-1.6*wave(t-.12),sword:-19+2*wave(t-.13),
 near:[-78,-61,0],far:[88,-81,0],arm:[-19+w,25+2*w],back:[-6-w,36-w],
 coat:-4+1.6*w,tail:1+4*wave(t-.21),flare:-9+3*wave(2*t)}
}
function gait(t,run){
 // 지지점 이동 거리 = 기준 속도 × 주기 × 접지 비율. 반 주기 차로 양발 교대.
 const span=(run?192:216)/bodyScale,stance=run?.32:.5,w=cos(2*t)
 function foot(q,front){
  const ground=front?-61:-79,off=front?-30:29
  if(q<stance)return [off+span*(.5-q/stance),ground,0]
  const u=(q-stance)/(1-stance),v=Math.sin(Math.PI*u),s=u*u*(3-2*u)
  const h=(run?93:44)*v*(1+.24*Math.cos(Math.PI*u))
  return [off+span*(s-.5)-(run?48:33)*wave(u),ground-h, -(run?66:34)*v*(1-u)+12*v*u]
 }
 const a=cos(t-.016)
 return {y:run?-22-18*cos(2*t-.32):-11-10*cos(2*t),
 lean:run?26+3*w:8+2*w,head:run?-9-3*w:-2-2*w,
 near:foot(t,true),far:foot((t+.5)%1,false),
 arm:run?[-24-38*a,46-19*a]:[-13-21*a,28-15*a],back:run?[-16+48*a,65+32*a]:[1+30*a,20+25*a],
 sword:run?9-16*a+3*w:-12-8*a+3*w,tail:(run?-37:-21)+5*wave(2*t-.2),flare:-12+5*w,
 coat:(run?-17:-7)-9*a,skirt:14*a}
}
function dash(t){
 const w=cos(t)
 const drive=wave(t-.08),follow=wave(t-.24)
 return {y:-77+15*w,lean:48-8*w,head:-12+3*w,
 near:[124-31*drive,-61*cosine(6+4*drive)-85*sine(6+4*drive),-6-4*drive],far:[-143+37*follow,-125-26*follow,-39-12*follow],
 arm:[-2-17*w,48+9*drive],back:[-87,-68],sword:5-4*w,
 tail:-39+8*follow,flare:-12+6*drive,coat:-35+8*follow,skirt:3}
}
function wall(t){
 const w=wave(t)
 return {x:-115,y:-2+2*w,lean:25,head:-8+2*w,near:[-70,-82,-29],far:[79,-111-4*w,-52],
 lift:24,arm:[19+2*w,109+2*w,119,-26,-14],back:[-124,-166,-75,-10,-12],
 sword:74+2*w,tail:53+3*wave(2*t),flare:9,coat:-7,skirt:8}
}
const keys=[
 [0,wall(0)],
 [1,{x:-83,y:6,lean:29,head:-7,near:[-114,-82,-35],far:[74,-140,-55],lift:21,arm:[23,108,114,-23,-14],back:[-113,-148,-85,-12,-9],sword:73,tail:42,flare:6,coat:-11,skirt:5}],
 [3,{x:-28,y:12,lean:28,head:-2,near:[-173,-110,-43],far:[76,-152,-49],lift:8,arm:[31,90,89,-14,-11],back:[-87,-98,-87,-15,0],sword:57,tail:11,flare:-6,coat:-18,skirt:1}],
 [6,{x:0,y:6,lean:16,head:2,near:[-169,-146,-55],far:[78,-148,-47],lift:0,arm:[34,60,38,0,-5],back:[-65,-42,-63,-10,0],sword:29,tail:-13,flare:-13,coat:-25,skirt:4}],
 [10,{x:0,y:0,lean:10,head:0,near:[-105,-146,-51],far:[74,-125,-28],arm:[1,34,0,0],back:[-31,0,0,0,0],sword:9,tail:-7,flare:-9,coat:-14,skirt:8}]
]
function release(t){
 const i=keys.findIndex(([f])=>f>=t*10-1e-5)
 if(i===0)return keys[0][1]
 const [l,a]=keys[i-1],[r,b]=keys[i],q=(t*10-l)/(r-l)
 const blend=(v,w)=>Array.isArray(w)?w.map((num,j)=>blend(v?.[j],num)):(v??0)*(1-q)+w*q
 return Object.fromEntries(Object.keys(b).map(k=>[k,blend(a[k],b[k])]))
}
function clip(name,count,fn,loop=true){
 const fps=60, samples=Array.from({length:count+1},(_,i)=>pose(fn(i===count&&loop?0:i/count)))
 const curves=[]
 for(const node in samples[0])for(const kind in samples[0][node]){
  const values=samples.map(p=>+p[node][kind].toFixed(4))
  if(loop&&values.at(-1)!==values[0])throw Error(name)
  curves.push({node,kind,values})
 }
 return {name,fps,loop,curves}
}
const motions=[clip('Idle',144,idle),clip('Walk',36,t=>gait(t,false)),clip('Dash',12,dash),clip('Run',24,t=>gait(t,true)),clip('WallSlide',48,wall),clip('WallJump',20,release,false)]
// 검 전용 자세. 이동과 판정은 게임 코드에 맡기고 리그 안에서만 체중을 이동한다.
// 양발의 목표는 바닥 기준이며 골반이 이동한 만큼 상쇄한다.
function stance(x,y,lean,head,arm,back,sword,tail,coat,rear=-78,lead=88){
 return {x,y,lean,head,arm,back,sword,tail,coat,flare:-12,skirt:5,
  near:[rear-x,-61,0],far:[lead-x,-81,0]}
}
const rest=idle(0)
const readyLow=stance(-18,-32,12,-6,[-30,31], [10,63],-19,-7,-8)
const cut=stance(42,-48,30,-12,[68,94,22,0,-22],[-66,-14],0,-38,-25,-96,153)
const finishLow=stance(36,-53,28,-12,[46,64,12,0,-17],[-52,5],-30,-26,-23,-96,153)
const high=stance(4,-14,7,-6,[60,127,27,0,-12],[-26,14],89,-17,-10,-78,115)
const low=stance(18,-47,25,-14,[33,62,16,0,-22],[-61,-7],-28,-33,-19,-78,121)
const riseCut=stance(29,-31,21,-4,[69,91,27,0,-14],[-42,10],12,-31,-12,-78,127)
const lifted=stance(-4,-12,-9,8,[74,140,35,0,-14],[-21,30],87,9,6,-78,125)
const plunge=stance(31,-61,34,-17,[50,62,30,0,-15],[-71,-29],-29,-44,-30,-87,149)
const guard=stance(-12,-26,5,-4,[18,112,18,0,-20],[9,83],78,-13,-7)
const brace=stance(-32,-44,-9,2,[12,120,23,0,-22],[11,92],97,5,3)
const stagger=stance(-21,-58,32,-24,[-10,42],[-54,4],-19,19,4)
const crouch=stance(-12,-93,33,-25,[-45,34],[-4,89],-9,8,-9)
const jumpTop={x:0,y:0,lean:3,head:15,arm:[92,139,30,0,-21],back:[-53,-22],sword:78,tail:43,coat:-7,near:[-78,-82,-42],far:[98,-158,-34]}
function action(name,frames){
 const end=frames.at(-1)[0]
 return clip(name,end,t=>{
  const f=end*t
  const i=frames.findIndex(([key])=>key>=f-1e-6)
  if(!i)return frames[0][1]
  const [l,a]=frames[i-1],[r,b]=frames[i]
  const u=clamp((f-l)/(r-l),0,1),q=u*u*(3-2*u)
  const mix=(m,n)=>Array.isArray(m)||Array.isArray(n)
   ?Array.from({length:Math.max(m?.length||0,n?.length||0)},(_,j)=>mix(m?.[j],n?.[j]))
   :(m??0)*(1-q)+(n??0)*q
  return Object.fromEntries([...new Set([...Object.keys(a),...Object.keys(b)])].map(k=>[k,mix(a[k],b[k])]))
 },false)
}
// PlayerCombat.Skills의 입력 시점에 바로 시작. 연환참은 9프레임마다 다음 동작으로 이어진다.
motions.push(
 action('Skill_SwordLunge',[[0,readyLow],[3,cut],[6,{...cut,x:57,lean:36,sword:8,tail:-47}],[10,finishLow],[15,{...readyLow,x:8,tail:-22}],[21,rest]]),
 action('Skill_SwordChain_1',[[0,high],[3,riseCut],[6,low],[9,{...low,tail:-12,sword:-32}]]),
 action('Skill_SwordChain_2',[[0,{...low,tail:-12,sword:-32}],[3,{...riseCut,sword:5}],[6,{...high,sword:69}],[9,lifted]]),
 action('Skill_SwordChain_3',[[0,lifted],[2,{...high,arm:[82,138,35,0,-20],sword:91}],[5,cut],[8,plunge],[12,{...plunge,tail:-12,coat:-22}],[19,readyLow],[27,rest]]),
 action('Skill_SwordParry',[[0,{...readyLow,sword:30,arm:[-5,76]}],[3,guard],[7,{...guard,tail:-19,sword:83}],[12,guard]]),
 action('Skill_SwordParry_Counter',[[0,guard],[2,brace],[5,{...cut,sword:12}],[7,finishLow],[11,{...finishLow,sword:-26,tail:-13}],[19,rest]]),
 action('Skill_SwordParry_Fail',[[0,guard],[5,stagger],[10,{...stagger,head:-20,tail:6,lean:28}],[18,rest]]),
 action('Swap_SuperJump_Windup',[[0,rest],[5,{...crouch,tail:-6}],[7,crouch]]),
 action('Swap_SuperJump',[[0,crouch],[3,{...riseCut,head:12,tail:21,sword:49}],[7,jumpTop],[14,{...jumpTop,tail:59,far:[89,-139,-54],sword:84}],[24,{...jumpTop,lean:10,head:8,arm:[43,90,22,0,-19],sword:42,tail:28,near:[-95,-125,-55]}]])
)
// 나머지 동작 43개 (기존 게임 리그와 같은 상태 이름 · 길이): more.cjs
motions.push(...require('./more.cjs')({pose,at,clamp,idle}))
// 골격과 이동 키에 같은 배율을 적용하고 벽면의 월드 좌표는 유지한다.
for(const n of nodes){n.x*=bodyScale;n.y*=bodyScale}
for(const m of motions)for(const c of m.curves){
 if(c.kind==='posX'||c.kind==='posY')c.values=c.values.map(v=>+(v*bodyScale).toFixed(4))
 if(c.node==='Hip'&&c.kind==='posX'&&m.name.startsWith('Wall'))
  c.values=c.values.map((v,i)=>+(v+243*(bodyScale-1)*(m.loop?1:Math.max(0,1-i/6))).toFixed(4))
}
const rig={ppu:480,nodes,motions}
ready.then(()=>{
 fs.mkdirSync('Docs/Sword45/Parts',{recursive:true})
 for(const n of nodes.filter(n=>n.sprite))fs.copyFileSync(out+'/Parts/'+n.name+'.png','Docs/Sword45/Parts/'+n.name+'.png')
 fs.writeFileSync(out+'/rig.json',JSON.stringify(rig))
 fs.writeFileSync('Docs/Sword45/data.js','window.swordRig='+JSON.stringify(rig)+';\n')
})

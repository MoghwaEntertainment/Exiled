// 화면 좌표는 아래가 +, 회전은 Unity와 동일한 반시계 방향.
function sample(rig,motion,t){
 const pose={}
 for(const c of motion.curves){
  const f=Math.min(t*motion.fps,c.values.length-1),i=Math.floor(f),r=f-i
  ;(pose[c.node]??={})[c.kind]=c.values[i]*(1-r)+(c.values[i+1]??c.values[i])*r
 }
 const points={PlayerRig:{x:0,y:0,r:0}}
 for(const n of rig.nodes){
  const a=points[n.parent],v=pose[n.name]||{},x=n.x+(v.posX||0),y=n.y-(v.posY||0),c=Math.cos(a.r),s=Math.sin(a.r)
  points[n.name]={x:a.x+x*c-y*s,y:a.y+x*s+y*c,r:a.r-((v.rot||0)+(n.rot||0))*Math.PI/180}
 }
 const q=pose.Squash||{}
 points.__scale=[1+(q.scaleX??0),1+(q.scaleY??0)]
 return points
}
// 무기는 동작 이름으로 하나만 그림 (게임에서는 PlayerRigAnimator 가 지금 무기만 켬)
const WEAPONS=['Sword','Spear','Hammer']
const weaponOf=m=>/Spear/.test(m.name)?'Spear':/Hammer/.test(m.name)?'Hammer':'Sword'
function draw(c,rig,imgs,motion,time,debug=false){
 const pts=sample(rig,motion,time),weapon=weaponOf(motion)
 // Squash(발 기준) 늘어남 · 눌림
 c.save();c.scale(pts.__scale[0],pts.__scale[1])
 for(const n of rig.nodes.filter(n=>n.sprite&&(!WEAPONS.includes(n.name)||n.name===weapon)).sort((a,b)=>a.order-b.order)){
   const p=pts[n.name];c.save();c.translate(p.x,p.y);c.rotate(p.r)
   if(imgs[n.name])c.drawImage(imgs[n.name],-n.px,-n.py);c.restore()
 }
 c.restore()
 if(debug)for(const n of rig.nodes){
   const a=pts[n.name],b=pts[n.parent]
   c.strokeStyle='#58fbd1';c.lineWidth=3;c.beginPath();c.moveTo(a.x,a.y);c.lineTo(b.x,b.y);c.stroke()
   c.beginPath();c.arc(a.x,a.y,6,0,Math.PI*2);c.fillStyle='#fc6';c.fill()
 }
 return pts
}
if(typeof module!=='undefined')module.exports={draw,sample}
// 검수 무대. 이동·벽 점프 배경은 동작 방향을 읽기 위한 연출이다.
const labels=['대기','걷기','대시','달리기','벽타기','벽 점프','파고베기','연환참 1타','연환참 2타','연환참 3타','흘려베기','성공 · 반격','실패 · 빈틈','슈퍼 점프 준비','슈퍼 점프 상승','연환참 3연격','흘려베기 성공','흘려베기 실패','슈퍼 점프']
const sequences={15:[7,8,9],16:[10,11],17:[10,12],18:[13,14]}
function duration(i){
 const frames=[144,36,12,24,48,20,21,9,9,27,12,19,18,7,24]
 return (sequences[i]||[i]).reduce((sum,j)=>sum+frames[j],0)/60
}
function step(i,time){
 const chain=sequences[i]||[i]
 for(const j of chain){
  if(time<=duration(j)||j===chain.at(-1))return [j,Math.min(time,duration(j))]
  time-=duration(j)
 }
}
function backdrop(c,i,t,plain){
 const wall=i===4||i===5
 const travel=i===6?Math.min(720,t*7200):([0,1440,9600,3000][i]||0)*t
 const line=wall?1000:i===14?Math.min(t*2600,800):0
 c.fillStyle=plain?'#c6cace':'#9aafba'
 c.fillRect(-2000,-1800,4000,3800)
 if(!plain){
  c.fillStyle='#adbfbe'
  c.beginPath();c.arc(0,-377,447,0,Math.PI*2);c.fill()
  c.fillStyle='#ebdabc'
  c.beginPath();c.arc(0,-367,372,0,Math.PI*2);c.fill()
  // 멀리 보이는 아치
  for(let j=-5;j<=5;j++){
   let x=j*535-((travel*.065)%535)
   c.fillStyle='#889faa'
   c.beginPath();c.moveTo(x-280,150);c.lineTo(x-280,-407)
   c.lineTo(x+280,-407);c.lineTo(x+280,150);c.lineTo(x+202,150);c.lineTo(x+202,-74)
   c.quadraticCurveTo(x+202,-219,x,-335);c.quadraticCurveTo(x-202,-219,x-202,-74)
   c.lineTo(x-202,150);c.fill()
   c.fillRect(x-279,-436,558,16)
   c.fillRect(x-279,-36,95,22)
  }
  for(let j=-6;j<=6;j++){
   const x=j*327-((travel*.13)%327),y=-92+Math.sin(j*3)*30
   c.fillStyle='#748d9b';c.beginPath();c.ellipse(x,y+263,258,302,0,0,Math.PI*2);c.fill()
  }
 }
 if(wall){
   const left=-240-(i===5?Math.min(420,t*1450):0)
   c.fillStyle='#2b4151';c.fillRect(left-1900,-1600,1900,3500)
   c.fillStyle='#526978'
   for(let y=-1650-(t*1440%180);y<1500;y+=180)c.fillRect(left-1100,y,1092,167)
   c.fillStyle='#c1d1ce';c.fillRect(left-8,-1400,8,2500)
 }else{
   c.fillStyle='#263e4b';c.fillRect(-2000,line,4000,1250)
   c.fillStyle='#718995'
   for(let x=-2100-travel%300;x<2100;x+=300)c.fillRect(x,line+10,291,21)
   c.fillStyle='#ead5aa';c.fillRect(-2000,line,4000,7)
   c.fillStyle='#10273666';c.beginPath();c.ellipse(0,line+4,180,13,0,0,Math.PI*2);c.fill()
 }
}
function stage(c,rig,imgs,i,t,options={}){
 const action=i
 ;[i,t]=step(i,t)
 const jump=i===5?Math.min(1,t*3):0
 c.save()
 if(options.left)c.scale(-1,1)
 if(action>=6){
  const zoom=action===6?.86:.77
  c.scale(zoom,zoom)
  c.translate(i===6?-218+Math.min(t*970,97):[10,12,13,14,17,18].includes(action)?-48:-147,0)
 }else c.translate(i===2?-90:i===5?-92+76*jump:i===4?-45:0, i===4||i===5?(-10-68*jump):0)
 backdrop(c,i,t,options.plain)
 draw(c,rig,imgs,rig.motions[i],Math.min(duration(i),t),options.debug)
 c.restore()
}
if(typeof module!=='undefined')module.exports={...module.exports,stage,labels,duration,sequences,step}

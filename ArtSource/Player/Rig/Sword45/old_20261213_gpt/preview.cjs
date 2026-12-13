// 리그 6개를 같은 프레임에 렌더링한다. 루트에서 node 실행, sharp 및 @napi-rs/canvas 사용.
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const {stage,labels,duration}=require('../../../Docs/Sword45/render.js')
const sharp=require('sharp'),fs=require('node:fs')
const folder='Assets/Art/Player/Sword45/',rig=JSON.parse(fs.readFileSync(folder+'rig.json')),imgs={}
async function render(){
 for(const n of rig.nodes.filter(n=>n.sprite)){
  const im=await loadImage(folder+'Parts/'+n.name+'.png')
  const tint=createCanvas(im.width,im.height),c=tint.getContext('2d')
  c.filter='brightness('+n.tint+')';c.drawImage(im,0,0);imgs[n.name]=tint
 }
 // 실제 임포트된 파츠를 원본 크기로 한 장에 배치한다.
 const rows=[['Helmet','ScarfWrap','ScarfTail_Upper','ScarfTail_Lower'],
 ['Torso','ShoulderCape','Tabard_Front','Tabard_Back'],
 ...[['UpperArm','Forearm','Hand'],['Thigh','Shin','Boot']].map(group=>['Front','Back'].flatMap(side=>group.map(k=>k+'_'+side))),['Sword']]
 const heights=rows.map(row=>Math.max(...row.map(k=>imgs[k].height))+36)
 const sheet=createCanvas(1280,heights.reduce((a,b)=>a+b,0)),ctx=sheet.getContext('2d')
 let y=0
 for(const [i,row] of rows.entries()){
  const gap=(sheet.width-row.reduce((a,k)=>a+imgs[k].width,0))/(row.length+1)
  let x=gap
  for(const k of row){
   const img=await loadImage(folder+'Parts/'+k+'.png')
   ctx.drawImage(img,Math.round(x),y+Math.floor((heights[i]-img.height)/2))
   x+=img.width+gap
  }
  y+=heights[i]
 }
 fs.writeFileSync('Docs/Sword45/parts.png',sheet.toBuffer('image/png'))
 const w=360,h=320,width=w*3,height=h*2,canvas=createCanvas(width,height),c=canvas.getContext('2d')
 const count=60,frames=Buffer.alloc(width*height*count*4)
 for(let f=0;f<count;f++){
  const time=f/25
  for(let i=0;i<6;i++){
   c.save();c.translate(i%3*w,Math.floor(i/3)*h)
   c.beginPath();c.rect(0,0,w,h);c.clip()
   const t=i===5?Math.max(0,Math.min(1/3,((time+.59)%1.2-.25)*.5)):i===2?time/4%.2:time%duration(i)
   c.save();c.translate(w/2,274);c.scale(.32,.32);stage(c,rig,imgs,i,t);c.restore()
   c.fillStyle='#142a36';c.fillRect(0,285,w,35);c.fillRect(0,0,2,h);c.fillRect(0,0,w,2)
   c.fillStyle='#f4d491';c.font='bold 16px "Malgun Gothic"';c.fillText(labels[i],16,308)
   c.fillStyle='#b5cfda';c.font='14px Consolas';c.textAlign='right';c.fillText(rig.motions[i].name+(i===2?'   x0.25':i===5?'   x0.5':''),w-16,308)
   c.restore()
  }
  if(f===0)fs.writeFileSync('Docs/Sword45/poses.png',canvas.toBuffer('image/png'))
  frames.set(c.getImageData(0,0,width,height).data,f*width*height*4)
 }
 const path='ArtSource/Player/Rig/Sword45/preview_Sword45_20261213.gif'
 await sharp(frames,{raw:{width,height:height*count,pageHeight:height,channels:4}}).gif({delay:40,loop:0,dither:0,effort:4}).toFile(path)
 // 같은 무대에서 검 스킬을 0.5배속으로 비교한다.
 const list=[6,15,18,10,16,17],offsets=[.075,.21,.29,.12,.29,.32]
 for(let f=0;f<count;f++){
  list.forEach((i,j)=>{
   c.save();c.translate(j%3*w,Math.floor(j/3)*h)
   c.beginPath();c.rect(0,0,w,h);c.clip()
   const phase=(f/50+offsets[j])%1.2,d=duration(i)
   const t=Math.min(d,phase%(d<=.36?.6:1.2))
   c.save();c.translate(w/2,274);c.scale(.32,.32);stage(c,rig,imgs,i,t);c.restore()
   c.fillStyle='#142a36';c.fillRect(0,285,w,35);c.fillRect(0,0,2,h);c.fillRect(0,0,w,2)
   c.fillStyle='#f4d491';c.font='bold 16px "Malgun Gothic"';c.fillText(labels[i],16,308)
   c.fillStyle='#b5cfda';c.font='14px Consolas';c.textAlign='right';c.fillText('x0.5',w-16,308)
   c.fillStyle='#e9c483';c.fillRect(2,282,(w-2)*t/d,3)
   c.restore()
  })
  if(!f)fs.writeFileSync('Docs/Sword45/Skills.png',canvas.toBuffer('image/png'))
  frames.set(c.getImageData(0,0,width,height).data,f*width*height*4)
 }
 await sharp(frames,{raw:{width,height:height*count,pageHeight:height,channels:4}}).gif({delay:40,loop:0,dither:0,effort:4}).toFile('Docs/Sword45/Skills.gif')
 fs.copyFileSync(path,'Docs/Sword45/Movement.gif')
 const m=await sharp(path,{animated:true}).metadata()
 console.log(m.width,m.pageHeight,m.pages)
}
render().catch(e=>{console.error(e);process.exitCode=1})

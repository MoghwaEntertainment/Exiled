from pathlib import Path
import sys
from math import *
from PIL import Image, ImageDraw
out=Path(__file__).resolve().parent
sys.dont_write_bytecode=True
sys.path.insert(0,str(out.parents[1]/'Tools/ArtPipeline/rig'))
import rigfk as rig

def frame(t,w):
    a=t*tau
    b=sin(a)
    swing=cos(a)
    bob=-cos(2*a-.72)
    rise=(-27+10*bob) if w else -14+6*b
    lean=-7+1.6*sin(2*a) if w else -2+1.8*b
    angles=dict(Torso=lean,Helmet=-lean+(-5+1.5*sin(2*a-.65) if w else -3+2*sin(a-.65)),
       ScarfTail_Upper=(-34+6*sin(2*a-.9)+3*b if w else -11+7*sin(a-.9)),
       ScarfTail_Lower=(-24+7*sin(2*a-2) if w else -3+6*sin(a-2)),
       ShoulderCape=-.5*lean,Tabard_Front=(-11+16*cos(a-.5) if w else -12+2*b),
       Tabard_Back=(-8-14*cos(a-.5) if w else 6+2*sin(a-.55)))
    for side,d in [('Front',1),('Back',-1)]:
        th,sh,ft=[x+'_'+side for x in ['Thigh','Shin','Boot']]
        u=(t+(0 if d==1 else .5))%1
        h=max(0,-sin(tau*u))
        x=(86-344*u if u<.5 else -86*cos(tau*(u-.5))-27*sin(2*tau*(u-.5))) if w else -d*47
        x+=w*(21 if d==1 else -25)
        y=232+rise-54*h*h*w
        j,k=rig.LOCAL[sh],rig.LOCAL[ft]
        l,m=hypot(*j),hypot(*k)
        dist=min(l+m,hypot(x,y))
        line=atan2(x,y)
        first=line+acos((l*l+dist*dist-m*m)/(2*l*dist))
        last=line-acos((m*m+dist*dist-l*l)/(2*m*dist))
        angles[th]=degrees(first-atan2(*j))
        angles[sh]=degrees(last-atan2(*k))-angles[th]
        angles[ft]=-angles[th]-angles[sh]-w*24*h*h*(1+.55*cos(tau*(u-.5)))
    arm=(-16*swing if w else 2*sin(a-.35))
    angles.update(UpperArm_Front=4+arm-lean,Forearm_Front=20-0.25*arm,Hand_Front=-12,
       UpperArm_Back=-7-1.7*arm-lean,Forearm_Back=11+5*b*w)
    angles['Sword']=-12-angles['Hand_Front']-angles['Forearm_Front']-angles['UpperArm_Front']-lean+(4*sin(a-.2) if w else 2*sin(a-.85))
    pose={n:{'rot':v} for n,v in angles.items()}
    pose['Hip']={'dy':rise}
    im=rig.render(pose,(840,910),hidden=('Spear','Hammer'))
    return im.crop((-49,41,847,937)).resize((448,448),Image.Resampling.LANCZOS)

def review():
    img=Image.new('RGB',(4*285,3*280),'#59616a')
    for i in range(12):
        a=frame(i/(4 if i<4 else 8),int(i>=4)).resize((280,280))
        img.paste(a,(i%4*285,i//4*280),a)
    img.save(out/'check.png')
if __name__=='__main__':review()
def export():
    cycles=[]
    for name,n in [('Idle',64),('Walk',32)]:
        frames=[frame(i/n,int(n==32)) for i in range(n)]
        cycles.append(frames)
        sheet=Image.new('RGBA',(448*8,448*(n//8)))
        for i,f in enumerate(frames):
            x,y,r,b=f.getbbox()
            assert x>0 and y>0 and r<448 and b<448
            sheet.paste(f,(448*(i%8),448*(i//8)))
        sheet.save(out/(name+'.png'))
    preview=[]
    for i,f in enumerate(cycles[0]):
        bg=Image.new('RGB',(896,448),'#252931')
        draw=ImageDraw.Draw(bg)
        draw.line((0,400,896,400),'#56524e')
        for j,im in enumerate((f,cycles[1][i%32])):
            c=200+j*448
            draw.ellipse((c-99,394,c+99,406),'#17181c')
            bg.paste(im,(448*j,0),im)
        preview.append(bg.quantize(256,dither=Image.Dither.NONE))
    preview[0].save(out/'HeroMotion.gif',save_all=True,append_images=preview[1:],loop=0,duration=[30,30,40]*22,optimize=False)
if __name__=='__main__':export()

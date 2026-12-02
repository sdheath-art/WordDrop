"""12-02 chest glow art (Spencer: glow inside the open chest like the Royal Match one; rays must come from INSIDE the chest).
Bakes, aligned 1:1 with Blockers/chest_open*.png (512x512):
  Blockers/chest_open_front[_silver|_red].png (suffix last, as ChestRewardModal.ChestTex wants)  the chest's FRONT (lip + padlock + everything below) - drawn over the light
  UI/Chest/inner_lid.png     orange colour laid on the lid lining (normal blend)
  UI/Chest/inner_sheet.png   white-hot sheet in the mouth + orange spill past the sides (additive: rgb = colour, a = strength)
  UI/Chest/inner_flame_a/b/c.png   three sets of flame tongues to flicker between (additive)
Run from UnityProject:  python3 tools/make_chest_glow_art.py
"""
from PIL import Image, ImageDraw, ImageFilter, ImageChops
import numpy as np, random, shutil, uuid, os, re
S=2; N=512*S; R='Assets/Resources/'
LIP=302   # art row of the front lip's top edge
def front(name):
    ch=Image.open(R+'Blockers/'+name+'.png').convert('RGBA'); a=np.array(ch); keep=np.zeros((512,512)); keep[LIP:,:]=255
    y0,x0,x1=270,185,327; box=a[y0:LIP,x0:x1].astype(int)   # the padlock pokes above the lip: keep its gold
    gold=(box[...,0]>170)&(box[...,1]>105)&(box[...,2]<120)&(box[...,0]-box[...,2]>90)
    gm=Image.fromarray((gold*255).astype('uint8')).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.6)); keep[y0:LIP,x0:x1]=np.array(gm)
    a[...,3]=(a[...,3]*keep/255).astype('uint8'); out=R+'Blockers/'+name.replace('chest_open','chest_open_front')+'.png'; Image.fromarray(a).save(out); meta(R+'Blockers/'+name+'.png',out)
def meta(src,dst):
    if os.path.exists(dst+'.meta'): return
    t=open(src+'.meta').read(); open(dst+'.meta','w').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,t,1))
ch=Image.open(R+'Blockers/chest_open.png').convert('RGBA').resize((N,N),Image.LANCZOS); m=ch.split()[3]
mx,my=N//2,int(N*290/512)
def mask(cx,cy,rx,ry,a,blur):
    L=Image.new('L',(N,N),0); ImageDraw.Draw(L).ellipse((cx-rx,cy-ry,cx+rx,cy+ry),fill=int(255*a)); return L.filter(ImageFilter.GaussianBlur(blur))
def tint(L,col): return Image.merge('RGB',[L.point(lambda v,c=c:v*c//255) for c in col])
BLACK=Image.new('RGB',(N,N),(0,0,0))
def save_add(rgb,path):   # additive: colour normalised to full brightness, strength in alpha
    a=np.array(rgb.resize((512,512),Image.LANCZOS)).astype(float); s=a.max(2); c=np.where(s[...,None]>0,a/np.maximum(s[...,None],1)*255,0)
    Image.fromarray(np.dstack([c,s]).astype('uint8')).save(R+path); meta(R+'UI/Chest/glow_rays.png',R+path)
# lid lining lit orange
lid=ImageChops.lighter(mask(mx,my-40*S,205*S,95*S,1.0,16*S), mask(mx,my-100*S,195*S,80*S,0.9,18*S)); lid=ImageChops.multiply(lid,m)
la=np.array(lid.resize((512,512),Image.LANCZOS)); la[LIP:,:]=0
Image.fromarray(np.dstack([np.full((512,512),236),np.full((512,512),124),np.full((512,512),12),la]).astype('uint8')).save(R+'UI/Chest/inner_lid.png'); meta(R+'UI/Chest/glow_rays.png',R+'UI/Chest/inner_lid.png')
# sheet + spill
sheet=Image.new('L',(N,N),0); ImageDraw.Draw(sheet).polygon([(mx-180*S,my-24*S),(mx+180*S,my-24*S),(mx+196*S,my+14*S),(mx-196*S,my+14*S)],fill=255)
g=tint(sheet.filter(ImageFilter.GaussianBlur(9*S)),(255,214,90))
g=ImageChops.screen(g,tint(sheet.filter(ImageFilter.GaussianBlur(4*S)).point(lambda v:max(0,v-70)*255//185),(255,253,235)))
g=Image.composite(g,BLACK,m); g=ImageChops.screen(g,tint(mask(mx,my-14*S,225*S,44*S,0.38,24*S),(255,140,20)))
save_add(g,'UI/Chest/inner_sheet.png')
# three sets of flame tongues
for k,seed in zip('abc',(5,23,61)):
    random.seed(seed); fl=Image.new('L',(N,N),0); d=ImageDraw.Draw(fl); x=mx-178*S
    while x<mx+178*S:
        w=random.uniform(14,30)*S; h=random.uniform(18,62)*S*(1-0.45*abs(x-mx)/(178*S))
        d.ellipse((x-w/2,my-8*S-h,x+w/2,my+10*S),fill=255); x+=random.uniform(12,24)*S
    outer=fl.filter(ImageFilter.GaussianBlur(7*S)); inner=fl.filter(ImageFilter.GaussianBlur(3*S)).point(lambda v:max(0,v-90)*255//165)
    f=ImageChops.screen(tint(outer,(255,150,10)),tint(inner,(255,226,90))); save_add(Image.composite(f,BLACK,m),'UI/Chest/inner_flame_'+k+'.png')
for n in ('chest_open','chest_open_silver','chest_open_red'): front(n)
print('done')

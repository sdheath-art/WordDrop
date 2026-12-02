"""12-02 (Spencer: "another thing that has been bothering me forever. how dark this gradient goes towards the bottom of the purple
icon"). MEASURED down the centre of UI/Buttons/settings_rimless.png: the purple FACE runs V 0.91 at the top to 0.32 at the bottom
(59 points); the blue booster button beside it (booster_slot_ready) runs 0.92 -> 0.78 (14 points). This remaps only the face's
VALUE into the booster's range (0.91 -> 0.76) and caps its saturation; hue, the gloss band, the outline ring, the dark edge and
the shadow are untouched. Writes the result over settings_rimless.png (original kept as ~/Documents/WordDrop_Art/
settings_button/settings_rimless_before_2026_12_02.png).   python3 Tools/fix_settings_button_face.py [out.png]"""
from PIL import Image
import numpy as np, sys, os, shutil, colorsys
SRC='Assets/Resources/UI/Buttons/settings_rimless.png'
keep=os.path.expanduser('~/Documents/WordDrop_Art/settings_button'); os.makedirs(keep,exist_ok=True)
orig=os.path.join(keep,'settings_rimless_before_2026_12_02.png')
if not os.path.exists(orig): shutil.copy(SRC,orig)
a=np.asarray(Image.open(orig).convert('RGBA')).astype(float)/255
H,W=a.shape[:2]; CX,CY,RF=248.5,253.0,133.0
r,g,b=a[...,0],a[...,1],a[...,2]; mx=a[...,:3].max(2); mn=a[...,:3].min(2); v=mx; s=np.where(mx>0,(mx-mn)/np.maximum(mx,1e-6),0)
LO,HI,NLO,NHI=0.32,0.91,0.76,0.91
v2=np.where(v>=HI,v,NLO+(np.clip(v,LO,HI)-LO)*(NHI-NLO)/(HI-LO))
s2=np.minimum(s,0.86)
yy,xx=np.mgrid[0:H,0:W]; d=np.sqrt((xx-CX)**2+(yy-CY)**2); m=np.clip((RF-d)/3.0,0,1)       # the face only, feathered 3 px
# rebuild rgb from (hue kept, s2, v2): scale each pixel's chroma
out=a.copy()
for i in range(3):
    c=a[...,i]; hue_pos=np.where(mx-mn>1e-6,(mx-c)/np.maximum(mx-mn,1e-6),0)      # 0 at the max channel, 1 at the min
    out[...,i]=v2*(1-s2*hue_pos)*m + c*(1-m)
dst=sys.argv[1] if len(sys.argv)>1 else SRC
Image.fromarray((np.clip(out,0,1)*255).astype('uint8')).save(dst); print('wrote',dst)

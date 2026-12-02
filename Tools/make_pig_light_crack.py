"""12-02 (Spencer: "the first hit on the piggy bank should maybe show a little bit of damage or cracking but not how cracked it
is on the second hit"). Blockers/pig_cracked_light.png = the whole pig with just two short cracks lifted from pig_cracked.png
(the one by the coin slot and the top of the big one). Run from UnityProject:  python3 Tools/make_pig_light_crack.py [out.png]"""
from PIL import Image, ImageFilter
import numpy as np, sys, os, re, uuid
R='Assets/Resources/Blockers/'
a=Image.open(R+'pig.png').convert('RGBA'); b=Image.open(R+'pig_cracked.png').convert('RGBA')
A=np.asarray(a).astype(int); B=np.asarray(b).astype(int)
dark=(A[...,:3].sum(2)-B[...,:3].sum(2))>110                                   # crack ink: clearly darker in the cracked picture
inside=np.asarray(a.split()[3].filter(ImageFilter.MinFilter(41)))>200          # well inside the body (not the outline)
keep=np.zeros_like(dark); keep[215:390,250:350]=True; keep[185:400,700:800]=True   # rows, cols: by the slot; top of the main crack
mask=Image.fromarray(((dark&inside&keep)*255).astype('uint8')).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.6))
light=a.copy(); light.paste(b,(0,0),mask); light.putalpha(a.split()[3])
out=sys.argv[1] if len(sys.argv)>1 else R+'pig_cracked_light.png'; light.save(out)
if out.startswith(R) and not os.path.exists(out+'.meta'):
    open(out+'.meta','w').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,open(R+'pig_cracked.png.meta').read(),1))

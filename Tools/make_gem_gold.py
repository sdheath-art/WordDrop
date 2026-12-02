"""12-02 GOLD GEM v2 (Spencer's "Golden Faceted Gemstone Game Tile": drawn as a TILE - same three-quarter view and its own lip -
after the flat icon needed a fake lip and stretching). Cuts it off its white ground and fits it to the letter tile's content box
(ivory_tile_form@2x.png: canvas 504 x 502, content x 3-492, y 31-498). No stretching beyond the ~1% the box needs, no added lip.
Source kept at ~/Documents/WordDrop_Art/gem_gold/gem_gold_tile_source_v2_2026_12_02.png.  python3 Tools/make_gem_gold.py [source]"""
from PIL import Image, ImageDraw, ImageFilter
import numpy as np, sys, os, re, uuid
src=sys.argv[1] if len(sys.argv)>1 else os.path.expanduser('~/Documents/WordDrop_Art/gem_gold/gem_gold_tile_source_v2_2026_12_02.png')
g=Image.open(src).convert('RGB'); m=g.copy(); W,H=g.size
for c in [(0,0),(W-1,0),(0,H-1),(W-1,H-1)]: ImageDraw.floodfill(m,c,(255,0,255),thresh=30)
a=np.asarray(m); alpha=Image.fromarray((~((a[...,0]==255)&(a[...,1]==0)&(a[...,2]==255))*255).astype('uint8')).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(1.5))
gem=g.convert('RGBA'); gem.putalpha(alpha); gem=gem.crop(gem.getbbox()); print('cut',gem.size,'ratio',round(gem.width/gem.height,3))
X0,Y0,X1,Y1=3,31,493,499
fit=gem.resize((X1-X0,Y1-Y0),Image.LANCZOS)
# 12-02 (Spencer: "its not centering the letters on the gem if you look closely. maybe its counting the bottom of the gems").
# MEASURED IN A GAME FRAME (4 letter tiles): the game draws a letter with its centre at about y 250 of the tile picture - 28 px
# below the middle of the cream face (36-407), i.e. letters sit a little LOW on every tile. The gem's flat face was centred at
# y 235, so its letter sat 15 px low on it. (My first correction used 222, the cream face's middle, and made it worse.) The art
# is re-spaced top to bottom so the gem's face centre lands on 250; the outline (top 31, bottom 499) does not move.
FACE_CY=250
fa=np.asarray(fit).astype(int); c=fa[fit.height//2, fit.width//2,:3]; dcol=np.abs(fa[:,fit.width//2,:3]-c).sum(1); t=b=fit.height//2
while t>0 and dcol[t-1]<40: t-=1
while b<fit.height-1 and dcol[b+1]<40: b+=1
cy=(t+b)//2; want=FACE_CY-Y0; print('face rows',t+Y0,b+Y0,'centre',cy+Y0,'->',FACE_CY)
upper=fit.crop((0,0,fit.width,cy)).resize((fit.width,want),Image.LANCZOS); lower=fit.crop((0,cy,fit.width,fit.height)).resize((fit.width,fit.height-want),Image.LANCZOS)
out=Image.new('RGBA',(504,502),(0,0,0,0)); out.alpha_composite(upper,(X0,Y0)); out.alpha_composite(lower,(X0,Y0+want))
dst='Assets/Resources/Tiles/gem_gold.png'; out.save(dst)
if not os.path.exists(dst+'.meta'):
    open(dst+'.meta','w').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,open('Assets/Resources/Tiles/ivory_tile_form@2x.png.meta').read(),1))
print('wrote',dst)

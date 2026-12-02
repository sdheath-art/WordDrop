"""12-02 (Spencer: the reward / chest rays are "too spiky and stretch out too far from the icons"; he picked mock A).
UI/Chest/glow_rays.png -> UI/Chest/glow_rays_soft.png: every thin spike is smeared ACROSS the angle into a broad soft shaft
(done in polar space) and the tips fade earlier. White picture, strength in alpha (the UI additive shader is SrcAlpha One).
Run from UnityProject:  python3 tools/make_soft_rays.py"""
from PIL import Image, ImageFilter
import numpy as np, os, re, uuid
R='Assets/Resources/UI/Chest/'; DEG, FALL, GAIN = 9, 1.3, 3.2
lin=lambda c: np.where(c<=0.04045,c/12.92,((c+0.055)/1.055)**2.4)
a=np.array(Image.open(R+'glow_rays.png').convert('RGBA')).astype(float)/255; L=lin(a[...,:3].max(2))*a[...,3]
n=L.shape[0]; c=(n-1)/2; T=720; Rn=n//2; th=np.linspace(0,2*np.pi,T,endpoint=False); rr=np.arange(Rn)
xs=(c+np.outer(rr,np.cos(th))).round().astype(int).clip(0,n-1); ys=(c+np.outer(rr,np.sin(th))).round().astype(int).clip(0,n-1); P=L[ys,xs]
k=int(DEG/360*T)|1; ker=np.hanning(k+2)[1:-1]; ker/=ker.sum()
P2=np.stack([np.convolve(np.concatenate([row[-k:],row,row[:k]]),ker,'same')[k:-k] for row in P])*(np.clip(1-rr/Rn,0,1)**FALL)[:,None]
yy,xx=np.mgrid[0:n,0:n]; dx=xx-c; dy=yy-c; d=np.sqrt(dx*dx+dy*dy); t=((np.arctan2(dy,dx)%(2*np.pi))/(2*np.pi)*T).astype(int)%T
out=P2[d.clip(0,Rn-1).astype(int),t]; out[d>=Rn-1]=0
al=Image.fromarray(np.clip(out*GAIN*255,0,255).astype('uint8')).filter(ImageFilter.GaussianBlur(1.2))
Image.merge('RGBA',[Image.new('L',(n,n),255)]*3+[al]).save(R+'glow_rays_soft.png')
if not os.path.exists(R+'glow_rays_soft.png.meta'):
    open(R+'glow_rays_soft.png.meta','w').write(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,open(R+'glow_rays.png.meta').read(),1))
print('done')

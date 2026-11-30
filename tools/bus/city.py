import sys, json; sys.path.insert(0, __import__('os').path.dirname(__file__)); from common import *
import numpy as np
src,dst,specout=sys.argv[1:4]
im=Image.open(src).convert('RGB'); a=np.asarray(im).astype(float)
# the white coachwork goes blue: light, colourless pixels take the blue at their own brightness; the dark and the
# coloured ones (tyres' arches, lamps, the old stripe) stay
lum=a.mean(2); sat=a.max(2)-a.min(2); BLUE=np.array([58,138,214.])
k=np.clip((lum-95)/70,0,1)*np.clip((60-sat)/30,0,1)
out=a*(1-k[...,None])+(BLUE*(lum/235.)[...,None]).clip(0,255)*k[...,None]
im=Image.fromarray(out.astype('uint8'))
sw=swatches(im,6,180,[('black',(12,12,14)),('red',(180,22,24)),('amber',(236,140,24)),('white',(238,238,232)),('glass',(14,20,30)),('steel',(150,154,160)),('blue',(58,138,214)),('navy',(22,58,110))])
txt=label(im,6,108,330,64,'12 PORT CALDER',(255,170,30),(10,10,12),scale=0.62)
im.save(dst,quality=93)
json.dump(sw,open(specout + '.swatches.json','w'))
S=Spec(); C=-0.022; ZR,ZF=-6.02,6.0; B=sw['blue']
for n,sg in (('x+',1),('x-',-1)):
    d=C+sg*1.172
    S.q(n,d,(ZR,ZF),(1.22,1.50),B)
    for a_ in ((ZR,-4.30),(-1.67,3.12),(4.50,ZF)): S.q(n,d,a_,(0.42,1.22),B)
    e=sg*0.003
    S.q(n,d+e,(ZR,ZF),(1.30,1.40),sw['white']); S.q(n,d+e,(ZR,ZF),(1.22,1.30),sw['navy'])
    for a_ in ((ZR,-4.30),(-1.67,3.12),(4.50,ZF)): S.q(n,d+e,a_,(0.42,0.60),sw['black'])
# kerb side: the entry door ahead of the front wheel
D=C-1.176; z0,z1=4.56,5.46
S.q('x-',D,(z0,z1),(0.42,2.66),B); S.frame('x-',D-0.002,(z0,z1),(0.42,2.66),0.04,sw['black'])
mid=(z0+z1)/2; S.q('x-',D-0.002,(mid-0.015,mid+0.015),(0.42,2.66),sw['black'])
for a_ in ((z0+0.09,mid-0.06),(mid+0.06,z1-0.09)): S.q('x-',D-0.002,a_,(0.72,2.50),sw['glass'])
# rear: a plain wall, engine vents, lamps, bumper: no screen, so the back cannot be taken for the front
Z=-6.115; n='z-'
S.q(n,Z,(C-1.14,C+1.14),(0.42,1.55),B); S.q(n,Z+0.06,(C-1.07,C+1.07),(1.55,3.02),B)
S.q(n,Z+0.057,(C-0.72,C+0.72),(1.80,2.50),sw['black'])
for i in range(7): S.q(n,Z+0.054,(C-0.68,C+0.68),(1.85+i*0.09,1.85+i*0.09+0.04),sw['steel'])
for sg in (1,-1):
    S.q(n,Z-0.003,tuple(sorted((C+sg*0.86,C+sg*1.04))),(0.95,1.30),sw['red']); S.q(n,Z-0.003,tuple(sorted((C+sg*0.86,C+sg*1.04))),(1.32,1.48),sw['amber'])
    S.q(n,Z-0.003,tuple(sorted((C+sg*0.62,C+sg*0.82))),(0.95,1.10),sw['white'])
S.q(n,Z-0.003,(C-0.30,C+0.30),(0.98,1.16),sw['white'])
S.q(n,Z-0.005,(C-1.16,C+1.16),(0.36,0.62),sw['black'])
# front: the destination blind over the screen, headlamps, bumper
S.q('z+',5.93,(C-0.86,C+0.86),(2.70,3.02),txt)
F=6.112
for sg in (1,-1):
    S.q('z+',F,tuple(sorted((C+sg*0.62,C+sg*0.98))),(0.74,0.94),sw['white']); S.frame('z+',F+0.003,tuple(sorted((C+sg*0.62,C+sg*0.98))),(0.74,0.94),0.02,sw['black'])
    S.q('z+',F,tuple(sorted((C+sg*1.0,C+sg*1.1))),(0.76,0.92),sw['amber'])
S.q('z+',F+0.004,(C-1.16,C+1.16),(0.36,0.62),sw['black'])
json.dump({'quads':S.quads,'drop':S.drop},open(specout,'w')); print(len(S.quads),'quads')

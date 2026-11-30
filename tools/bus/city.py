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
S=Spec(); C=-0.022; ZR,ZF=-6.02,6.0; B=sw['blue']; K=sw['black']
for n,sg in (('x+',1),('x-',-1)):
    d=C+sg*1.172
    S.q(n,d,(ZR,ZF),(1.22,1.50),B)
    for a_ in ((ZR,-4.30),(-1.67,3.12),(4.50,ZF)): S.q(n,d,a_,(0.42,1.22),B)
    e=sg*0.003
    S.q(n,d+e,(ZR,ZF),(1.30,1.40),sw['white']); S.q(n,d+e,(ZR,ZF),(1.22,1.30),sw['navy'])
    for a_ in ((ZR,-4.30),(-1.67,3.12),(4.50,ZF)): S.q(n,d+sg*0.02,a_,(0.42,0.60),K,t=0.02)
    # the window band's surround: a black sill under it, and over it the roof's edge in two steps (the side leans
    # in), where the model's skin and glass ran on in wedges (phone, build d88c8be)
    S.q(n,d,(ZR,ZF),(1.50,1.62),K)
    S.q(n,C+sg*1.150,(ZR,ZF),(2.60,2.72),K); S.q(n,C+sg*1.150,(ZR,ZF),(2.72,2.86),B); S.q(n,C+sg*1.118,(ZR,ZF),(2.86,3.04),B)
    # what ran over: skin hanging into the band, and loose glass above it
    lo,hi=sorted((C+sg*1.0,C+sg*1.4))
    S.drop.append({'min':[lo,1.68,-5.95],'max':[hi,2.56,5.95],'mats':['paint','trim','lights']})
    S.drop.append({'min':[lo,2.66,-6.2],'max':[hi,3.4,6.2],'mats':['glass']})
# kerb side: the entry door ahead of the front wheel
D=C-1.192; z0,z1=4.56,5.46
S.q('x-',D,(z0,z1),(0.42,2.66),B,t=0.02); S.frame('x-',D-0.012,(z0,z1),(0.42,2.66),0.04,K,depth=0.012)
mid=(z0+z1)/2; S.q('x-',D-0.012,(mid-0.015,mid+0.015),(0.46,2.62),K,t=0.012)
for a_ in ((z0+0.09,mid-0.06),(mid+0.06,z1-0.09)): S.q('x-',D-0.002,a_,(0.72,2.50),sw['glass'])
# rear: a plain wall, engine vents set in a frame, lamp clusters and a bumper bar that stand off it: no screen, so
# the back cannot be taken for the front
Z=-6.115; n='z-'
S.q(n,Z,(C-1.14,C+1.14),(0.42,1.55),B); S.q(n,Z+0.06,(C-1.07,C+1.07),(1.55,3.02),B)
S.q(n,Z+0.055,(C-0.72,C+0.72),(1.80,2.50),K)
S.frame(n,Z+0.03,(C-0.76,C+0.76),(1.76,2.54),0.04,sw['steel'],depth=0.03)
for i in range(7): S.q(n,Z+0.04,(C-0.72,C+0.72),(1.85+i*0.09,1.85+i*0.09+0.045),sw['steel'],t=0.015,side=sw['navy'])
for sg in (1,-1):
    a_=tuple(sorted((C+sg*0.84,C+sg*1.06)))
    S.q(n,Z-0.03,a_,(0.90,1.52),K,t=0.03)
    S.q(n,Z-0.04,(a_[0]+0.025,a_[1]-0.025),(0.93,1.24),sw['red'],t=0.01); S.q(n,Z-0.04,(a_[0]+0.025,a_[1]-0.025),(1.27,1.49),sw['amber'],t=0.01)
    S.lamp(n,Z,C+sg*0.66,1.02,0.07,sw['white'],K)
S.q(n,Z-0.02,(C-0.30,C+0.30),(0.94,1.14),K,t=0.02); S.q(n,Z-0.022,(C-0.27,C+0.27),(0.97,1.11),sw['white'])
S.q(n,Z-0.12,(C-1.18,C+1.18),(0.34,0.62),K,t=0.12,side=sw['navy'])
# front: the destination blind over the screen, round headlamps, a bumper bar
S.q('z+',5.94,(C-0.90,C+0.90),(2.67,3.05),K,t=0.02); S.q('z+',5.942,(C-0.86,C+0.86),(2.70,3.02),txt)
F=6.112
for sg in (1,-1):
    S.lamp('z+',F,C+sg*0.74,0.84,0.10,sw['white'],sw['steel'],t=0.04); S.lamp('z+',F,C+sg*0.96,0.84,0.06,sw['white'],sw['steel'],t=0.04)
    S.lamp('z+',F,C+sg*1.09,0.84,0.04,sw['amber'],K,t=0.03)
S.q('z+',F+0.12,(C-1.18,C+1.18),(0.34,0.62),K,t=0.12,side=sw['navy'])
json.dump({'quads':S.quads,'drop':S.drop},open(specout,'w')); print(len(S.quads),'parts')

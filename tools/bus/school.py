import sys, json; sys.path.insert(0, __import__('os').path.dirname(__file__)); from common import *
src,dst,specout=sys.argv[1:4]
im=Image.open(src).convert('RGB')
sw=swatches(im,266,112,[('black',(14,14,16)),('red',(176,22,24)),('amber',(232,138,24)),('white',(236,236,228)),('glass',(16,22,34)),('steel',(150,154,160))])
YEL=[0.0703,0.8984]
txt=label(im,6,112,250,56,'SCHOOL BUS',(14,14,16),(236,184,62))
im.save(dst,quality=93)
S=Spec(); X=0.998; ZR,ZF=-5.88,3.92
for n,sg in (('x+',1),('x-',-1)):
    d=sg*X
    S.q(n,d,(ZR,ZF),(1.27,2.23),YEL)                       # the side below the windows, flat
    S.q(n,d,(ZR,-2.93),(0.60,1.27),YEL); S.q(n,d,(-1.42,ZF),(0.52,1.27),YEL)   # and down to the skirt, either side of the wheel
    S.q(n,sg*0.986,(ZR,ZF),(2.915,3.07),YEL)               # header over the windows
    S.q(n,d,(ZR,-5.64),(2.2,2.93),YEL)                     # the band's rear end, where the glass ran out in a wedge
    for y in ((1.80,1.89),(1.38,1.47)): S.q(n,sg*(X+0.003),(ZR,ZF),y,sw['black'])     # rub rails
    S.q(n,sg*(X+0.003),(ZR,-2.93),(0.80,0.87),sw['black']); S.q(n,sg*(X+0.003),(-1.42,ZF),(0.80,0.87),sw['black'])
# driver's side: the band's front end
S.q('x+',X,(3.55,ZF),(2.2,2.93),YEL)
# kerb side: the entry door, two leaves, each with an upper and a lower light
D=-(X+0.004); z0,z1=3.02,3.90
S.q('x-',D,(z0,z1),(0.52,2.95),YEL); S.frame('x-',D-0.002,(z0,z1),(0.52,2.95),0.04,sw['black'])
mid=(z0+z1)/2; S.q('x-',D-0.002,(mid-0.015,mid+0.015),(0.52,2.95),sw['black'])
for a in ((z0+0.09,mid-0.06),(mid+0.06,z1-0.09)):
    S.q('x-',D-0.002,a,(1.72,2.80),sw['glass']); S.q('x-',D-0.002,a,(0.78,1.52),sw['glass'])
S.drop.append({'min':[-1.2,1.2,2.6],'max':[-1.0,2.2,3.95],'mats':['paint','trim','marking','lights']})
# rear: a wall of its own with three lights, the emergency door drawn on it, lamps, bumper, lettering
Z=-5.915; n='z-'
S.q(n,Z,(-0.975,0.975),(0.74,3.20),YEL)
for a in ((-0.90,-0.37),(-0.27,0.27),(0.37,0.90)): S.q(n,Z-0.003,a,(2.30,2.98),sw['glass'])
S.q(n,Z-0.004,(-0.99,0.99),(0.48,0.74),sw['black'])
S.frame(n,Z-0.003,(-0.33,0.33),(0.80,3.06),0.025,sw['black'])
S.q(n,Z-0.003,(-0.22,0.22),(1.25,1.85),sw['glass']); S.frame(n,Z-0.004,(-0.24,0.24),(1.23,1.87),0.02,sw['black'])
S.q(n,Z-0.004,(0.22,0.28),(1.98,2.12),sw['black'])
for sg in (1,-1):
    S.q(n,Z-0.003,tuple(sorted((sg*0.64,sg*0.80))),(1.55,1.73),sw['red']); S.q(n,Z-0.003,tuple(sorted((sg*0.46,sg*0.60))),(1.55,1.73),sw['amber'])
    S.q(n,Z-0.003,tuple(sorted((sg*0.64,sg*0.80))),(1.30,1.44),sw['white'])
S.q(n,Z,(-0.58,0.58),(3.20,3.37),YEL)
for sg in (1,-1):
    S.q(n,Z-0.003,tuple(sorted((sg*0.78,sg*0.92))),(3.04,3.17),sw['red']); S.q(n,Z-0.003,tuple(sorted((sg*0.62,sg*0.76))),(3.04,3.17),sw['amber']); S.q(n,Z-0.004,(-0.52,0.52),(3.13,3.34),txt)
# front: lettering over the windscreen, a grille, headlamps, bumper
S.q('z+',4.135,(-0.52,0.52),(3.02,3.22),txt)
# the nose leans back, so the grille stands in two steps
for G,y0,y1 in ((5.895,0.86,1.18),(5.805,1.18,1.46)):
    S.q('z+',G,(-0.46,0.46),(y0,y1),sw['black'])
for i in range(6):
    y=0.90+i*0.09; G=5.895 if y+0.035<=1.18 else 5.805
    S.q('z+',G+0.003,(-0.42,0.42),(y,y+0.035),sw['steel'])
G=5.895
for sg in (1,-1):
    S.q('z+',G,tuple(sorted((sg*0.52,sg*0.78))),(0.92,1.16),sw['white']); S.frame('z+',G+0.003,tuple(sorted((sg*0.52,sg*0.78))),(0.92,1.16),0.02,sw['black'])
    S.q('z+',G,tuple(sorted((sg*0.80,sg*0.90))),(0.95,1.13),sw['amber'])
S.q('z+',5.905,(-0.97,0.97),(0.50,0.74),sw['black'])
json.dump({'quads':S.quads,'drop':S.drop},open(specout,'w')); print(len(S.quads),'quads')

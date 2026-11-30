# The school bus's dressing: python3 school.py <body map in> <body map out> <spec.json>
import sys, json; sys.path.insert(0, __import__('os').path.dirname(__file__)); from common import *
src,dst,specout=sys.argv[1:4]
im=Image.open(src).convert('RGB')
sw=swatches(im,266,112,[('black',(14,14,16)),('red',(176,22,24)),('amber',(232,138,24)),('white',(236,236,228)),('glass',(16,22,34)),('steel',(150,154,160)),('dark',(58,60,64))])
YEL=[0.0703,0.8984]; STOP=[0.400390625,0.099609375,0.517578125,0.216796875]
txt=label(im,6,112,250,56,'SCHOOL BUS',(14,14,16),(236,184,62))
im.save(dst,quality=93)
S=Spec(); X=0.998; ZR,ZF=-5.88,3.92; K=sw['black']
for n,sg in (('x+',1),('x-',-1)):
    d=sg*X
    S.q(n,d,(ZR,ZF),(1.27,2.23),YEL)                       # the side below the windows, flat
    S.q(n,d,(ZR,-2.93),(0.60,1.27),YEL); S.q(n,d,(-1.42,ZF),(0.52,1.27),YEL)   # and down to the skirt, either side of the wheel
    S.q(n,sg*0.986,(ZR,ZF),(2.915,3.07),YEL)               # header over the windows
    S.q(n,d,(ZR,-5.40),(2.2,2.93),YEL)                     # the band's rear end, where the glass ran out in a wedge
    r=sg*(X+0.018)                                         # rub rails: bars that stand off the panel
    for y in ((1.80,1.89),(1.38,1.47)): S.q(n,r,(ZR,ZF),y,K,t=0.018)
    S.q(n,r,(ZR,-2.93),(0.80,0.87),K,t=0.018); S.q(n,r,(-1.42,ZF),(0.80,0.87),K,t=0.018)
def octagon(n,d,z,y,R):
    """The stop arm: a red board on a short stalk, the sign's face on it."""
    S.q(n,S.out(n,d,0.05),(z-R,z+R),(y-R,y+R),STOP,t=0.03,side=sw['red'],disc=8)
# driver's side: a quarter light where the screen turns the corner, then the windows
S.q('x+',X,(3.50,ZF),(2.2,2.93),sw['glass']); S.frame('x+',X+0.012,(3.50,ZF),(2.2,2.93),0.035,K,depth=0.012)
# kerb side, as on a real bus: a narrow quarter light at the corner, the entry door right behind it, then the
# windows. No stop arm here: it swings out on the driver's side only.
S.q('x-',-X,(3.58,ZF),(2.2,2.93),sw['glass']); S.frame('x-',-(X+0.012),(3.58,ZF),(2.2,2.93),0.035,K,depth=0.012)
D=-(X+0.02); z0,z1=2.68,3.54
S.q('x-',D,(z0,z1),(0.52,2.95),YEL,t=0.02); S.frame('x-',D-0.012,(z0,z1),(0.52,2.95),0.04,K,depth=0.012)
mid=(z0+z1)/2; S.q('x-',D-0.012,(mid-0.015,mid+0.015),(0.56,2.91),K,t=0.012)
for a in ((z0+0.09,mid-0.06),(mid+0.06,z1-0.09)):
    S.q('x-',D-0.002,a,(1.72,2.80),sw['glass']); S.q('x-',D-0.002,a,(0.78,1.52),sw['glass'])
S.drop.append({'min':[-1.2,1.2,2.6],'max':[-1.0,2.2,3.95],'mats':['paint','trim','marking','lights']})
# rear: a wall of its own, the lights set in rubber, the emergency door standing off it, round lamps, a bumper bar
Z=-5.915; n='z-'
S.q(n,Z,(-0.975,0.975),(0.74,3.20),YEL)
for a in ((-0.90,-0.37),(-0.27,0.27),(0.37,0.90)):
    S.q(n,Z-0.002,a,(2.30,2.98),sw['glass']); S.frame(n,Z-0.02,(a[0]-0.03,a[1]+0.03),(2.27,3.01),0.035,K,depth=0.02)
S.frame(n,Z-0.015,(-0.33,0.33),(0.80,3.06),0.025,sw['dark'],depth=0.015)
S.q(n,Z-0.002,(-0.22,0.22),(1.25,1.85),sw['glass']); S.frame(n,Z-0.02,(-0.25,0.25),(1.22,1.88),0.035,K,depth=0.02)
S.q(n,Z-0.03,(0.22,0.28),(1.98,2.12),K,t=0.03)
for sg in (1,-1):
    S.lamp(n,Z,sg*0.72,1.64,0.10,sw['red'],K); S.lamp(n,Z,sg*0.48,1.64,0.08,sw['amber'],K); S.lamp(n,Z,sg*0.72,1.36,0.07,sw['white'],K)
    S.lamp(n,Z,sg*0.84,3.10,0.075,sw['red'],K); S.lamp(n,Z,sg*0.66,3.10,0.075,sw['amber'],K)
S.q(n,Z-0.14,(-1.02,1.02),(0.46,0.72),K,t=0.14,side=sw['dark'])
S.q(n,Z,(-0.58,0.58),(3.20,3.37),YEL); S.q(n,Z-0.012,(-0.54,0.54),(3.12,3.35),K,t=0.012); S.q(n,Z-0.014,(-0.52,0.52),(3.135,3.335),txt)
# front: lettering over the screen, a grille set in a frame up the nose, round headlamps, a bumper bar
S.q('z+',4.147,(-0.54,0.54),(3.01,3.23),K,t=0.012); S.q('z+',4.149,(-0.52,0.52),(3.02,3.22),txt)
G=5.905                                                    # a grille box up the nose: the nose leans back behind it, the box's sides close the gap
S.q('z+',G,(-0.44,0.44),(0.98,1.50),K,t=0.14,side=sw['dark'])
S.frame('z+',G+0.03,(-0.48,0.48),(0.94,1.54),0.04,sw['steel'],depth=0.17)
for i in range(6):
    y=1.01+i*0.085; S.q('z+',G+0.02,(-0.44,0.44),(y,y+0.035),sw['steel'],t=0.02,side=sw['dark'])
for sg in (1,-1):
    S.lamp('z+',5.90,sg*0.66,1.08,0.11,sw['white'],sw['steel'],t=0.04); S.lamp('z+',5.90,sg*0.86,1.08,0.05,sw['amber'],K,t=0.03)
S.q('z+',6.04,(-1.02,1.02),(0.46,0.74),K,t=0.16,side=sw['dark'])
json.dump({'quads':S.quads,'drop':S.drop},open(specout,'w')); print(len(S.quads),'parts')

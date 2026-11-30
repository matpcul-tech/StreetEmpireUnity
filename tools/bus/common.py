from PIL import Image, ImageDraw, ImageFont
FONT='/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
def swatches(im, x, y, cols, cell=22):
    """Paint flat colour cells into free map space; returns name -> uv of each cell's centre."""
    W,H=im.size; d=ImageDraw.Draw(im); out={}
    for i,(name,c) in enumerate(cols):
        d.rectangle([x+i*cell, y, x+(i+1)*cell-1, y+cell-1], fill=c); out[name]=[(x+i*cell+cell/2)/W,(y+cell/2)/H]
    return out
def label(im, x, y, w, h, text, fg, bg, pad=4, scale=0.78):
    W,H=im.size; k=4; big=Image.new('RGB',(w*k,h*k),bg); d=ImageDraw.Draw(big); size=int(h*k*scale)
    while True:
        f=ImageFont.truetype(FONT,size); bb=d.textbbox((0,0),text,font=f)
        if bb[2]-bb[0] <= (w-2*pad)*k or size<8: break
        size-=4
    d.text(((w*k-(bb[0]+bb[2]))/2,(h*k-(bb[1]+bb[3]))/2),text,font=f,fill=fg)
    im.paste(big.resize((w,h),Image.LANCZOS),(x,y))
    return [(x+1.5)/W,(y+1.5)/H,(x+w-1.5)/W,(y+h-1.5)/H]
class Spec:
    def __init__(s): s.quads=[]; s.drop=[]
    def q(s,n,d,a,y,c): 
        if a[1]-a[0]<=0 or y[1]-y[0]<=0: return
        e={'n':n,'d':d,'a':list(a),'y':list(y)}; e['rect' if len(c)==4 else 'uv']=list(c); s.quads.append(e)
    def frame(s,n,d,a,y,t,c):
        s.q(n,d,(a[0],a[1]),(y[0],y[0]+t),c); s.q(n,d,(a[0],a[1]),(y[1]-t,y[1]),c); s.q(n,d,(a[0],a[0]+t),y,c); s.q(n,d,(a[1]-t,a[1]),y,c)
    def wall(s,n,d,a,y,holes,c):
        """A wall with rectangular openings (all at one height band)."""
        hy0=min(h[1][0] for h in holes); hy1=max(h[1][1] for h in holes)
        s.q(n,d,a,(y[0],hy0),c); s.q(n,d,a,(hy1,y[1]),c)
        xs=sorted(h[0] for h in holes); cur=a[0]
        for h in xs: s.q(n,d,(cur,h[0]),(hy0,hy1),c); cur=h[1]
        s.q(n,d,(cur,a[1]),(hy0,hy1),c)

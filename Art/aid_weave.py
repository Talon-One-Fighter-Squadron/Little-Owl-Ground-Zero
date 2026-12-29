"""Bake the field dressing pouch's print, badge and trim into one RGBA atlas."""
from pathlib import Path

from PIL import Image
from math import exp, hypot, sin, cos, sqrt

# Desaturated greens shared by the shell, bartacks, and zipper tape.
PALETTE = (
    (32, 37, 31), (46, 50, 40), (55, 60, 48), (72, 74, 57),
    (24, 26, 24), (139, 33, 24), (37, 42, 33), (23, 26, 24),
    (37, 38, 33), (49, 54, 42), (56, 59, 46), (15, 18, 16),
)


def noise(x, y):
    # Match the original unsigned, unchecked 32-bit textile pattern.
    h = (x * 0x51D7348D + y * 0x94D049BB) & 0xFFFFFFFF
    h = ((h ^ (h >> 15)) * 0x7FEB352D) & 0xFFFFFFFF
    return (h ^ (h >> 16)) & 255


def field(x, y, width):
    i, a = divmod(x, width)
    j, b = divmod(y, width)
    a /= width
    b /= width
    return ((1-b)*((1-a)*noise(i,j)+a*noise(i+1,j)) +
            b*((1-a)*noise(i,j+1)+a*noise(i+1,j+1)))/255-.5


def texel(x, y):
    grain = noise(x,y)/255-.5
    shade = 10*grain
    relief = .087*grain
    if x < 400:
        u,v=x-200,y-256
        dx,dy=abs(u),abs(v)
        # Low-contrast broken print. Pattern scale is independent of the
        # textile grain, including across the rolled edge of the pouch.
        a,b=x//3+16,y//3+47
        dye=(.72*field(a,b,17)+.51*field(a,b,8)+.39*field(a,b,4)+
             .26*field(a,b,2)+.175*field(a,b,1))
        ink=0 if dye<-.215 else 1 if dye<-.041 else 2 if dye<.183 else 3
        # A few short puckers at actual attachment points. Avoid periodic
        # waves and large specular ridges on the flat central panel.
        seam=hypot(max(dx-100,0),max(dy-124,0))+min(max(dx-100,dy-124),0)-22
        tape=abs(abs(v-13.5)-78.5)
        patch=hypot(max(dx-33,0),max(abs(v-15)-36,0))
        wrinkle=0
        if dx>68:
            for y0,slant in ((-94,.18),(-44,-.38),(73,.25),(104,-.42)):
                d=130-dx
                c=(v-y0+slant*d+(u>0)*8)/(2.4+.039*abs(d))
                wrinkle+=exp(-((d-9)/31)**2)*(exp(-c*c)-.55*exp(-((c-1.5)**2)))
        yarn=((x&1)-.5)*((y&1)-.5)
        nap=field(x,y,11)+.56*field(x+61,y,5)
        relief+=.23*yarn+.56*wrinkle+.12*nap-.24*exp(-(seam/1.6)**2)
        shade+=9*yarn+7*nap+6*wrinkle
        shade-=18*exp(-((tape-15)/6)**2) + 19*exp(-((patch-10.5)/6)**2)
        shade-=min(14,max(0,seam)*.53)+9*exp(-(seam/2.7)**2)
        if abs(abs(seam)-1.9)<.78 and (y if dx-100>dy-124 else x)%6<4:
            shade+=21
            relief+=.27
    elif y<128:
        dx,dy=abs(x-456),abs(y-64)
        d=hypot(max(dx-33,0),max(dy-36,0))+min(max(dx-33,dy-36),0)
        ink=5 if dx<=29 and dy<=32 and min(dx,dy)<=9 else 4
        # Embroidered crimson on a dark bound patch.
        thread=(x+int(y*.38))%3==0
        if ink==5:
            relief+=.10*thread+.25
            shade+=8*thread-4
        else:
            shade+=grain*9
        if d>=6:
            ink=7
            shade+=8 if (x+y)%3==0 else -3
            relief+=.34*exp(-((d-9)/3)**2)
        if 2<d<4 and (x if dy>dx else y)%6<4:
            shade+=20
    else:
        swatch=y//64
        ink=swatch+4
        if swatch==3:
            ink=8 if (x+(4 if y&32 else 0))&7<5 else 11
        if swatch in (2,5):
            j=(y&63)-32
            ridge=abs(j)
            rib=((x+(y//3)%2)%2-.5)
            shade+=rib*5+3*field(x,y,8)-max(ridge-13,0)*1.8
            relief+=rib*.075-.16*exp(-((ridge-16)/1.4)**2)
            if ridge in (16,17) and x%4<3:
                shade+=17
                relief+=.18
            if swatch==5 and abs(abs(x-456)-18)<=1:
                shade-=10 if j%3==0 else 4
    r,g,b=PALETTE[ink]
    return tuple(max(0,min(255,round(c+shade))) for c in (r,g,b))+(255,),relief


def bake_aid():
    out = Path(__file__).resolve().parents[1] / "Baked" / "AidWeave.png"
    out.parent.mkdir(parents=True, exist_ok=True)
    # UV row zero is at the bottom. PNG rows begin at the top.
    atlas = Image.new("RGBA", (512, 512))
    data, height = zip(*(texel(x,y) for y in reversed(range(512)) for x in range(512)))
    atlas.putdata(data)
    # Tangent normals, sampled only for the closest IFAK. PNG Y points down.
    def surface(i):
        a = height[max(i-1,0)]-height[min(i+1,len(height)-1)]
        b = height[min(i+512,len(height)-1)]-height[max(i-512,0)]
        scale = 127/sqrt(a*a+b*b+4)
        return (128+round(a*scale/4)*4,128+round(b*scale/4)*4, min(255,128+round(2*scale/4)*4),255)
    bump = Image.new("RGBA", atlas.size)
    bump.putdata([surface(i) for i in range(len(height))])
    bump.save(out.with_name("AidRelief.png"),optimize=True)
    atlas.save(out, optimize=True)


if __name__ == "__main__":
    bake_aid()

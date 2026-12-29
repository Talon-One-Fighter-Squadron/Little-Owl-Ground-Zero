"""Three UV islands for the carried Tern, fitted inside its old 512 x 128 panel.
Arguments to project() are local metres. Highlights and recesses are baked once.
"""
import numpy as np
from PIL import Image,ImageDraw
from scipy.ndimage import gaussian_filter

# UV origin is bottom left, paint coordinates are top left.
def project(island,y,z):
    if island==0:return 13.5+(282-z*1000)*1.5,12.5+(140-y*1000)*1.45
    if island==1:return 14+(152-z*1000)*1.17,77+(99-y*1000)*.56
    return 268+(-41-z*1000)*1.25,76+(141-y*1000)*.55

def uv(island,y,z):
    x,t=project(island,y,z)
    return ((x-12)/487,(117-t)/106)

def receiver_finish(grit):
    # Resample the small pressed features once, instead of layering
    # coplanar plates and individual screw heads on hundreds of rifles.
    q=4
    img=Image.new("RGB",(512*q,128*q),(152,126,90))
    ink=ImageDraw.Draw(img)
    def bevel(box,r,shade):
        x,y,u,v=[round(k*q) for k in box]
        ink.rounded_rectangle((x,y+4,u,v+5),r*q,fill=(201,174,129))
        ink.rounded_rectangle((x-2,y-3,u+2,v+1),r*q,fill=(88,68,46))
        ink.rounded_rectangle((x+2,y,u-2,v-1),r*q,fill=shade)
    def line(coords,c,width=1):
        ink.line(tuple(round(z*q) for z in coords),fill=c,width=max(1,round(width*q)))
    def pin(x,y,r,bright=False):
        for shift,s,colour in ((.72,1.28,(202,177,132)),(0,1.18,(72,56,40)),(0,.94,(107,107,94) if bright else (68,67,61)),(-.15,.61,(30,32,32))):
            ry=r*.48 if y>73 else r
            ink.ellipse(tuple(round(k*q) for k in (x-r*s,y+shift-ry*s,x+r*s,y+shift+ry*s)),fill=colour)
        line((x-r*.56,y+.3,x+.4*r,y+r*.51),(106,107,96),.53)
    deep=(29,29,27)
    # The same profile on both sides with a continuous dark track under
    # the sliding handle, three vents, and two thin extrusion lines.
    for y,c in ((16,(192,162,116)),(18,(133,107,75)),(46,(188,160,117)),(47,(99,78,52)),(49,(169,139,99)),(65,(103,84,59))):
        line((9,y,502,y),c,1.1)
    def slot(z0,z1,h):
        left,mid=project(0,.124,z1)
        right=project(0,.124,z0)[0]
        bevel((left,mid-h,right,mid+h),h,deep)
        line((left+h,mid-h+1,right-h,mid-h+1),(16,17,17),1.7)
        line((left+h,mid+h-1.8,right-h,mid+h-1.8),(81,81,72),1.2)
        if h>6:
            line((left+h,mid+.7,right-h,mid+.7),(53,56,57),4.6)
            line((left+h,mid-.6,right-h,mid-.6),(98,101,101),.83)
    slot(.038,.180,7.5)
    for z in (.2035,.2285,.2535):slot(z-.009,z+.009,5)
    # Fasteners below the track. Real ejection port on the right cuts
    # through this panel, so the same island can serve both elevations.
    for z in (-.032,-.021,.032,.184,.195):
        pin(*project(0,.110,z),3)
    for z in (-.033,.273):pin(*project(0,.126,z),3.35)
    bevel((203,51,268,63),4,(168,138,94))
    for x in (212,234,256):pin(x,56.9,3.6,True)
    # Moulded lower and extension have a separate texture grain.
    ink.rectangle((0,73*q,253*q,128*q),fill=(135,108,73))
    ink.rectangle((254*q,73*q,512*q,128*q),fill=(141,115,79))
    line((6,78,251,78),(110,84,57),2)
    line((6,79,251,79),(163,132,92),1)
    line((41,83,114,83),(165,136,92),1.1)
    line((46,111,116,116),(92,69,48),2)
    line((46,110,116,115),(187,149,99),1.45)
    bevel((86,82,108,93),3,(127,102,71))
    pin(97,87.5,4.2)
    pin(205,85,2.75)
    pin(224,85,2.65)
    for n,c in enumerate(((129,44,28),(212,188,143),(210,184,137))):
        for j in range(1+(n==2)*2):
            x=169+9*n+2*j
            line((x,81,x,83.4),c,1.28)
    # Cheekpiece seam, latch release and adjustment notches.
    line((271,99,475,90),(92,68,46),1.9)
    line((271,100,475,91),(188,156,111),1.15)
    bevel((333,104,408,111),2,(71,60,46))
    for j in range(8):
        line((338+9*j,105,338+9*j,110),(144,118,81),4)
    line((264,96,309,99),(186,149,105),1.0)
    pin(419,104,2.85)
    raw=np.asarray(img.resize((512,128),Image.Resampling.LANCZOS)).astype(float)
    y,x=np.indices(grit.shape)
    grain=grit*1.9+gaussian_filter(grit,(.55,8))*8+gaussian_filter(grit,(5,13))*21
    raw+=grain[...,None]
    # Darken the junctions under the top rail and around the folding hinge.
    contact=1-.21*np.exp(-((y-11)/3.)**2)-.23*np.exp(-((x-496)/9.)**2)*(y<70)
    contact-=.20*np.exp(-((y-76)/4.)**2)*(x<250)
    raw*=contact[...,None]
    return Image.fromarray(np.uint8(np.clip(raw,0,255)))

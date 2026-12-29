"""Procedural finish cards for the fictional infantry kit.
The shared atlas is 1024 wide. The lower half keeps the cloth and metal
swatches. The upper half adds sixteen padded 512 by 128 unwrap panels.
No photo or game texture input. Dimensions below are texels.
"""
from pathlib import Path
import math
import numpy as np
from scipy.ndimage import gaussian_filter as blur
from PIL import Image,ImageDraw,ImageFont
def paint(base,metal):
    rng=np.random.default_rng(9518)
    al=np.zeros((2048,1024,3),np.uint8)
    sm=np.zeros((2048,1024,4),np.uint8)
    al[1024:]=base
    sm[1024:]=metal
    def face(t):
        return np.array([(t>>16)&255,(t>>8)&255,t&255],float)
    def font(h):
        files=[Path('C:/Windows/Fonts')/p for p in ['bahnschrift.ttf','arialbd.ttf']]
        for path in files:
            if path.exists():return ImageFont.truetype(str(path),h)
        return ImageFont.load_default(size=h)
    names=['TERN-6','HR   3','CV   6','KS   4','PG   2','CR   8']
    colors=[0x444940,0x34393b,0x535343,0x43483e,0x34393a,0x464c47]
    for slot in range(16):
        # One triplanar projection is insufficient for the broad forged flats.
        # Give each one a unique milled area, fasteners and witness marks.
        m=.39;s=.36
        n=slot%6
        c=colors[n] if slot<6 else 0x343839 if slot<9 else 0x262a2a
        if slot==10:c=0x596053
        if slot==11:c=0x606054
        if slot==12:c=0x494f45;m=.012;s=.17
        if slot==13:c=0x393d38;m=.014;s=.23
        if slot==14:c=0x273338;m=.7;s=.96
        if slot==15:c=0x353839
        # The two old scout panels are reserved for the Tern. A second
        # plain swatch lets the small bevels share the same satin finish.
        if slot in (0,7):c=0x967d59;m=.26;s=.31
        # The Heron's two retired panels now wrap its receiver and finish
        # swatches. Keep their UV footprint so the full kit still batches.
        if slot==1:c=0x836348;m=.22;s=.28
        if slot==6:c=0x8b7054;m=.24;s=.31
        grid_y,grid_x=y,x=np.indices((128,512))
        grit=rng.normal(size=(128,512))
        noise=grit*2.8+blur(grit,(2,22))*22+blur(grit,(9,15))*76
        if slot in (12,13):
            noise+=np.sin(y*2.76+x*.25)*np.cos(y*.05-x*2.4)*6
        tone=np.clip((.9+.13*y/96-.09*np.cos(x*.012)),.85,1.11)
        if slot==14:
            tone=.38+.42*np.cos(x*.012-y*.02)+.69*np.exp(-((x-263)/143)**2)
            noise*=.1
        pix=face(c)*tone[...,None]+noise[...,None]
        panel=Image.fromarray(np.uint8(np.clip(pix,0,255)))
        d=ImageDraw.Draw(panel,mode='RGBA')
        def inset(b,r=2,well=False):
            hi=(171,179,168,141);dk=(6,11,11,195)
            d.rounded_rectangle((b[0],b[1]+2,b[2],b[3]+2),r,outline=hi,width=2)
            d.rounded_rectangle(b,r,outline=dk,width=2,fill=(5,10,11,199 if well else 32))
        def pin(x,y,r=6):
            d.ellipse((x-r-1,y-r,x+r+1,y+r+2),fill=(155,164,166,160))
            d.ellipse((x-r-1,y-r-1,x+r+1,y+r),fill=(17,21,24,255))
            d.ellipse((x-r+1,y-r+1,x+r-1,y+r-1),fill=(92,99,99,205))
            d.line((x-2,y+2,x+2,y-2),fill=(18,23,24,233),width=2)
        def label(x,y,text,h,alpha=177):d.text((x,y),text,font=font(h),fill=(200,199,184,alpha))
        if slot==0:
            from tern_panels import receiver_finish
            panel=receiver_finish(grit)
            d=ImageDraw.Draw(panel,mode='RGBA')
        elif slot==7:
            tint=np.array(panel).astype(float)
            tint[:,208:417]=face(0x826847)+noise[:,208:417,None]*.7
            tint[:,417:]=face(0x303033)+grit[:,417:,None]*3
            tint[46:111,431:493]+=grit[46:111,431:493,None]*5
            panel=Image.fromarray(np.uint8(np.clip(tint,0,255)))
            d=ImageDraw.Draw(panel,mode='RGBA')
            d.rounded_rectangle((431,47,492,112),radius=11,outline=(111,111,110,148))
            d.rounded_rectangle((431,46,492,111),radius=11,outline=(9,9,10,214),width=2)
            for j in range(52,109,4):
                for x in (423,494):
                    d.line((x,j,x+6,j),fill=(17,17,18,180))
                    d.line((x,j+1,x+6,j+1),fill=(105,105,104,140))
        elif slot==1:
            # Plain recessed receiver flats. A soft rolled highlight follows
            # the length of the bronze shell, with subtle directional grain.
            edge=np.exp(-((grid_y-19)/7)**2)*10-np.exp(-((grid_y-106)/9)**2)*12
            grain=noise*.64+blur(grit,(.38,18))*6+edge
            panel=Image.fromarray(np.uint8(np.clip(face(c)+grain[...,None],0,255)))
            d=ImageDraw.Draw(panel,mode='RGBA')
        elif slot==6:
            # Roughened anodised alloy, dark oxide and moulded composite.
            swatches=np.asarray(panel).astype(float).copy()
            swatches[:,:230]=face(c)+noise[:,:230,None]*.8
            swatches[:,230:368]=face(0x474749)+noise[:,230:368,None]*.57
            swatches[:,368:]=face(0x343436)+grit[:,368:,None]*3
            panel=Image.fromarray(np.uint8(np.clip(swatches,0,255)))
            d=ImageDraw.Draw(panel,mode='RGBA')
        elif slot<6:
            inset((59,31,196,93),7)
            label(74,41,names[n],18)
            label(73,66,'NS   04   /   '+str(5081+n*137),11,133)
            for X in [31,480]:
                for Y in (35,87):pin(X,Y)
            inset((232,31,423,62),7,True)
            d.rectangle((241,36,412,54),fill=(47,52,55,255))
            d.line((244,38,396,38),fill=(173,179,185,157),width=2)
            for j in range(3+n%4):
                x=258+9*j;d.line((x,40,x-4,53),fill=(16,19,22,190),width=2)
            for j in range(3):
                x=239+23*j
                d.ellipse((x,82,x+7,89),fill=(183,69,45,201) if not j else (200,199,184,135))
            label(364,74,'L  '+str(n+8),13,132)
        elif slot in (8,10,11):
            count=[6,8,4,6,7,5][slot-6]
            inset((23,22,487,100),13)
            for j in range(count):
                x=41+j*(433//count);w=(433//count)-16
                if slot==8:
                    for y in [31,68]:inset((x,y,x+w,y+25),9,True)
                elif slot==7:
                    inset((x,32,x+w,91),10,True)
                else:
                    inset((x,42,x+w,79),10,True)
                    d.line((x+6,34,x+w-6,34),fill=(130,137,138,133),width=2)
                    d.line((x+6,88,x+w-6,88),fill=(10,15,15,198),width=2)
        elif slot==9:
            for j in range(26):
                xx=17+j*19
                d.line((xx+4,21,xx-2,108),fill=(7,11,15,168),width=5)
                d.line((xx+8,21,xx+2,108),fill=(122,129,129,96),width=3)
        elif slot in (12,13):
            for yy in (18,105):
                for j in range(16,495,10):d.line((j,yy,j+6,yy),fill=(157,147,113,164),width=2)
            if slot==12:
                label(51,32,'04   /   075',30,159)
                label(53,70,'LOT    C  481-02',15,124)
            else:
                for xx in (28,113,381,461):inset((xx,30,xx+16,91),5)
        elif slot==14:
            d.polygon([(48,0),(102,0),(471,104),(499,124),(440,129)],fill=(143,211,217,41))
        else:
            for yy in (31,98):
                pin(41,yy);pin(471,yy)
            inset((101,27,420,100),8)
            label(135,39,'M  2    /    FEED',22,149)
            label(137,69,'TURN       1    2    3',13,124)
        if slot!=14:
            for i in range(117):
                xx,yy=rng.uniform([11,15],[499,113])
                length=rng.exponential(3.5)
                d.line((xx,yy,xx+length,yy+rng.normal()*1.7),fill=(204,199,189,int(rng.uniform(6,54))),width=1)
        # Smooth edge abrasion tied to the actual contour. Darken recesses and
        # expand the padding so distant views do not pull color from a neighbor.
        dist=np.minimum.reduce([grid_x-12,499-grid_x,grid_y-11,116-grid_y])
        wear=np.clip((4-dist)*.23+grit*.265,0,1)
        if slot>=12:wear*=.12
        rough=np.array(panel).astype(float)
        occlusion=np.clip((rough.mean(2)-10)/24,.14,1)
        painted=rough*(1-wear[...,None]*.43)+np.array([74,77,74])*wear[...,None]
        mask=np.zeros((128,512,4))
        mask[:,:,0:3]=(np.minimum(1,(m+.32*wear)*occlusion)*255)[:,:,None]
        mask[:,:,3]=np.maximum(0,(s+.145*wear+.005*noise)*occlusion*255)
        if slot==0:
            # Satin upper, less reflective polymer below.
            mask[73:,:,:3]=8
            mask[73:,:,3]=np.clip(53+grit[73:]*4,0,255)
        if slot==6:
            mask[:,232:365,:3]=164
            mask[:,232:365,3]=np.clip(108+noise[:,232:365]*1.4,0,255)
            mask[:,368:,:3]=3
            mask[:,368:,3]=np.clip(50+grit[:,368:]*6,0,255)
        row,col=(7-slot//2)*128,(slot%2)*512
        for dst,src in ((al,painted),(sm,mask)):
            pad=np.pad(src[11:-11,12:-12],((11,11),(12,12),(0,0)),mode='edge')
            dst[row:row+128,col:col+512]=np.clip(pad,0,255)
    # Tile 9 was vacant (the folding sight uses the gun atlas directly).
    # The same four leather swatches and padding as the existing Owl gloves.
    # Flip rows for Unity's bottom-up UVs on the loaded texture.
    tint=(0x34342e,0x252624,0x383a37,0x40413b)
    seed=19217
    for y in range(64):
        for x in range(256):
            k=x//64
            seed=(seed*1664525+1013904223)&0xffffffff
            delta=(seed>>28)-8
            if k==2: delta+=((x+y*2)&3)*7-10
            al[479-y,640+x]=face(tint[k])+delta
    al[384:512,512:1024]=np.pad(al[416:480,640:896],((32,32),(128,128),(0,0)),mode='edge')
    sm[384:512,512:1024]=(0,0,0,56)
    return al,sm

"""Kestrel automatic rifle, shouldered on the existing automatic rig."""
from section_arms import *
from shapes import Z
from forge import spin
OXIDE=36
SHELL=37

def stock(g,eye):
    # Open heel with sloping lower web, telescoping tube and rubber pad.
    if not g.hi:
        cast(g,SHELL,[(-219,61,126,38,5),(-94,76,129,38,6)])
        pad(g,RUB,(0,61,-222),(40,137,15))
        plate(g,SHELL,[(-219,-4),(-199,1),(-105,83),(-132,83)],29)
        pad(g,BLACK,(0,104,-69),(33,34,66))
        return
    spin(g,[(-.134,.016,BLACK),(-.066,.016,FE),(-.061,.019,BLACK),(-.053,.019,FE),
            (-.053,.017,BLACK),(-.038,.017,BLACK)],.104,n=16 if eye else 10)
    cast(g,SHELL,[(-221,44,118,35,5),(-204,55,127,42,8),
                  (-166,66,130,44,9),(-91,75,130,41,9),(-85,86,121,34,7)])
    cast(g,RUB,[(-234,-6,108,32,3),(-229,-10,117,40,4),(-220,-9,118,41,5)])
    plate(g,SHELL,[(-221,-9),(-206,-3),(-195,41),(-194,78),(-221,78)],35)
    plate(g,SHELL,[(-213,-3),(-189,4),(-107,77),(-130,78)],28)
    plate(g,BLACK,[(-167,67),(-136,48),(-113,59),(-101,79)],25)
    for side in (-1,1):
        plate(g,BLACK,[(-201,74),(-183,74),(-183,81),(-201,81)],2,side*21)
        pin(g,side*18,34,-206,4,eye)
        if eye:
            pad(g,OXIDE,(side*20.6,88,-135),(1.6,4,78),.7)
            pad(g,RUB,(side*21.5,85,-132),(.8,1,68))
            for z in (-73,-70,-67):
                pad(g,BLACK,(side*15.9,104,z),(1,4,1))

def receiver(g,eye):
    # Faceted upper, narrow lower around the trigger and a flared well.
    cast(g,OXIDE,[(-49,88,121,33,4),(-38,80,137,46,7),
         (-12,79,138,46,7),(145,79,138,46,7),(160,84,134,41,5)])
    cast(g,BLACK,[(-29,58,83,32,4),(-14,51,84,36,4),
         (54,51,84,36,4),(68,47,84,42,4),(144,54,84,42,4)])
    cast(g,BLACK,[(62,16,61,40,3),(70,11,61,45,4),(139,22,61,45,4),(146,31,61,42,4)])
    if not g.hi:return
    pad(g,FE,(0,19,103),(48,8,84),1.3 if eye else 0,(-8,0,0))
    pad(g,BLACK,(0,125,-41),(58,8,18),1.4)
    pad(g,FE,(-28,126,-46),(13,11,13),1.7)
    for s in (-1,1):
        pad(g,BLACK,(s*23,89,44),(2,5,153))
        pad(g,FE,(s*22,67,105),(3,5,64))
        pin(g,23.4*s,92,-20,3.7,eye)
        pin(g,23.4*s,94,135,3.3,eye)
        if eye:
            pin(g,18.7*s,62,36,2.8,True)
            pad(g,FE,(s*22.9,127,52),(1.7,1.5,155))
            pad(g,BLACK,(s*23.3,128.4,52),(.6,.8,144))
            for j in range(3):
                pad(g,RUB,(s*27,129.1,-46+j*3),(6,1,1))
    # Spent-case window faces away from the support palm.
    pad(g,RUB,(23.4,110,85),(2,19,79))
    pad(g,FE,(24.5,111,82),(1,12,67))
    pad(g,BLACK,(24,95,84),(4,9,74))
    plate(g,FE,[(29,105),(37,97),(42,100),(42,121),(30,121)],10,27)
    pad(g,FE,(-24,107,68),(4,26,13),1 if eye else 0)
    pad(g,BLACK,(-27,114,68),(5,12,21),1 if eye else 0)
    pad(g,FE,(-29,96,73),(6,8,12))
    for j in range(4):pad(g,OXIDE,(-30,109+j*3,68),(1,1.2,17))
    if eye:
        # Raised magazine catch housing and the shallow forged shoulder.
        pad(g,FE,(-20.5,74,90),(5,9,36),1)
        pin(g,-24,74,81,3,True)
        pad(g,BLACK,(-23,42,107),(1.9,17,43),.5)
        pad(g,OXIDE,(-23.95,42,107),(.55,15,41))
        for i in range(6):
            pad(g,FE,(-24.5,48,94+4*i),(.55,1,2))

def windows(g,side,z,count,y=110):
    # Short chamfered bevels retreat from the opening into a dark liner.
    def ring(d,w,h):
        return m([(side*d,y+b,z+a) for a,b in
                  [(-w+3,-h),(w-3,-h),(w,-h+3),(w,h-3),(w-3,h),(-w+3,h),(-w,h-3),(-w,-h+3)]][::side])
    a=ring(25.55,12,6)
    b=ring(25.10,10.8,5)
    g.face(RUB,b[::-1])
    base=ring(24.75,12,6)
    for j in range(8):
        g.face(BLACK if j in (0,1,2,3) else FE,[a[j-1],b[j-1],b[j],a[j]])
        g.face(BLACK,[base[j-1],a[j-1],a[j],base[j]])

def front(g,eye):
    if g.hi:
        cast(g,BLACK,[(149,87,133,45,6),(158,82,138,50,9),(414,82,138,50,9),(422,87,134,44,7)])
    else:
        # Eight open windows between the upper and lower rails. The barrel
        # remains visible through the gaps, even at grazing angles.
        pad(g,BLACK,(0,93,286),(50,22,272))
        pad(g,BLACK,(0,127,286),(50,22,272))
        for start,end in [(150,175),*((197+i*30,205+i*30) for i in range(7)),(407,422)]:
            pad(g,BLACK,(0,110,(start+end)/2),(50,12,end-start))
        g.rod(RUB,m((0,107,155)),m((0,107,419)),.008,14,cap=False)
    pad(g,BLACK,(0,83,258),(30,10,81))
    pad(g,FE,(0,80,258),(28,7,60))
    if g.hi:
        for side in (-1,1):
            pad(g,OXIDE,(side*24.7,99,297),(1.5,3,227))
            for j in range(8):
                z=186+30*j
                if eye:windows(g,side,z,8)
                else:pad(g,RUB,(side*25,110,z),(1,10,21))
                if eye:
                    pad(g,OXIDE,(side*24.9,124,z),(1.2,4,16),.45)
                    pad(g,RUB,(side*25.6,124,z),(.4,2,14))
            for z in (169,209):
                pin(g,side*25.7,94,z,3.2,eye)
            if eye:
                for j in range(5):
                    pad(g,RUB,(side*24.5,91,283+j*27),(1.7,4,15))
        top(g,155,418,137,eye)
        cast(g,FE,[(419,94,125,37,5),(432,91,130,36,7),(439,94,123,32,6)])
        pad(g,BLACK,(0,143,386),(23,9,43))
        pad(g,FE,(0,149,381),(13,5,29))
        # Folded support legs sit along the handguard, clear of the glove.
        for s in (-1,1):
            g.rod(BLACK,m((s*23,84,408)),m((s*26,84,313)),.005,8)
            g.rod(RUB,m((s*26,84,329)),m((s*26,84,311)),.007,8)
            pad(g,FE,(s*21,86,409),(17,15,19),1 if eye else 0)
            pin(g,s*30,86,409,4.7)
        spin(g,[(.409,.012,BLACK),(.463,.012,FE),(.465,.010,BLACK),
                (.538,.010,BLACK),(.541,.012,FE),(.550,.012,BLACK),
                (.555,.014,FE),(.602,.014,BLACK),(.608,.013,FE),
                (.608,.008,BLACK),(.590,.008,RUB)],n=20 if eye else 10,back=False)
        for j in range(3):
            for s in (-1,1):
                pad(g,RUB,(s*13.8,107,565+j*12),(1,6,6))
    else:
        spin(g,[(.409,.011,BLACK),(.55,.011,FE),(.555,.014,BLACK),
                (.608,.014,BLACK)],n=12,back=False)

def rifle(g,eye,fore):
    if not g.mid:
        pad(g,SHELL,(0,97,-125),(36,53,193))
        pad(g,RUB,(0,55,-223),(38,126,15))
        pad(g,BLACK,(0,100,185),(46,87,479))
        pad(g,BLACK,(0,107,513),(20,20,190))
        pad(g,BLACK,(0,172,17),(32,60,103))
        hands(g,False,0,258,-2)
        return
    stock(g,eye)
    receiver(g,eye)
    controls(g,eye,18.4)
    top(g,-37,152,137,eye)
    front(fore if eye else g,eye)
    hands(g,eye,0,258,-2)
    scope(g,eye,0)

def magazine(g):
    if not g.mid:
        pad(g,BLACK,(0,-23,12),(38,173,73),r=(-11,0,0))
        return
    # The inlaid stiffeners follow the same curve as the sides.
    rows=[(-69,36,68,0,4),(-6,36,68,0,4),(38,36,69,5,4),
          (76,36,70,14,4),(111,36,70,26,4)]
    g.form(BLACK,Z,m(rows if g.hi else (rows[0],rows[2],rows[-1])),turn(90,0,0))
    pad(g,RUB,(0,-109,26),(41,10,76),1.7,(16,0,0))
    if not g.hi:return
    for s in (-1,1):
        for off in (-24,-14,12,23):
            for a,b in zip(rows[1:],rows[2:]):
                g.bar(FE,m((18*s,-a[0],a[3]+off)),m((18*s,-b[0],b[3]+off)),.0016,.0034)
        g.bar(RUB,m((18*s,-30,1)),m((18*s,-74,12)),.002,.010)
        for i in range(3):
            pad(g,OXIDE,(s*19,-43-7*i,4+i*1.7),(1,2,5),r=(14,0,0))

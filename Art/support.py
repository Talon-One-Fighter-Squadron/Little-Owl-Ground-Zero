"""Art for the two four-person crews. Same pivot and scale in every mesh tier.
Pivots use Unity coordinates. Wheel axis +X. Each leg runs down -Y from the
clamp, the sliding section starts inside that leg. The tongue points to +Z.
"""
from forge import *

def saddle(g,wheeled=False):
    if not g.mid:
        g.box(BLACK,(0,-.031,0),(.14,.078,.141))
        if wheeled:g.box(BLACK,(0,-.188,0),(.054,.284,.054))
        return
    g.rod(FE,(0,-.051,0),(0,.019,0),.038,15)
    for y,r,m in [(-.064,.057,OD),(-.056,.058,BLACK),(-.024,.049,BLACK),(-.009,.046,EDGE),(.011,.044,BLACK)]:
        g.rod(m,(0,y,0),(0,y+.01,0),r,16)
    g.box(BLACK,(0,.013,0),(.088,.023,.102),edge=.006)
    for s in (-1,1):
        g.box(FE,(.038*s,.031,0),(.018,.049,.076),edge=.006)
        g.rod(EDGE,(s*.042,.035,0),(s*.061,.035,0),.013,10)
        if g.hi:
            screw(g,.0611*s,.035,0,.008)
            for u in [-.023,.023]:screw(g,.0474*s,.025,u)
    g.rod(FE,(0,-.024,-.028),(0,-.043,-.084),.008,9)
    g.rod(RUB,(0,-.036,-.071),(0,-.049,-.107),.013,10)
    if wheeled:
        g.rod(BLACK,(0,-.051,0),(0,-.326,0),.028,14)
        g.rod(OD,(0,-.091,0),(0,-.21,0),.033,14)
        g.rod(EDGE,(0,-.216,0),(0,-.201,0),.034,16)
        for s in (-1,1):
            g.bar(FE,(s*.035,-.104,-.009),(s*.032,-.269,-.002),.012,.023,.002)
            if g.hi:
                for j in range(3):screw(g,s*.042,-.181-.023*j,0,.0046)
    else:
        for angle in [0,112,-112]:
            r=turn(0,angle,0)
            g.box(OD,r@(0,-.056,.05),(.044,.04,.048),r,.006)
            if g.hi:
                g.rod(EDGE,r@(-.027,-.055,.049),r@(.027,-.055,.049),.009,9)

def pole(g):
    if not g.mid:
        g.box(OD,(0,-.208,0),(.031,.416,.031));return
    g.rod(OD,(0,-.413,0),(0,-.009,0),.016,10)
    g.rod(BLACK,(0,-.398,0),(0,-.34,0),.019,10)
    g.rod(FE,(-.02,0,0),(.02,0,0),.018,10)
    if g.hi:
        g.rod(BIND,(0,-.087,0),(0,-.005,0),.018,10)
        for y in [-.093,-.34,-.411]:g.rod(EDGE,(0,y,0),(0,y+.011,0),.019,10)
        g.box(BLACK,(0,-.371,.017),(.024,.057,.012),edge=.003)
        g.box(FE,(0,-.349,.026),(.024,.009,.014),edge=.003)
        g.rod(EDGE,(0,-.326,.011),(0,-.104,.011),.006,6)
def extension(g):
    if not g.mid:
        g.box(BLACK,(0,.195,0),(.02,.39,.02));return
    g.rod(FE,(0,.005,0),(0,.402,0),.0114,10)
    g.box(BLACK,(0,.023,.003),(.045,.038,.054),edge=.007)
    g.box(RUB,(0,.008,0),(.062,.017,.078),edge=.004)
    if g.hi:
        g.rod(EDGE,(-.026,.029,0),(.026,.029,0),.009,8)
        g.rod(BLACK,(0,.04,0),(0,.079,0),.014,10)
        for j in range(6):g.rod(RUB,(0,.121+.043*j,.009),(0,.121+.043*j,.012),.003,6)

def truck(g):
    # Folded cannon axle. The pads align with the top and the wheel stems.
    g.box(OD,(0,0,0),(.131,.061,.078),edge=.008)
    if not g.mid:
        g.box(FE,(0,.16,0),(.044,.32,.044));return
    g.rod(FE,(0,0,0),(0,.32,0),.022,12)
    g.rod(EDGE,(0,.076,0),(0,.104,0),.024,12)
    g.box(BLACK,(0,.046,.006),(.092,.039,.061),edge=.006)
    g.rod(BLACK,(-.084,0,0),(.084,0,0),.024,11)
    g.rod(FE,(-.066,0,0),(.066,0,0),.027,11)
    if g.hi:
        for s in (-1,1):
            g.rod(FE,(.049*s,0,-.041),(.049*s,0,.041),.014,8)
            g.box(FE,(s*.043,.046,0),(.014,.058,.029),edge=.002)
            screw(g,.051*s,.044,0,.006)
            g.rod(RUB,(0,.061,0),(.066*s,.073,0),.007,9)
            g.box(BLACK,(.067*s,.073,0),(.01,.029,.024),edge=.003)
def outrigger(g):
    g.box(OD,(.117,0,0),(.246,.029,.031),edge=.005)
    if g.mid:
        g.rod(FE,(.201,0,0),(.253,0,0),.024,9)
        g.box(BLACK,(.027,0,0),(.056,.041,.039),edge=.005)
        if g.hi:
            g.rod(FE,(.018,.024,0),(.018,-.024,0),.009,9)
            g.box(BLACK,(.136,0,0),(.026,.038,.036),edge=.002)
            g.rod(EDGE,(.042,.015,0),(.211,.016,0),.006,8)
def wheel(g):
    # A turned sidewall with a real void from hub to rim. Outer face +X.
    if not g.mid:
        g.rod(RUB,(-.024,0,0),(.024,0,0),.132,9)
        return
    n=20 if g.hi else 9
    rings=[(-.014,.076,OD),(-.02,.084,FE),(-.023,.089,EDGE),(-.02,.097,RUB),(-.025,.109,RUB),
           (-.024,.119,RUB),(-.016,.13,RUB),(.016,.13,RUB),(.024,.119,RUB),(.025,.109,RUB),
           (.02,.097,RUB),(.023,.089,EDGE),(.02,.084,FE),(.014,.076,OD),(-.014,.076,BLACK)]
    if not g.hi:rings=[rings[i] for i in (0,4,6,7,9,13,14)]
    old=None
    for x,r,m in rings:
        ring=np.array([(x,r*cos(2*pi*i/n),r*sin(2*pi*i/n)) for i in range(n)])
        if old is not None:
            for j in range(n):g.face(m,[old[j-1],old[j],ring[j],ring[j-1]])
        old=ring
    g.rod(OD,(-.025,0,0),(.027,0,0),.033,16)
    g.rod(BLACK,(.023,0,0),(.033,0,0),.024,12)
    for i in range(6):
        R=turn(60*i,0,0)
        g.box(FE,R@(.002,.056,0),(.024,.064,.018),R,.003)
        if g.hi:g.rod(EDGE,R@(.028,.016,0),R@(.035,.016,0),.004,7)
    if g.hi:
        for j in range(32):
            R=turn(j*11.25,0,0)
            g.box(BLACK,R@(0,.130,0),(.039,.009,.011),R@turn(0,21*(-1 if j%2 else 1),0))
def shaft(g):
    # One side of the drawbar, flexible end grip and elbow offset.
    g.bar(OD,(0,0,0),(0,0,.446),.026,.026,.004)
    if g.mid:
        g.rod(BLACK,(-.022,0,0),(.022,0,0),.019,11)
        g.rod(EDGE,(0,0,.416),(0,0,.448),.019,10)
        if g.hi:
            g.box(FE,(0,.013,.412),(.017,.016,.042),edge=.003)
            for y in (.018,-.018):screw(g,y,0,0,.009)
def handle_end(g):
    g.rod(FE,(0,0,-.38),(0,0,-.03),.0107,9)
    g.rod(RUB,(0,0,-.097),(0,0,.018),.017,11)
    if g.hi:
        for u in (-.094,-.004):g.rod(BLACK,(0,0,u),(0,0,u+.012),.0195,9)
        for i in range(4):g.box(BLACK,(0,.013,-.023-.017*i),(.025,.009,.01),edge=.002)
def brace(g):
    g.box(OD,(0,0,.234),(.025,.021,.468),edge=.003)
    if g.mid:
        g.rod(FE,(-.021,0,0),(.021,0,0),.014,10)
        g.box(BLACK,(0,0,.444),(.036,.032,.044),edge=.003)
        g.box(RUB,(0,0,.468),(.07,.025,.064),edge=.005)
def carriage(g):
    # Sliding head for elevated fire. The lower casting stays on the ground
    # with the axle or the splayed legs, even on a side slope.
    if not g.mid:
        g.box(BLACK,(0,-.016,0),(.113,.085,.102))
        return
    g.rod(OD,(0,-.068,0),(0,-.021,0),.036,12)
    g.rod(EDGE,(0,-.055,0),(0,-.05,0),.039,12)
    g.rod(BLACK,(0,-.031,0),(0,-.002,0),.049,14)
    g.box(FE,(0,.006,0),(.099,.019,.099),edge=.003)
    for s in (-1,1):
        g.box(FE,(.046*s,.027,0),(.016,.054,.063),edge=.005)
        g.rod(EDGE,(.055*s,.032,0),(.062*s,.032,0),.013,10)
        if g.hi:screw(g,.062*s,.032,0,.007)

def column(g):
    if not g.mid:
        g.box(FE,(0,.5,0),(.047,1,.047))
        return
    for lo,hi,r,m in [(0,.55,.026,OD),(.54,.58,.031,BLACK),(.58,.595,.029,EDGE),
                      (.59,.95,.022,FE),(.94,1,.026,BLACK)]:
        g.rod(m,(0,lo,0),(0,hi,0),r,12 if g.hi else 8)
    if g.hi:
        g.box(BLACK,(-.027,.52,0),(.012,.076,.018),edge=.002)
        g.bar(FE,(-.032,.537,0),(-.049,.422,0),.008,.013)

def hardware():
    return dict(Carriage=carriage,PostSlide=column,Rest=lambda g:saddle(g),Pole=pole,Foot=extension,Yoke=lambda g:saddle(g,True),Bogey=truck,LinkArm=outrigger,Wheel=wheel,Tow=shaft,Grip=handle_end,Trail=brace)

def part(g,f,t,r=None,scale_x=1):
    """Weld a complete travel pose into one render submission."""
    m=Shape(g.lod);f(m)
    if r is None:r=np.eye(3)
    indices=[]
    for v in m.v:
        d=struct.unpack('<8f',v)
        p,n=d[:3],d[3:6]
        if scale_x!=1:
            p=(p[0]*scale_x,p[1],p[2])
            n=unit((n[0]/scale_x,n[1],n[2]))
        key=struct.pack('<8f',*(r@p+t),*(r@n),*d[6:])
        indices.append(len(g.v));g.v.append(key)
    g.f.extend(indices[i] for i in m.f)

def folded_rest(g):
    saddle(g)
    for angle in [0,112,-112]:
        mat=turn(0,angle,0);station=mat@(0,-.055,.049)
        part(g,pole,station,mat)
        part(g,extension,station-(0,.472,0),mat)
def folded_cart(g):
    saddle(g,True)
    offset=np.array((0,-.311,0))
    part(g,truck,offset)
    for s in (-1,1):
        mat=turn(0,90*(1-s),0)
        base=offset+(s*.054,0,0)
        # Match the telescoping members on GunStand.Wagon at zero spread.
        part(g,outrigger,base,mat,scale_x=(.086-.054)/.244)
        part(g,wheel,offset+(s*.086,0,0),mat)
        tow=np.array((s*.031,-.057,.046))
        part(g,shaft,tow,turn(90,0,0))
        part(g,handle_end,tow-(0,.556,0),turn(90,0,0))
        part(g,brace,(s*.031,-.064,-.054),turn(90,180,0))
def travel():
    return dict(Folded=folded_rest,CarryCart=folded_cart)

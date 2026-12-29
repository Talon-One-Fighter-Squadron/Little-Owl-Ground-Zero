"""Rear yoke, shoulder bows and controls for the carried twin.

The breeches, spade grips and shoulder blades all stay in gun-local space.
Coordinates are in mm from the right grip. The lower swivel is the shared
attachment point for the packed head and the folding carriage.
"""
from math import sin, cos, pi, hypot
from shapes import BLACK, FE, EDGE, RUB, BIND, Z, turn
from forge import profile, screw


def _m(point):
    return tuple(q*.001 for q in point)


def _box(g,c,at,size,e=0,r=Z):
    g.box(c,_m(at),_m(size),r,e*.001)


def _bar(g,c,a,b,w,h,e=0):
    g.bar(c,_m(a),_m(b),w*.001,h*.001,e*.001)


def _rod(g,c,a,b,r,n=10,end=None,cap=True):
    g.rod(c,_m(a),_m(b),r*.001,n,end=None if end is None else end*.001,cap=cap)


def _plate(g,c,x,w,zy):
    profile(g,[_m(p) for p in zy],c,w*.001,x*.001)


def _bolt(g,x,y,z,r=5,c=EDGE):
    screw(g,x*.001,y*.001,z*.001,r*.001,c,7)


def _bow(g,x,y,section,half,steps):
    # Sweep a folded metal or leather cross section around the shoulder.
    # Blend only along the bow; the returns at the lip stay sharply defined.
    def cap(edge):
        # The rolled pad lips turn back inwards. A boundary vertex fan
        # misses the return; close it from the middle of the padded core.
        if len(edge)<8:
            g.face(section[0][2],edge)
            return
        hub=tuple(sum(q)/len(q) for q in zip(*edge))
        for j in range(len(edge)):
            g.face(RUB,[hub,edge[j-1],edge[j]])
    previous=None
    for k in range(steps+1):
        angle=(2*k/steps-1)*half*pi/180
        u,v=sin(angle),cos(angle)
        current=[_m((x+u*r,y+v*r,z)) for r,z,_ in section]
        if previous is None:
            cap(current[::-1])
        else:
            for j,(r,z,c) in enumerate(section):
                r0,z0,_=section[j-1]
                dr,dz=r-r0,z-z0
                length=hypot(dr,dz)
                radial,axial=dz/length,-dr/length
                n0=(a*radial,b*radial,axial)
                n1=(u*radial,v*radial,axial)
                g.face(c,[previous[j-1],previous[j],current[j],current[j-1]],
                       [n0,n0,n1,n1])
        previous=current
        a,b=u,v
    cap(current)


def _pad(g,s,eye):
    x=-80+s*151
    y=9
    joint=-80+s*118
    if not g.hi:
        _bow(g,x,y,[(74,-152,BLACK),(74,-102,FE),
                    (55,-102,BLACK),(55,-152,RUB)],96,7)
        _bar(g,FE,(joint,53,28),(x,87,-123),19,19)
        return
    # A continuous spring-steel arch and a separate, deeper rolled liner.
    metal=[(74,-151,FE),(74,-102,FE),(67,-102,BLACK),(67,-151,BLACK)]
    pad=[(68,-155,RUB),(68,-98,RUB),(55,-98,BIND),
         (52,-104,RUB),(52,-149,RUB),(55,-155,BIND)]
    if eye:
        metal=[(73,-152,EDGE),(74,-151,FE),(74,-102,FE),
               (73,-101,EDGE),(67,-101,BLACK),(67,-152,BLACK)]
        pad=[(67,-156,RUB),(69,-154,BIND),(69,-150,BIND),
             (67,-145,RUB),(67,-106,RUB),(69,-102,BIND),
             (69,-98,BIND),(66,-96,RUB),(57,-96,BIND),
             (53,-98,RUB),(51,-104,RUB),(51,-149,RUB),
             (53,-154,RUB),(57,-156,BIND)]
    steps=32 if eye else 12
    _bow(g,x,y,metal,94,steps)
    _bow(g,x,y,pad,98,steps)
    if eye:
        for z in (-147,-103):
            _bow(g,x,y,[(74.2,z-1,BLACK),(75.5,z,FE),
                        (74.2,z+1,FE),(73,z,BLACK)],86,steps)
        for j in range(-3,4):
            angle=j*pi/8
            a,b=sin(angle),cos(angle)
            _rod(g,BLACK,(x+73*a,y+73*b,-125),(x+76*a,y+76*b,-125),3.8)
            _rod(g,FE,(x+75*a,y+75*b,-125),(x+77*a,y+77*b,-125),2.3)
    # A pair of ears captures a transverse shoulder pivot. The arm meets
    # the crown of the arch, leaving the path through the pad unobstructed.
    _box(g,BLACK,(x,83,-125),(34,9,34),2 if eye else 0)
    if eye:
        for j in (-1,1):
            _plate(g,FE,x+13*j,5,[(-141,84),(-138,99),(-131,106),
                                    (-120,106),(-113,97),(-108,84)])
    _rod(g,FE,(x-17,95,-125),(x+17,95,-125),11,14 if eye else 8)
    _bolt(g,x+s*17.3,95,-125,6)
    _bar(g,FE,(joint,52,29),(x,95,-125),18,15,2 if eye else 0)
    _bar(g,BLACK,(joint,52,29),(joint+17*s,75,-53),24,20,2 if eye else 0)
    if eye:
        _bar(g,EDGE,(joint+16*s,73,-48),(joint+18*s,76,-57),25,22,2)
        for j in range(4):
            t=.61+j*.078
            cx=joint+33*t*s
            cy=52+43*t
            cz=29-154*t
            _rod(g,RUB,(cx,cy+6,cz),(cx,cy+8,cz),2.4,8)


def _spade(g,s,eye):
    x=-80+80*s
    if not g.hi:
        _box(g,RUB,(x,1,0),(35,111,36),r=(9,0,0))
        _box(g,FE,(x,48,13),(38,20,52))
        return
    rings=[(-56,39,39,0,9),(-49,40,42,0,10),(-39,33,37,-1,10),
           (20,32,37,-1,10),(39,37,38,0,10),(48,37,40,0,10)]
    g.form(RUB,_m((x,0,0)),[_m(v) for v in rings],turn(-81,0,0))
    _box(g,FE,(x,48,21),(39,22,56),3 if eye else 0)
    _box(g,BLACK,(x,-54,-8),(39,7,41),2 if eye else 0)
    # Independent thumb paddle and forward trigger blade.
    _box(g,BLACK,(x,60,4),(24,8,23),2 if eye else 0,(12,0,0))
    _plate(g,FE,x,9,[(23,9),(27,-5),(31,-4),(36,28),
                      (35,42),(27,42)])
    _bolt(g,x+s*20,48,12,4)
    if eye:
        _rod(g,BLACK,(x-21,48,12),(x+21,48,12),6,12)
        _bolt(g,x+s*21.4,48,12,4)
        for i in range(8):
            y=-34+7*i
            _box(g,BLACK,(x,y,-19+.158*y),(18,2.8,3),.8,(9,0,0))
        for j in range(4):
            _box(g,FE,(x,63.6+j*.68,-4+4*j),(20,1.4,2),.3,(12,0,0))
        g.ribbon(BLACK,[_m((x,y,z)) for y,z in
                 ((37,45),(15,44),(-6,40),(-16,33),(-17,13))],.012,thick=.004)


def _link(g,s,eye):
    # A lightened diagonal link. The web is built around a through-slot so
    # even a shallow angle against sky shows the actual open centre.
    x=-80+23*s
    if not g.hi:
        _bar(g,FE,(x,48,30),(x,110,134),14,19)
        _bar(g,BLACK,(x,41,25),(x,49,165),22,15)
        return
    _bar(g,BLACK,(x,43,32),(x,49,161),14,16,2 if eye else 0)
    a=(31,51)
    b=(128,114)
    length=hypot(b[0]-a[0],b[1]-a[1])
    u,v=(b[0]-a[0])/length,(b[1]-a[1])/length
    def on(t,w):
        return (a[0]+t*u-w*v,a[1]+t*v+w*u)
    _plate(g,FE,x,14,[on(-12,-5),on(-7,-12),on(12,-12),on(26,-6),
                       on(26,6),on(12,12),on(-7,12),on(-12,5)])
    _plate(g,FE,x,14,[on(length-26,-6),on(length-12,-12),on(length+7,-12),
                      on(length+12,-5),on(length+12,5),on(length+7,12),
                      on(length-12,12),on(length-26,6)])
    for k in (-1,1):
        _plate(g,FE,x,14,[on(12,k*12),on(26,k*6),on(length-26,k*6),
                          on(length-12,k*12)])
    for z,y in (a,b):
        _rod(g,BLACK,(x-10,y,z),(x+10,y,z),8,8)
        _bolt(g,x-s*10.3,y,z,5)
        if eye:
            _bolt(g,x+s*10.3,y,z,5)
    if eye:
        for t in (36,74):
            z,y=on(t,10)
            _bar(g,FE,(x,y,z),(-80,y,z),6,5)


def _crank(g,eye):
    # A fixed hub, counterweighted lever and turned handwheel knob. The
    # spindle exits the right housing just behind the forward drum.
    _rod(g,FE,(34,102,91),(66,102,91),14,14 if eye else 9)
    _plate(g,FE,66,9,[(112,78),(116,85),(74,165),(65,170),
                       (56,163),(56,154),(86,99),(101,79)])
    _rod(g,BLACK,(57,102,91),(75,102,91),11,12)
    _bolt(g,75.4,102,91,6)
    _rod(g,FE,(61,157,67),(112,157,67),5.2,9)
    _rod(g,RUB,(75,157,67),(113,157,67),8,12,end=10)
    if eye:
        for x in (75,110):
            _rod(g,BLACK,(x,157,67),(x+4,157,67),11,14)
        _bolt(g,114.3,157,67,5)
        _rod(g,BLACK,(45,102,91),(53,102,91),25,24)
        _rod(g,FE,(52,102,91),(57,102,91),22,24)
        for i in range(24):
            a=i*pi/12
            _box(g,BLACK,(50,102+24*cos(a),91+24*sin(a)),(8,4,3),
                 r=(i*15,0,0))


def controls(g,eye=False):
    if not g.mid:
        _box(g,BLACK,(-80,51,115),(191,25,211))
        for s in (-1,1):
            _box(g,RUB,(-80+s*80,0,0),(36,108,37))
            # One tapered strut per side. The ends sit inside the bridge
            # and shoulder blocks so they need no end caps at this distance.
            x=-80+151*s
            a=[_m((-80+87*s+u,51+v,28)) for u,v in ((-12,8),(12,8),(0,-9))]
            b=[_m((x+u,75+v,-127)) for u,v in ((-12,8),(12,8),(0,-9))]
            for j in range(3):
                g.face(BLACK,[a[j-1],a[j],b[j],b[j-1]])
            _box(g,BLACK,(x,70,-125),(108,26,50))
        return
    _box(g,BLACK,(-80,42,179),(203,28,106),5 if eye else 0)
    _box(g,FE,(-80,51,31),(249,25,25),4 if eye else 0)
    _bar(g,BLACK,(-80,53,31),(-80,64,171),34,24,3 if eye else 0)
    for s in (-1,1):
        _spade(g,s,eye)
        _pad(g,s,eye)
        _link(g,s,eye)
    if not g.hi:
        _bar(g,BLACK,(55,103,91),(62,157,67),12,14)
        _box(g,RUB,(88,157,67),(54,18,18))
        _box(g,FE,(45,102,91),(40,24,29))
        return
    _rod(g,FE,(-80,18,192),(-80,50,192),41,14)
    _box(g,FE,(-80,66,137),(90,23,33),3 if eye else 0)
    _rod(g,FE,(-129,114,128),(-31,114,128),8,9)
    _rod(g,BLACK,(-97,114,128),(-63,114,128),14,11)
    _box(g,BLACK,(-80,95,128),(23,42,23),2 if eye else 0)
    _crank(g,eye)
    for s in (-1,1):
        x=-80+s*80
        _box(g,BLACK,(x+35*s,53,31),(19,33,35),3 if eye else 0)
        _rod(g,FE,(x+35*s,53,16),(x+35*s,53,9),8,10)
        _rod(g,EDGE,(x+35*s,53,11),(x+35*s,53,7),4,6)
        if eye:
            _box(g,FE,(x,69,59),(28,5,19),1)
            _rod(g,BLACK,(x,71,61),(x,79,61),6,10)

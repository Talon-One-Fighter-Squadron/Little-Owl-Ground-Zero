"""Peregrine, belt-fed tripod gun. Rear hand at zero, dimensions in mm.

The stock, cradle pin and lifting feed cover use the same sockets in the
carried and deployed rigs. The left ammunition pouch takes its belt with it.
"""
from math import sin, cos, pi
from shapes import BLACK, FE, EDGE, RUB, BRASS, CANVAS, BIND, WEB, Z, turn
from forge import hull, profile, screw, spin

OXIDE, SHELL = 36, 37


def _m(point):
    return tuple(q*.001 for q in point)


def _box(g, c, p, size, edge=0, rotation=Z):
    g.box(c, _m(p), _m(size), rotation, edge*.001)


def _body(g, c, stations):
    hull(g, c, [_m(s) for s in stations])


def _cast(g, c, points, width, x=0):
    profile(g, [_m(p) for p in points], c, width*.001, x*.001)


def _pin(g, x, y, z, r=4.0, c=FE):
    screw(g, x*.001, y*.001, z*.001, r*.001, c, 7)


def _lathe(g, rows, y=107, n=16, front=True):
    spin(g, [(z*.001, r*.001, c) for z,r,c in rows],
         y*.001, n=n, back=False, front=front)


def _stock(g):
    # Telescoping comb shown on a short setting. Keep the existing heel
    # station and leave real daylight between the stay and cheek tube.
    if not g.hi:
        _cast(g,OXIDE,[(-66,67),(-62,112),(-39,122),(-39,54)],46)
        g.rod(SHELL,(0,.098,-.061),(0,.098,-.163),.014,12,end=.011)
        _box(g,OXIDE,(0,61,-62),(16,14,21))
        g.rod(FE,(0,.062,-.063),(0,.055,-.141),.005,10)
        _cast(g,OXIDE,[(-162,95),(-142,99),(-115,50),(-115,43),(-154,39)],20)
        _cast(g,BLACK,[(-181,4),(-154,9),(-151,90),(-178,105)],25)
        _box(g,RUB,(0,57,-186),(39,126,20))
        return
    # Faceted receiver adapter with separate locking ring on its sloping face.
    _body(g,OXIDE,[(-71,78,111,32,6),(-64,62,117,43,6),
                   (-56,48,121,49,5),(-45,45,125,54,6),(-39,46,124,53,6)])
    _body(g,BLACK,[(-68,70,114,39,6),(-64,61,119,45,6),
                   (-61,60,119,46,6),(-59,58,117,44,5)])
    _lathe(g,[(-164,9,BLACK),(-161,11,FE),(-116,11,OXIDE),
              (-115,13,BLACK),(-112,15,SHELL),(-76,15.7,SHELL),
              (-74,16.5,BLACK),(-68,16.5,OXIDE)],y=98,n=14)
    for z in (-159,-136):
        _lathe(g,[(z-6,11,BLACK),(z-4,13,OXIDE),(z+4,13,OXIDE),
                  (z+5,11,FE)],y=98,n=14,front=False)
    # Under-stay with a sleeve, fine raised thread bands and a clamp boss.
    def spindle(c,za,zb,r,r2=None):
        def axis(z):return _m((0,68+z*.09,z))
        g.rod(c,axis(za),axis(zb),r*.001,9,end=(r if r2 is None else r2)*.001)
    spindle(OXIDE,-58,-84,9.8,7.8)
    spindle(FE,-83,-86,8.2,7.4)
    spindle(FE,-85,-139,4.4)
    for z in range(-113,-86,3):
        spindle(BLACK,z,z+1,5.25,4.8)
    g.rod(OXIDE,(0,.066,-.076),(0,.085,-.076),.0036,8)
    # Forged open web. Twin collars surround a narrow adjustment wheel.
    # The lower strut and pierced boss make a second, larger opening.
    _cast(g,OXIDE,[(-163,92),(-153,92),(-146,42),(-146,7),
                   (-155,5),(-161,57)],18)
    _cast(g,OXIDE,[(-135,91),(-132,74),(-120,73),(-119,81),(-129,88)],17)
    _cast(g,OXIDE,[(-124,77),(-113,62),(-108,65),(-119,81)],16)
    _cast(g,OXIDE,[(-141,93),(-131,93),(-131,77),(-139,74)],17)
    _cast(g,OXIDE,[(-119,65),(-110,67),(-106,41),(-112,34),(-119,40)],17)
    _cast(g,OXIDE,[(-150,40),(-148,49),(-113,49),(-110,44),(-114,39)],17)
    _cast(g,OXIDE,[(-153,6),(-152,12),(-103,25),(-99,22),(-99,17)],17)
    _cast(g,OXIDE,[(-116,38),(-108,45),(-98,32),(-98,21),(-107,19)],17)
    _cast(g,BLACK,[(-141,43),(-134,43),(-134,85),(-140,85)],12)
    # Low-profile wheel and side bolt recesses. The wheel is seen
    # through the narrow slot between the two cast ribs.
    g.rod(FE,(0,.066,-.146),(0,.066,-.14),.015,18)
    g.rod(BLACK,(0,.066,-.150),(0,.066,-.136),.0044,8)
    for k in range(14):
        angle=2*pi*k/14
        _box(g,OXIDE,(15*cos(angle),66+15*sin(angle),-143),
             (2,2.8,5.1),rotation=(0,0,360*k/14))
    g.rod(OXIDE,(-.010,.056,-.129),(.010,.056,-.129),.0066,10)
    g.rod(FE,(0,.059,-.129),(0,.078,-.129),.0036,9)
    g.rod(BLACK,(0,.068,-.129),(0,.072,-.129),.006,8)
    # Independent heel carrier and an elastomer pad with curved heel and toe.
    _cast(g,SHELL,[(-176,2),(-164,4),(-159,58),(-164,74),(-175,80)],25)
    for y in (15,23,61):
        g.rod(FE,(0,.001*y,-.171),(0,.001*y,-.150),.003,8)
    g.rod(BLACK,(-.015,.056,-.166),(.015,.056,-.166),.0075,12)
    for c,z in ((OXIDE,-175),(RUB,-187)):
        depth=9 if c==OXIDE else 17
        # Each cross section runs laterally. Retreat slightly at the centre,
        # where the pad meets the shoulder, with a rolled perimeter.
        g.form(c,_m((0,0,z)),[_m((y,w,depth-cut,shift,bevel)) for y,w,cut,shift,bevel in (
               (-5,26,4,-1,2),(-1,34,0,0,3),(18,36,0,-1,3),
               (55,38,0,-2.5,3),(94,39,0,-2,3),(120,36,0,0,3),
               (125,29,3,-1,2))],turn(-90,0,0))
    for y in range(4,118,8):
        sag=2.5*max(0,1-((y-57)/61)**2)
        _box(g,BLACK,(0,y,-195+sag),(24,2.5,2))
    for s in (-1,1):
        for x,y,z,r in ((10,56,-129,4.4),(8.5,28,-105,4.6),(15,56,-166,5.4)):
            _pin(g,s*(x+.16),y,z,r)
        _pin(g,s*26.9,92,-46,5.3,BLACK)


def _grips(g,eye):
    # Same unmarked RVG and palm contact as the Tern. The top clamp bites
    # the underside of the rail, with its side fasteners exposed below it.
    from support import part
    from tern import vertical
    part(g,lambda mesh:vertical(mesh,eye),(0,-.031,.119))
    if not g.hi:
        _cast(g,SHELL,[(-43,-46),(-4,38),(29,41),(3,-59),(-31,-54)],35)
        g.ribbon(BLACK,[(0,.017,.023),(0,.013,.063),(0,.051,.073)],.014)
        return
    # Hollow at the web of the thumb and a gently flared, slanted heel.
    # Keep the hand socket at zero, with the trigger shoe in the same arc.
    def grip(c,rows):
        g.form(c,Z,[_m(r) for r in rows],turn(-68,0,0))
    grip(SHELL,[(-53,37,50,1,9),(-47,37,48,1,10),(-36,35,44,0,10),
                (-17,34,42,0,10),(12,34,40,0,10),(23,32,38,-1,9),
                (32,32,39,0,9),(40,34,46,5,8),(51,34,55,10,6)])
    grip(BLACK,[(-57,34,46,1,6),(-55,39,52,1,8),(-51,39,52,1,10),
                (-49,37,49,1,9)])
    grip(RUB,[(-58,28,39,1,5),(-56,34,45,1,6)])
    _cast(g,OXIDE,[(-17,41),(-11,32),(19,32),(25,35),(43,36),
                   (46,48),(-17,48)],37)
    g.ribbon(FE,[(0,.048,.031),(0,.030,.037),(0,.024,.046)],.010)
    g.ribbon(OXIDE,[(0,.017,.023),(0,.014,.032),(0,.013,.054),
                     (0,.014,.061),(0,.017,.066),(0,.023,.070),
                     (0,.035,.072),(0,.051,.073)],.014,thick=.0045)
    for s in (-1,1):
        _pin(g,s*18.7,39,14,4.8,FE)
        if eye:
            # Boundary following the moulded grip, inset palm pad and
            # transverse checkering where the middle fingers curl around.
            _cast(g,BLACK,[(-24,-28),(-7,14),(4,16),(11,11),
                           (-6,-33),(-18,-37)],1.7,s*16.75)
            _cast(g,RUB,[(-21,-27),(-6,12),(4,13),(8,10),
                         (-7,-31),(-17,-34)],1.5,s*17.15)
            for j in range(8):
                _box(g,SHELL,(s*18,-28+j*5,-14+j*2),(1.1,1.25,13),
                     rotation=(21,0,0))
            g.rod(FE,_m((s*18,39,14)),_m((s*20,39,14)),.0037,10,end=.0029)


def _receiver(g,eye):
    # Two pressed rails and a radiused lower channel. The feed tray itself
    # is open so the linked rounds remain visible when the cover lifts.
    if not g.hi:
        _cast(g,OXIDE,[(-43,60),(-40,110),(-27,135),(195,135),
                       (248,121),(251,79),(204,55)],61)
        _cast(g,BLACK,[(-35,45),(-12,36),(190,36),(221,64),(-35,72)],48)
        _box(g,BLACK,(0,34,187),(49,23,44))
        _box(g,FE,(-42,100,155),(34,11,85))
        _box(g,FE,(48,71,91),(47,16,18))
        _box(g,BLACK,(34,74,137),(7,16,131))
        for s in (-1,1):
            _box(g,BLACK,(s*31,93,83),(3,8,192))
        return
    _body(g, BLACK,[(-43,47,85,42,5),(-23,39,83,49,7),
                    (52,39,83,49,7),(67,35,83,50,6),(88,35,83,51,5),
                    (109,43,83,51,5),(195,43,83,51,5),
                    (228,54,83,44,6),(248,60,82,36,5)])
    _body(g, OXIDE,[(-46,57,108,48,6),(-32,52,109,61,6),
                    (200,52,109,61,6),(219,57,109,58,6),
                    (244,64,109,53,6),(251,71,106,49,6)])
    _body(g,OXIDE,[(-46,99,128,48,4),(-36,98,136,60,5),
                   (-13,98,136,61,6),(107,98,133,61,5),
                   (114,98,126,58,4)])
    _body(g,BLACK,[(192,98,132,59,5),(200,98,137,65,6),
                   (220,98,136,61,7),(239,98,123,55,5),
                   (251,98,120,47,5)])
    # Flush head with a narrow turned shoulder. Lower LOD uses the same
    # fastener pattern with an economical flat recess.
    def rivet(s,x,y,z,r=3.4,c=FE):
        if eye:
            g.rod(c,_m((s*(x-.35),y,z)),_m((s*(x+1.2),y,z)),
                  r*.001,10,end=r*.00081)
            x+=1.2
        _pin(g,s*(x+.16),y,z,r*.72,c)
    # Buffer sleeve and the fixed, folded iron aperture at the back.
    _body(g,BLACK,[(-48,76,131,53,6),(-42,73,139,62,6),
                   (-32,73,139,65,6),(-29,75,136,63,6)])
    # Stowed sight leaf below the ocular. Fold the ears inboard and leave
    # the cradle open so that the pivot is visible through the side cheeks.
    _body(g,OXIDE,[(-47,126,135,41,3),(-43,128,140,50,4),
                   (-28,132,141,47,3),(-13,134,138,38,1.4)])
    for s in (-1,1):
        _cast(g,BLACK,[(-46,136),(-46,142),(-41,148),(-34,149),
                      (-20,145),(-16,137)],4,s*17)
        rivet(s,19,142,-39,3.1)
        g.rod(OXIDE,_m((s*12,142,-39)),_m((s*15,142,-39)),.005,10)
    g.rod(BLACK,(-.012,.142,-.039),(.012,.142,-.039),.0033,12)
    _body(g,BLACK,[(-39,139,144,21,1.6),(-34,139,146,20,2),
                   (-18,139,144,16,2),(-16,140,142,12,.7)])
    _box(g,RUB,(0,145,-27),(7,1.3,11),.34)
    # Fixed hinge foundation. Short outer knuckles interleave the two
    # rotating bosses, leaving the feed throat open at full elevation.
    for s in (-1,1):
        _cast(g,BLACK,[(190,129),(190,149),(195,154),(202,154),
                      (217,134),(217,128)],5,s*31.6)
        g.rod(OXIDE,_m((s*29,148,193)),_m((s*34.2,148,193)),.007,12)
    g.rod(BLACK,_m((-15,148,193)),_m((15,148,193)),.0086,14)
    _box(g,OXIDE,(0,138,203),(29,14,19),2)
    # Side rails have rolled, stepped ends and a shadow line under the lip.
    # The shelf stops short of both side walls of the movable box.
    for s in (-1,1):
        _cast(g,BLACK,[(-39,58),(-39,122),(-32,133),(-20,133),
                       (-13,127),(-13,56),(-31,52)],5,s*30.7)
        _cast(g,BLACK,[(-13,55),(-7,51),(190,51),(208,58),
                       (196,61),(-8,61)],4,s*29.7)
        _cast(g,OXIDE,[(-10,92),(-3,87),(191,87),(203,91),
                       (197,98),(-4,98)],5,s*30.4)
        _cast(g,BLACK,[(-6,94),(-2,91),(187,91),(193,94),
                       (187,96),(-3,96)],1.7,s*32.7)
        _cast(g,BLACK,[(-9,124),(-3,120),(97,120),(109,126),
                       (106,133),(-8,133)],5,s*30.5)
        _cast(g,OXIDE,[(181,54),(191,47),(203,47),(218,62),
                       (222,118),(213,131),(203,131),(194,120)],7,s*30)
        _cast(g,BLACK,[(164,44),(171,29),(184,19),(198,19),
                       (208,28),(213,49),(164,49)],6,s*23)
        rivet(s,26,33,192,6)
        for z,y in ((-26,64),(-26,110),(-24,126)):
            rivet(s,33.2,y,z,4)
        for z in (2,70,132,176):
            rivet(s,31.7,56,z,3.1)
        for z in (3,94):
            rivet(s,33,126,z,3.6)
        rivet(s,33.5,113,207,6.3)
        rivet(s,33.5,79,210,4)
        # Rolled guide and the narrow seam below the long upper pressing.
        g.rod(OXIDE,_m((s*32,91,-9)),_m((s*32,91,194)),.003,8)
        _cast(g,BLACK,[(-8,107),(-3,103),(85,103),(99,109),
                       (91,114),(-4,114)],2.8,s*30.8)
        _cast(g,OXIDE,[(-3,109),(3,105),(84,105),(93,109),(85,112),
                       (2,112)],1.8,s*32)
        rivet(s,33,108,88,3.2)
        if eye:
            _box(g,FE,(s*32.9,130,49),(1.4,1.6,104))
            _box(g,BLACK,(s*30.5,85,47),(.86,1.5,107))
            _box(g,OXIDE,(s*24,45,33),(3,4,92),.8)
    _body(g,BLACK,[(154,40,50,36,3),(173,29,51,44,4),
                   (196,28,51,44,4),(206,39,51,41,3)])
    # Latch, scalloped thumb lever and cross bolt.
    _cast(g,BLACK,[(-2,70),(8,63),(39,63),(53,78),(41,85),(1,85)],6,-31)
    rivet(-1,34,74,13,8)
    _cast(g,OXIDE,[(10,70),(34,65),(45,65),(46,74),(15,79),(10,77)],5,-36)
    if eye:
        for z in range(28,45,3):
            _box(g,BLACK,(-38.8,71-(z-28)*.1,z),(1.7,7,1.55),.35,(6,0,0))
    rivet(-1,30.5,74,72,5)
    # Visible tray under the belt. Keep the clear slot between 119 and
    # 191 mm along Z for the full length of each animated cartridge.
    _box(g,RUB,(0,108,155),(61,3,80))
    _box(g,OXIDE,(-41,105,155),(34,7,83),1.3)
    for z in (115,195):
        _cast(g,OXIDE,[(z-4,103),(z-4,126),(z-2,132),
                       (z+2,132),(z+4,124),(z+4,102)],34,-41)
        rivet(-1,58,112,z,2.7)
    if eye:
        for z in (127,160,181):
            _box(g,FE,(-10,109.4,z),(74,1.1,3),.4)
        for s in (-1,1):
            _box(g,BLACK,(s*23,132.8,54),(8,3.5,108),.8)
            _box(g,FE,(s*21,134.5,54),(2,1,104))
        _box(g,BLACK,(0,133.4,58),(21,3.3,99),1)
    # Open port opposite the box and the recessed charging track beneath.
    _cast(g,BLACK,[(108,101),(110,128),(118,134),(184,134),
                   (192,128),(192,101)],5,30.6)
    _cast(g,RUB,[(113,108),(117,105),(186,105),(189,110),
                 (189,123),(184,128),(117,128),(113,124)],1.2,33)
    _box(g,FE,(33.6,107,151),(2.2,3,72),.65)
    _cast(g,BLACK,[(60,69),(67,63),(190,63),(200,70),(200,82),
                   (68,84),(60,80)],9,33.4)
    _cast(g,RUB,[(67,73),(73,68),(189,68),(194,72),(194,76),
                 (189,80),(73,80),(67,76)],2,37.6)
    _box(g,FE,(38.8,69,131),(1.3,2,115))
    _box(g,OXIDE,(39.6,74,92),(4,11,25),1)
    for x,x1,r,r1,c in ((40,57,6,6,FE),(56,60,8,9,BLACK),
                         (60,71,9,12,OXIDE),(71,75,13,13,BLACK),(75,78,13,10,OXIDE)):
        g.rod(c,_m((x,74,91)),_m((x1,74,91)),r*.001,12,end=r1*.001)
    rivet(1,78,74,91,7,BLACK)


def _jacket(g, eye):
    # The lower rail takes the original vertical grip. Its stepped fore-end
    # leaves the gas piston and the tucked bipod feet visible in profile.
    if not g.hi:
        _cast(g, BLACK, [(222,57),(236,100),(399,100),
                         (399,51),(240,51)], 53)
        _cast(g, BLACK, [(399,100),(421,99),(481,85),
                         (480,76),(399,69)], 50)
        _cast(g, SHELL, [(277,99),(281,138),(483,135),(515,119),(518,99)],48)
        _box(g,BLACK,(0,107,259),(39,27,57))
        _box(g,FE,(0,66,524),(24,24,268))
        for s in (-1,1):
            for z in (302,322,342,362,401,421,441,461):
                x=s*.0244
                g.face(RUB,[(x,.116,z*.001),(x,.124,z*.001),
                            (x,.124,(z+11)*.001),(x,.116,(z+11)*.001)][::s])
        g.bar(BLACK,(.023,.11,.251),(.057,.161,.224),.014)
        _box(g,RUB,(57,168,175),(24,23,116),rotation=(10,0,0))
        return

    _lathe(g,[(225,17,BLACK),(239,21,OXIDE),(261,21,BLACK),(264,15,FE),
              (283,14,OXIDE),(515,12,BLACK)],n=12,front=False)
    _lathe(g,[(387,14,FE),(478,13,BLACK),(494,13,OXIDE),(497,11,FE),
              (561,11,BLACK),(564,15,OXIDE),(583,15,BLACK),(584,12,FE),
              (595,12,OXIDE),(599,9,FE),(654,9,BLACK)],y=67,n=12)
    _body(g,SHELL,[(221,58,89,53,6),(245,53,92,59,7),(261,50,111,61,7),
                   (278,50,113,61,8),(392,50,112,59,8),(398,52,111,58,7),
                   (404,75,111,55,6),(418,80,110,55,7),
                   (474,80,108,53,7),(484,84,102,47,5)])
    _body(g,BLACK,[(235,49,60,36,3),(251,47,60,43,4),
                   (385,47,60,43,4),(399,51,60,37,3)])
    for s in (-1,1):
        _cast(g,OXIDE,[(240,59),(244,55),(393,55),(391,76),
                       (383,80),(243,80)],6,s*30)
        _box(g,BLACK,(s*33,67,317),(4,16,151),1)
        for z in range(250,390,10):
            _box(g,FE,(s*35,67,z),(5,19,6),.8 if eye else 0)
        for z in (259,379):
            _pin(g,s*37.8,67,z,4.2,BLACK)
        _cast(g,BLACK,[(264,88),(280,84),(384,84),(400,88),
                       (384,91),(282,91)],2.8,s*29.7)
        _cast(g,OXIDE,[(273,88),(283,86),(384,86),(394,88),
                       (380,89),(282,89)],1,s*31)
        _pin(g,s*28,94,461,5.8,OXIDE)
        if eye:
            for z in range(256,390,10):
                _box(g,BLACK,(s*19,50,z),(6,7,6))
            _box(g,FE,(s*36.8,67,320),(2,4,86))
    # Rolled shield. The side and shoulder openings follow its taper,
    # with a solid bridge separating the two punched banks.
    outline=[(26,102),(25,116),(15,134),(0,138),(-15,134),(-25,116),(-26,102)]
    def point(a,b,u,z,depth=0):
        x=a[0]+(b[0]-a[0])*u
        y=a[1]+(b[1]-a[1])*u
        t=(z-280)/207
        k=1-.117*t-depth/30
        return _m((x*k,105+(y-105)*k,z))
    for i,(a,b) in enumerate(zip(outline,outline[1:])):
        def pt(u,z,d=0):return point(a,b,u,z,d)
        if not eye or i not in (1,4):
            g.face(OXIDE,[pt(0,280),pt(1,280),pt(1,487),pt(0,487)])
        if i not in (1,4):continue
        for lo,hi in ((280,371),(396,487)):
            for j in range(4):
                z=lo+(j+.5)*(hi-lo)/4
                ring=[(.5+.285*cos(k*pi/4),z+6.5*sin(k*pi/4)) for k in range(8)]
                if not eye:
                    g.face(RUB,[pt(u,v,-.42) for u,v in ring])
                    continue
                cell=[pt(.5+.5*u,z+(hi-lo)*v/8) for u,v in
                      ((1,0),(1,1),(0,1),(-1,1),(-1,0),(-1,-1),(0,-1),(1,-1))]
                rim=[pt(u,v) for u,v in ring]
                well=[pt(u,v,2.4) for u,v in ring]
                for k in range(8):
                    g.face(OXIDE,[cell[k-1],cell[k],rim[k],rim[k-1]])
                    g.face(FE,[rim[k-1],rim[k],well[k],well[k-1]])
                g.face(RUB,well)
        if eye:g.face(OXIDE,[pt(0,371),pt(1,371),pt(1,396),pt(0,396)])
    _body(g,BLACK,[(270,94,129,42,9),(275,95,138,53,14),(281,95,138,53,14)])
    _body(g,OXIDE,[(486,94,134,46,12),(492,95,133,45,12),
                   (505,97,124,40,8),(517,97,119,31,6)])
    # Offset carrying handle. A bent stem, retaining flange and scalloped
    # polymer overmould above the hinge keep the feed lid free to lift.
    g.rod(OXIDE,(.014,.111,.249),(.058,.111,.249),.012,12)
    _pin(g,58.5,111,249,7)
    g.tube(BLACK,[(.055,.111,.249),(.055,.146,.249),(.055,.155,.239),
                  (.055,.159,.218)],.0058,10)
    g.rod(OXIDE,(.055,.141,.249),(.055,.146,.249),.0063,10)
    for z in range(126,223,16):
        y=176-(z-121)*.175
        g.rod(RUB,_m((55,y,z)),_m((55,y-1.4,z+8)),.012,10,end=.0107,cap=False)
        g.rod(RUB,_m((55,y-1.4,z+8)),_m((55,y-2.8,z+16)),.0107,10,end=.012,cap=False)
    for z in (121,235):
        y=176-(z-121)*.175
        g.rod(BLACK,_m((55,y,z)),_m((55,y-1,z+6)),.013,12)


def _front(g):
    if not g.hi:
        _lathe(g,[(498,13,BLACK),(652,10,FE),(741,9,BLACK),
                  (749,13,FE),(800,13,BLACK)],n=14)
        _box(g,BLACK,(0,101,647),(26,93,22))
        _box(g,OXIDE,(0,60,573),(42,37,31))
        for s in (-1,1):
            g.bar(BLACK,(s*.023,.043,.574),(s*.029,.044,.399),.013,.015)
        return
    _lathe(g,[(501,12,BLACK),(559,12,OXIDE),(561,10,FE),(624,10,BLACK),
              (627,13,OXIDE),(657,13,BLACK),(660,10,FE),(733,9,OXIDE),
              (735,11,BLACK),(747,11,BLACK),(749,10,FE),
              (752,10,OXIDE),(755,13,BLACK),(762,13,OXIDE),
              (762,7,RUB)],n=16)
    # Short, open flash cage. The dark inner bore is visible through six
    # progressively relieved windows, with a turned lip at the muzzle.
    _lathe(g,[(791,12.8,OXIDE),(797,13.3,BLACK),(800,12,FE),
              (800,9,OXIDE),(797,8,RUB),(791,8,BLACK)],n=18,front=False)
    for i in range(6):
        def tooth(z,r,a):
            t=i*pi/3+a
            return _m((r*cos(t),107+r*sin(t),z))
        prev=None
        for z,w in ((762,.47),(765,.30),(788,.28),(791,.45)):
            curr=[tooth(z,13,-w),tooth(z,13,0),tooth(z,13,w),
                  tooth(z,8,w),tooth(z,8,-w)]
            if prev:
                for j in range(5):
                    g.face(BLACK if j in (0,3,4) else OXIDE,
                           [prev[j-1],prev[j],curr[j],curr[j-1]])
            prev=curr
    # A split gas block below the barrel and open sight tower on top.
    _lathe(g,[(622,10,BLACK),(626,13,OXIDE),(654,13,BLACK),
              (658,14,FE),(662,14,OXIDE),(663,7,BLACK),(660,6,RUB)],y=67,n=10)
    _body(g,OXIDE,[(631,63,121,19,4),(635,62,125,24,5),
                   (651,62,125,24,5),(655,67,121,19,4)])
    _box(g,BLACK,(0,141,643),(25,7,15),1)
    _box(g,OXIDE,(0,151,643),(3,15,4))
    _cast(g,OXIDE,[(631,119),(638,143),(642,143),(638,119)],19)
    for s in (-1,1):
        _cast(g,BLACK,[(637,139),(637,159),(640,164),(647,162),(651,139)],3,s*11)
        _pin(g,s*12.3,70,643,4.4)
        _pin(g,s*12.3,110,643,4.3,BLACK)
        _pin(g,s*12.3,91,643,3.6)
    _cast(g,OXIDE,[(652,119),(649,142),(645,142),(646,119)],19)
    # Folded telescoping legs run back either side of the gas tube. The
    # wider articulated feet dock just ahead of the gripping hand.
    _body(g,BLACK,[(562,44,78,26,5),(567,38,81,37,5),
                   (582,38,81,37,5),(587,46,76,29,5)])
    for s in (-1,1):
        _cast(g,OXIDE,[(556,46),(563,38),(583,37),(588,55),
                       (585,68),(565,70)],8,s*19)
        g.rod(FE,_m((s*17,47,574)),_m((s*32,47,574)),.009,10)
        _pin(g,s*32.3,47,574,5,BLACK)
        _cast(g,BLACK,[(467,38),(467,52),(564,56),(578,54),
                       (582,47),(578,39)],11,s*25)
        _cast(g,OXIDE,[(475,41),(475,48),(550,50),(562,44)],2,s*30.6)
        _box(g,OXIDE,(s*25,45,438),(9,10,78),1)
        _box(g,BLACK,(s*25,45,470),(14,17,14),1.7)
        _pin(g,s*32.3,45,471,3.4)
        _cast(g,BLACK,[(390,35),(390,54),(395,59),(402,58),
                       (407,49),(407,39),(399,32)],16,s*25)
        _pin(g,s*33.3,45,399,4.5)
        _box(g,RUB,(s*25,47,391),(20,28,4),1.2)


def chassis(g,k='Peregrine',first_person=False,fore=None):
    if not g.mid:
        _box(g,BLACK,(0,46,-118),(48,88,155),rotation=(-14,0,0))
        _box(g,BLACK,(0,88,103),(65,99,301))
        _box(g,BLACK,(0,96,393),(57,76,298))
        _box(g,BLACK,(0,107,670),(25,25,260))
        _box(g,RUB,(0,4,0),(39,121,48),rotation=(22,0,0))
        _box(g,RUB,(0,5,334),(35,104,44))
        _box(g,RUB,(45,162,194),(28,47,122))
        return
    if first_person:
        g.pupil_data=(.212,-.024,.0142)
    _stock(g)
    _grips(g,first_person)
    _receiver(g,first_person)
    front=g if fore is None else fore
    _jacket(front,first_person)
    _front(front)


def mag(g,key='Peregrine'):
    # Local origin is the centre of the pouch. The last link is level with
    # the feed tray on the left of the receiver, just below its moving lid.
    if not g.hi:
        _box(g, WEB, (0,3,0),(98,139,88))
        if g.mid:
            _box(g, BIND,(0,61,0),(102,27,92))
            _box(g, BIND,(0,-60,0),(100,16,90))
            g.ribbon(BLACK,[(-.01,.066,0),(.015,.105,0),(.072,.105,0)],
                     .032,axis=(0,0,1),thick=.010)
            for x,y in ((0,84),(13,102),(28,105),(43,105),(58,105)):
                _box(g,BRASS,(x,y,0),(10,9,66))
        return
    g.form(CANVAS,Z,[(-.068,.087,.078,0,.008),(-.058,.098,.088,0,.009),
                      (-.020,.101,.089,-.001,.008),(.046,.097,.089,0,.008),
                      (.069,.095,.087,0,.006)],turn(-90,0,0))
    _box(g,BIND,(0,-59,0),(101,20,90),5)
    _box(g,WEB,(0,57,0),(102,30,92),5)
    _box(g,BLACK,(4,71,0),(92,11,89),2)
    _box(g,RUB,(9,76,0),(53,3,78))
    for z in (-28,28):
        _box(g,BIND,(-50,-1,z),(6,119,15))
        _box(g,BLACK,(-54,32,z),(5,19,22),1)
        _box(g,WEB,(-57,32,z),(2,9,15))
    _box(g,FE,(56,69,0),(27,19,65),2)
    # Exposed rounds use the same atlas as the other equipment, no extra
    # draw calls. Loop the belt towards the tray in a shallow catenary.
    path=[(-.015,.075),(-.008,.088),(.003,.100),(.016,.106),
          (.030,.109),(.044,.108),(.058,.107),(.072,.106)]
    g.ribbon(BLACK,[(x,y,0) for x,y in path],.026,axis=(0,0,1),thick=.009)
    for x,y in path:
        g.rod(BRASS,(x,y,-.034),(x,y,.014),.0054,7)
        g.rod(FE,(x,y,-.014),(x,y,.004),.0066,7,cap=False)
        g.rod(BLACK,(x,y,.014),(x,y,.033),.0045,7,end=.0013)


def feed_box(g):
    """First-person pouch. The feed is an opening, not a painted rectangle.

    Local mm: slot x -33..-11, z -38..38. The folded lining stops below
    the first round. Neither the lid nor the webbing crosses the slot.
    """
    g.form(CANVAS,Z,[(-.068,.087,.078,0,.008),(-.058,.098,.088,0,.009),
                      (-.020,.101,.089,-.001,.008),(.031,.099,.089,0,.006)],
           turn(-90,0,0))
    _box(g,BIND,(0,-59,0),(101,20,90),5)
    _box(g,BLACK,(0,32,0),(98,3,86),1)
    # Top welt and rim in four sections. Full-height dark walls inside the
    # well keep the carrier hidden until it rises above the rolled corners.
    for x,w in ((-42,18),(20,62)):
        _box(g,WEB,(x,50,0),(w,40,91),2)
        _box(g,BLACK,(x,72,0),(w,8,91),1.4)
        _box(g,RUB,(-33.6 if x<0 else -10.4,53,0),(1.2,39,76))
    for side in (-1,1):
        _box(g,WEB,(-22,50,side*42),(23,40,8),1)
        _box(g,BLACK,(-22,72,side*42),(23,8,8),1)
        _box(g,FE,(-22,76,side*41),(30,5,6),1)
        _box(g,FE,(-22+side*13,76,0),(4,5,78),1)
        _box(g,BIND,(-50,-1,side*28),(6,119,15))
        _box(g,BLACK,(-54,32,side*28),(5,19,22),1)
        _box(g,WEB,(-57,32,side*28),(2,9,15))
    _box(g,FE,(56,69,0),(27,19,65),2)
    _box(g,RUB,(21,76,0),(45,2,67),1)
    for z in (-27,27):
        _box(g,BIND,(24,77,z),(38,2,6))


def feed_link(g):
    """One complete cartridge and interleaved steel carrier, centred at zero."""
    spin(g,[(-.031,.0053,BRASS),(-.030,.0055,BRASS),(-.0294,.0047,BRASS),
            (-.028,.0047,FE),(-.027,.0055,BRASS),(.011,.0051,BRASS),
            (.014,.0038,BRASS),(.017,.0038,BRASS),(.018,.0035,BRASS),
            (.025,.0034,BRASS),(.031,.0008,BRASS)],y=0,n=10)
    g.rod(FE,(0,0,-.03115),(0,0,-.0308),.00255,9)
    g.rod(BRASS,(0,0,-.03136),(0,0,-.0311),.00195,9)
    # Two dark split bands, an embossed bridge and offset joining tabs.
    # The tabs nest without a solid ribbon passing through neighbouring links.
    for z in (-.015,.001):
        spin(g,[(z-.003,.0054,BLACK),(z-.0027,.0063,FE),
                (z+.0027,.0063,BLACK),(z+.003,.0054,FE)],
             y=0,n=9,back=False,front=False)
    _box(g,BLACK,(0,5.4,-7),(6,2,16),.55)
    _box(g,FE,(0,6.45,-7),(3,.5,8))
    _box(g,BLACK,(6.7,0,-7),(4.8,4,7))
    for z in (-13, -1):
        _box(g,FE,(-6.7,0,z),(4.6,4,4))
    g.rod(FE,(.007,0,-.013),(.007,0,-.001),.0016,6)

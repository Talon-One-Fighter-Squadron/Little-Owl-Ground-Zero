"""Clove six-shot launcher.

Rig distances are millimetres. Barrel and cylinder are coaxial with the
upper chamber at index zero. The side-opening carrier pivots about the thin
upper spindle and the cylinder indexes on its own axle inside the carrier.
"""
from math import pi, sin, cos
import numpy as np
from shapes import BLACK, FE, RUB, RED, AL, BRASS, turn
from section_arms import m, cast, plate, pad, pin, scope, spin
from support import part

SAND, POLY, SLEEVE, STEEL, GRIP = 32, 33, 35, 36, 37
PIVOT = (0,.148,.137)


def shell(g):
    # Local origin on the primer. The rim seats proud of the rear face.
    if not g.hi:
        g.rod(BRASS, (0,0,0), (0,0,.085), .019, 12)
        return
    spin(g, [(0,.0214,BRASS),(.002,.0214,BRASS),(.003,.0196,STEEL),
             (.040,.0196,BRASS),(.041,.019,BLACK),(.064,.019,GRIP),
             (.076,.014,GRIP),(.083,.004,GRIP)], y=0, n=12)
    g.rod(BLACK, (0,0,-.0003), (0,0,.001), .0073, 8)
    g.rod(AL, (0,0,-.0006), (0,0,0), .0056, 8)


def drum(g):
    if not g.hi:
        if g.mid:
            spin(g,[(-.056,.066,BLACK),(-.052,.072,POLY),(.049,.072,SAND),
                    (.056,.070,SLEEVE)],y=0,n=20)
        else:
            g.rod(SAND,(0,0,-.057),(0,0,.057),.071,8)
        return
    # Six contiguous sectors. The rear rim of each one wraps all the way
    # into its socket. Recessed black well floors stay visible when empty.
    for i in range(6):
        a=(i*2+3)*pi/6
        center=np.array([cos(a),sin(a),0])*.045
        t=np.linspace(-pi/6,pi/6,9)
        direction=np.column_stack((np.cos(t+a),np.sin(t+a),np.zeros(9)))
        r=.070+.0045*np.cos(6*t)-.0012*np.cos(12*t)
        side=direction*r[:,None]
        # Derivative of the lobe provides smooth normals up to each fillet.
        dr=-.027*np.sin(6*t)+.0144*np.sin(12*t)
        nr=direction*r[:,None]+dr[:,None]*direction[:,[1,0,2]]*[1,-1,0]
        nr/=np.linalg.norm(nr,axis=1)[:,None]
        for j in range(8):
            lo,hi=side[j],side[j+1]
            v,w=nr[j],nr[j+1]
            for z0,z1,r0,r1,color in [(-.056,-.053,.973,1.,POLY),
                                       (-.053,.051,1.,1.,SAND),
                                       (.051,.056,1.,.976,SLEEVE)]:
                g.face(color,[lo*r0+(0,0,z0),hi*r0+(0,0,z0),
                              hi*r1+(0,0,z1),lo*r1+(0,0,z1)],
                       [v,w,w,v] if r0==r1 else None)
            g.face(SLEEVE,[(0,0,.056),lo*.976+(0,0,.056),hi*.976+(0,0,.056)])
        # Border shared with each neighbour on the two sector radii.
        edge=np.vstack([side, np.outer([.84,.6,.38,0],side[-1]),
                       np.outer([.38,.6,.84],side[0])])*.973
        rays=edge-center
        rays/=np.linalg.norm(rays,axis=1)[:,None]
        last=edge+(0,0,-.056)
        for z,radius,col in [(-.056,.022,SLEEVE),(-.055,.0216,FE),
                             (-.053,.0216,STEEL),(-.052,.0203,BLACK),
                             (.038,.0203,RUB)]:
            row=center+rays*radius+(0,0,z)
            for j in range(len(row)):
                g.face(col,[last[j-1],row[j-1],row[j],last[j]])
            last=row
        g.face(RUB,last[::-1])
    spin(g,[(-.058,.013,BLACK),(-.056,.018,STEEL),(-.055,.019,BLACK)],y=0,n=12)
    g.rod(FE,(0,0,-.059),(0,0,-.057),.006,6)


def yoke(g,carried=False):
    # Rig origin at the upper pin. The carrier is a separate first-person
    # part so the spindle can swing out without spinning the front plate.
    y=-.086
    if not g.hi:
        g.rod(SLEEVE,(0,y,.056),(0,y,.070),.077,30)
        pad(g,POLY,(0,-10,64),(26,36,13))
        return
    if carried:
        spin(g,[(.056,.074,BLACK),(.060,.077,SAND),(.066,.077,SAND),
                (.071,.068,POLY)],y=y,n=14)
        pad(g,POLY,(0,-10,64),(26,36,13))
        g.rod(STEEL,(0,y,.070),(0,y,.079),.015,8)
        return
    spin(g,[(.0574,.073,BLACK),(.058,.076,POLY),(.060,.077,SAND),
            (.064,.077,SAND),(.065,.075,SLEEVE),(.067,.075,POLY),
            (.071,.068,SLEEVE)],y=y,n=36)
    cast(g,SAND,[(57,-25,6,23,3),(61,-34,11,32,4),(68,-42,11,32,4),
                 (71,-41,6,25,3)])
    g.rod(SLEEVE,(0,0,.056),(0,0,.072),.010,16)
    g.rod(STEEL,(0,0,.070),(0,0,.074),.0062,12)
    g.rod(FE,(0,0,.073),(0,0,.0745),.0035,6)
    for s in (-1,1):
        pin(g,16*s,-2,64,3.8)
        pad(g,SLEEVE,(s*12,-16,64),(5,18,10))
    spin(g,[(.070,.018,SLEEVE),(.0715,.018,SAND),(.072,.015,POLY),
            (.072,.009,BLACK),(.073,.009,STEEL)],y=y,n=16)
    g.rod(STEEL,(0,y,.056),(0,y,.060),.012,12)
    for j in range(6):
        a=j*pi/3
        x=.061*cos(a)
        u=y+.061*sin(a)
        g.rod(BLACK,(x,u,.070),(x,u,.072),.0038,8)
        g.rod(FE,(x,u,.071),(x,u,.0724),.0023,6)

def stock(g,eye):
    # Sliding stock with a perforated adjustment bar and open sling loop.
    if not g.hi:
        plate(g,POLY,[(-198,-8),(-178,5),(-110,85),(-198,85)],24)
        pad(g,SAND,(0,105,-128),(48,53,137))
        pad(g,RUB,(0,65,-203),(45,135,18))
        pad(g,BLACK,(0,110,-15),(30,29,99))
        return
    cast(g,RUB,[(-212,0,137,32,6),(-208,-4,141,43,8),
                (-200,-4,141,46,8),(-193,-2,138,42,8)])
    cast(g,POLY,[(-195,3,131,28,6),(-187,6,133,35,6),(-180,16,128,31,5)])
    # Rounded comb shoulders and the long black adjustment tube.
    spin(g,[(-.092,.016,BLACK),(-.062,.016,BLACK),(-.060,.017,STEEL),
            (-.051,.017,BLACK),(-.05,.015,STEEL),(.021,.015,BLACK)],
         y=.112,n=18 if eye else 10)
    cast(g,SAND,[(-196,72,126,43,7),(-191,69,133,56,11),
                 (-62,69,133,56,11),(-58,72,130,51,8)])
    for s in (-1,1):
        g.rod(SLEEVE,m((s*18,92,-194)),m((s*18,92,-60)),
              .0125,12 if eye else 8)
        g.rod(POLY,m((s*18,92,-61)),m((s*18,92,-58)),.012,10)
        if eye:
            pad(g,POLY,(s*28,114,-126),(1.3,1.5,120))
            for j in range(8):
                pad(g,SLEEVE,(s*28.3,115,-183+j*15),(1.1,1.5,8))
    # Leave a series of open slots visible in profile.
    plate(g,SLEEVE,[(-193,7),(-156,38),(-136,57),(-193,57)],17)
    plate(g,POLY,[(-157,22),(-101,61),(-127,61),(-157,42)],15)
    pad(g,SAND,(0,55,-143),(20,9,102))
    for j in range(8):
        pad(g,POLY,(0,65,-186+j*12),(19,14,4))
    pad(g,POLY,(0,67,-83),(21,18,27))
    pad(g,BLACK,(0,58,-78),(15,10,25))
    pad(g,STEEL,(0,43,-105),(10,22,10))
    pad(g,SLEEVE,(0,46,-115),(21,5,46),1)
    g.rod(BLACK,m((-11,40,-175)),m((11,40,-175)),.008,10)
    g.rod(FE,m((-11.5,40,-175)),m((11.5,40,-175)),.004,8)
    g.ribbon(STEEL,m([(0,137,-195),(0,137,-166),(0,134,-163),
                      (0,130,-163)]),.006,thick=.0035)
    if eye:
        for i in range(5):
            pad(g,GRIP,(0,25+18*i,-211),(30,4,3))


# Shared with FieldPrism.CloveShift. The sight rides on the fixed spindle,
# so the cylinder and its carrier can still swing underneath it.
SIGHT_SHIFT=(0.,.019,.116)

def saddle(g,eye):
    part(g,lambda item:scope(item,eye,0),SIGHT_SHIFT)
    if eye:
        g.compact_prism=True
        g.prism_shift=SIGHT_SHIFT
    if not g.hi:
        pad(g,BLACK,(0,156,134),(21,15,62))
        return
    # Split clamps under a short dovetail. Leave the middle of the pivot
    # visible along both sides and preserve clearance above the cylinder.
    for z in (112,157):
        spin(g,[((z-5)*.001,.010,STEEL),((z-4)*.001,.011,BLACK),
                ((z+4)*.001,.011,BLACK),((z+5)*.001,.010,STEEL)],y=.148,n=14 if eye else 10)
    cast(g,BLACK,[(101,157,161,14,1),(104,154,163,20,2),
                  (165,154,163,20,2),(168,157,161,14,1)])
    if eye:
        for z in (112,157):
            pin(g,-10,158,z,1.85,True)


def receiver(g,eye):
    # Firing group, rear plate and a relieved strip under the rotating body.
    if g.hi:
        # The slim diagonal runs straight back to the grip tang. Roll the
        # bottom edge up over the trigger and leave the stock tube exposed.
        cast(g,SAND,[(-13,72,79,38,2),(-8,60,81,39,2.5),
                     (-4,57,82.6,40,2.5),(1,57,84.6,40,2.5),
                     (12,60,89,40,2),(47,60,103,40,2),
                     (54,57,105.8,40,2),(62,49,109,38,3)])
        cast(g,BLACK,[(-21,104,121,26,3),(-17,100,126,32,4),
                      (-11,99,129,34,4),(24,99,129,34,4),
                      (30,99,124,30,3),(39,99.4,124,30,3),
                      (54,105.4,124,30,3),(59,107.4,121,24,3)])
    else:
        plate(g,SAND,[(-15,78),(61,109),(65,57),(-6,57)],39)
        pad(g,BLACK,(0,113,6),(30,27,103))
    # A recessed shoe carries the stock knuckle at the front of the
    # sloping web. Keep the back half open above the grip.
    plate(g,BLACK,[(35,98),(35,103),(60,113),(60,108)],23)
    plate(g,SLEEVE,[(48,115),(54,115),(62,145),(45,145)],17)
    if g.hi:
        spin(g,[(.022,.006,BLACK),(.024,.009,STEEL),(.031,.009,SAND),
                (.193,.009,SAND),(.198,.008,BLACK)],y=.148,n=16 if eye else 10)
        g.rod(BLACK,(0,.062,.066),(0,.062,.076),.073,30 if eye else 22)
        g.rod(SLEEVE,(0,.062,.059),(0,.062,.068),.071,28 if eye else 20)
    else:
        g.rod(SAND,(0,.148,.022),(0,.148,.198),.009,12)
        g.rod(SLEEVE,(0,.062,.059),(0,.062,.076),.073,28)
    pad(g,SLEEVE,(0,30,65),(25,102,11))
    pad(g,SLEEVE,(0,-21,136),(27,4,147))
    pad(g,POLY,(0,29,213),(24,100,11))
    if not g.hi:return
    for s in (-1,1):
        pin(g,s*17.2,113,-6,4,eye)
        pin(g,s*17.2,113,15,6,eye)
        pin(g,s*15.4,115,44,3,eye)
        # Low disc and a rounded thumb tab tucked into the bevel.
        g.rod(BLACK,m((s*19,70,12)),m((s*23,70,12)),.0056,14 if eye else 8)
        pin(g,s*23.4,70,12,2.9,eye)
        plate(g,BLACK,[(-4,67),(-4,71),(10,73),(10,68)],3,s*21)
        g.rod(BLACK,m((s*19,69,-3)),m((s*23,69,-3)),.0034,10)
        pad(g,RED,(s*20,62,6),(.8,2,1.8))
        pad(g,FE,(s*20,79,12),(.8,1.8,1.8))
        if eye:
            pin(g,s*20.1,86,31,2.2,True)
    g.rod(BLACK,(0,.148,.096),(0,.148,.099),.0098,12)
    g.rod(STEEL,(0,.148,.183),(0,.148,.188),.0097,12)
    # A narrow paddle hinges flush along the raised edge of the plate.
    plate(g,POLY,[(42,85),(42,90),(59,93),(61,85)],4,-20)
    pin(g,-22.4,88,46,2.3,eye)
    if eye:
        for i in (0,1):
            pad(g,SAND,(0,-18,171+18*i),(23,4,11))
    # Reinforced front key joins the skid to the barrel with a small
    # semicircular cut above it for the plate retaining nut.
    plate(g,POLY,[(211,30),(216,11),(226,53),(226,65),(211,65)],19)
    pad(g,BLACK,(0,61,220),(22,12,20))


def grips(g,eye):
    if not g.hi:
        pad(g,RUB,(0,12,300),(33,108,42))
        pad(g,RUB,(0,10,-4),(32,110,40),r=(21,0,0))
        plate(g,GRIP,[(-27,71),(-14,78),(20,57),(14,34),(-9,40)],34)
        pad(g,BLACK,(0,21,41),(12,5,46))
        return
    origin=(0,.009,-.010)
    tilt=turn(113,0,0)
    # Rounded black beavertail rises behind the selector and blends
    # into the palm swell below the firing group.
    # Horizontal sections let the backstrap, neck and upper tang run
    # into one another without a straight joint across the palm.
    contour=[(78.5,-16,-12,31,1),(75,-24,-10,35,2),(72,-28,-8,36,3),
             (68,-29,-5,36,4),(63,-27,0,36,4),(59,-25,9,36,4),
             (56,-24,16,36,5),(51,-22,19,35,5),(39,-21,19,33,6),
             (33,-22,18,32,6),(28,-23,15,32,6),(23,-25,11,32,6),
             (14,-29,8,33,7),(0,-36,3,34,7),(-18,-44,-5,34,8),
             (-34,-52,-12,36,7),(-37,-52,-14,36,6)]
    if not eye:
        contour=[contour[i] for i in (0,2,3,5,7,9,11,13,15,16)]
    g.form(GRIP,(0,0,0),m([(-y,w,b-a,(a+b)*.5,ch)
                           for y,a,b,w,ch in contour]),turn(90,0,0))
    g.form(RUB,(0,-.039,-.033),m([(-5,38,44,0,6),(-3,39,46,0,7),
                                  (2,39,46,0,7),(4,34,41,0,6)]),turn(96,0,0))
    for s in (-1,1):
        g.form(BLACK,(s*.016,.009,-.010),m([(-19,2,13,0,.5),(-10,3,21,0,1),
               (25,4,22,0,1),(40,3,17,0,1)]),tilt)
        if eye:
            for j in range(10):
                z=-9+4.5*j
                g.box(GRIP,np.array(origin)+tilt@m((s*17.7,0,z)),
                      m((1.8,18,2.15)),tilt@turn(-13,0,0))
    # Thin bent guard leaves a real open trigger window.
    g.ribbon(BLACK,m([(0,54,17),(0,30,20),(0,22,25),(0,20,30),
                      (0,20,59),(0,25,62)]),.010,thick=.003)
    g.ribbon(BLACK,m([(0,60,43),(0,47,37),(0,40,37),(0,33,41)]),
             .007,thick=.0045)
    from tern import vertical
    from section_arms import drive_wall
    part(g,lambda item:vertical(item,eye),(0,-.025,.085))
    if eye:
        # Join the recessed screw faces to the same two full-length
        # clamping bolts used by the other first-person section grips.
        for dz in (-10,10):
            g.rod(BLACK,m((-24.9,56,300+dz)),m((24.9,56,300+dz)),.0051,8)
    else:
        for dz in (-10,10):
            for s in (-1,1):
                drive_wall(g,s*24,56,300+dz,s,6.9,6)

def handguard(g,eye):
    if not g.hi:
        spin(g,[(.208,.034,SLEEVE),(.384,.034,SAND),(.384,.022,BLACK),
                (.446,.022,BLACK)],n=20)
        pad(g,BLACK,(0,142,300),(22,11,162))
        pad(g,BLACK,(0,67,300),(21,22,162))
        for s in (-1,1):
            pad(g,BLACK,(s*32,107,298),(11,21,166))
        return
    n=32 if eye else 12
    spin(g,[(.207,.023,STEEL),(.210,.025,BLACK),(.220,.025,STEEL),
            (.223,.022,BLACK),(.392,.022,BLACK),(.439,.022,STEEL),
            (.440,.024,BLACK),(.445,.024,BLACK),(.446,.023,STEEL),
            (.446,.0198,FE),(.444,.0195,BLACK),(.342,.0195,RUB)],
            n=n)
    # Sixteen slots in the sloping shoulders. They are cut all the way
    # through on the first-person guard, exposing the black inner barrel.
    center=np.array([0,.107,0])
    for a in (45,135,225,315):
        frame=turn(0,0,a)
        def patch(x,w,z,d):
            g.box(SAND,center+frame@m((x,32,z)),m((w,3.2,d)),frame)
        if eye:
            patch(-11,7,300,168)
            patch(11,7,300,168)
            start=216
            for z in [225,235,245,265,275,285,305,315,325,345,355,365,375]:
                patch(0,15,(start+z-2.4)*.5,z-start-2.4)
                start=z+2.4
            patch(0,15,(start+384)*.5,384-start)
            for z in (255,295,335):
                g.rod(STEEL,center+frame@m((0,33.3,z)),center+frame@m((0,34.2,z)),.0028,8)
        else:
            patch(0,29,300,168)
            for z in (227,240,253,277,290,303,327,340,353,366):
                g.face(RUB,[center+frame@m((x,33.9,z+d))
                            for x,d in [(-7,2.5),(7,2.5),(7,-2.5),(-7,-2.5)]])
    # Black slotted accessory rails meet the shoulders at their flat lands.
    for a in (0,90,180,270):
        frame=turn(0,0,a)
        g.box(BLACK,center+frame@m((0,32,300)),m((27,6,168)),frame)
        for z in range(220,384,10 if eye else 16):
            g.box(BLACK,center+frame@m((0,37,z)),m((22,5,6 if eye else 10)),frame)
    for s in (-1,1):
        for z in (244,291,358):
            pin(g,s*39.5,107,z,3.5,eye)
        if eye:
            for z in (307,331):
                g.rod(STEEL,m((s*39,110,z)),m((s*41,110,z)),.004,8)
            g.ribbon(STEEL,m([(s*39,110,307),(s*44,110,311),
                     (s*45,110,326),(s*39,110,331)]),.005,(0,1,0),.0025)
    # Moulded transition between front bearing and the rail.
    cast(g,SAND,[(209,66,150,44,7),(212,65,153,49,7),
                 (217,69,148,47,7),(220,74,145,35,6)])
    pad(g,BLACK,(0,67,300),(29,7,54))
    if eye:
        for s in (-1,1):
            pin(g,24*s,99,214,4.6,True)


def launcher(g,eye,fore):
    if not g.mid:
        pad(g,SAND,(0,105,-125),(46,52,153))
        pad(g,POLY,(0,60,-199),(40,135,24))
        pad(g,BLACK,(0,112,0),(31,27,120))
        plate(g,SAND,[(-16,78),(60,110),(67,56),(-9,56)],34)
        pad(g,SAND,(0,140,134),(20,29,168))
        pad(g,BLACK,(0,107,332),(54,66,229))
        pad(g,BLACK,(0,185,134),(35,64,91))
        plate(g,GRIP,[(-29,71),(-14,78),(17,56),(-14,-42),(-54,-38)],33)
        pad(g,RUB,(0,19,300),(34,122,42))
        return
    stock(g,eye)
    receiver(g,eye)
    grips(g,eye)
    if not eye:
        part(g,lambda item:yoke(item,True),PIVOT)
    handguard(fore if eye else g,eye)
    saddle(g,eye)

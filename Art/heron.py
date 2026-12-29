"""Heron. Local hero model and three independent world silhouettes.
All pieces share the infantry atlas, receiver pivot and existing hand sockets.
"""
from shapes import *
from forge import hull, profile, screw, spin, face_glass
from forge import slot
BRONZE,OXIDE,COMB=35,36,37

def ocular(g,y):
    # Put real coated glass between the retaining ring and the temporary
    # black pupil. All of it belongs to the original fore mesh, which goes
    # away at eye relief. Leave the sight axis and the open lip untouched.
    n=56
    def sample(i,r):
        a=2*pi*i/n
        u,v=r*cos(a),r*sin(a)
        return ((.01925*u,y+.01925*v,-.09912+.00091*r*r),
                unit((.19*u+.035,.19*v+.11,-1)),
                (.52+.413*u+.178*v,.56+.374*v-.171*u))
    # Panel 14 is the existing cool, multicoated glass strip. A shallow
    # crown catches a sky reflection above the darker reflected ground.
    ring=[sample(i,1.) for i in range(n)]
    for i in range(n):
        p,normal,uv=zip(sample(0,0.),ring[i],ring[i-1])
        g.face(30,p,normal,uv)
    for side in (-1,1):
        g.rod(RUB,(side*.0181,y,-.09816),(side*.0181,y,-.0994),.0019,5)

def saddle(g):
    # The first rail tooth is at -2 mm. The rear jaw starts *on* it;
    # the short swept web above it carries the rear ring back to z=1 mm.
    # Two independent feet wrap the dovetail, joined by a narrow spine.
    body(g,COMB,[(0,150.75,153,19,.65),(7,150.75,155,23,1.2),
                 (24,150.75,154.5,19,1.1),(66,150.75,154.5,19,1.1),
                 (86,150.75,155,23,1.2),(95,150.75,153,19,.65)])
    for z,foot in ((1,9),(83,83)):
        for side in (-1,1):
            plate(g,BLACK,[(foot-9,149),(foot-6,146),(foot+6,146),
                (foot+9,149),(foot+9,155),(foot-9,155)],4.2,side*12)
            # A chamfered fastener with a dark hex socket on each clamp.
            p=np.array((side*.014,.1545,foot*.001))
            axis=np.array((side,0,0))
            g.rod(RUB,p,p+axis*.0009,.0047,8,cap=False)
            g.rod(OXIDE,p+axis*.0009,p+axis*.0027,.0041,6,end=.0036)
            g.face(RUB,[p+axis*.00287+np.array([0,.00182*cos(j*pi/3),.00182*sin(j*pi/3)])
                        for j in range(6)][::side])
        body(g,COMB,[(foot-10,152.5,156,24,1),(foot-7,151.8,160,29,1.55),
                     (foot+7,151.8,160,29,1.55),(foot+10,152.5,156,24,1)])
        body(g,BLACK,[(z-9,171,176,16,1.5),(foot-3,157.5,179,22,2.5),
                      (foot+4,157.5,179,22,2.5),(z+15,169,172,17,1)])
        for side in (-1,1):
            screw(g,.01106*side,.166,(foot+.5)*.001,.0028,OXIDE,10)

def turret(g,origin,axis,r,length,teeth):
    # A closed, lobed adjustment cap. A single chamfer joins the knurl to
    # the milled end, without stacked coplanar disks under the rim.
    o=np.array(origin)
    axis=np.array(axis)
    phase=np.arange(teeth*2)*pi/teeth
    normals=np.stack((np.cos(phase),np.sin(phase),phase*0),axis=1)@frame(axis).T
    base=o+r*normals*np.where((np.arange(2*teeth)%2)[:,None],.957,1)
    ends=base+axis*length
    face=o+axis*(length+.00056)+.89*r*normals
    for i in range(len(base)):
        g.face(COMB if i%2 else BLACK,[base[i-1],base[i],ends[i],ends[i-1]])
        g.face(RUB,[o,base[i],base[i-1]])
        g.face(BLACK,[ends[i-1],ends[i],face[i],face[i-1]])
    g.face(COMB,face)
    p=o+axis*(length*.5)
    g.rod(RUB,p-axis*.00026,p+axis*.00026,r*1.004,teeth,cap=False)

def scope(g,close):
    # Recessed blue-black glass behind a moulded rubber eyecup, separate
    # magnification collar, saddle, two clamp rings and a flared objective.
    y=.195
    if not g.mid:
        g.box(BLACK,(0,.166,.047),(.030,.071,.105))
        g.box(BLACK,(0,.195,.022),(.037,.035,.254))
        g.box(BLACK,(0,.195,.168),(.054,.057,.056))
        return
    if not close:
        # Keep both light wells, the open space between the split mounts
        # and the eyepiece throw lever in the observer's silhouette.
        rows=[(-.097,.019,RUB),(-.104,.019,RUB),(-.104,.0235,OXIDE),
              (-.091,.0235,RUB),(-.087,.021,FE),(-.055,.021,BLACK),
              (-.053,.023,OXIDE),(-.033,.023,OXIDE),(-.030,.021,FE),
              (-.015,.0158,BLACK)]
        if not g.hi:
            rows=[(-.096,.019,RUB),(-.104,.023,RUB),(-.033,.023,BLACK),(-.015,.016,FE)]
        for z in (.001,.083):
            if g.hi:
                rows.extend([(z-.010,.016,BLACK),(z-.010,.021,OXIDE),
                             (z+.010,.021,BLACK),(z+.010,.016,FE)])
            else:
                rows.extend([(z-.009,.016,BLACK),(z-.009,.021,OXIDE),
                             (z+.009,.021,BLACK),(z+.009,.016,FE)])
            g.box(FE,(0,.161,z),(.039,.017,.028))
            g.box(BLACK,(0,.175,z),(.026,.021,.020))
            if g.hi:
                g.box(OXIDE,(0,y,z),(.050,.010,.021))
                for side in (-1,1):screw(g,.0196*side,.161,z,.005,OXIDE,7)
        rows.extend([(.104,.0158,BLACK),(.154,.032,BLACK),(.193,.032,BLACK),
                     (.196,.031,OXIDE),(.196,.028,FE),(.188,.028,RUB)])
        spin(g,rows,y,n=14,back=False,front=False)
        for z,r,sign in ((-.0974,.0192,-1),(.1882,.0282,1)):
            if g.hi:face_glass(g,z,y,0,r,sign,14)
            else:
                g.face(GLASS,[(r*cos(j*pi/4),y+r*sin(j*pi/4),z) for j in range(8)][::sign])
        g.rod(BLACK,(0,y,.042),(0,y+.040,.042),.017,12)
        g.rod(BLACK,(-.037,y,.042),(.038,y,.042),.015,12)
        if g.hi:
            g.box(FE,(0,y,.042),(.039,.039,.039))
            g.rod(OXIDE,(0,y+.025,.042),(0,y+.039,.042),.018,12,cap=False)
            g.rod(OXIDE,(.027,y,.042),(.038,y,.042),.016,12,cap=False)
            screw(g,.0382,y,.042,.009,EDGE,9)
            screw(g,-.0372,y,.042,.009,OXIDE,9)
            g.bar(OXIDE,(-.011,y+.019,-.043),(-.019,y+.032,-.043),.008,.009)
        return
    # Distinct rolled lips and inner steps leave no gaps at grazing angles.
    # The ocular occupies most of the screen. Keep the fine bevels here,
    # independent of the distant silhouette and the objective behind it.
    spin(g,[(-.097,.019,RUB),(-.100,.019,RUB),(-.1004,.0194,BLACK),
        (-.1012,.0194,COMB),(-.1014,.0191,OXIDE),(-.1027,.0191,RUB),
        (-.1044,.0197,COMB),(-.105,.0203,BLACK),(-.105,.0218,COMB),
        (-.1045,.0226,RUB),(-.103,.0235,RUB),(-.094,.0235,RUB)],
        y,n=112,back=False,front=False)
    # Reserve the satin oxide for rolled transitions and the narrow wear
    # lands. Broad flats use the neutral low-gloss charcoal in panel six.
    spin(g,[(-.094,.0235,RUB),(-.092,.022,RUB),(-.084,.022,COMB),(-.082,.021,BLACK),(-.055,.021,COMB),(-.053,.023,BLACK),
        (-.033,.023,RUB),(-.031,.021,OXIDE),(-.026,.021,COMB),(-.015,.0158,COMB),
        (.102,.0158,COMB),(.107,.016,BLACK),(.150,.031,COMB),(.156,.032,COMB),
        (.186,.032,COMB),(.187,.031,BLACK),(.189,.032,RUB),(.196,.032,COMB),
        (.197,.031,OXIDE),(.197,.029,BLACK),(.189,.029,RUB)],y,n=40,back=False,front=False)
    ocular(g,y)
    face_glass(g,.1893,y,0,.0293,1,44)
    for j in range(44):
        a=2*pi*j/44
        g.box(COMB,(.0231*sin(a),y+.0231*cos(a),-.043),(.00195,.0014,.016),(0,0,-math.degrees(a)))
    g.bar(BLACK,(-.011,y+.019,-.043),(-.014,y+.026,-.043),.008,.009,.0014)
    for j in range(-11,12):
        a=j*.128
        g.box(INK if j%3==0 else STONE,(.02115*sin(a),y+.02115*cos(a),-.064),
              (.00058,.00042,.009 if j%3==0 else .004),(0,0,-math.degrees(a)))
    g.rod(COMB,(-.037,y,.042),(-.038,y,.042),.0145,28)
    saddle(g)
    for z in (.001,.083):
        spin(g,[(z-.010,.016,BLACK),(z-.010,.020,COMB),(z-.009,.021,OXIDE),
                (z+.009,.021,COMB),(z+.010,.020,BLACK),(z+.010,.016,COMB)],y,n=26,back=False,front=False)
        for s in (-1,1):
            g.box(BLACK,(s*.021,y,z),(.009,.012,.020),edge=.001)
            for dz in (-.005,.005):
                g.rod(FE,(s*.022,y+.005,z+dz),(s*.022,y+.008,z+dz),.0032,10)
                g.rod(RUB,(s*.022,y+.008,z+dz),(s*.022,y+.0083,z+dz),.0016,6)
    g.box(COMB,(0,y,.042),(.039,.039,.039),edge=.005)
    g.rod(COMB,(0,y+.017,.042),(0,y+.026,.042),.017,28,cap=False)
    turret(g,(0,y+.026,.042),(0,1,0),.018,.015,34)
    g.rod(COMB,(-.031,y,.042),(.027,y,.042),.015,28,cap=False)
    turret(g,(.026,y,.042),(1,0,0),.016,.012,26)
    g.rod(BLACK,(-.029,y,.042),(-.037,y,.042),.016,28)
    screw(g,-.0381,y,.042,.006,BLACK,12)
    for j in range(40):
        a=j*pi/20
        g.box(INK if j%5==0 else STONE,(.0172*sin(a),y+.022,.042+.0172*cos(a)),
            (.00064,.005 if j%5==0 else .002,.00048),(0,math.degrees(a),0))

def action(g,close):
    # The spindle and the swept handle pull back together past the port.
    if close:
        spin(g,[(-.036,.012,FE),(-.035,.013,OXIDE),(-.012,.013,OXIDE),(-.009,.012,FE),
            (.084,.012,EDGE),(.086,.012,BLACK),(.090,.012,OXIDE),(.108,.012,FE),
            (.111,.011,EDGE)],y=.107,x=.004,n=24)
        for j in range(6):
            theta=pi*j/3
            x=.004+.012*cos(theta)
            y=.107+.012*sin(theta)
            g.rod(OXIDE,(x,y,.012),(x,y,.078),.0009,5)
    g.rod(FE,(.010,.108,.012),(.037,.107,.006),.007,12 if close else 8)
    g.rod(BLACK,(.034,.107,.006),(.056,.083,-.002),.006,12 if close else 8)
    g.rod(BLACK,(.052,.088,0),(.068,.069,-.009),.010,14 if close else 10,end=.014)
    if close:
        g.rod(FE,(.068,.069,-.009),(.071,.066,-.010),.014,20,end=.012)
        for j in range(3):
            c=np.array([.059,.080,-.004])+j*np.array([.0028,-.0032,-.0014])
            g.rod(RUB,c,c+[.0012,-.0014,-.0006],.0125+j*.0006,18,cap=False)

# Elevations below are drawn in local millimetres, positive Z forward.
# The scope, action, magazine, gloves and butt all use the original rig origin.
def plate(g,material,outline,width,x=0):
    profile(g,[(z*.001,y*.001) for z,y in outline],material,width*.001,x*.001)

def body(g,material,rows,x=0):
    hull(g,material,[[v*.001 for v in r] for r in rows],x*.001)

def pin(g,side,z,y,outer,r):
    x=outer*.001*side
    g.rod(RUB,(x-side*.0015,y*.001,z*.001),(x,y*.001,z*.001),.001*r,12)
    screw(g,x+side*.0002,y*.001,z*.001,.00078*r,OXIDE,10)

def world_pin(g,side,z,y,outer,r):
    # Flush outer head and dark, inset hex. Unlike floating dot decals
    # the recess and the socket share their boundary.
    x=side*outer*.001
    def ring(size,d):
        return [(x+side*d*.001,(y+size*cos(i*pi/3))*.001,
                 (z+size*sin(i*pi/3))*.001) for i in range(6)][::side]
    a,b=ring(r,.3),ring(.54*r,.05)
    for j in range(6):g.face(OXIDE,[a[j-1],a[j],b[j],b[j-1]])
    g.face(RUB,b)

def stock(g,close):
    if not g.hi:
        body(g,RUB,[(-225,-5,100,32,4),(-206,-4,104,36,6)])
        plate(g,BRONZE,[(-208,-3),(-195,-2),(-183,35),(-184,102),(-208,103)],29)
        g.box(BRONZE,(0,.032,-.171),(.025,.012,.057))
        plate(g,BRONZE,[(-151,32),(-141,26),(-127,56),(-139,56)],25)
        g.box(BRONZE,(0,.059,-.130),(.027,.012,.127))
        g.box(BRONZE,(0,.099,-.130),(.029,.013,.127))
        g.box(BRONZE,(0,.079,-.159),(.023,.039,.009))
        g.box(BRONZE,(0,.079,-.088),(.024,.039,.017))
        g.box(COMB,(0,.092,-.127),(.032,.060,.020))
        body(g,COMB,[(-179,121,129,35,3),(-165,116,137,42,7),
                     (-88,116,137,42,7),(-77,120,129,35,4)])
        body(g,BRONZE,[(-76,57,106,34,4),(-60,56,112,39,4)])
        return
    # The recoil pad rises to the top of the slim rear frame. The negative
    # spaces in the frame remain open from both sides and on the middle LOD.
    body(g,RUB,[(-225,-2,100,29,5),(-223,-5,103,35,6),(-212,-4,104,36,6)])
    body(g,COMB,[(-213,-4,104,36,5),(-207,-4,104,36,5),(-202,-2,102,31,4)])
    plate(g,BRONZE,[(-203,-3),(-194,-2),(-187,32),(-186,101),(-203,103)],29)
    plate(g,BRONZE,[(-198,25),(-144,26),(-138,32),(-142,37),(-198,39)],25)
    plate(g,BRONZE,[(-197,33),(-174,33),(-166,41),(-170,55),(-193,55)],26)
    plate(g,BRONZE,[(-146,28),(-125,53),(-126,60),(-137,58),(-152,35)],24)
    body(g,BRONZE,[(-197,52,60,26,2),(-152,53,60,27,2),(-70,56,66,28,2)])
    body(g,BRONZE,[(-198,93,104,27,2),(-83,94,105,30,2),(-64,91,106,33,3)])
    plate(g,BRONZE,[(-195,83),(-126,82),(-119,88),(-195,89)],21)
    plate(g,BRONZE,[(-184,57),(-156,56),(-151,62),(-152,67),(-183,67)],24)
    plate(g,BRONZE,[(-161,36),(-154,36),(-151,98),(-159,101)],23)
    plate(g,BRONZE,[(-132,58),(-121,58),(-118,98),(-131,98)],25)
    plate(g,BRONZE,[(-122,77),(-86,78),(-84,85),(-123,84)],26)
    plate(g,BRONZE,[(-94,59),(-73,59),(-69,102),(-84,102)],29)
    # A centre riser and an overhanging, contoured cheek saddle.
    plate(g,COMB,[(-135,79),(-117,79),(-114,109),(-141,109)],32)
    plate(g,COMB,[(-141,107),(-114,107),(-87,121),(-166,121)],32)
    body(g,COMB,[(-179,121,129,35,3),(-175,117,135,40,6),(-165,116,137,42,7),
                 (-88,116,137,42,7),(-80,118,135,39,6),(-77,120,129,35,4)])
    body(g,BRONZE,[(-74,57,106,34,4),(-68,55,110,39,4),(-60,56,112,39,4)])
    g.rod(BRONZE,(-.019,.056,-.064),(-.019,.108,-.064),.007,12)
    if g.hi:
        for s in (-1,1):
            fastener=pin if close else world_pin
            fastener(g,s,-126,89,17.4 if close else 16.0,5.6)
            fastener(g,s,-93,64,15.4 if close else 14.5,6.2)
            fastener(g,s,-178,46,14.4 if close else 13.0,5)
        if close:
            for y in (61,74,89,103):
                g.rod(OXIDE,(-.019,y*.001,-.064),(-.019,y*.001+.0014,-.064),.00735,12)
            for j in range(5):
                g.box(OXIDE,(0,.024,-.187+j*.008),(.018,.004,.004))
            for j in range(9):
                g.box(BLACK,(0,.005+j*.011,-.225),(.027,.005,.0015),edge=.0005)
            for s in (-1,1):
                g.box(BLACK,(s*.0135,.072,-.127),(.002,.026,.004),edge=.0007)
                pin(g,s,-77,88,16,4.5)
                pin(g,s,-76,74,16,4.5)
                g.rod(FE,(s*.009,.075,-.190),(s*.009,.075,-.125),.002,8)

def lower(g,close):
    if not g.hi:
        plate(g,BRONZE,[(-61,55),(4,50),(56,50),(162,72),(162,91),(-61,91)],36)
        plate(g,BRONZE,[(-35,-43),(-11,-46),(14,52),(-21,58)],34)
        plate(g,BRONZE,[(56,29),(62,24),(83,48),(83,89),(56,89)],40)
        plate(g,BRONZE,[(83,48),(144,58),(167,79),(167,89),(83,89)],40)
        g.box(BRONZE,(0,.015,.033),(.012,.005,.054))
        g.box(BRONZE,(0,.034,.057),(.012,.042,.005))
        g.box(BRONZE,(0,.034,.009),(.012,.042,.005))
        g.box(BLACK,(0,.040,.034),(.007,.025,.004))
        g.rod(OXIDE,(-.021,.067,.010),(.021,.067,.010),.005,10)
        for side in (-1,1):
            g.bar(BLACK,(side*.021,.067,.010),(side*.021,.059,-.005),.005,.004)
        return
    # The heel rolls forward into the underside of the receiver. A hollow
    # trapezoidal bow separates the swept grip from the angled magazine well.
    body(g,BRONZE,[(-61,55,91,34,4),(-21,58,91,36,3),(-9,56,91,37,3),
                   (4,50,91,36,3),(56,50,91,36,3),(162,72,91,36,3)])
    plate(g,BRONZE,[(-26,31),(8,28),(14,52),(-21,58)],33)
    # Elliptical sections create a curved backstrap and a small palm swell.
    g.form(BRONZE,(0,0,-.012),[(-.031,.034,.038,.005,.009),(-.020,.033,.038,.004,.009),
                    (.018,.034,.041,.002,.010),(.045,.035,.046,.002,.009),
                    (.052,.038,.051,.002,.008),(.056,.038,.051,.002,.008)],
           turn(104,0,0))
    if g.hi:
        for s in (-1,1):
            plate(g,BRONZE,[(-35,-43),(-10,-48),(5,15),(-20,21)],1,s*16.8)
            if close:
                for j in range(17):
                    y=-.040+j*.00335
                    z=-.012+.245*y
                    g.bar(BRONZE,(s*.0175,y,z-.011),(s*.0175,y-.003,z+.009),.00086,.0011)
    path=[(0,.051,.012),(0,.021,.010),(0,.014,.020),(0,.014,.052),
          (0,.019,.059),(0,.041,.060),(0,.054,.057)]
    g.ribbon(BRONZE,path,.012,thick=.004)
    g.ribbon(BLACK,[(0,.051,.039),(0,.044,.035),(0,.032,.034),(0,.025,.039)],.007,thick=.004)
    # Recessed flats follow the raked lower edge. Keep both ends open
    # around the separately animated magazine during its downward travel.
    body(g,BRONZE,[(56,29,87,35,2),(62,24,88,40,3),(70,35,88,41,3),
                   (83,48,88,41,3),(144,58,88,41,3),(151,71,88,38,3),(167,79,88,35,3)])
    g.box(BLACK,(0,.035,.055),(.017,.023,.006),(16,0,0),.001)
    if not g.hi:return
    for s in (-1,1):
        g.rod(OXIDE,(s*.017,.067,.010),(s*.021,.067,.010),.005,12 if close else 8)
        g.bar(BLACK,(s*.021,.067,.010),(s*.021,.059,-.005),.005,.004)
        if not close:continue
        for z,paint in ((.022,RED),(-.002,INK)):
            g.rod(paint,(s*.017,.074,z),(s*.0184,.074,z),.0012,8)
        for j in range(3):
            z=74+j*24
            for y in (66,77):
                plate(g,BRONZE,[(z,y-3),(z+18,y-3),(z+20,y),(z+18,y+4),(z,y+4),(z-1,y)],
                      .6,s*20.6)
                plate(g,17,[(z+1,y-2),(z+17,y-2),(z+18,y),(z+17,y+3),(z+1,y+3)],
                      .35,s*21.0)
        pin(g,s,146,74,21.7,4)
        pin(g,s,42,66,19,2.5)

def opening_row(g,side,y):
    # The top and bottom scallops are genuine openings. Split the outside
    # surface into strips so the corners and the returns shade independently.
    r=.0031
    xa,xb=.0196*side,.0165*side
    def quad(p):
        g.face(BRONZE,p if side<0 else p[::-1])
    def strip(za,zb,lo,hi):
        quad([(xa,lo,za),(xa,lo,zb),(xa,hi,zb),(xa,hi,za)])
    start=.239
    for j in range(11):
        a=.257+j*.0236
        b=a+.0108
        strip(start,a-r,y-r,y+r)
        for z,d in ((a,-1),(b,1)):
            curve=[(z+d*r*cos(t),y+r*sin(t)) for t in np.linspace(-pi/2,pi/2,7)]
            for (u,l),(v,h) in zip(curve,curve[1:]):
                wall=[(xa,l,u),(xb,l,u),(xb,h,v),(xa,h,v)]
                # The inner face points toward the centre of each cut.
                g.face(BRONZE,wall if side*d<0 else wall[::-1])
                rim=[(xa,l,z+d*r),(xa,l,u),(xa,h,v),(xa,h,z+d*r)]
                if abs(u-z-d*r)<1.e-7:rim.pop(1)
                if abs(v-z-d*r)<1.e-7:rim.pop(-2)
                g.face(BRONZE,rim if d*side>0 else rim[::-1])
        start=b+r
    strip(start,.523,y-r,y+r)

def ventilated(g):
    # Both rows are cut out of the wall. A single dark backing reads
    # through each row, without any stacked decal faces to fight at range.
    body(g,BRONZE,[(165,81,138,41,5),(194,84,135,39.2,4),(239,84,135,39.2,4)])
    def point(x,y,z):return (x*.001,y*.001,z*.001)
    for side in (-1,1):
        x=19.6*side
        def wall(a,b,lo,hi):
            g.face(BRONZE,[point(x,lo,a),point(x,lo,b),point(x,hi,b),point(x,hi,a)][::-side])
        for low,high in ((88,92),(98,119),(125,131)):
            wall(239,523,low,high)
        for y in (95,122):
            # The end facets cut off the four corners of the stamped holes.
            start=239
            for j in range(11):
                a=254+j*23.6
                b=a+16.8
                wall(start,a,y-3,y+3)
                if g.hi:
                    for z,d in ((a,1),(b,-1)):
                        for edge in (1,-1):
                            p=point(x,y+edge*3,z)
                            q=point(x,y+edge*3,z+d*2.2)
                            r=point(x,y+edge*.8,z)
                            g.face(BRONZE,[p,q,r][::side*d*edge])
                start=b
            wall(start,523,y-3,y+3)
        # Match returns to the upper and lower roll on both sides.
        for y,sign in ((88,-1),(131,1)):
            a=point(x,y,239);b=point(x,y,523)
            c=point(15.6*side,y+4*sign,523);d=point(15.6*side,y+4*sign,239)
            g.face(BRONZE,[a,b,c,d][::-side*sign])
    for y,sign in ((84,-1),(135,1)):
        g.face(BRONZE,[point(x,y,z) for x,z in
            ((-15.6,239),(-15.6,523),(15.6,523),(15.6,239))][::sign])
    g.box(RUB,(0,.1085,.381),(.0368,.039,.284))

def handguard(g,close):
    # The flat centre section is flush with the receiver. Rounded side vents
    # and short accessory rails leave a clear seat for the support hand.
    if close:
        for s in (-1,1):
            opening_row(g,s,.095)
            opening_row(g,s,.122)
            g.box(BRONZE,(s*.018,.1085,.381),(.0032,.0208,.284))
            g.box(RUB,(s*.014,.108,.381),(.003,.036,.285))
        for lo,hi in ((.084,.0919),(.1251,.135)):
            body(g,BRONZE,[(239,lo*1000,hi*1000,39.2,3),(523,lo*1000,hi*1000,39.2,3)])
        body(g,BRONZE,[(165,81,138,41,5),(194,84,135,39.2,4),(239,84,135,39.2,4)])
    else:ventilated(g)
    body(g,BRONZE,[(523,84,135,39.2,4),(533,84,132,39,4),(545,85,124,38,5),
                  (548,87,119,35,4)])
    for s in (-1,1):
        g.box(BLACK,(s*.021,.109,.445),(.006,.021,.086),edge=.001 if close else 0)
        if g.hi and not close:
            for j in range(10):
                if j not in (2,7):g.box(OXIDE,(s*.025,.109,.407+j*.0084),(.003,.023,.005))
            for z in (424,466):world_pin(g,s,z,109,24,4.6)
        if close:
            for j in range(10):
                z=.407+j*.0084
                if j not in (2,7):g.box(BLACK,(s*.025,.109,z),(.005,.023,.005),edge=.0007)
            for z in (424,466):pin(g,s,z,109,25.6,4.6)
            for z in (343,521):pin(g,s,z,109,20,1.9)
    g.box(BLACK,(0,.083,.437),(.020,.006,.093),edge=.001 if close else 0)
    if close:
        for j in range(11):g.box(BLACK,(0,.079,.396+j*.008),(.022,.004,.0045))

def receiver(g,close):
    # Flat, uninterrupted receiver walls and a short recessed action track.
    # Keep the right side open for the animated bolt and case.
    if close:
        body(g,BRONZE,[(-61,119,122,31,1),(-54,119,125,40,2),(-15,119,125,40,2),
                     (-3,119,137,40,3),(142,119,138,41,4),(166,119,138,41,4)])
        body(g,BRONZE,[(-61,82,95,35,3),(-54,81,95,40,3),(143,81,95,41,3),(166,81,95,41,3)])
        g.box(RUB,(-.007,.107,.041),(.009,.026,.197))
        g.box(BRONZE,(-.0155,.107,.040),(.009,.026,.195))
        body(g,BRONZE,[(-57,94,120,36,2),(-19,94,120,39,2),(-10,96,119,39,2)],0)
        body(g,BRONZE,[(118,94,120,40,2),(166,94,120,41,2)])
        # The left flat catches light at its two rolled edges. Keep the
        # finish unmarked so it reads as a single length of bronze alloy.
        slot(g,1,-1,.02052,-.055,.146,.091,.120)
        g.box(BRONZE,(-.0207,.120,.043),(.001,.002,.198),edge=.0004)
        g.box(BRONZE,(-.0206,.091,.043),(.001,.002,.198),edge=.0004)
        for z in (-42,130):pin(g,-1,z,105,21.2,2.2)
        g.box(BLACK,(.0195,.119,.059),(.001,.002,.118))
        g.box(OXIDE,(.0195,.095,.067),(.001,.001,.102))
    else:
        body(g,BRONZE,[(-61,81,122,38,4),(-15,81,125,40,4),(-3,81,137,40,4),
                        (166,81,138,41,4)])
        # One dark channel with a curved steel bolt and a visible guide at
        # the ejection side. No nested thin, nearly coplanar plates.
        g.box(BLACK,(.0195,.107,.053),(.004,.023,.128))
        g.rod(OXIDE,(.018,.107,-.005),(.018,.107,.111),.008,10)
        if g.hi:
            for z in (-42,130):world_pin(g,-1,z,105,20.5,2.3)
            g.box(OXIDE,(-.020,.122,.047),(.003,.002,.173))
    body(g,BRONZE,[(137,82,88,39,2),(149,77,89,42,2),(177,77,89,42,2),(193,84,88,37,1)])
    if g.hi:
        for s in (-1,1):
            for z in (155,175):(pin if close else world_pin)(g,s,z,85,22.2 if close else 21.0,4.5)
    handguard(g,close)
    # A narrow ramp starts beneath the rear scope ring. Leave the butt above
    # the hinge rounded and clear as in the side silhouette.
    body(g,BRONZE,[(-12,125,129,18,1),(0,131,145,22,3),(161,132,145,22,3),
                  (518,133,145,22,3),(530,132,135,15,1)])
    g.box(BRONZE,(0,.145,.257),(.018,.005,.524))
    if close:
        for j in range(58):
            z=-.002+j*.0091
            body(g,BRONZE,[(z*1000,147,151,21,1.5),(z*1000+5.6,147,151,21,1.5)])
    else:g.box(BRONZE,(0,.149,.257),(.021,.004,.524))
    if not close:g.box(BLACK,(0,.152,.042),(.025,.006,.110),edge=.0008)

def barrel(g,close):
    if not close:
        if not g.hi:
            g.rod(BLACK,(0,.107,.542),(0,.107,.715),.010,12,cap=False)
            g.rod(BLACK,(0,.107,.711),(0,.107,.774),.012,12)
            return
        spin(g,[(.542,.011,BLACK),(.677,.0095,BLACK),(.704,.011,OXIDE),
                (.711,.0125,FE),(.733,.0125,BLACK),(.736,.011,OXIDE)],n=10,back=False)
        for sign in (-1,1):
            g.box(BLACK,(0,.107+sign*.009,.751),(.016,.005,.041))
        for z in (.746,.765):
            g.rod(BLACK,(0,.107,z),(0,.107,z+.007),.012,10)
        spin(g,[(.772,.011,BLACK),(.774,.010,OXIDE),(.774,.005,FE),(.772,.005,RUB)],
             n=10,back=False,front=False)
        return
    spin(g,[(.542,.011,BLACK),(.556,.011,BLACK),(.680,.0095,BLACK),
            (.704,.0095,BLACK),(.705,.011,OXIDE),(.710,.011,BLACK),
            (.711,.0125,FE),(.728,.0125,BLACK),(.729,.011,FE)],n=28)
    for j in range(9):
        t=2*pi*j/9
        a=(.0108*sin(t),.107+.0108*cos(t),.559)
        b=(.0096*sin(t),.107+.0096*cos(t),.677)
        g.rod(FE,a,b,.00058,6)
    # Two open windows crossed by narrow bands at the end of the silhouette.
    for s in (-1,1):
        g.box(BLACK,(0,.107+s*.009,.748),(.017,.005,.045),edge=.0015)
    for z in (.729,.749,.768):
        spin(g,[(z-.004,.011,BLACK),(z-.003,.012,FE),(z+.003,.012,BLACK),
             (z+.004,.011,BLACK),(z+.004,.006,OXIDE),(z-.004,.006,RUB)],
             n=20,back=False,front=False)
    spin(g,[(.770,.010,BLACK),(.774,.010,BLACK),(.774,.005,FE),(.768,.005,RUB)],n=20,back=False,front=False)

def rifle(g,close=False,moving=None):
    if not g.mid:
        g.box(BRONZE,(0,.081,-.111),(.035,.053,.181))
        g.box(COMB,(0,.120,-.127),(.040,.031,.098))
        g.box(BLACK,(0,.049,-.213),(.036,.108,.026))
        g.box(BRONZE,(0,.106,.243),(.040,.058,.605))
        g.box(BRONZE,(0,.065,.041),(.038,.049,.204))
        g.box(BLACK,(0,.107,.658),(.020,.020,.232))
        g.box(BRONZE,(0,.003,-.011),(.033,.115,.040),(14,0,0))
        scope(g,False)
        return
    g.near_finish=close
    stock(g,close)
    lower(g,close)
    receiver(g,close)
    barrel(g,close)
    if moving is not None:action(moving,True)
    else:action(g,False)
    scope(g,close)


def magazine(g):
    # Single continuous sleeve. Recesses replace the wall, rather than
    # placing separate thin plates within the depth precision of the wall.
    if not g.mid:
        g.box(BRONZE,(0,.016,0),(.034,.104,.072))
        return
    if not g.hi:
        body(g,BRONZE,[(-37,-38,70,31,2),(-34,-38,71,35,3),(33,-29,71,35,3),
                       (37,-28,70,32,2)])
        g.box(COMB,(0,-.034,0),(.038,.006,.077),(-7.5,0,0))
        return
    # z across the side, h along the magazine, d recess depth. Retain
    # the rake of the base and straighten toward the feed lips.
    def point(side,z,h,d=0):
        return (side*(.0175-d*.001),(.13*z*(1-h/104)+h-33)*.001,z*.001)
    for side in (-1,1):
        def face(points,c=BRONZE):
            g.face(c,[point(side,*v) for v in points][::-side])
        edges=[-34,-11.5,11.5,34]
        rows=[0,21,44,67]
        for a,b in zip(edges,edges[1:]):
            for l,t in zip(rows,rows[1:]):
                outer=[(a,l),(b,l),(b,t),(a,t)]
                def rim(u,d):
                    return [(a+u,l+u,d),(b-u,l+u,d),(b-u,t-u,d),(a+u,t-u,d)]
                ledge,well=rim(1.65,0),rim(3.25,1.55)
                for i in range(4):
                    face([outer[i-1],outer[i],ledge[i],ledge[i-1]])
                    face([ledge[i-1],ledge[i],well[i],well[i-1]])
                face(well,17)
            face([(a,67),(b,67),(b,104),(a,104)])
        for sign in (-1,1):
            a,b=34*sign,37*sign
            face([(a,0),(b,0,3),(b,104,3),(a,104)][::sign])
        z=37*side
        g.face(BRONZE,[point(x,z,h,3) for x,h in ((-1,0),(1,0),(1,104),(-1,104))][::side])
    for level in (0,104):
        outline=[(-1,-37,3),(-1,-34,0),(-1,34,0),(-1,37,3),(1,37,3),(1,34,0),(1,-34,0),(1,-37,3)]
        g.face(BRONZE,[point(x,z,level,d) for x,z,d in outline][::1 if level else -1])
    # Tapered shoe, with a small dark reveal at the lower edge.
    g.form(COMB,(0,-.034,0),[(-.038,.036,.004,0,.001),(-.035,.038,.007,0,.002),
           (.035,.038,.007,0,.002),(.038,.036,.004,0,.001)],turn(-7.5,0,0))
    g.box(BLACK,(0,.071,0),(.031,.006,.068),edge=.002)
    g.rod(BRASS,(0,.072,-.029),(0,.072,.015),.005,8)
    g.rod(FE,(0,.072,.015),(0,.072,.030),.004,7,end=.001)

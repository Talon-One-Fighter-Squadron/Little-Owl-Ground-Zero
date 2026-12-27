"""Original transport fittings for the existing stock chassis, in metres.
Rail points out of the vehicle. Tunnel points inward. Tread points aft.
The original vehicle owns the paint and exterior door face.
"""
from shapes import *

def tunnel(g):
    # Fixed ribs and insulation in the shaded space behind the rubber seal.
    g.box(BIND,(0,-.018,.5),(1.01,.036,1.0))
    g.box(BLACK,(0,1.008,.5),(1.02,.032,1.0))
    g.box(RUB,(0,.499,.995),(1,.997,.021))
    for side in (-1,1):
        g.box(BLACK,(.5*side,.503,.49),(.026,1,.997))
        if not g.mid:continue
        g.box(RUB,(.118*side,.001,.47),(.222,.012,.926))
        for z in (.124,.481,.909):
            g.box(FE,(.478*side,.489,z),(.025,.98,.022))
        g.box(FE,(.472*side,.621,.49),(.026,.031,.981))
        g.box(WEB,(.361*side,.912,.967),(.141,.039,.013))
        g.box(FE,(.358*side,.91,.962),(.102,.022,.012))
        if not g.hi:continue
        for k in range(6):
            g.box(BIND,(.46*side,.404,.15+.142*k),(.031,.238,.129),edge=.009)
        for k in range(8):
            g.box(FE,(.113*side,.007,.076+.119*k),(.213,.005,.008))
    if g.mid:
        g.box(BIND,(0,.462,.973),(.472,.742,.026),edge=.009)
        g.box(FE,(.175,.452,.954),(.033,.161,.021),edge=.009)
        for z in (.092,.465,.883):
            g.box(BLACK,(0,.98,z),(.931,.037,.032))
            if g.hi:g.box(AL,(0,.956,z),(.147,.015,.018),edge=.004)

def scout_tunnel(g):
    # The scout hull tapers above the wheel wells. Narrow the upper frame
    # and rotate the normals by the inverse transpose of the taper.
    tunnel(g)
    for i,data in enumerate(g.v):
        x,y,z,nx,ny,nz,u,v=struct.unpack('<8f',data)
        f=1.0-.306*y
        a=nx/f
        b=ny+.306*x*a
        length=sqrt(a*a+b*b+nz*nz) or 1.0
        g.v[i]=struct.pack('<8f',x*f,y,z,a/length,b/length,nz/length,u,v)

def surround(g):
    # X is width. Y follows the rake of the door seam, Z points into the bay.
    for k in (-1,1):
        g.box(RUB,(k*.502,.497,.228),(.027,1.023,.623))
        g.box(BLACK,(k*.504,.5,-.071),(.049,1.013,.035),edge=.007 if g.hi else 0)
        if not g.mid:continue
        g.box(EDGE,(k*.483,.5,-.064),(.014,.963,.031))
        if not g.hi:continue
        # Full length non-slip handrail at shoulder height in a crouch.
        # The embedded feet reach the gasket. Keep a clear knuckle gap.
        for y in (.296,.666):
            g.box(FE,(k*.453,y,.067),(.107,.024,.059),edge=.007)
            g.rod(EDGE,(k*.47,y,.037),(k*.47,y,.042),.008,7)
        g.rod(EDGE,(k*.405,.296,.067),(k*.405,.666,.067),.013,8)
        g.rod(RUB,(k*.405,.344,.067),(k*.405,.616,.067),.016,9)
        for y in (.34,.616):
            g.rod(BLACK,(k*.405,y,.067),(k*.405,y+.005,.067),.017,8)
        for y in (.048,.31,.704,.937):
            g.rod(FE,(k*.505,y,-.088),(k*.505,y,-.098),.008,6)
    g.box(BLACK,(0,1.004,.368),(1.04,.038,.948))
    g.box(BLACK,(0,.998,-.073),(1.04,.036,.041))
    g.box(RUB,(0,-.024,.194),(1.039,.044,.549))
    if g.mid:g.box(EDGE,(0,-.011,-.078),(1.035,.022,.044))

def leaf(g):
    # A load-bearing pressed inner face. The outside uses the actual paint.
    g.box(FE,(0,.5,-.026),(.999,1.0,.045),edge=.005 if g.hi else 0)
    g.box(BIND,(0,.505,.01),(.911,.937,.032),edge=.014 if g.hi else 0)
    if not g.mid:return
    for k in (-1,1):
        x=.379*k
        g.box(BLACK,(x,.504,.032),(.07,.81,.017),edge=.004 if g.hi else 0)
        g.rod(EDGE,(x,.119,.056),(x,.866,.056),.014,8)
        for y in (.119,.48,.858):
            g.box(FE,(x,y,.052),(.075,.038,.036),edge=.006 if g.hi else 0)
    for k in range(4):
        g.box(WEB,(0,.21+k*.194,.023),(.574,.117,.021),edge=.009 if g.hi else 0)
    if g.hi:
        g.box(BLACK,(.262,.484,.051),(.17,.056,.046),edge=.008)
        g.box(EDGE,(.226,.48,.075),(.149,.034,.016),edge=.005)
        for k in (-1,1):
            for j in (.035,.965):
                g.rod(EDGE,(.449*k,j,.002),(.449*k,j,.013),.011,6)

def tread(g):
    g.box(BLACK,(0,-.029,-.504),(.962,.042,.989),edge=.006 if g.hi else 0)
    for k in (-1,1):
        x=.462*k
        g.box(FE,(x,-.004,-.503),(.047,.068,1.002),edge=.007 if g.hi else 0)
        if g.mid:
            g.rod(BLACK,(k*.361,-.017,-.947),(k*.483,-.017,-.947),.031,8)
            g.box(OCHRE,(x,.031,-.93),(.035,.004,.068))
            g.box(EDGE,(x,.031,-.195),(.035,.003,.311))
    for i in range(7 if g.mid else 3):
        z=-.093-(.136 if g.mid else .414)*i
        g.box(EDGE,(0,-.004,z),(.892,.016,.082))
        if g.hi:
            for s in (-1,1):
                g.box(RUB,(0,.005,z+.024*s),(.841,.006,.018))
                g.rod(AL,(.393*s,.004,z),(.393*s,.012,z),.009,6)

def stirrup(g):
    # Low detachable rear seat for open riders. The turret stays independent.
    g.box(FE,(0,-.037,-.243),(.776,.077,.564),edge=.013 if g.hi else 0)
    g.box(CANVAS,(0,.007,-.225),(.626,.045,.374),edge=.022 if g.hi else 0)
    for s in (-1,1):
        x=s*.307
        g.bar(BLACK,(x,-.04,-.506),(x,-.496,.196),.046,.044)
        g.bar(BLACK,(x,-.026,.018),(x,-.495,.19),.038,.036)
        g.box(FE,(x,-.127,-.519),(.072,.276,.056))
        if not g.mid:continue
        g.tube(FE,[(x,.001,-.057),(x,.057,-.057),(x,.057,.046),(x,-.065,.046)],.014,8)
        g.rod(RUB,(x,.057,-.048),(x,.057,.034),.017,8)
        for y in (-.187,-.074):g.rod(AL,(x,y,-.499),(x,y,-.475),.013,6)
        g.box(EDGE,(x,-.219,.079),(.052,.093,.052))
    g.box(BLACK,(0,-.517,.172),(.705,.046,.149),edge=.008 if g.hi else 0)
    if g.mid:
        g.box(FE,(0,-.494,.178),(.599,.012,.13))
        for j in (-1,0,1):g.box(RUB,(0,-.487,.174+.047*j),(.591,.006,.023))
        for s in (-1,1):g.box(STONE,(s*.312,-.512,.253),(.054,.024,.011))

def bolster(g,hull):
    # Bolt each beam into the sloping stock transom at two different heights.
    # Distances from the socket plane were sampled across the whole foot pad.
    span,lo,dlo,hi,dhi=hull
    e=.006 if g.hi else 0
    g.box(BLACK,(0,-.092,.047),(span,.132,.108),edge=e)
    for s in (-1,1):
        x=s*.613
        a=(x,-.085,.046)
        b=(x,lo,dlo-.029)
        c=(x,hi,dhi-.029)
        g.bar(FE,a,b,.092,.087,e)
        g.bar(FE,a,c,.082,.063,e)
        g.bar(BLACK,b,c,.141,.062,e)
        for p,d in ((b,dlo),(c,dhi)):
            g.box(FE,(x,p[1],d+.001),(.213,.117,.112),edge=e)
            if g.mid:
                for dx in (-.078,.078):
                    g.rod(AL,(x+dx,p[1],d-.053),(x+dx,p[1],d-.072),.016,6)
        if g.mid:
            # Collar sits against the stop and covers both diagonal toes.
            g.box(FE,a,(.18,.151,.123),edge=e)
            g.rod(EDGE,(x,-.092,-.026),(x,-.092,-.011),.035,10)
            g.rod(AL,(x,-.092,-.037),(x,-.092,-.024),.022,6)
            g.box(FE,(s*(span*.5-.018),-.092,.047),(.043,.137,.116),edge=e)
        if span>2:
            # Short outrigger knee to unload the outer pair.
            g.bar(BLACK,(s*1.298,-.096,.052),b,.059,.052,e)

def fastframe(g,span):
    # Clamp, folding tubular A-frame and central roller. Pivot at deck lip.
    # Two sizes keep the hinges on the deck rails rather than stretching the tube.
    y,z=2.021,-.862
    N=10 if g.hi else 7 if g.mid else 5
    g.rod(BLACK,(-span-.047,y,z),(span+.047,y,z),.036,N)
    for s in (-1,1):
        x=span*s
        g.rod(FE,(x,0,0),(x,y,z),.034,N)
        g.bar(BLACK,(x,.011,.008),(x,.636,-.263),.075,.079)
        g.rod(EDGE,(x-.079,.009,0),(x+.079,.009,0),.065,N)
        g.rod(BLACK,(x,1.631,-.695),(x-s*.348,y,z),.021,N)
        g.rod(FE,(s*.045,y,z),(s*.16,y,z),.049,N)
        g.bar(BLACK,(s*.052,y+.038,z),(s*.052,y-.114,z),.039,.118)
        if not g.mid:continue
        g.rod(RUB,(x,1.837,-.781),(x,2.052,-.875),.042,N)
        g.rod(AL,(x-.084,.009,0),(x+.084,.009,0),.024,6)
        for j in (.06,.77):
            g.rod(FE,(x,j,z*j/y),(x,j+.057,z*(j+.057)/y),.042,N)
        for j in (.844,1.747):
            g.rod(OCHRE,(x,j,z*j/y),(x,j+.029,z*(j+.029)/y),.036,N)
        for j in (-.132,-.101,.101,.132):
            g.rod(EDGE,(j-.008,y,z),(j+.008,y,z),.053,N)
        g.rod(EDGE,(x-.061,y,z),(x+.061,y,z),.049,N)
        if g.hi:
            g.rod(AL,(x-.064,y,z),(x+.064,y,z),.014,6)
            g.rod(AL,(s*.068,y-.092,z),(s*.08,y-.092,z),.015,6)
            g.rod(RUB,(s*.19,y,z),(s*.33,y,z),.041,N)
    g.rod(FE,(-.072,y-.092,z),(.072,y-.092,z),.036,N)
    g.rod(RUB,(-.041,y-.092,z),(.041,y-.092,z),.043,N)

def vehicle_parts():
    return dict(CabinTunnel=tunnel,ScoutWell=scout_tunnel,EntrySeal=surround,DoorBack=leaf,LowerStep=tread,RiderRail=stirrup,
                TypeBrace=lambda g:bolster(g,(3.292,.08,.463,.375,.153)),
                SpearBrace=lambda g:bolster(g,(3.292,.055,.54,.40,.339)),
                AeroBrace=lambda g:bolster(g,(2.012,.040,.60,.430,.32)),
                AnvilBrace=lambda g:bolster(g,(2.012,.03,.55,.406,.388)),
                IbisDavit=lambda g:fastframe(g,.713),QuadDavit=lambda g:fastframe(g,1.244))

"""Camera-independent Tern geometry. The eye model is baked separately.

Keep small cutouts and fasteners in the side-panel UVs. Spend vertices on
the stock bridge, hinge, sliding action, rail lands and optical housing.
"""
from shapes import Shape, BLACK, FE, RUB, np, struct, turn
from forge import hull, profile, spin, screw, face_glass
from tern_panels import uv
from prism import tern_scale, tern_shift, axis, base, rear, scale

SAND,POLY=32,33

def panels(g,start,island):
    # Project only vertical flats. A small cheek bevel can keep its own finish.
    for i in range(start,len(g.v)):
        x,y,z,nx,ny,nz,a,b=struct.unpack('<8f',g.v[i])
        if abs(nx)<.98:continue
        s,t=uv(island,y,z)
        if not (0<=s<=1 and 0<=t<=1):
            raise ValueError("Tern panel outside texture island",island,x,y,z,s,t)
        g.v[i]=struct.pack('<8f',x,y,z,nx,ny,nz,(12+487*s)/1024,.5+(11+105*t)/2048)

def wheel(g,x0,x1,y,z,r,n=8):
    # Surface of the boss and exposed end. The inside cap is buried.
    g.rod(FE,(x0,y,z),(x1,y,z),r,n,cap=False)
    screw(g,x1,y,z,r,FE,n)

def butt(g):
    # The cheek comb overhangs a telescoping channel above the heel.
    # Leave the small gap *above* the butt open to match the eye model.
    i=len(g.v)
    if g.hi:
        hull(g,POLY,[(-.171,.071,.113,.041,.004),(-.145,.071,.117,.043,.005),
                     (-.052,.071,.129,.044,.005)])
        hull(g,POLY,[(-.171,.103,.124,.043,.004),(-.161,.102,.130,.049,.006),
                     (-.069,.101,.141,.050,.007),(-.052,.103,.141,.046,.006)])
    else:
        profile(g,[(-.171,.072),(-.051,.072),(-.051,.141),(-.161,.130),(-.171,.124)],POLY,.044)
    panels(g,i,2)
    profile(g,[(-.217,-.002),(-.194,.006),(-.154,.074),(-.154,.111),(-.217,.111)],POLY,.041)
    g.box(POLY,(0,.120,-.191),(.039,.006,.054))
    if g.hi:
        hull(g,RUB,[(-.224,-.005,.124,.036,.004),(-.219,-.006,.126,.044,.005),
                    (-.211,-.004,.124,.044,.005)])
        g.box(POLY,(0,.027,-.178),(.0418,.005,.012),(26,0,0))
    else:g.box(RUB,(0,.060,-.217),(.044,.132,.014))
    # Shared folding collar reaches both halves, including the middle tier.
    g.box(SAND,(0,.104,-.048),(.048,.076,.016),(-4,0,0))
    if g.hi:
        g.box(POLY,(0,.104,-.057),(.045,.070,.006),(-4,0,0))
        g.rod(POLY,(.022,.066,-.045),(.022,.141,-.051),.006,8)
        for side in (-1,1):
            a=side*.0278
            g.rod(POLY,(side*.021,.116,-.074),(a,.116,-.074),.012,10,cap=False)
            screw(g,a,.116,-.074,.012,POLY,10)
            g.rod(BLACK,(a,.116,-.074),(side*.0287,.116,-.074),.0076,10)
            g.box(POLY,(side*.0288,.116,-.074),(.001,.0024,.010))
            for y in (.079,.130):screw(g,side*.0245,y,-.048,.0031,FE,7)
    else:
        for s in (-1,1):wheel(g,s*.021,s*.028,.116,-.074,.009,6)

def upper(g,wall):
    # Keep the spine continuous. Side faces have their own complete UV
    # islands including the vents on the charging handle side.
    shell=Shape(g.lod)
    hull(shell,SAND,[(-.044,.098,.144,.043,.004),(.282,.098,.144,.043,.004)])
    for tri in np.array(shell.f).reshape(-1,3):
        data=[struct.unpack('<8f',shell.v[j]) for j in tri]
        if abs(data[0][3])<.99:
            g.face(SAND,[v[:3] for v in data],uv=[((v[2]+.044)/.326,(v[1]-.098)/.046) for v in data])
    # At the back the hinge overlaps by 3 mm. Keep the actual port dark
    # and inset while the opposite side has no false second port.
    wall(g,1,False)
    wall(g,-1,False)
    if g.hi:
        for s in (-1,1):
            g.box(SAND,(s*.0219,.1164,.121),(.0017,.0018,.319))
            # Thin, raised reinforcements along the lower edge.
            profile(g,[(.112,.107),(.117,.112),(.151,.112),(.155,.107),
                       (.150,.104),(.116,.104)],SAND,.003,s*.0222)
            for z in (.119,.132,.145):screw(g,s*.0238,.108,z,.00265,FE,7)
        g.box(POLY,(.024,.108,.043),(.009,.014,.012),edge=.0012)
    else:g.box(POLY,(.024,.108,.043),(.009,.014,.012))

def rail(g):
    g.box(SAND,(0,.146,.121),(.019,.006,.328))
    g.box(SAND,(0,.093,.206),(.031,.012,.160))
    for s in (-1,1):
        g.box(POLY,(s*.024,.108,.242),(.006,.015,.088))
    if not g.hi:return
    # Each tooth has a contact face and four exposed faces. Omit the
    # underside, and the lands covered by the optic shoe.
    for side in (0,-1,1):
        for j in range(11 if side else 41):
            z=(.202 if side else -.039)+j*.008
            if not side and -.008<z<.048:continue
            a,b=z-.00225,z+.00225
            if side:
                def pos(x,y,z):return (side*(.027+y),.108-side*x,z)
                w,h=.0076,.0045
            else:
                def pos(x,y,z):return (x,.149+y,z)
                w,h=.011,.002
            # Local +y points out from the web.
            row=[pos(-w,0,a),pos(-w,0,b),pos(w,0,b),pos(w,0,a)]
            cap=[pos(-w,h,a),pos(-w,h,b),pos(w,h,b),pos(w,h,a)]
            g.face(SAND,cap)
            for k in range(4):g.face(SAND,[row[k-1],row[k],cap[k],cap[k-1]])
        if side:
            for z in (.212,.267):
                wheel(g,side*.026,side*.032,.108,z,.0043,8)

def lower(g,grip):
    i=len(g.v)
    hull(g,POLY,[(-.045,.070,.102,.037,.004),(-.009,.066,.101,.038,.004),
                 (.009,.052,.099,.036,.003),(.071,.055,.098,.035,.003),
                 (.137,.064,.098,.033,.003),(.152,.085,.098,.035,.003)])
    hull(g,POLY,[(.058,.036,.087,.033,.004),(.063,.031,.087,.037,.004),
                 (.119,.041,.087,.037,.004),(.129,.068,.089,.034,.003)])
    panels(g,i,1)
    g.form(POLY,(0,.009,-.003),[(-.05,.031,.038,0,.007),(.005,.029,.034,.001,.006),
                                  (.05,.032,.037,0,.005)],turn(116,0,0))
    g.box(POLY,(0,-.034,-.025),(.032,.008,.039),(18,0,0))
    g.ribbon(POLY,[(0,.055,.018),(0,.030,.022),(0,.029,.052),(0,.036,.064)],.013,thick=.004)
    if g.hi:
        g.ribbon(BLACK,[(0,.060,.043),(0,.044,.039),(0,.036,.043)],.006,thick=.0034)
        g.box(POLY,(0,.038,.092),(.039,.005,.063),(-9,0,0))
        # Cover the selector pivot with a recessed axle on each side.
        for s in (-1,1):
            wheel(g,s*.016,s*.022,.079,.006,.0068)
            g.bar(BLACK,(s*.022,.079,.006),(s*.023,.074,-.006),.005,.006)
            g.box(POLY,(s*.0186,.0965,.045),(.0024,.0036,.171))
        g.box(BLACK,(-.019,.076,.059),(.007,.021,.009))
        g.box(FE,(-.021,.088,.059),(.004,.010,.010))
        g.box(BLACK,(-.020,.090,.072),(.006,.005,.021))
        g.box(POLY,(-.019,.069,.058),(.006,.013,.016))
        screw(g,-.0224,.069,.058,.0047,FE,8)
    grip(g,False)

def barrel(g):
    if g.hi:
        spin(g,[(.281,.012,BLACK),(.294,.014,FE),(.319,.014,FE),(.321,.008,BLACK),
                (.342,.008,FE),(.343,.011,BLACK),(.353,.011,FE),(.354,.0066,BLACK),
                (.423,.0066,FE),(.424,.009,BLACK),(.434,.009,FE),(.436,.007,BLACK),
                (.444,.007,BLACK),(.447,.009,FE),(.472,.009,BLACK),(.473,.005,FE),
                (.466,.005,RUB)],n=9,back=False)
        for s in (-1,1):
            for j in range(3):
                g.box(RUB,(s*.0086,.107,.454+j*.006),(.001,.007,.0035))
        g.rod(BLACK,(-.014,.135,.300),(.014,.135,.300),.0058,8)
    else:
        spin(g,[(.281,.010,FE),(.35,.010,FE),(.354,.007,BLACK),(.43,.007,FE),
                (.434,.010,FE),(.473,.010,BLACK)],n=12,back=False)
    g.box(FE,(0,.118,.303),(.024,.039,.034))
    g.box(BLACK,(0,.140,.312),(.015,.009,.036))

def prism(g):
    # Work directly in the reduced sight's rail coordinates. The caps
    # sit inside the rings, without a second cylinder through the body.
    y=(base+scale*axis+.008)*tern_scale+tern_shift[1]
    z0=rear*tern_scale+tern_shift[2]
    back=z0-.655*scale*tern_scale
    front=z0+.61*scale*tern_scale
    g.box(BLACK,(0,.1545,.020),(.027,.011,.064))
    g.box(BLACK,(0,.165,.014),(.024,.015,.043))
    if g.hi:
        spin(g,[(back,.0132,FE),(back,.0163,BLACK),(back+.006,.0167,BLACK),
                (back+.008,.0156,FE),(-.017,.0156,BLACK),(-.015,.0149,FE),
                (.029,.0149,BLACK),(.031,.0167,FE),(.054,.0167,BLACK),
                (front,.016,FE),(front,.0128,BLACK)],y,n=12,back=False,front=False)
        face_glass(g,back+.0002,y,0,.01335,-1,12)
        face_glass(g,front-.0002,y,0,.013,1,12)
        for z in (.001,.0368):wheel(g,-.011,-.0168,.155,z,.0037)
        g.rod(FE,(0,.192,.003),(0,.203,.003),.010,10,cap=False)
        g.rod(BLACK,(0,.200,.003),(0,.208,.003),.0131,10)
        g.rod(FE,(0,.208,.003),(0,.210,.003),.0131,10,end=.0118)
        g.rod(BLACK,(0,.193,.032),(0,.206,.032),.0078,9)
        g.rod(FE,(.012,y,.032),(.026,y,.032),.0078,9,cap=False)
        g.rod(BLACK,(.023,y,.032),(.028,y,.032),.008,9)
    else:
        spin(g,[(back,.016,BLACK),(-.016,.016,FE),(.030,.015,BLACK),(front,.016,FE)],y,n=14)
        g.rod(BLACK,(0,.192,.003),(0,.210,.003),.013,12)
        g.rod(BLACK,(.010,y,.032),(.027,y,.032),.007,10)

def distant(g):
    # A few connected profiles preserve the open trigger area, heel and
    # the magazine well even when the whole rifle fits in a few pixels.
    heel=[(-.221,.125),(-.224,-.004),(-.194,.004),(-.155,.071),(-.039,.071),(-.039,.139)]
    # Split at the shoulder of the concave butt before reversing winding.
    a,b=[[(x,y,z) for z,y in heel] for x in (-.020,.020)]
    for row,side in ((a,1),(b,-1)):
        g.face(POLY,row[:4][::side])
        g.face(POLY,([row[0]]+row[3:])[::side])
    for j in range(6):g.face(POLY,[a[j-1],b[j-1],b[j],a[j]])
    begin=len(g.v)
    g.box(SAND,(0,.120,.121),(.043,.058,.330))
    # Reuse the carried finish even when the chamfers disappear.
    for i in range(begin,len(g.v)):
        x,y,z,nx,ny,nz,_,_=struct.unpack('<8f',g.v[i])
        if abs(nx)>.98:
            a,b=uv(0,.140 if y>.120 else .102,.282 if z>.121 else -.041)
            g.v[i]=struct.pack('<8f',x,y,z,nx,ny,nz,(12+487*a)/1024,.5+(11+105*b)/2048)
    g.box(POLY,(0,.073,.050),(.037,.054,.189))
    g.box(BLACK,(0,.107,.377),(.016,.016,.192))
    # Keep the step down to the narrow mount in the silhouette.
    for z0,z1,bottom,top,w in ((-.041,.058,.169,.202,.033),(-.011,.039,.146,.171,.026)):
        g.box(BLACK,(0,.5*(bottom+top),.5*(z0+z1)),(w,top-bottom,z1-z0))
    g.box(POLY,(0,.015,0),(.031,.114,.040),(23,0,0))
    g.box(BLACK,(0,.040,.215),(.033,.106,.043))

def carried(g,wall,grip):
    if not g.mid:return distant(g)
    butt(g)
    upper(g,wall)
    lower(g,grip)
    rail(g)
    barrel(g)
    prism(g)

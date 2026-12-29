"""TERN-6. Original field rifle built around the existing scout rig.

All three carried meshes and the view model share this silhouette. No scene
import, texture import or external file is used to generate the rifle.
"""
from shapes import *
from forge import hull, profile, screw, spin
from prism import tern_prism
from tern_panels import uv as panel_uv

SAND,POLY,GRIP=32,33,34

def latch(g):
    if not g.mid:
        g.box(BLACK,(.01,0,0),(.03,.010,.013))
        return
    # Straight lateral stem with a radiused paddle, broad at its outboard
    # end. Only the carriage travels rearward, along the right-hand race.
    g.rod(FE,(-.014,0,0),(.010,0,0),.0047,10)
    g.rod(BLACK,(.002,0,0),(.024,0,.001),.0052,12,end=.0071)
    if g.hi:
        g.rod(FE,(.022,0,.001),(.026,0,.001),.0075,12)
        g.rod(BLACK,(.026,0,.001),(.033,0,.002),.0079,14,end=.0074)
        g.rod(BLACK,(.033,0,.002),(.036,0,.002),.0074,14,end=.004)
        for x in (.027,.029,.031):
            g.rod(RUB,(x,0,.0016),(x+.0007,0,.0016),.0080,12,cap=False)
    else:g.rod(BLACK,(.023,0,.001),(.036,0,.002),.008,8,end=.005)

def stock(g,detail):
    # Broad, gently rising cheek piece on a square extension. Separate
    # bridge and toe leave a real open slot above the butt.
    if not g.hi:
        hull(g,POLY,[(-.214,.076,.121,.038,.004),(-.151,.071,.128,.041,.005),
                    (-.055,.072,.141,.041,.006)])
        profile(g,[(-.219,-.005),(-.198,.003),(-.15,.077),(-.214,.118)],POLY,.038)
        g.box(RUB,(0,.065,-.219),(.044,.135,.012))
        return
    hull(g,POLY,[(-.158,.072,.114,.039,.004),(-.151,.071,.117,.043,.006),
                 (-.063,.071,.126,.044,.006),(-.047,.078,.132,.042,.005)])
    hull(g,POLY,[(-.171,.103,.124,.043,.005),(-.162,.101,.129,.049,.007),
                 (-.093,.101,.136,.050,.009),(-.063,.102,.141,.050,.007),
                 (-.050,.106,.141,.045,.006)])
    hull(g,POLY,[(-.218,-.001,.112,.038,.005),(-.210,.000,.112,.042,.005),
                 (-.198,.005,.112,.042,.005),(-.191,.013,.112,.041,.005),
                 (-.158,.072,.112,.041,.006),(-.153,.077,.107,.04,.004)])
    g.box(POLY,(0,.120,-.192),(.041,.006,.053),edge=.0015)
    # Rubber pad with a very slight concave centre.
    hull(g,RUB,[(-.224,-.005,.124,.036,.005),(-.219,-.006,.126,.044,.005),
                (-.211,-.004,.124,.044,.005)])
    if not detail:
        g.box(SAND,(0,.104,-.048),(.048,.077,.014),(-4,0,0))
        g.rod(POLY,(-.029,.116,-.074),(.029,.116,-.074),.012,9)
        return
    for y,a in ((.013,-6),(.106,6)):
        g.box(BLACK,(0,y,-.224),(.042,.041,.006),(a,0,0),.002)
    for j in range(7):
        g.box(POLY,(0,.011+j*.008,-.191+j*.0045),(.038,.006,.008),edge=.001)
    # Tall folding joint and the rounded push button.
    g.box(SAND,(0,.104,-.048),(.048,.077,.014),(-4,0,0),.002)
    g.rod(POLY,(.022,.066,-.045),(.022,.141,-.051),.006,10)
    for side in (-1,1):
        x=side*.022
        g.box(POLY,(x,.104,-.056),(.009,.072,.009),(-4,0,0),.002)
        g.rod(POLY,(x,.116,-.074),(side*.030,.116,-.074),.012,14)
        screw(g,side*.0305,.116,-.074,.0096,POLY,14)
        g.rod(POLY,(x*.82,.094,-.182),(side*.024,.094,-.182),.008,10)
        g.box(POLY,(x,.094,-.196),(.005,.015,.029),edge=.002)
        g.box(SAND,(x,.094,-.196),(.006,.003,.029))
    g.box(POLY,(-.024,.086,-.063),(.006,.018,.014),edge=.002)

def vertical(g,detail):
    # Waisted polymer foregrip on the underside rail. Contact centre
    # follows the hand socket in Gear. No logo or imported texture.
    z=.215
    if not g.hi:
        g.form(RUB,(0,0,z),[(-.074,.03,.040,0,.006),(-.043,.034,.044,0,.008),
                            (.015,.030,.040,0,.007)],turn(90,0,0))
        g.box(RUB,(0,.081,z),(.041,.016,.057))
        return
    # Rings down the handle, widest at the palm. Flattened oval, with
    # smooth longitudinal normals and the grip pattern in the shared atlas.
    rows=[(.082,.018,.024),(.075,.018,.023),(.070,.0158,.0205),
          (.064,.0144,.019),(.058,.0146,.019),(.050,.0165,.021),
          (.043,.017,.022),(.016,.0166,.0217),(-.008,.0156,.0205),
          (-.014,.015,.020),(-.016,.013,.018)]
    if not detail:rows=[rows[i] for i in (0,2,3,5,7,8,10)]
    n=32 if detail else 8
    rings=[]
    for y,w,d in rows:
        a=np.arange(n)*2*pi/n
        c=np.cos(a);s=np.sin(a)
        rings.append(np.stack((w*np.sign(c)*abs(c)**.62,np.full(n,y),z+d*np.sign(s)*abs(s)**.62),axis=1))
    for j,p in enumerate(rings):
        slope=rings[min(j+1,len(rows)-1)]-rings[max(0,j-1)]
        ns=np.cross(np.roll(p,-1,axis=0)-np.roll(p,1,axis=0),slope)
        ns/=np.linalg.norm(ns,axis=1)[:,None]
        if j:
            for i in range(n):
                k=(i+1)%n
                # Wrap one complete panel per side. Do not mirror letters.
                def uv(row):return ((row[2]-z)/.046+.5,(row[1]+.016)/.098)
                g.face(GRIP,[a0[i],a0[k],p[k],p[i]],[prev[i],prev[k],ns[k],ns[i]],
                       [uv(a0[i]),uv(a0[k]),uv(p[k]),uv(p[i])])
        a0=p;prev=ns
    g.face(BLACK,rings[0][::-1]);g.face(RUB,rings[-1])
    g.box(BLACK,(0,.081,z),(.044,.015,.056),edge=.003)
    g.box(RUB,(0,.089,z),(.038,.006,.049),edge=.0015 if detail else 0)
    for sign in (-1,1):
        for dz in (-.010,.010):
            if not detail:
                g.rod(BLACK,(.020*sign,.081,z+dz),(.024*sign,.081,z+dz),.0069,6,cap=False)
                screw(g,sign*.024,.081,z+dz,.0069,FE,6)
                continue
            g.rod(BLACK,(.019*sign,.081,z+dz),(.024*sign,.081,z+dz),.0069,10)
            screw(g,sign*.0244,.081,z+dz,.0055,FE,10)
            g.box(RUB,(sign*.0251,.081,z+dz),(.001,.0015,.009),(22,0,0))

def grips(g,detail):
    # Angled pistol grip, shallow finger shelf and open trigger bow.
    g.form(POLY,(0,.009,-.003),[(-.050,.031,.038,0,.007),(-.032,.030,.033,.002,.005),
                               (.005,.029,.034,.001,.006),(.050,.032,.037,0,.005)],turn(116,0,0))
    if g.hi:
        g.box(POLY,(0,-.034,-.025),(.032,.008,.039),(18,0,0),.002)
        g.box(POLY,(0,.014,.015),(.028,.006,.008),(12,0,0),.002)
        g.ribbon(POLY,[(0,.058,.018),(0,.031,.022),(0,.029,.052),(0,.035,.064),(0,.058,.066)],.013,thick=.004)
        g.ribbon(BLACK,[(0,.060,.043),(0,.044,.039),(0,.036,.043)],.006,thick=.0034)
    vertical(g,detail)

def rail(g,begin,end,y,n,side=0,detail=False):
    # Low repeating rail lands. Share the same finish as the upper.
    if side:
        g.box(SAND,(.024*side,y,(begin+end)*.5),(.006,.015,end-begin))
    else:
        g.box(SAND,(0,y,(begin+end)*.5),(.018,.005,end-begin))
    if g.hi:
        step=(end-begin)/n
        for i in range(n):
            z=begin+step*(i+.5)
            if detail and not side:
                # Bevel the top and front lands, including the normally
                # visible lip ahead of the optic, with no stacked quads.
                pitch=step*.31
                hull(g,SAND,[(z-pitch,y+.001,y+.004,.020,.0008),
                    (z-pitch+.0007,y+.001,y+.005,.022,.0013),
                    (z+pitch-.0007,y+.001,y+.005,.022,.0013),
                    (z+pitch,y+.001,y+.004,.020,.0008)])
            elif side:g.box(SAND,(side*.029,y,z),(.005,.015,step*.56),edge=.00068 if detail else 0)
            else:g.box(SAND,(0,y+.003,z),(.022,.004,step*.6))

def solid_side(g,side,detail=True):
    # Near-view receiver. Stitch curved edges directly into the upper
    # so oblique highlights and parallax persist during a magazine change.
    x=.0215
    mid=.124
    bottom,top=.102,.140
    def panel(points):
        # (depth, elevation, station) in the left or right elevation.
        verts=[(side*w,y,z) for w,y,z in points][::side]
        uv=[((.283-z)/.326,(y-.102)/.038) for _,y,z in verts]
        if detail:
            g.face(SAND,verts,uv=uv)
        else:
            g.face(16,verts,uv=[panel_uv(0,y,z) for _,y,z in verts])
    def band(z1,z2,a,b,c,d):
        panel([(x,a,z1),(x,b,z1),(x,c,z2),(x,d,z2)])
    at=-.041 if detail else -.044
    if side>0:
        # Cut the right flat below the slide rail. The mouth at the case
        # origin is open all the way back to the recessed steel action.
        split=.1146
        def port(depth,inset):
            l,r=.051+inset,.109-inset
            a,b=.10235+inset,.11165-inset
            c=.00165-inset*.5
            return [(depth,y,z) for y,z in ((a+c,l),(b-c,l),(b,l+c),(b,r-c),
                                            (b-c,r),(a+c,r),(a,r-c),(a,l+c))]
        rim=port(x,0)
        band(at,.051,bottom,split,split,bottom)
        band(.109,.282,bottom,split,split,bottom)
        for i in (1,2,3):
            _,y1,z1=rim[i]
            _,y2,z2=rim[i+1]
            band(z1,z2,y1,split,split,y2)
            band(z1,z2,bottom,.214-y1,.214-y2,bottom)
        walls=[(.02075,.00065,EDGE),(.014,.00065,BLACK)] if g.hi else [(.014,0,BLACK)]
        for depth,inset,metal in walls:
            inner=port(depth,inset)
            for i in range(8):
                g.face(metal,[rim[i-1],rim[i],inner[i],inner[i-1]])
            rim=inner
        g.face(RUB,rim)
        if detail or g.hi:
            g.box(FE,(.0143,.107,.081),(.0015,.0054,.050),edge=.0005)
            g.box(EDGE,(.0151,.1087,.081),(.0003,.00065,.048))
        bottom=split
    if not detail:
        band(at,.282,bottom,top,top,bottom)
        return
    for l,h,r in ((.043,.175,.00535),(.198,.209,.00345),(.223,.234,.00345),(.248,.259,.00345)):
        # Two half-round ends with real metal lips, inner wall and
        # darker backing. The bolt and steel liner stay on their own axis.
        arc=[(l,cos(a),sin(a)) for a in np.linspace(pi,pi/2,7)]
        arc.extend((h,cos(a),sin(a)) for a in np.linspace(pi/2,0,7))
        band(at,l-r,bottom,top,top,bottom)
        for (a,u,v),(b,w,f) in zip(arc,arc[1:]):
            z1,z2=a+u*r,b+w*r
            band(z1,z2,mid+r*v,top,top,mid+r*f)
            band(z1,z2,bottom,mid-r*v,mid-r*f,bottom)
        def ring(w,radius):
            pts=[(side*w,mid+v*radius,a+u*radius) for a,u,v in arc]
            pts+=[(side*w,mid-v*radius,a+u*radius) for a,u,v in arc[-2:0:-1]]
            return pts[::side]
        last=ring(x,r)
        for depth,rr,color in ((.0207,r-.00075,SAND),(.0172,r-.00075,BLACK),(.0166,r-.0014,FE)):
            inner=ring(depth,rr)
            for i in range(len(last)):
                g.face(color,[last[i-1],last[i],inner[i],inner[i-1]])
            last=inner
        g.face(RUB,last)
        at=h+r
    band(at,.282,bottom,top,top,bottom)
    g.rod(FE,(side*.0178,.124,.048),(side*.0178,.124,.174),.0022,10)

def close_fittings(g):
    for side in (-1,1):
        solid_side(g,side)
        x=.0215*side
        # Thin raised lands around the receiver, nested fasteners on the
        # hinge, and a relieved edge where the stock meets the upper.
        g.box(SAND,(x,.1165,.120),(.0024,.0023,.321),edge=.00075)
        g.box(POLY,(side*.0186,.0965,.045),(.0024,.0036,.171),edge=.0008)
        g.box(POLY,(side*.019,.051,.090),(.0026,.004,.061),(-10,0,0),.0009)
        g.rod(FE,(side*.024,.116,-.074),(side*.031,.116,-.074),.008,18)
        screw(g,side*.0312,.116,-.074,.0066,POLY,16)
        g.box(POLY,(side*.0319,.116,-.074),(.0011,.0021,.010),edge=.0004)
        for yy in (.080,.132):
            g.rod(POLY,(x,yy,-.048),(side*.0277,yy,-.048),.0045,12)
            screw(g,side*.0279,yy,-.048,.0032,FE,12)
    # Small tactile ribs in the bolt catch and release. No lettering.
    for i in range(4):
        g.box(FE,(-.0236,.080+i*.0025,.059),(.002,.0011,.008),edge=.00035)
    for i in range(5):
        g.box(BLACK,(-.021,.090,.063+.0035*i),(.006,.006,.0015),edge=.00045)
    # Two small crossbolts tuck under the clamp screws. Their heels engage
    # the sides of the 22 mm rail without extending past the receiver.
    for z in (.001,.0368):
        g.box(FE,(0,.151,z),(.026,.006,.009),edge=.001)
        for side in (-1,1):
            g.box(BLACK,(side*.0118,.149,z),(.004,.007,.014),(0,0,side*12),.0006)

def receiver(g,detail):
    # Polymer lower and the distinctive sloping edge of the feed housing.
    hull(g,POLY,[(-.045,.070,.103,.036,.003),(-.019,.070,.101,.038,.004),
                 (-.007,.066,.101,.038,.004),(.009,.052,.099,.036,.004),
                 (.036,.055,.098,.035,.004),(.071,.055,.098,.035,.004),
                 (.137,.064,.098,.033,.003),(.152,.085,.098,.035,.003)])
    hull(g,POLY,[(.058,.036,.087,.033,.004),(.063,.031,.087,.037,.004),
                 (.119,.041,.087,.037,.004),(.126,.047,.085,.037,.003),
                 (.129,.076,.089,.034,.003)])
    # One continuous rail spine. The web separates the extrusion from the lower.
    shell=Shape(g.lod)
    hull(shell,SAND,[(-.044,.098,.143,.038,.003),(-.041,.098,.144,.043,.004),
                 (.282,.098,.144,.043,.004),(.286,.099,.142,.040,.003)])
    start=len(g.v)
    for vertex in shell.v:
        x,y,z,nx,ny,nz,u,v=struct.unpack('<8f',vertex)
        if abs(nx)>.99:
            s=max(0,min(1,(.282-z)/.323))
            t=max(0,min(1,(y-.102)/.038))
            u=(12+487*s)/1024
            v=.5+(11+105*t)/2048
            vertex=struct.pack('<8f',x,y,z,nx,ny,nz,u,v)
        g.v.append(vertex)
    # Replace the right flat at both carried scales and both flats in
    # first person. Keep the original spine, underside and chamfers.
    normals=np.frombuffer(b''.join(shell.v),'<8f')[:,3]
    for j in range(0,len(shell.f),3):
        face=shell.f[j:j+3]
        nx=normals[face[0]]
        if nx<.99 and (not detail or nx>-.99):g.f.extend(start+i for i in face)
    if detail:
        close_fittings(g)
    else:
        solid_side(g,1,False)
    rail(g,-.043,.285,.145,41,detail=detail)
    g.box(SAND,(0,.095,.206),(.031,.009,.160))
    for side in (-1,1):
        rail(g,.198,.286,.108,11,side,detail)
        if not detail:continue
        for z in (.205,.264):
            g.rod(SAND,(side*.025,.108,z),(side*.032,.108,z),.006,9)
            screw(g,side*.0322,.108,z,.004,FE,9)
        for z in (.183,.195):screw(g,side*.0217,.109,z,.0023,FE,12)
        for z in (-.032,-.021,.087 if side<0 else .031):
            screw(g,side*.0217,.110,z,.0021,FE,12)
        g.rod(POLY,(side*.017,.079,.006),(side*.022,.079,.006),.007,16)
        g.bar(BLACK,(side*.023,.079,.006),(side*.024,.074,-.005),.005,.006,.001)
        g.rod(FE,(side*.020,.079,.006),(side*.0255,.079,.006),.004,14)
        screw(g,side*.0257,.079,.006,.003,BLACK,12)
        for i in range(3):
            g.box(RED if i==0 else BLACK,(side*.020,.085,.012-.006*i),(.002,.0018,.0016))
        profile(g,[(.113,.102),(.145,.102),(.155,.107),(.148,.113),(.117,.113),
                   (.112,.111)],SAND,.006,side*.022)
        for z in (.118,.131,.143):screw(g,side*.0258,.108,z,.0028,FE,8)
    if not g.hi:return
    g.box(SAND,(.025,.108,.043),(.009,.014,.012),edge=.002)
    g.box(BLACK,(-.019,.076,.059),(.007,.021,.009),edge=.001)
    g.box(FE,(-.021,.088,.059),(.004,.010,.010),edge=.002)
    g.box(BLACK,(-.020,.090,.072),(.006,.005,.021),edge=.001)
    g.box(POLY,(-.019,.069,.058),(.006,.013,.016),edge=.002)
    screw(g,-.0224,.069,.058,.0047,FE,10)
    if not detail:return
    for j in range(15):
        g.box(SAND,(0,.089,.136+.010*j),(.022,.004,.006))

def nose(g):
    if not g.hi:
        g.rod(FE,(0,.107,.281),(0,.107,.451),.007,9)
        g.rod(BLACK,(0,.107,.431),(0,.107,.473),.010,9)
        g.box(FE,(0,.118,.303),(.027,.040,.034))
        return
    spin(g,[(.284,.012,BLACK),(.292,.012,BLACK),(.294,.014,FE),
            (.319,.014,FE),(.321,.008,BLACK),(.342,.008,FE),(.343,.011,BLACK),
            (.353,.011,FE),(.354,.0066,BLACK),(.423,.0066,FE),(.424,.009,BLACK),
            (.428,.009,FE),(.429,.008,EDGE),(.433,.008,BLACK),(.435,.010,FE),
            (.438,.010,FE),(.439,.008,BLACK),(.445,.008,FE),(.447,.009,FE),
            (.472,.009,BLACK),(.473,.008,FE),(.473,.004,EDGE),(.453,.004,RUB)],n=12)
    for s in (-1,1):
        g.box(RUB,(s*.0088,.107,.463),(.0008,.0035,.019))
        for j in range(3):
            g.box(FE,(s*.009,.107,.457+.006*j),(.0008,.012,.001))
    hull(g,FE,[(.288,.103,.131,.022,.003),(.296,.101,.135,.024,.003),
               (.314,.102,.134,.023,.003),(.321,.105,.128,.018,.003)])
    g.rod(BLACK,(-.015,.136,.300),(.015,.136,.300),.006,10)
    g.box(BLACK,(0,.140,.312),(.015,.009,.036),edge=.002)
    for s in (-1,1):
        screw(g,s*.0152,.136,.300,.004)
        g.box(FE,(s*.007,.141,.328),(.004,.012,.012),edge=.001)

def rifle(g,first_person,fore):
    if not first_person:
        from tern_carried import carried
        return carried(g,solid_side,vertical)
    g.near_finish=first_person
    stock(g,first_person)
    grips(g,first_person)
    receiver(g,first_person)
    nose(fore if fore is not None else g)
    # Rail lands top out at .150 m. This web bridges their grooves and
    # overlaps the underside of the machined shoe at .1544 m.
    g.box(BLACK,(0,.152,.020),(.021,.0068,.058),edge=.001)
    tern_prism(g,first_person)

def magazine(g):
    if not g.mid:
        g.box(FE,(0,.017,0),(.030,.126,.052))
        return
    rows=[(-.079,.029,.050,-.005,.003),(-.044,.029,.050,-.005,.003),
          (-.012,.029,.050,-.003,.003),(.018,.030,.050,.001,.003),(.045,.030,.051,.009,.003)]
    g.form(FE,Z,rows,turn(90,0,0))
    g.box(BLACK,(0,-.045,.009),(.032,.006,.054),(-14,0,0),.001)
    if not g.hi:return
    for sign in (-1,1):
        for offset in (-.016,0,.016):
            prev=None
            for z,w,_,v,_ in rows:
                row=[(sign*(w*.5+out),-z,offset+v+dz)
                     for dz,out in [(-.003,-.0004),(-.0015,.0012),(.0015,.0012),(.003,-.0004)]]
                if prev:
                    for j,c in enumerate((BLACK,FE,EDGE)):
                        g.face(c,[prev[j],prev[j+1],row[j+1],row[j]][::sign])
                prev=row

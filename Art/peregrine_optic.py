"""Top-mounted 4x. The base, rail and optic are all on the moving feed cover."""
from shapes import BLACK, FE, RUB, EDGE, RED, turn, np, pi, sin, cos
from section_arms import pad, cast, plate, m, pin
from forge import spin, face_glass
from support import part

def fit(g, eye):
    # Local to the hinge at (0,148,193). Keep the teeth outside the
    # clamp, with a pair of opposing jaws below the rail's shoulders.
    if not g.mid:
        pad(g,BLACK,(0,56,-129),(39,54,163))
        return
    cast(g,BLACK,[(-184,17,22,18,1),(-179,15,24,24,2),
                  (-47,15,24,24,2),(-43,17,22,18,1)])
    pad(g,FE,(0,24,-114),(16,4,133),.8)
    if g.hi:
        for i in range(14):
            z=-179+10*i
            cast(g,FE,[(z-2.48,25,30,21,1.8),(z+2.48,25,30,21,1.8)])
        for side in (-1,1):
            pad(g,BLACK,(side*12.25,29,-123),(5.2,8.8,72),1.)
            pad(g,FE,(side*11.2,26.4,-123),(5.6,2,69),.65)
    else:
        pad(g,FE,(0,28,-115),(21,4,131))
    part(g,lambda o:body(o,eye),(0,.017-.148,.032-.193))
    if eye:
        g.pupil_data=(.212-.148,-.024-.193,.0142)

def _hood(g,eye):
    # Shear the hood lip, not the glass. Tangents include the changing
    # axial displacement so the forging shades continuously up to its bevel.
    rows=[(65,24.4,0,BLACK),(71,25.2,0,BLACK),(73,25.6,0,FE),
          (90,25.6,.46,BLACK),(91.2,24.8,.46,FE),(91.2,21.4,.46,BLACK),
          (89.8,20.8,.46,FE),(74.5,20.8,0,RUB),(73,19.8,0,BLACK),(70,19.8,0,RUB)]
    if not g.hi:rows=[rows[i] for i in (0,3,5,9)]
    n=48 if eye else 20 if g.hi else 10
    a=np.arange(n)*2*pi/n
    c,s=np.cos(a),np.sin(a)
    for z,r,k,col in rows:
        ring=m(np.column_stack((r*c,195+r*s,z+k*r*s)))
        if z!=65:
            dr=r-r0
            dz=z-z0+s*(k*r-k0*r0)
            def normals(slope):
                v=np.column_stack((c*dz,s*dz+slope*dr,np.full(n,-dr)))
                return v/np.linalg.norm(v,axis=1)[:,None]
            p,q=normals(k0),normals(k)
            for i in range(n):
                j=(i+1)%n
                g.face(col,[prev[i],prev[j],ring[j],ring[i]],[p[i],p[j],q[j],q[i]])
        prev,z0,r0,k0=ring,z,r,k
    face_glass(g,.071,.195,0,.020,1,32 if eye else 14)

def body(g,eye):
    def tube(rows,n):
        spin(g,[(z*.001,r*.001,c) for z,r,c in rows],.195,0,n,False,False)
    n=48 if eye else 20
    if not g.hi:
        tube([(-57,17,BLACK),(-25,16,BLACK),(-24,21,BLACK),(-9,17,BLACK),
              (14,16.8,BLACK),(44,20,BLACK),(52,24,BLACK),(65,24.4,BLACK)],20)
        face_glass(g,-.056,.195,0,.017,-1,10)
        _hood(g,False)
        pad(g,BLACK,(0,166,37),(29,10,74))
        cast(g,BLACK,[(-1,168,183,23,2),(63,168,181,23,2),(74,168,173,20,2)])
        g.rod(RED,m((0,212,14)),m((0,223,95)),.0025,8)
        g.rod(BLACK,(0,.21,.003),(0,.222,.003),.009,10)
        return
    # Dovetailed sole rising into the swept web beneath the objective.
    cast(g,BLACK,[(0,163,166,25,1),(2,161,168,32,1.6),
                  (72,161,168,32,1.6),(76,163,166,27,1)])
    cast(g,FE,[(0,167,173,20,1),(3,166,174,26,1.5),
               (71,166,172,25,1.5),(75,167,170,21,1)])
    cast(g,BLACK,[(-5,173,185,18,2),(-3,171,187,23,2),
                   (12,169,186,23,2),(48,168,182,26,2),
                   (68,168,181,27,2),(79,168,178,24,2),(85,168,170,19,.8)])
    for z in (12,61):
        for side in (-1,1):
            x=side*15.5
            g.rod(BLACK,m((x,163,z)),m((x+side*3.3,163,z)),.0067 if side<0 else .0044,16)
            g.rod(FE,m((side*18.8,163,z)),m((side*20.1,163,z)),.0044,8)
            pin(g,side*20.25,163,z,2.55,eye)
    # Knurled eye guard, locking nut, then the four tie-bolt shoulders.
    tube([(-48,14.2,RUB),(-54,14.2,RUB),(-55,14.7,FE),(-56,14.7,RUB),
          (-57,15.6,RUB),(-57,17.6,RUB),(-56,18,BLACK),(-52,18,RUB),
          (-51,16.1,FE),(-45,16.1,BLACK),(-44,17.1,FE),(-41,17.1,BLACK),
          (-40,16.1,RUB),(-28,16.1,BLACK),(-27,19.6,BLACK),(-26,20.8,FE),
          (-21,20.8,BLACK),(-20,18.1,BLACK),(-12,18.1,BLACK),(-9,16.5,FE)],72 if eye else 24)
    if not eye:face_glass(g,-.054,.195,0,.0145,-1,18)
    tube([(-9,16.5,BLACK),(7,18.2,BLACK),(12,18.2,BLACK),(14,16.7,FE),
          (43,19.8,BLACK),(51,23.9,BLACK),(65,24.4,BLACK)],n)
    _hood(g,eye)
    for x in (-11.4,11.4):
        for y in (180.8,209.2):
            def along(z):return m((x,y,z))
            g.rod(BLACK,along(-26),along(-12),.0048,12)
            g.rod(BLACK,along(-12),along(-6),.0048,12,end=.0018)
            g.rod(FE,along(-28.8),along(-26),.0032,10)
            g.rod(RUB,along(-29.1),along(-28.8),.0017,6)
    # Arched collector in a recessed channel. Low twin raised lips protect
    # the exposed fibre from the rear fitting to the swept front corner.
    path=[(9,214),(15,214),(39,219),(56,222),(76,223.5),(96,223.8),(100,222)]
    cast(g,BLACK,[(z,y-5,y-.35,8,1.2) for z,y in path])
    for (z,y),(zz,yy) in zip(path,path[1:]):
        g.rod(RED,m((0,y,z)),m((0,yy,zz)),.00172,10 if eye else 7)
        for side in (-1,1):
            g.rod(FE,m((side*3,y-.6,z)),m((side*3,yy-.6,zz)),.0011,8)
    # Low offset adjusters seated into forged flats.
    for angle in (0,-90,90):
        axis=turn(0,0,angle)
        origin=m((0,195,2))
        def at(t):return origin+axis@m((0,t,0))
        end=26 if angle==0 else 23
        radius=8.8 if angle==0 else 8.1 if angle==90 else 5.8
        for a,b,r,c in [(13,19.5,radius+1.6,BLACK),(19.5,20.5,radius-.7,FE),
                          (20.5,end,radius,RUB),(end,end+.65,radius-.55,BLACK)]:
            g.rod(c,at(a),at(b),.001*r,24 if eye else 12)
        if eye:
            for j in range(20):
                basis=axis@turn(0,j*18,0)
                g.box(BLACK,at(end-1.18)+basis@m((0,0,radius)),m((.73,2.3,.46)),basis)

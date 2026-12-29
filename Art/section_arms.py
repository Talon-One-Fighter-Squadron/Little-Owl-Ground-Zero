"""Common fittings for the Kestrel and Clove. Dimensions in rig millimetres."""
from shapes import BLACK, EDGE, FE, RUB, RED, STONE, OD, AL, turn, np, Shape
from forge import hull, profile, spin
from support import part

STIPPLE=34
COMPOSITE=35

def m(p):
    return np.asarray(p)*.001

def cast(g,c,rows,x=0):
    hull(g,c,m(rows),x*.001)

def plate(g,c,points,width,x=0):
    profile(g,m(points).tolist(),c,.001*width,.001*x)

def pad(g,c,p,d,e=0,r=(0,0,0)):
    g.box(c,m(p),m(d),r,e*.001)

def drive_wall(g,x,y,z,s,r,n):
    # Same phase and radius as the inherited screw insert in forge.screw.
    a=np.arange(n)*s*2*np.pi/n
    rim=m(np.column_stack([np.zeros(n),r*.49*np.cos(a),r*.49*np.sin(a)]))
    low=rim+m((x,y,z))
    high=low+m((s*.5,0,0))
    for i in range(n):
        g.face(RUB,[low[i-1],low[i],high[i],high[i-1]])

def pin(g,x,y,z,r,detail=False):
    # Short recessed fastener. Both the outer wall and socket meet the rim.
    s=1 if x>0 else -1
    n=8 if detail else 6
    a=np.arange(n)*s*2*np.pi/n
    radial=m(np.column_stack([np.zeros(n),r*np.cos(a),r*np.sin(a)]))
    base=radial+m((x-1.8*s,y,z))
    lip=radial+m((x+.34*s,y,z))
    for i in range(n):
        g.face(BLACK,[base[i-1],base[i],lip[i],lip[i-1]])
    if not detail:
        g.face(FE,lip)
        return
    seat=radial*.52+m((x+.14*s,y,z))
    for i in range(n):
        g.face(FE,[lip[i-1],lip[i],seat[i],seat[i-1]])
    g.face(RUB,seat)

class SectionPrism(Shape):
    # The scalloped knobs are concave. Triangulate their caps about the
    # axle, not the edge, to avoid overlapping fans and inverted triangles.
    def face(self,col,pts,ns=None,uv=None):
        if len(pts)>=64 and ns is None:
            center=np.mean(pts,axis=0)
            for i in range(len(pts)):
                super().face(col,[center,pts[i-1],pts[i]])
            return
        super().face(col,pts,ns,uv)

    def rod(self,col,a,b,r,n=12,end=None,cap=True):
        # The narrow indicator bands wrap the ridged outer wall.
        if not cap:r*=.993
        super().rod(col,a,b,r,n,end,cap)

def section_prism(g):
    from prism import optic,tern_scale,tern_shift
    p=SectionPrism(g.lod)
    optic(p,'Kite',True)
    # Seat the side dial in a recessed collar.
    p.rod(BLACK,(.021,.2063,.0392),(.030,.2063,.0392),.010,20)
    v=np.frombuffer(b''.join(p.v),'<f4').reshape(-1,8).copy()
    v[:,:3]=(v[:,:3]+[0,.008,0])*tern_scale+tern_shift
    faces=np.asarray(p.f).reshape(-1,3)
    # The shared casting has a repeated pair on the shoe and one inverted
    # facet. Correct them here without changing any other optic.
    _,ids=np.unique(v[:,:3],axis=0,return_inverse=True)
    _,first=np.unique(np.sort(ids.ravel()[faces],axis=1),axis=0,return_index=True)
    faces=faces[np.sort(first)]
    a,b,c=v[faces,:3].transpose(1,0,2)
    flip=(np.cross(b-a,c-a)*v[faces,3:6].mean(1)).sum(1)<0
    faces[flip]=faces[flip,::-1]
    g.f.extend((faces+len(g.v)).ravel().tolist())
    g.v.extend(row.tobytes() for row in v)

def scope(g,eye,x):
    # Bake the ocular and controls into the same single render mesh.
    # Lateral offset stays in rig space so the camera ray and coating agree.
    if x:
        cast(g,BLACK,[(-19,139,147,84,2),(-13,137,151,89,3),
                      (51,137,151,89,3),(55,139,147,81,2)],x*.5)
        if g.hi:
            for z in (-8,43):
                pin(g,x*.5-44.9,144,z,2.6,eye)
    cast(g,BLACK,[(-16,143,151,22,2),(-12,141,155,29,3),
                  (49,141,155,29,3),(53,143,151,22,2)],x)
    if eye:
        part(g,section_prism,(x*.001,0,0))
        g.compact_prism=True
    else:
        from tern_carried import prism
        part(g,prism,(x*.001,0,0))
        if g.hi:
            # Close the sides of the two raised drive inserts on this shoe.
            for z in (1,36.8):
                drive_wall(g,x-16.8,155,z,-1,3.7,8)

def hands(g,eye,x,z,drop):
    # The underside of the shoe overlaps its mounting plate. The same
    # waisted grip fits the working hand on both asymmetrical mounts.
    if g.hi:
        from tern import vertical
        part(g,lambda o:vertical(o,eye),(x*.001,drop*.001,z*.001-.215))
        if eye:
            for dz in (-10,10):
                g.rod(BLACK,m((x-24.9,81+drop,z+dz)),m((x+24.9,81+drop,z+dz)),.0051,8)
        else:
            for dz in (-10,10):
                for s in (-1,1):
                    drive_wall(g,x+s*24,81+drop,z+dz,s,6.9,6)
        g.form(STIPPLE,(0,.008,-.004),m([(-54,31,40,0,6),(-34,29,35,2,6),
              (-16,32,39,3,7),(21,34,40,1,7),(45,33,40,0,6),(50,35,42,0,6)]),turn(108,0,0))
        pad(g,BLACK,(0,-40,-19),(35,7,42),1.7,(18,0,0))
        g.ribbon(BLACK,m([(0,57,15),(0,29,21),(0,24,29),(0,24,55),
                           (0,31,63),(0,56,67)]),.014,thick=.005)
        g.ribbon(FE,m([(0,56,43),(0,42,39),(0,33,44)]),.006,thick=.004)
    else:
        pad(g,RUB,(x,38+drop,z),(34,105,42))
        pad(g,RUB,(0,9,-4),(32,106,38),r=(18,0,0))
        if g.mid:pad(g,BLACK,(0,26,40),(12,5,57))

def top(g,a,b,h,close):
    # One bridge underneath. Only expose the cuts outside the prism shoe.
    pad(g,BLACK,(0,h+3,(a+b)/2),(19,7,b-a))
    if not g.hi:return
    step=10 if close else 13
    for z in range(a+4,b,step):
        if -13<z<51:continue
        pad(g,FE,(0,h+7,z),(22,5,step*.62))

def controls(g,eye,width):
    if not g.hi:return
    for s in (-1,1):
        w=s*width
        pin(g,w,79,9,5,eye)
        pad(g,BLACK,(w+s*1.1,75,1),(4,6,18),.9 if eye else 0,(-22,0,0))
        panel=26 if width>20 else 23
        pad(g,RED,(s*panel,87,9),(1,1.7,2.4))
        pin(g,w,66,43 if width>20 else 56,2.5)
        if eye:
            pad(g,AL,(s*(width-.4),79,20),(.9,1.4,1.4))
            pad(g,RUB,(s*panel,86,45),(2,9,16),1)
            pad(g,FE,(s*(panel+1.6),85,45),(2,5,11),.6)

def endcap(g,tip,y=107):
    # Cheap connected silhouette for distant infantry.
    pad(g,BLACK,(0,y,tip-16),(24,24,32))

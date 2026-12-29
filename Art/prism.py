"""Offline compact prism fittings for the crew's own material atlas.

The reference is in its own units with +Z toward the eye. Retain the machined
receiver and shoe on the close model. Rebuild the lenses, dials and all troop
LODs. No source material, UVs, decals or OBJ data are read by the game.
"""
from functools import lru_cache
from shapes import *
from scipy.sparse import coo_matrix,csgraph
from forge import spin,face_glass

scale=.136
rear=.014
base=.139
axis=.48245

# The TERN has a lower, narrower shoe than the crew guns. Use one similarity
# transform for the housing, dials, glass and all carried detail levels. The
# input coordinates include the common .008 m riser on the old rail.
tern_scale=.58
tern_shift=np.array([0.,.0611,.002])

def tern_prism(g,eye):
    m=Shape(g.lod)
    optic(m,'Kite',eye)
    first=len(g.v)
    for v in m.v:
        x,y,z,*normal_uv=struct.unpack('<8f',v)
        g.v.append(struct.pack('<8f',x*tern_scale,(y+.008)*tern_scale+tern_shift[1],
                               z*tern_scale+tern_shift[2],*normal_uv))
    g.f.extend(first+i for i in m.f)

@lru_cache(None)
def casting_data():
    vertices=[];normals=[];faces=[]
    for line in (HOME/'CG_Monstrum2x.obj').read_text(encoding='utf8').splitlines():
        t=line.split()
        if not t:continue
        if t[0]=='v':vertices.append([float(x) for x in t[1:4]])
        elif t[0]=='vn':normals.append([float(x) for x in t[1:4]])
        elif t[0]=='f':
            f=[s.split('/') for s in t[1:]]
            for j in range(1,len(f)-1):
                faces.append([[int(f[k][0])-1,int(f[k][2])-1] for k in (0,j+1,j)])
    f=np.array(faces)
    idx=f[:,:,0]
    edges=coo_matrix((np.ones(idx.size),(idx.ravel(),np.roll(idx,1,axis=1).ravel())),shape=(len(vertices),)*2)
    count,group=csgraph.connected_components(edges,directed=False)
    assert count==20 and len(f)==17087
    return np.array(vertices)*[1,1,-1],np.array(normals)*[1,1,-1],f,group[idx[:,0]]

def cast(g,x):
    v,n,f,grp=casting_data()
    pts=v*scale+[x,base,rear]
    use={1:BLACK,5:BLACK,7:FE,8:RUB,9:RUB,10:RUB,11:RUB,13:FE,
        14:BLACK,17:RUB,18:RUB}
    for face,k in zip(f,grp):
        if k not in use:continue
        tri=pts[face[:,0]]
        normals=n[face[:,1]]
        # Planar atlas coordinates stay continuous over each machined face.
        a=int(np.argmax(abs(normals.sum(0))))
        uv=.5+2.8*(tri[:,[(a+1)%3,(a+2)%3]]-[([x,base+.053,rear][(a+1)%3]),([x,base+.053,rear][(a+2)%3])])
        g.face(use[k],tri,normals,uv)

def shoe_screw(g,x,z):
    # Replace the projecting clamp knobs with a shallow bevel and a
    # recessed hex drive. Both heads share the rifle material and draw.
    def point(depth,radius,k):
        a=k*pi/9
        return np.array([x-depth,.155+radius*cos(a),z-radius*sin(a)])
    def ring(depth,radius,hexagon=False):
        p=[point(depth,radius,i) for i in range(18)]
        if hexagon:
            for k in range(0,18,3):
                a,b=p[k],p[(k+3)%18]
                p[k+1]=(2*a+b)/3
                p[k+2]=(a+2*b)/3
        return p
    prev=ring(.0221,.0072)
    for d,r,hexagon,material in [
            (.0237,.0072,False,RUB),(.0242,.0064,False,BLACK),
            (.0273,.0064,False,FE),(.0284,.0054,False,FE),
            (.0284,.0031,True,BLACK),(.0279,.0026,True,FE),
            (.0258,.0026,True,RUB)]:
        nxt=ring(d,r,hexagon)
        for i in range(18):
            g.face(material,[prev[i-1],prev[i],nxt[i],nxt[i-1]])
        prev=nxt
    g.face(RUB,prev[::3])

def dial(g,origin,right,r,length,teeth,rows):
    # A scalloped barrel replaces the thousands of facets in the knurl.
    # One cap and narrow recessed bands give the dial its profile.
    axis0=np.array([1,0,0] if right else [0,1,0])
    o=np.array(origin)
    basis=frame(axis0)
    phase=np.arange(teeth*2)*pi/teeth
    normals=np.stack((np.cos(phase),np.sin(phase),phase*0),axis=1)@basis.T
    radial=normals*np.where((np.arange(2*teeth)%2)[:,None],r*.957,r)
    start=o+radial
    end=start+axis0*length
    for i in range(len(phase)):
        g.face(BLACK if i%2 else FE,[start[i-1],start[i],end[i],end[i-1]])
    g.face(RUB,start[::-1]);g.face(BLACK,end)
    for j in range(1,rows):
        at=o+axis0*(length*j/rows)
        g.rod(RUB,at-axis0*.00026,at+axis0*.00026,r*1.004,teeth,cap=False)
    g.rod(FE,o+axis0*length,o+axis0*(length+.00056),r*.965,teeth,end=r*.89)

def optic(g,k,eye):
    x=-.072 if k=='Peregrine' else -.052 if k=='Clove' else 0.
    y=base+scale*axis
    if x:g.box(FE,(x*.5,.144,.027),(.046-x,.016,.094),edge=.003)
    # Measurements from the stepped shoulders on the supplied housing.
    def bell(rows,segments,cy=y):
        spin(g,[(rear+z*scale,r*scale,c) for z,r,c in rows],cy,x,segments,False,False)
    if not eye:
        # No per-soldier optic object, glass material, script or extra draw.
        g.box(BLACK,(x,.155,.031),(.046,.020,.105))
        g.box(BLACK,(x,.174,.015),(.043,.024,.075))
        bell([(-.655,.21,BLACK),(-.29,.21,BLACK),(-.255,.197,FE),(.30,.197,BLACK),
              (.37,.212,FE),(.61,.212,BLACK)],16)
        g.rod(BLACK,(x,.226,.001),(x,.255,.001),.022,16)
        g.rod(FE,(x+.023,y,.039),(x+.047,y,.039),.013,12)
        if g.hi:
            g.rod(BLACK,(x,.228,.038),(x,.251,.038),.013,12)
            for z in (.002,.061):
                g.rod(FE,(x-.0284,.155,z),(x-.021,.155,z),.0064,10)
                g.rod(RUB,(x-.0286,.155,z),(x-.0283,.155,z),.0028,6)
            bell([(-.655,.180,FE),(-.655,.21,BLACK)],16)
            bell([(.61,.212,BLACK),(.61,.167,FE)],16)
            face_glass(g,rear-.654*scale,y,x,.02455,-1,16)
            face_glass(g,rear+.609*scale,y,x,.0229,1,16)
        else:
            g.rod(GLASS,(x,y,rear-.655*scale),(x,y,rear+.61*scale),.0279,16)
        return
    cast(g,x)
    for z in (.002,.061):shoe_screw(g,x,z)
    # Continuous, open rear retaining rings. The view-only coated pupil is
    # seated in the last recess. No opaque glass or imported logo in the bore.
    # From the recess out to the viewer-facing annulus, then forward
    # along the outer wall. Overlap the cast lip by a millimetre.
    bell([(-.591,.170,RUB),(-.624,.172,RUB),(-.627,.176,BLACK),
          (-.627,.182,RUB),(-.641,.182,BLACK),(-.646,.189,FE),
          (-.6555,.192,BLACK),(-.6555,.206,BLACK),(-.652,.211,FE),
          (-.641,.211,BLACK),(-.563,.211,BLACK),(-.556,.203,FE)],112)
    bell([(.292,.166,BLACK),(.302,.188,BLACK),(.358,.188,FE),(.382,.212,BLACK),(.563,.212,BLACK),
          (.610,.207,FE),(.610,.194,RUB),(.54,.163,BLACK)],40,base+.4716*scale)
    face_glass(g,rear+.54*scale,base+.4716*scale,x,.0222,1,32)
    g.box(BLACK,(x,.157,.031),(.030,.013,.099),edge=.002)
    g.box(BLACK,(x,.165,.006),(.036,.012,.060),edge=.003)
    z=rear-.09455*scale
    g.rod(BLACK,(x,.232,z),(x,.241,z),.0214,48)
    dial(g,(x,.2408,z),False,.0225,.0156,64,6)
    dial(g,(x,.233,rear+.177*scale),False,.0132,.0176,32,4)
    dial(g,(x+.029,.2063,rear+.1853*scale),True,.0132,.0175,32,4)
    for j in range(32):
        a=j*pi/16
        g.box(STONE,(x+.0214*sin(a),.2380,z-.0214*cos(a)),
            (.00034,.003 if j%4==0 else .00135,.00026),(0,-math.degrees(a),0))

def clear_pupil(g,fore,lateral,tern=False):
    # Partition the first-person mesh once at bake time. Hide only surfaces
    # behind the glass that could intrude into the focused view. Capped dials
    # and edge details stay in the common mesh at every angle.
    xyz=np.frombuffer(b''.join(g.v),'<8f')[:,:3].astype(float)
    if tern or getattr(g,'compact_prism',False):
        # Test the whole rifle, not just the reduced optic, in the same
        # coordinates as the original aperture and eye-relief samples.
        # Offset sights shrink around their own optical axis.
        origin=np.array([lateral,0.,0.])
        xyz=(xyz-tern_shift-origin-getattr(g,'prism_shift',0.))/tern_scale+origin
    y,z,radius=getattr(g,'pupil_data',(.008+base+scale*axis,rear-.6555*scale,.02322))
    xyz-=[lateral,y,z]
    idx=np.array(g.f).reshape(-1,3)
    tri=xyz[idx]
    pupil=np.zeros(len(idx),bool)
    for distance in (.148,.174,.248):
        depth=distance+tri[:,:,2:]
        xy=tri[:,:,:2]/np.maximum(depth,.01)
        delta=np.roll(xy,-1,axis=1)-xy
        t=np.clip(-(xy*delta).sum(2)/np.maximum((delta*delta).sum(2),1.e-14),0,1)
        d2=((xy+t[:,:,None]*delta)**2).sum(2)
        cross=xy[:,:,0]*delta[:,:,1]-xy[:,:,1]*delta[:,:,0]
        centre=(cross.min(1)>0)|(cross.max(1)<0)
        pupil|=((d2.min(1)<(radius/(distance+.00876))**2)|centre)&(tri[:,:,2].max(1)>.010)
    # Keep the flared ocular itself intact.
    pupil&=(tri[:,:,2].mean(1)>.011)
    ids,inv=np.unique(idx[pupil].reshape(-1),return_inverse=True)
    fore.f.extend((inv+len(fore.v)).tolist())
    fore.v.extend(g.v[i] for i in ids)
    ids,inv=np.unique(idx[~pupil].reshape(-1),return_inverse=True)
    g.v=[g.v[i] for i in ids];g.f=inv.tolist()

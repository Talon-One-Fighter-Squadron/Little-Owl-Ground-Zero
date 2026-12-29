"""Little Owl equipment. Authored in metres. X right, Y up, Z forward.
Keys and origin are the game animation sockets, never centered by the exporter.
Run build.py in Python with numpy, PIL, scipy. Then import_blender.py in Blender.
"""
from pathlib import Path
from math import pi,cos,sin,sqrt
import math, struct
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as blur
HOME=Path(__file__).parent
OUT=HOME.parent/'Baked'
# Base, cold edge finish, Parkerized, alloy, rubber, web, drab, stone,
# woven nylon, binding, ochre, safety, glass, brass, white paint, blue steel.
BLACK,EDGE,FE,AL,RUB,WEB,OD,STONE,CANVAS,BIND,OCHRE,RED,GLASS,BRASS,INK,BLUE=range(16)
palette=[
 (0x303437,.37,.37),(0x596165,.54,.52),(0x424a4f,.55,.36),(0x959b99,.78,.57),
 (0x181b1c,.01,.16),(0x474d44,.015,.21),(0x424940,.09,.24),(0x777662,.06,.25),
 (0x4e594e,.01,.155),(0x343a36,.02,.21),(0xbd934b,.21,.35),(0x923832,.20,.40),
 (0x233d46,.67,.94),(0xb99a5f,.59,.53),(0xabaab0,.09,.35),(0x48575d,.43,.44)]
def atlas():
    # Uniform tile pitch in world space. Keep the atlas padded for mipmaps.
    rng=np.random.default_rng(1625)
    n=256
    base=np.zeros((n*4,n*4,3),np.uint8);spec=np.zeros((4*n,4*n,4),np.uint8)
    y,x=np.indices((n,n))
    for k,(t,m,s) in enumerate(palette):
        rgb=np.array([(t>>16)&255,(t>>8)&255,t&255],np.float32)
        grain=rng.normal(size=(n,n))
        crock=blur(grain,(3,9))*9
        pin=(grain>2.53)*rng.uniform(.18,.5,(n,n))
        marks=blur(grain,(.49,4))*.23
        fabric=k in (WEB,STONE,CANVAS,BIND)
        if fabric:
            twill=(np.sin(y*1.56+x*.23)*np.sin(x*1.41-y*.11)+.34*np.cos((x+y)*.89))
            noise=.054*grain+.076*twill+.063*crock
        elif k==GLASS:
            noise=np.cos(x*.019+y*.014)*.11+.005*grain
        else:
            noise=.033*grain+.051*crock+.54*pin+marks*.43
            # Scuffs and shallow stamped steel dings. Vary finish more than pigment.
            for j in range(36):
                xx,yy=rng.uniform(0,n,2);ln=rng.uniform(1,10);slope=rng.uniform(-1,1)
                noise+=np.maximum(0,1-abs(yy-y+slope*(x-xx)))*np.maximum(0,1-abs(x-xx)/ln)*rng.uniform(-.16,.31)
        row=(3-k//4)*n;col=(k%4)*n
        base[row:row+n,col:col+n]=np.clip(rgb*(1+noise[...,None]),0,255)
        mask=spec[row:row+n,col:col+n]
        mask[:,:,0]=mask[:,:,1]=mask[:,:,2]=round(m*255)
        mask[:,:,3]=np.clip((s+noise*.38-.034*crock)*255,5,249)
    from finish import paint
    base,spec=paint(base,spec)
    Image.fromarray(base).save(OUT/'AirWeave.png',optimize=True)
    Image.fromarray(spec).save(OUT/'AirFinish.png',optimize=True)

def unit(v):
    a=np.linalg.norm(v);return np.array(v,dtype=float)/max(1.e-10,a)
def frame(v):
    z=unit(v)
    ref=(0.,1.,0.) if abs(z[1])<.88 else (0.,0.,1.)
    x=unit(np.cross(ref,z));y=np.cross(z,x)
    return np.array([x,y,z]).T
def turn(a,b,c):
    a,b,c=np.deg2rad([a,b,c]);ca,cb,cc=cos(a),cos(b),cos(c);sa,sb,sc=sin(a),sin(b),sin(c)
    return np.array([[cb,0,sb],[0,1,0],[-sb,0,cb]]) @ np.array([[1,0,0],[0,ca,-sa],[0,sa,ca]]) @ np.array([[cc,-sc,0],[sc,cc,0],[0,0,1]])
def rotation(r):
    return turn(*r) if isinstance(r,tuple) else r
Z=(0,0,0)
class Shape:
    def __init__(self,lod):
        self.lod=lod;self.hi=lod==0;self.mid=lod<2
        self.v=[];self.f=[];self.idx={};self.n=0
    def face(self,col,pts,ns=None,uv=None):
        # Winding is authored outward. Share position/normal/UV at smooth rings.
        p=np.array(pts)
        n=np.cross(p[1]-p[0],p[2]-p[0]);length=np.linalg.norm(n)
        if length<1e-10:return
        n=n/length
        if ns is None:ns=[n]*len(p)
        if uv is None:
            k=np.argmax(abs(n));a=(k+1)%3;b=(k+2)%3
            # Use a bounded projection within one physical swatch.
            def tex(t):
                m=t.mean()
                density=13.5 if col==33 and getattr(self,'near_finish',False) else 3.0
                return .5+(t-m)*min(density,.78/max(float(np.ptp(t)),.001))+.025*sin(m*97)
            uv=np.array([tex(p[:,a]),tex(p[:,b])]).T
        ids=[]
        for pos,normal,st in zip(p,ns,uv):
            u=(col%4+.06+.88*max(0,min(1,st[0])))*.25
            v=(col//4+.06+.88*max(0,min(1,st[1])))*.125
            if col>=35:
                lo,hi=((17,222),(239,358),(379,488))[col-35]
                u=(lo+(hi-lo)*max(0,min(1,st[0])))/1024
                v=.5+(3*128+11+105*max(0,min(1,st[1])))/2048
            elif col>=32:
                # Tern stock, upper and hand-stipple share panel seven.
                lo,hi=((12,200),(216,410),(424,499))[col-32]
                u=(512+lo+(hi-lo)*max(0,min(1,st[0])))/1024
                v=.5+(3*128+11+105*max(0,min(1,st[1])))/2048
            elif col>=16:
                i=col-16
                u=((i%2)*512+12+487*max(0,min(1,st[0])))/1024
                v=((i//2)*128+11+105*max(0,min(1,st[1])))/2048+.5
            key=struct.pack('<8f',*pos,*normal,u,v)
            ix=self.idx.get(key)
            if ix is None:
                ix=len(self.v);self.v.append(key);self.idx[key]=ix
            ids.append(ix)
        for j in range(2,len(ids)):
            self.f.extend([ids[0],ids[j-1],ids[j]])
    def box(self,col,c,size,r=Z,edge=0):
        c=np.array(c);h=np.array(size)*.5;R=rotation(r)
        # Edge facet normals are continuous at the land, flat on the broad faces.
        e=min(edge,np.min(h)*.86) if self.hi else 0
        inner=h-e
        axes=np.eye(3)
        for i in range(3):
            a=i;b=(i+1)%3;d=(i+2)%3
            for sign in [-1,1]:
                quad=[(1,1),(-1,1),(-1,-1),(1,-1)][::sign]
                base=c+R[:,a]*(sign*h[a])
                self.face(col,[base+R[:,b]*x*inner[b]+R[:,d]*y*inner[d] for x,y in quad])
        if not e:return
        for a in range(3):
            b=(a+1)%3;d=(a+2)%3
            for s in [-1,1]:
                for t in [-1,1]:
                    nn=R[:,a]*s;mm=R[:,b]*t
                    cen=c+nn*inner[a]+mm*inner[b]
                    k=R[:,d]*inner[d]*(s*t)
                    self.face(col,[cen+e*nn-k,cen+e*mm-k,cen+e*mm+k,cen+e*nn+k],[nn,mm,mm,nn])
        for a in [-1,1]:
            for b in [-1,1]:
                for d in [-1,1]:
                    q=np.array([a,b,d])
                    cen=c+R@(q*inner)
                    normals=(R*q).T[::a*b*d]
                    self.face(col,[cen+e*n for n in normals],normals)
    def form(self,col,c,rings,r=Z):
        # Chamfered body with a variable width, height, and corner at each station.
        R=rotation(r);prior=None
        for z,w,h,y,ch in rings:
            a=.5*w;b=.5*h;t=min(ch,a*.88,b*.88)
            p=np.array([[a-t,b],[t-a,b],[-a,b-t],[-a,t-b],[t-a,-b],[a-t,-b],[a,t-b],[a,b-t]])
            row=[np.array(c)+R@np.array([u,v+y,z]) for u,v in p]
            if prior is None:self.face(col,row[::-1])
            else:
                for i in range(8):self.face(col,[prior[i-1],prior[i],row[i],row[i-1]])
            prior=row
        self.face(col,row)
    def rod(self,col,a,b,r,n=12,end=None,cap=True):
        a=np.array(a);b=np.array(b);d=b-a
        if np.dot(d,d)<1e-10:return
        R=frame(d)
        n=n if self.hi else max(5,n//2) if self.mid else 5
        ring=[R[:,0]*cos(2*pi*i/n)+R[:,1]*sin(2*pi*i/n) for i in range(n)]
        p=[a+r*x for x in ring];q=[b+(r if end is None else end)*x for x in ring]
        for i in range(n):
            self.face(col,[p[i-1],p[i],q[i],q[i-1]],[ring[i-1],ring[i],ring[i],ring[i-1]],[(i/n,0),((i+1)/n,0),((i+1)/n,1),(i/n,1)])
        if cap:
            self.face(col,p[::-1]);self.face(col,q)
    def tube(self,col,points,r,n=8):
        for a,b in zip(points,points[1:]): self.rod(col,a,b,r,n)
    def bar(self,col,a,b,w,h=None,e=0):
        d=np.subtract(b,a)
        self.box(col,(np.array(a)+b)/2,(w,h or w,np.linalg.norm(d)),frame(d),e)
    def ribbon(self,col,pts,w,axis=(1,0,0),thick=.005):
        p=np.array(pts)
        for a,b in zip(p,p[1:]):
            z=unit(b-a);y=unit(np.cross(z,axis));x=np.cross(y,z)
            self.box(col,(a+b)*.5,(w,thick,np.linalg.norm(b-a)+thick*.7),np.array([x,y,z]).T)
    def write(self,f):
        if len(self.v)>65534: raise ValueError(len(self.v))
        f.write(struct.pack('<2i',len(self.v),len(self.f)))
        f.write(b''.join(self.v));f.write(np.array(self.f,dtype='<u2').tobytes())
def bake(models):
    atlas()
    stats=[]
    with (OUT/'AirObjects.bin').open('wb') as f:
        f.write(struct.pack('<ii',0x4c4f4101,len(models)))
        for name,build in models.items():
            f.write(struct.pack('<B',len(name))+name.encode('ascii'))
            stat=[name]
            for lod in range(3):
                shape=Shape(lod);build(shape);shape.write(f)
                stat.append(len(shape.f)//3)
            stats.append(stat)
    (OUT/'AirObjects.tsv').write_text('model\tnear\tmedium\tdistant\n'+'\n'.join('\t'.join(map(str,line)) for line in stats)+'\n')

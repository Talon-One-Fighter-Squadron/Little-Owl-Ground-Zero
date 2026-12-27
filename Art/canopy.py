"""Radial gores with shared tension points. Runtime and DCC share these vertices.
UV unit = one gore x radial section. For the cords, x selects the skirt
attachment and negative y encodes distance along the corresponding line.
"""
from shapes import *
from math import tau
def panel(x,t):
    a=x*tau/28
    f=x-math.floor(x)
    angle=.076+t*1.347
    phase=math.sin(pi*f)**.89
    lobe=phase*(.24+.76*math.sin(t*pi*.51))
    ripple=.019*sin(x*11+t*37)*phase*t
    r=4.754*math.sin(angle)/math.sin(1.423)+lobe*(.124+ripple)*t
    y=5.63+4.12*(math.cos(angle)-math.cos(1.423))+.076*lobe-.228*lobe*t**9
    return np.array([r*cos(a),y,r*sin(a)])
def section(x,t):
    span=panel(x+.023,t)-panel(x-.023,t)
    slope=panel(x,t+.012)-panel(x,t-.012)
    n=unit(np.cross(span,slope))
    return panel(x,t),n
def attachment(x,u):
    side=1 if cos(x*tau/28)>=0 else -1
    p=np.array([side*.143,-.016,.001])
    ring=np.array([side*.284,.495,.166])
    if u<0:return ring+(ring-p)*u*2
    return ring+(panel(x,1)-ring)*u-np.array([0,.024*sin(u*pi),0])
def canopy(lod,rest=False):
    cuts=(8,4,2)[lod]
    levels=(17,10,5)[lod]
    cols=cuts*28
    verts=[];faces=[]
    def quad(b,up,right=1):
        faces.extend([(b,b+right,b+up),(b+right,b+right+up,b+up)])
    for i in range(levels+1):
        t=i/levels
        for j in range(cols+1):
            x=j/cuts
            p,n=section(x,t)
            verts.append([*p,*n,x,t])
            if i<levels and j<cols:quad(len(verts)-1,cols+1)
    def cord(x,rows,r,w,n):
        start=len(verts)
        normal=attachment(x,rows[-1])-attachment(x,rows[0])
        ref=frame(normal)
        for i,u in enumerate(rows):
            for j in range(n):
                a=tau*j/n
                norm=ref[:,0]*cos(a)+ref[:,1]*sin(a)
                offset=ref[:,0]*r*cos(a)+ref[:,1]*w*sin(a)
                if rest:offset+=attachment(x,u)
                verts.append([*offset,*norm,x,-1-u])
                if i+1<len(rows):quad(len(verts)-1,n,1 if j<n-1 else 1-n)
    for index in [0,14]:
        cord(index,[-.5,-.11,-.09,0],.018,.008,6 if lod==0 else 4)
        if not lod:
            cord(index,[-.145,-.12],.023,.016,8)
            cord(index,[-.042,-.019],.023,.016,8)
    count=(28,28,14)[lod]
    for j in range(count):
        r=(.0055,.0092,.0155)[lod]
        cord(j*28//count,np.linspace(0,1,(7,4,2)[lod]),r,r,(4,3,3)[lod])
    return np.array(verts,dtype='<f4'),np.array(faces,dtype='<u2')
def bake_silk():
    with (OUT/'AirFoil.bin').open('wb') as f:
        f.write(struct.pack('<ii',0x4c4f4101,1))
        f.write(b'\x04Silk')
        for i in range(3):
            v,t=canopy(i)
            f.write(struct.pack('<2i',len(v),t.size))
            f.write(v.tobytes());f.write(t.tobytes())
if __name__=='__main__':bake_silk()

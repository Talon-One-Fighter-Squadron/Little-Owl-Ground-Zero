"""Validate an artist round trip by indexed triangles, including UVs and normals."""
import struct,sys,pathlib,csv
import numpy as np
base=pathlib.Path(__file__).resolve().parents[1]
def read(file):
    meshes={}
    with file.open('rb') as f:
        magic,n=struct.unpack('<ii',f.read(8));assert magic==0x4c4f4101
        for _ in range(n):
            name=f.read(f.read(1)[0]).decode()
            for i in range(3):
                v,t=struct.unpack('<ii',f.read(8))
                a=np.frombuffer(f.read(32*v),'<f4').reshape(v,8)
                idx=np.frombuffer(f.read(2*t),'<u2')
                assert idx.max()<v and len(idx)==t and t%3==0 and np.isfinite(a).all()
                assert (name,i) not in meshes
                meshes[name,i]=a[idx]
        assert not f.read(1)
    return meshes
if __name__=='__main__':
    src=read(base/'Baked/AirObjects.bin')
    dst=read(pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else base/'Evidence/Equipment/checked.bin')
    assert src.keys()==dst.keys()
    a=[]
    for (part,i),x in src.items():
        y=dst[part,i]; assert x.shape==y.shape
        delta=np.abs(x-y)
        angle=np.linalg.norm(x[:,3:6]-y[:,3:6],axis=1)
        a.append([part,i,len(x)//3,delta[:,:3].max(),delta[:,6:].max(),np.degrees(2*np.arcsin(np.clip(.5*angle,0,1))).max()])
    with (base/'Evidence/scene.csv').open('w',newline='') as f:
        w=csv.writer(f);w.writerow(['part','LOD','triangles','max_position_axis_m','max_uv_axis','max_normal_deg']);w.writerows(a)
    peaks=np.amax([x[3:] for x in a],axis=0)
    print(len(a),'levels',sum(x[2] for x in a),'triangles, worst errors',peaks)
    print('worst normals:',[(r[0],r[1],round(float(r[-1]),4)) for r in sorted(a,key=lambda x:-x[-1])[:4]])
    if any(peaks>np.array([.0001,.00001,.25])):raise ValueError("round trip changed shape or shading")

"""Refresh the primary rifle, moving pieces, sights and HUD without changing other gear."""
import io, struct
from aid_weave import bake_aid
from field import bake_sights
from shapes import Shape, OUT, atlas
from arms import weapons

def refresh():
    path=OUT/'AirObjects.bin'
    data=path.read_bytes()
    src=io.BytesIO(data)
    magic,count=struct.unpack('<ii',src.read(8))
    assert magic==0x4c4f4101
    out=io.BytesIO()
    out.write(data[:8])
    table=['model\tnear\tmedium\tdistant']
    models=weapons()
    pending={'Heron','HeronMag','Kite','KiteMag','Kestrel','Peregrine','Clove','TernLatch'}
    for i in range(count):
        start=src.tell()
        key=src.read(src.read(1)[0]).decode('ascii')
        out.write(data[start:src.tell()])
        stat=[key]
        for lod in range(3):
            start=src.tell()
            verts,idx=struct.unpack('<ii',src.read(8))
            src.seek(verts*32+idx*2,1)
            if key in pending:
                mesh=Shape(lod)
                models[key](mesh)
                mesh.write(out)
                idx=len(mesh.f)
            else:
                out.write(data[start:src.tell()])
            stat.append(str(idx//3))
        if key in pending:
            pending.remove(key)
            print(*stat)
        table.append('\t'.join(stat))
    if 'TernLatch' in pending:
        key='TernLatch'
        pending.remove(key)
        out.write(bytes([len(key)])+key.encode('ascii'))
        stat=[key]
        for lod in range(3):
            mesh=Shape(lod)
            models[key](mesh)
            mesh.write(out)
            stat.append(str(len(mesh.f)//3))
        table.append('\t'.join(stat))
        out.seek(4)
        out.write(struct.pack('<i',count+1))
    assert not pending and src.tell()==len(data)
    atlas()
    bake_sights()
    bake_aid()
    path.write_bytes(out.getvalue())
    path.with_suffix('.tsv').write_text('\n'.join(table)+'\n')

if __name__=='__main__':
    refresh()

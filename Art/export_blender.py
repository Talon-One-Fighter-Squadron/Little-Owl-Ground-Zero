"""Write an edited AirObjects.bin from the inventory scene.
blender -b Equipment.blend --python-exit-code 5 --python export_blender.py -- OUTPUT.bin
Only the in-game equipment is exported. The shader-packed Silk mesh is authored
separately in canopy.py and is deliberately left untouched.
"""
from pathlib import Path
import bpy,sys,struct,math
from mathutils import Matrix
dest=Path(sys.argv[sys.argv.index('--')+1])
def game(p):return (-p.y,p.z,p.x)
def collect(child,ob):
    # Parent transforms provide staging and animated sockets, never baked here.
    obj=ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh=obj.to_mesh(preserve_all_data_layers=True,depsgraph=bpy.context.evaluated_depsgraph_get())
    try:
        transform=child.matrix_world.inverted() @ ob.matrix_world
        normal=transform.to_3x3().inverted().transposed()
        src=mesh.attributes.get('SourceNormal')
        ref=mesh.attributes.get('ImportedCorner')
        uv=mesh.uv_layers.get('Kit')
        if uv is None:raise ValueError('Missing Kit UV on '+ob.name)
        mesh.calc_loop_triangles()
        verts={}
        ids=[]
        winding=(0,2,1) if transform.to_3x3().determinant()>0 else (0,1,2)
        for tri in mesh.loop_triangles:
            if tri.area<1.e-11:continue
            for k in winding:
                n=tri.loops[k]
                v=mesh.vertices[mesh.loops[n].vertex_index].co
                vec=game(transform @ v)
                corner=mesh.corner_normals[n].vector
                if src and ref and (ref.data[n].vector-corner).length_squared<1e-12:
                    exact=src.data[mesh.loops[n].vertex_index].vector
                    if exact.length_squared>.5:corner=exact
                no=game((normal @ corner).normalized())
                st=uv.data[n].uv
                if not all(math.isfinite(x) for x in (*vec,*no,*st)):raise ValueError(ob.name)
                key=struct.pack('<8f',*vec,*no,*st)
                ids.append(verts.setdefault(key,len(verts)))
        if not (2<len(verts)<=65534 and 2<len(ids)<500000):raise ValueError(ob.name)
        return struct.pack('<ii',len(verts),len(ids))+b''.join(verts.keys())+struct.pack('<%dH'%len(ids),*ids)
    finally:obj.to_mesh_clear()
assemblies={o['part']:o for o in bpy.data.objects if o.get('part') and o['part']!='Silk'}
if not assemblies:raise ValueError('No equipment in this blend.')
blocks=[]
for key,assembly in sorted(assemblies.items()):
    lods={o['lod']:o for o in assembly.children if 'lod' in o and o.type=='MESH'}
    if set(lods)!={0,1,2}:raise ValueError(key+' requires 3 levels')
    encoded=key.encode('ascii')
    if len(encoded)>127:raise ValueError(key)
    blocks.append(struct.pack('B',len(encoded))+encoded)
    for i in range(3):blocks.append(collect(assembly,lods[i]))
file=struct.pack('<ii',0x4c4f4101,len(assemblies))+b''.join(blocks)
dest.write_bytes(file)
print('EXPORTED',len(assemblies),'parts',len(file),'bytes')

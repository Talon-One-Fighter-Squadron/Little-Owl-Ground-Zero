"""Create the editable artist file and reference views from the source geometry.
Run Blender in background with --python import_blender.py -- <name> [all|key] [px].
Coordinates in the file are X along the item, Z up. Mesh origins are animation sockets.
"""
from pathlib import Path
import sys,struct,bpy
from mathutils import Vector
from math import radians
P=Path(__file__).resolve().parent
out=P.parent/'Baked'
cmd=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
name=cmd[0] if cmd else 'Equipment'
what=cmd[1] if len(cmd)>1 else ''
size=int(cmd[2]) if len(cmd)>2 else 1560
evidence=P.parent/'Evidence'/name
evidence.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
root=scene.collection
objects={}
def collection(label,parent=root):
    link=bpy.data.collections.new(label);parent.children.link(link);return link
art=collection('Airborne')
lit=bpy.data.materials.new('Field equipment | shared atlas')
lit.use_nodes=True
tree=lit.node_tree
surface=tree.nodes.get('Principled BSDF')
def add(kind,x,y):
    n=tree.nodes.new('ShaderNode'+kind);n.location=(x,y);return n
for boolean in [0,1]:
    n=add('TexImage',-760,160-boolean*370)
    image=n.image=bpy.data.images.load(str(out/('AirFinish.png' if boolean else 'AirWeave.png')))
    if boolean:image.colorspace_settings.name='Non-Color';image.alpha_mode='CHANNEL_PACKED'
    image.pack()
    image.filepath_raw="//../../Baked/"+image.name
    if not boolean:tree.links.new(n.outputs[0],surface.inputs['Base Color'])
    else:
        tree.links.new(n.outputs[0],surface.inputs['Metallic'])
        inv=add('Math',-290,-320);inv.operation='SUBTRACT';inv.inputs[0].default_value=1
        tree.links.new(n.outputs[1],inv.inputs[1]);tree.links.new(inv.outputs[0],surface.inputs['Roughness'])
fabric=bpy.data.materials.new('Woven olive | deployment handled in Silk.shader')
fabric.diffuse_color=(.16,.19,.108,1)
def pt(v):return (v[2],-v[0],v[1])
def assembly(key,child):
    group=collection(key,art)
    x=bpy.data.objects.new(key,None)
    x.empty_display_size=.05;group.objects.link(x)
    x['part']=key
    objects[key]=(x,group)
    for lod in range(3):
        nv,nt=struct.unpack('<ii',child.read(8))
        vertices=list(struct.iter_unpack('<8f',child.read(32*nv)))
        tris=list(struct.iter_unpack('<HHH',child.read(nt*2)))
        mesh=bpy.data.meshes.new(key+'.L'+str(lod))
        # A handedness change swaps the winding once.
        mesh.from_pydata([pt(v) for v in vertices],[],[(a,c,b) for a,b,c in tris])
        mesh.materials.append(fabric if key=='Silk' else lit)
        mesh.polygons.foreach_set('use_smooth',[True]*len(tris))
        uv=mesh.uv_layers.new(name='Kit')
        uv.data.foreach_set('uv',[f for a,b,c in tris for idx in (a,c,b) for f in vertices[idx][6:]])
        ns=[pt(v[3:]) for v in vertices]
        attr=mesh.attributes.new(name='SourceNormal',type='FLOAT_VECTOR',domain='POINT')
        attr.data.foreach_set('vector',[v for p in ns for v in p])
        if key!='Silk':mesh.normals_split_custom_set_from_vertices(ns)
        mesh.update()
        # The split-normal codec can quantize authored tangents. Preserve an
        # exact reference to what Blender decoded so artists can still edit it.
        if key!='Silk':
            ref=mesh.attributes.new(name='ImportedCorner',type='FLOAT_VECTOR',domain='CORNER')
            parts=[0.0]*(3*len(mesh.loops))
            mesh.corner_normals.foreach_get('vector',parts)
            ref.data.foreach_set('vector',parts)
        ob=bpy.data.objects.new(mesh.name,mesh)
        group.objects.link(ob);ob.parent=x;ob['lod']=lod
        if lod>0:ob.hide_set(True);ob.hide_render=True
for b in ('AirObjects.bin','AirFoil.bin'):
    with open(out/b,'rb') as f:
        h,n=struct.unpack('<ii',f.read(8))
        if h!=0x4c4f4101:raise ValueError('Bad source.')
        for _ in range(n):
            key=f.read(f.read(1)[0]).decode()
            assembly(key,f)
def locate(child,base,translation):
    if child not in objects:return
    obj=objects[child][0]
    obj.parent=objects[base][0];obj.location=pt(translation)
items=['Heron','Peregrine','Condor','Kestrel','Clove','Kite']
for j,k in enumerate(items):
    mag=((.086,.001,.127) if j in (1,2) else (0,-.008,[.103,0,0,.105,.124,.101][j]))
    locate(k+'Mag',k,mag)
    objects[k][0].location=(0,0,(5-j)*.58+.36)
locate('Feed','Peregrine',(0,.148,.193))
locate('Flap','Pack',(0,.201,-.267))
extras=[k for k,v in objects.items() if k not in items and not v[0].parent and k!='Silk']
for i,k in enumerate(extras):objects[k][0].location=(2.01+(i%4)*1.33,0,3.07-i//4*1.26)
objects['Silk'][0].location=(14,0,0)
readme=bpy.data.texts.new('Start here')
readme.write('Little Owl | Airborne Infantry\n\nThe six designs are drawn at game scale, with magazines and covers on their animation sockets. L0 is visible. L1 and L2 are hidden. The Shader reference is in Art/Silk.shader. The raw Silk object stores rest geometry and line parameters, not final deformed fabric. The uniforms are resolved in game and never reshipped. See the README for the procedural sources, rebuild and export instructions.\n')
studio=collection('Review')
def point(o,p,target):
    o.location=p;o.rotation_euler=(Vector(target)-Vector(p)).to_track_quat('-Z','Y').to_euler()
scene.world=bpy.data.worlds.new('Overcast')
scene.world.color=(.47,.53,.62)
def soft(label,p,power,wide,rgb):
    data=bpy.data.lights.new(label,'AREA');data.energy=power;data.shape='DISK';data.size=wide;data.color=rgb
    obj=bpy.data.objects.new(label,data);studio.objects.link(obj);point(obj,p,(.2,0,1.7))
soft('Key',(-1.7,-2.2,5.4),470,3.3,(1,.938,.85))
soft('Edge',(1.1,1.66,3.91),510,2.85,(.73,.85,1))
soft('Bounce',(2,-2.9,.85),223,3.18,(.89,.93,1))
cam=bpy.data.objects.new('Study',bpy.data.cameras.new('Study'));studio.objects.link(cam);scene.camera=cam
cam.data.type='ORTHO';cam.data.ortho_scale=3.92
point(cam,(1,-6,2),(.21,0,1.75))
scene.render.engine='CYCLES'
scene.cycles.samples=14;scene.cycles.use_denoising=True
scene.cycles.max_bounces=3
scene.render.resolution_x=size;scene.render.resolution_y=round(size*.54);scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
scene.render.film_transparent=True
scene.view_settings.view_transform='AgX'
scene.render.filepath='//study.png'
for area in bpy.context.screen.areas if bpy.context.screen else []:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_location=Vector((.245,0,1.67))
        area.spaces.active.region_3d.view_distance=4
        area.spaces.active.overlay.show_overlays=False
        area.spaces.active.shading.color_type='TEXTURE'
bpy.ops.wm.save_as_mainfile(filepath=str(evidence/(name+'.blend')),compress=True,relative_remap=False)
print('EQUIPMENT SAVED',len(objects))
if what and what!='none':
    try:
        prefs=bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type='OPTIX';prefs.get_devices()
        available=False
        for d in prefs.devices:
            d.use=d.type=='OPTIX'
            if d.use:available=True
        if available:scene.cycles.device='GPU'
    except Exception as e:print('CPU rendering',e)
    for k in items if what=='all' else what.split('+'):
        o=objects[k][0]
        center=Vector(((.78 if k=='Heron' else .745 if k in items[1:3] else .608 if k=='Kestrel' else .47)*.5-.11,0,.069))+o.location
        point(cam,center+Vector((2.37,-5,1.25)),center)
        cam.data.ortho_scale=1.072 if k in items[:3] else .883 if k=='Kestrel' else .775
        for key,(obj,tree) in objects.items():
            parent=obj
            while parent.parent is not None:parent=parent.parent
            tree.hide_render=parent!=o
        scene.render.filepath=str(evidence/(k+'.png'))
        bpy.ops.render.render(write_still=True)
        print('RENDERED KIT',k)

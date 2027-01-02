"""Blender 5.1 from project root. Pass the folder containing both Tripo GLBs after --."""
import bpy, sys, math, json, struct
from mathutils import Vector, Matrix
from pathlib import Path
import numpy as np

folder=Path(sys.argv[sys.argv.index('--')+1])
dest=Path.cwd()/'Assets/Art/RoomKit'
def load(source,name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(source),merge_vertices=True)
    mesh,=bpy.context.selected_objects
    bpy.context.view_layer.objects.active=mesh
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    raw=source.read_bytes()
    size=struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:20+size])
    for key,ext in [('basecolor','.jpg'),('normal','Normal.png'),('rm','Mask.jpg')]:
        image,=[i for i in doc['images'] if '_'+key+'.' in i['name']]
        view=doc['bufferViews'][image['bufferView']]
        start=size+28+view.get('byteOffset',0)
        (dest/(name+ext)).write_bytes(raw[start:start+view['byteLength']])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.separate(type='LOOSE')
    bpy.ops.object.mode_set(mode='OBJECT')
    return sorted(bpy.context.selected_objects,key=lambda o:sum(v.co.z for v in o.data.vertices)/len(o.data.vertices))

def coords(o):
    return np.array([v.co[:] for v in o.data.vertices])
def align(o,name,yaw,height):
    o.data.materials.clear()
    o.name=o.data.name=name
    o.data.transform(Matrix.Rotation(math.radians(yaw),4,'Z'))
    v=coords(o)
    v-=(v.min(0)+v.max(0))*.5
    if name=='FuneralBell':
        # Fit the broad circular lip, ignoring the clapper below it.
        pts=v[np.linalg.norm(v[:,:2],axis=1)>.209]
    else:
        # Fit a rigid support plane through the four feet or runners.
        feet=[]
        for a in [-1,1]:
            for b in [-1,1]:
                side=v[(v[:,0]*a>.045)&(v[:,1]*b>.035)]
                feet.append(side[side[:,2].argmin()])
        pts=np.array(feet)
    A,B,_=np.linalg.lstsq(np.column_stack((pts[:,:2],np.ones(len(pts)))),pts[:,2],rcond=None)[0]
    q=Vector((-A,-B,1)).rotation_difference(Vector((0,0,1)))
    o.data.transform(q.to_matrix().to_4x4())
    v=coords(o)
    lo,hi=v.min(0),v.max(0)
    origin=(lo+hi)*.5
    origin[2]=hi[2]-.035 if name=='FuneralBell' else lo[2]
    if name=='FuneralBell':origin[:2]=v[v[:,2]>hi[2]-.05,:2].mean(0)
    factor=height/(hi[2]-lo[2])
    if name=='ChapelPew':factor=2.46/(hi[0]-lo[0])
    if name=='FuneralBier':factor=2.52/(hi[0]-lo[0])
    o.data.transform(Matrix.Scale(factor,4)@Matrix.Translation(-Vector(origin)))
    if name=='ChapelPew':
        # Tripo expanded the seat. Fit the aisle footprint and keep the back low.
        o.data.transform(Matrix.Diagonal(Vector((1,.65,.93,1))))
    print(name,np.ptp(coords(o),axis=0),A,B)
bell,chair,horse=load(folder/'chair horse bell (1).glb','ChapelKeepsakes')
if chair.bound_box[0][0]>horse.bound_box[0][0]:chair,horse=horse,chair
align(chair,'CeremonialChair',-40,.96)
align(horse,'RockingHorse',22,.59)
align(bell,'FuneralBell',0,.91)
bpy.ops.export_scene.fbx(filepath=str(dest/'ChapelKeepsakes.fbx'),object_types={'MESH'},bake_space_transform=True,bake_anim=False)

bier,pew=load(folder/'pew bier.glb','ChapelWood')
align(pew,'ChapelPew',12.4,1)
align(bier,'FuneralBier',-3.8,1)
bpy.ops.export_scene.fbx(filepath=str(dest/'ChapelWood.fbx'),object_types={'MESH'},bake_space_transform=True,bake_anim=False)

import bpy, bmesh
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(Path.cwd()/'Assets/Art/Prefabs/Floors/cobblestone_tiled.fbx'))
for ob in bpy.context.selected_objects:
    print(ob.name,ob.dimensions[:],ob.location[:],ob.rotation_euler[:],len(ob.data.polygons),[m.name for m in ob.data.materials])
bpy.context.view_layer.objects.active=bpy.context.selected_objects[0]
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.separate(type='LOOSE')
bpy.ops.object.mode_set(mode='OBJECT')
# Retain the bevels and UV islands from the original cobbles. Pull only
# their bottom edges down to form the two courses of risers.
import random
from mathutils import Vector
rng=random.Random(141)
stones=[o for o in bpy.context.selected_objects if o.dimensions.x>.30 and o.dimensions.y>.34 and o.dimensions.x<.61]
mortar=next(o for o in bpy.context.selected_objects if len(o.data.polygons)==1)
blocks=[]
def row(x,y,z,width,depth,n,turn=False):
    unit=width/n
    for j in range(n):
        src=rng.choice(stones)
        ob=src.copy()
        ob.data=src.data.copy()
        bpy.context.collection.objects.link(ob)
        low=Vector(ob.bound_box[0])
        size=ob.dimensions.copy()
        for v in ob.data.vertices:
            u,w,h=v.co-low
            if turn:u,w=1-w/size.y,u/size.x
            else:u,w=u/size.x,w/size.y
            v.co=(x+unit*j-.008+(unit+.016)*u,y-.008+(depth+.016)*w,z+(.069*(h/size.z-1) if h>.0001 else -.19))
        blocks.append(ob)
# Centre is the binding stone. Blender +Y is local Unity +Z.
# Long coping blocks across the front and rear cover the ends of the
# side runs. The lower tier is one full border stone deep.
for z,w,d,n in [(.18,4.32,7.2,6),(.36,3.6,6.4,5)]:
    y=-.92-d/2
    for edge in [y,y+d-.4]:row(-w/2,edge,z,w,.4,n)
    for x in [-w/2,w/2-.36]:
        for k in range(8):row(x,y+.4+k*(d-.8)/8,z,.36,(d-.8)/8,1,True)
for k in range(11):
    row(-1.44,-3.72+k*5.6/11,.36,2.88,5.6/11,6)
# Reuse the recessed grout surface and its atlas mapping from the floor.
for z,w,d in [(0,4.18,7.06),(.18,3.46,6.26)]:
    core=mortar.copy()
    core.data=mortar.data.copy()
    bpy.context.collection.objects.link(core)
    for v in core.data.vertices:
        v.co=(v.co.x*w/3,v.co.y*d/3-.92,z+.104)
    blocks.append(core)
bpy.ops.object.select_all(action='DESELECT')
for o in blocks:o.select_set(True)
bpy.context.view_layer.objects.active=blocks[0]
bpy.ops.object.join()
result=bpy.context.object
result.name=result.data.name='Chancel'
print('Chancel',result.dimensions[:],len(result.data.polygons),[m.name for m in result.data.materials])
bpy.ops.export_scene.fbx(filepath=str(Path.cwd()/'Assets/Art/RoomKit/Chancel.fbx'),use_selection=True,bake_space_transform=True,bake_anim=False)

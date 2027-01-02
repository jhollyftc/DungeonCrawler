"""Run in Blender from project root. Pass the supplied GLB after --."""
import bpy, sys
import numpy as np
from pathlib import Path
from mathutils import Matrix

dest=Path.cwd()/"Assets/Art/Characters/Kobold/Spear"
dest.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=sys.argv[sys.argv.index("--")+1])
obj,=[o for o in bpy.context.scene.objects if o.type=="MESH"]
v=np.array([tuple(obj.matrix_world @ i.co) for i in obj.data.vertices])
axis=np.linalg.eigh(np.cov(v.T))[1][:,-1]
axis*=np.sign(axis[2])
h=v@axis
t=(h-h.min())/np.ptp(h)
# Refine the shaft axis on the exposed wood, away from the blade.
def center(a,b):
    q=v[(t>a)&(t<b)]
    return (q.min(0)+q.max(0))/2
grip=center(.35,.39)
axis=center(.55,.61)-center(.07,.13)
axis/=np.linalg.norm(axis)
blade=v[(t>.77)&(t<.83)]
x=np.linalg.eigh(np.cov(blade.T))[1][:,-1]
x-=axis*(x@axis)
x*=np.sign(x[0])/np.linalg.norm(x)
axes=np.stack((x,np.cross(axis,x),axis))
coords=(v-grip)@axes.T
coords*=np.array([.83,.83,1])*1.38/np.ptp(coords[:,2])
obj.matrix_world=Matrix.Identity(4)
obj.name="Kobold Spear"
for vertex,p in zip(obj.data.vertices,coords):
    vertex.co=p
obj.data.update()
obj.data.materials.clear()
for suffix,role in (("","basecolor"),("Normal","normal"),("Mask","rm")):
    image,=(i for i in bpy.data.images if i.name.endswith("_"+role))
    (dest/("Spear"+suffix+".jpg")).write_bytes(image.packed_file.data)
mod=obj.modifiers.new("Game mesh","DECIMATE")
mod.ratio=.24
bpy.context.view_layer.objects.active=obj
bpy.ops.object.modifier_apply(modifier=mod.name)
print("Spear",len(obj.data.polygons),coords.min(0),coords.max(0))
bpy.ops.export_scene.fbx(filepath=str(dest/"Spear.fbx"),object_types={"MESH"},bake_space_transform=True,bake_anim=False)

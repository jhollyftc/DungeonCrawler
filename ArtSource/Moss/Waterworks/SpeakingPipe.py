"""Blender 5.1 from project root, optional -- <Brass Pipe.glb>.

Keep the original Tripo UVs, normals and three JPEG maps. Unity owns the
shared dungeon material and import settings alongside the exported mesh.
"""
from pathlib import Path
from math import atan2
import sys

import bpy
from mathutils import Vector, Matrix

source = Path(sys.argv[sys.argv.index("--")+1]) if "--" in sys.argv else Path.home()/"Downloads/Brass Pipe.glb"
dest = Path.cwd()/"Assets/Resources/Memories"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(source), merge_vertices=True)
pipe, = (o for o in bpy.context.scene.objects if o.type == 'MESH')
bpy.context.view_layer.objects.active = pipe
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
pipe.name = pipe.data.name = "SpeakingPipe"

# Socket at floor level. Aim the bell centre along Blender +Y (Unity -Z).
# A uniform scale preserves the round section through the elbow and rim.
vertices = pipe.data.vertices
def bounds_centre(points):
    return Vector([(min(a)+max(a))*.5 for a in zip(*points)])

base = bounds_centre(v.co for v in vertices if v.co.z < .03)
base.z = min(v.co.z for v in vertices)
lip = bounds_centre(v.co for v in vertices if v.co.y < -.22)
lip.y = -.268
axis = lip-base
scale = 1.34/axis.z
fit = Matrix.Rotation(atan2(axis.x, axis.y),4,'Z') @ Matrix.Scale(scale,4) @ Matrix.Translation(-base)
pipe.data.transform(fit)
# The scanned end has a roughly 9 degree slant and a wavy rim. Straighten
# only the flare, then dress its high spots to the cover's flat seat.
for v in vertices:
    x,y,z=v.co
    t=max(0,min(1,(y-.31)/.19))
    v.co.y=min(.585,y+t*t*(3-2*t)*(.05*(z-1.34)-.15*x))
pipe.data.update()
print("Bell centre relative to base",fit@lip,"radius",max(v.co.x for v in vertices if v.co.z<.03))

for suffix, role in (("", "basecolor"),("Normal", "normal"),("Mask", "rm")):
    image, = (i for i in bpy.data.images if i.name.endswith("_"+role))
    packed = image.packed_file.data
    assert packed[:2] == b'\xff\xd8'
    (dest/("PipeBrass"+suffix+".jpg")).write_bytes(packed)
pipe.data.materials.clear()
# Unbroken projection across the atlas islands. Red marks sheltered seams.
grain=pipe.data.uv_layers.new(name="Patina")
wear=pipe.data.color_attributes.new(name="Deposit",type="FLOAT_COLOR",domain="POINT")
pipe.data.color_attributes.active_color=wear
for v in vertices:
    x,y,z=v.co
    lip=max(0,1-abs(y-.549)/.04)
    rings=max(0,1-abs(y-.22)/.039) if z>1.06 else 0
    foot=max(0,1-z/.32)
    wear.data[v.index].color=(max(lip,rings,foot),0,0,1)
for loop in pipe.data.loops:
    x,y,z=vertices[loop.vertex_index].co
    grain.data[loop.index].uv=(x+.72*y,z-.51*y)
pipe.data.uv_layers.active_index=0
bpy.ops.export_scene.fbx(filepath=str(dest/"SpeakingPipe.fbx"), object_types={"MESH"},
                         bake_space_transform=True, bake_anim=False)

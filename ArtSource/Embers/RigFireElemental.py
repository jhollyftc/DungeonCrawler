"""Rebuild the skinned ash elemental from the supplied Tripo model with Blender 5.1.
Run in background with factory settings. Unity drives the deform bones in actor space.
"""
from pathlib import Path
import bpy
from mathutils import Vector

src = Path.home() / 'Documents/Forgotten/GLB Models/fire elemental.glb'
dest = Path(__file__).resolve().parents[2] / 'Assets/Art/Embers'
dest.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(src), merge_vertices=True)
mesh, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
mesh.name = mesh.data.name = 'Basalt'
paint, = [im for im in bpy.data.images if im.packed_file]
(dest / 'Basalt.jpg').write_bytes(paint.packed_file.data)
mesh.data.materials.clear()
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
scale = 2.18
mesh.scale = (scale,) * 3
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bones = bpy.data.armatures.new('Pyre')
rig = bpy.data.objects.new('Pyre', bones)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')

def joint(name, start, end, parent=None):
    b = bones.edit_bones.new(name)
    b.head = Vector(start) * scale
    b.tail = Vector(end) * scale
    if parent:
        b.parent = bones.edit_bones[parent]
    mesh.vertex_groups.new(name=name)

hip = (0, .009, .49)
joint('Mantle', hip, (0, .001, .743))
joint('Crown', (0, 0, .745), (0, 0, .915), 'Mantle')
for sign, side in ((-1, 'A'), (1, 'B')):
    shoulder = (.119*sign, .006, .711)
    elbow = (.258*sign, .011, .686)
    wrist = (.378*sign, -.012, .674)
    joint('Upper'+side, shoulder, elbow, 'Mantle')
    joint('Lower'+side, elbow, wrist, 'Upper'+side)
    joint('Claw'+side, wrist, (.49*sign,-.035,.636), 'Lower'+side)
n = 7
step = hip[2]/n
for i in range(n):
    joint('Wake'+str(i), (0,.009,(n-i)*step), (0,.009,(n-i-1)*step),
          'Wake'+str(i-1) if i else 'Mantle')
bpy.ops.object.mode_set(mode='OBJECT')

def ramp(a, b, x):
    t = min(1, max(0, (x-a)/(b-a)))
    return t*t*(3-2*t)

# Analytic weights keep duplicated UV border vertices and the hard armor ridges together.
for v in mesh.data.vertices:
    x, y, z = v.co/scale
    side = 'A' if x < 0 else 'B'
    x = abs(x)
    w = {}
    if z < .54:
        w['Mantle'] = 1
        for i in range(n):
            top = (n-i)*step
            t = ramp(top+.047, top-.047, z)
            w['Mantle' if not i else 'Wake'+str(i-1)] -= t
            w['Wake'+str(i)] = t
    else:
        arm = ramp(.085, .135, x) * ramp(.575,.648,z)
        elbow = ramp(.224, .287, x)
        wrist = ramp(.355, .398, x)
        head = ramp(.735,.776,z) * ramp(.078,.045,x)
        w = {'Mantle': 1-arm-head, 'Crown': head, 'Upper'+side: arm*(1-elbow),
             'Lower'+side: arm*(elbow-wrist), 'Claw'+side: arm*wrist}
    assert abs(sum(w.values())-1) < .00001 and min(w.values())>=0
    for name, weight in w.items():
        if weight > 0:
            mesh.vertex_groups[name].add([v.index], weight, 'REPLACE')
mesh.parent = rig
mesh.modifiers.new('Pyre', 'ARMATURE').object = rig
bpy.ops.export_scene.fbx(filepath=str(dest / 'FireElemental.fbx'),
                         object_types={'MESH', 'ARMATURE'}, add_leaf_bones=False,
                         bake_anim=False, axis_forward='-Z', axis_up='Y', use_tspace=False)
print('Pyre:', len(bones.bones), 'joints,', len(mesh.data.vertices), 'weighted vertices', mesh.dimensions[:])

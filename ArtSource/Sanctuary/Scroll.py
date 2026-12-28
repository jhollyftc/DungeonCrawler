"""Convert the supplied Scroll GLB in Blender 5.1, from the Unity project root."""
import bpy
from pathlib import Path

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(Path.home() / 'Documents/Forgotten/GLB Models/Scroll.glb'))
scroll, = (o for o in bpy.context.scene.objects if o.type == 'MESH')
out = Path.cwd() / 'Assets/Resources/Undercroft'
bpy.context.view_layer.objects.active = scroll
scroll.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# Put the lowest point on the supporting surface and centre the two ends.
xs, ys, zs = zip(*(v.co[:] for v in scroll.data.vertices))
scale = 0.42 / (max(xs) - min(xs))
origin = ((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, min(zs))
for v in scroll.data.vertices:
    v.co = [(p - base) * scale for p, base in zip(v.co, origin)]

for source, suffix in [('Scroll_basecolor', ''), ('Scroll_normal', 'Normal'), ('Scroll_rm', 'Mask')]:
    image = bpy.data.images[source]
    image.filepath_raw = str(out / ('ApothecaryScroll' + suffix + '.png'))
    image.file_format = 'PNG'
    image.save()
scroll.name = scroll.data.name = 'ApothecaryScroll'
scroll.data.materials.clear()
bpy.ops.export_scene.fbx(filepath=str(out / 'ApothecaryScroll.fbx'), use_selection=True,
                         object_types={'MESH'}, bake_space_transform=True, bake_anim=False)
print('Scroll', scroll.dimensions)

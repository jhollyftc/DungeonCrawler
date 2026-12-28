"""Extract three additional objects from the original library without changing the .blend."""
from pathlib import Path
import bpy
from mathutils import Vector, Matrix

source = Path.home() / 'Documents/DungeonCrawler_Assets_2.blend'
out = Path.cwd() / 'Assets/Art/RoomKit'
out.mkdir(exist_ok=True,parents=True)
props = [('Reliquary_01','VotiveCase',1.62),('LootBag','DrawstringBag',.245),
         ('LootBag.001','WornBag',.23)]
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(source),link=False) as (_,data):
    data.objects = [row[0] for row in props]
for obj, (_,name,height) in zip(data.objects,props):
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    lo,hi = (Vector([fn(v.co[i] for v in obj.data.vertices) for i in range(3)]) for fn in (min,max))
    center=(lo+hi)*.5
    center.z=lo.z
    obj.data.transform(Matrix.Scale(height/(hi.z-lo.z),4) @ Matrix.Translation(-center))
    maps = set()
    for node in obj.active_material.node_tree.nodes:
        if node.type != 'TEX_IMAGE': continue
        image=node.image
        suffix = '' if image.colorspace_settings.name=='sRGB' else (
            'Normal' if any(l.to_node.type=='NORMAL_MAP' for l in node.outputs[0].links) else 'Mask')
        maps.add(suffix)
        texture=image.packed_file.data
        extension='.jpg' if texture[:2]==b'\xff\xd8' else '.png'
        (out/(name+suffix+extension)).write_bytes(texture)
        print(name,suffix,image.name)
    assert maps == {'','Normal','Mask'}
    obj.data.materials.clear()
    obj.name=obj.data.name=name
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},
                             bake_space_transform=True,bake_anim=False)
    obj.select_set(False)

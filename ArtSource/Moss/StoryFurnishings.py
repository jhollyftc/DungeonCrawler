"""Blender 5.1, project root. Use -- <GLB folder> for the register and rose, append rose for V2 alone or orra for the scale alone."""
import json
from pathlib import Path
import struct
import sys
import bpy
from mathutils import Vector

source = Path(sys.argv[sys.argv.index("--") + 1])
assets = Path.cwd() / "Assets"

def convert(stem, name, folder, scale, center):
    path = source / (stem + ".glb")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path))
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    low, high = [Vector([fn(v.co[i] for v in obj.data.vertices) for i in range(3)])
                 for fn in (min, max)]
    origin = (low + high) * .5
    if not center:
        origin.z = low.z
    # Preserve the supplied topology, split normals and original UV islands.
    for v in obj.data.vertices:
        v.co = (v.co - origin) * scale
    obj.data.update()
    obj.name = obj.data.name = name
    obj.data.materials.clear()

    raw = path.read_bytes()
    length = struct.unpack_from('<I',raw,12)[0]
    doc = json.loads(raw[20:20+length])
    mat, = doc['materials']
    pbr = mat['pbrMetallicRoughness']
    def extract(texture, suffix):
        image = doc['images'][doc['textures'][texture['index']]['source']]
        view = doc['bufferViews'][image['bufferView']]
        start = length + 28 + view.get('byteOffset',0)
        ext = {'image/jpeg':'.jpg','image/png':'.png'}[image['mimeType']]
        (folder / (name+suffix+ext)).write_bytes(raw[start:start+view['byteLength']])
    extract(pbr['baseColorTexture'], '')
    if not center:
        extract(mat['normalTexture'], 'Normal')
        extract(pbr['metallicRoughnessTexture'], 'Mask')
    bpy.ops.export_scene.fbx(filepath=str(folder / (name+'.fbx')), object_types={'MESH'},
                             bake_space_transform=True, bake_anim=False)
    print(name, 'bounds', list(obj.dimensions), 'triangles', len(obj.data.polygons))

if sys.argv[-1] == "orra":
    convert("Orra's Balance", "OrraBalance", assets/"Art/RoomKit", Vector((1.29,)*3), False)
    sys.exit(0)
# The key rail, ledger and lectern fit the existing gaoler's station footprint.
if sys.argv[-1] != "rose":
    convert("Warden's register", "WardenRegister", assets/"Art/RoomKit", Vector((1.26,.98,1.406)), False)
# The rose is mounted by its centre and sized to the apse in Unity.
convert("Rose of the Forgotten V2", "SanctuaryRose", assets/"Resources/Undercroft", Vector((1,1,1)), True)

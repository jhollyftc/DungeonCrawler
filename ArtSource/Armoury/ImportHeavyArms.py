"""Run Blender --background --factory-startup --python ArtSource/Armoury/ImportHeavyArms.py
from the project, then Tools > Forgotten > Rebuild campaign arms in Unity.
Optional trailing argument after -- is the directory containing the Tripo GLBs.
"""
from pathlib import Path
import struct
import sys
import bpy

source = Path(sys.argv[sys.argv.index('--') + 1]) if '--' in sys.argv[:-1] else Path.home() / 'Documents/Forgotten/GLB Models'
root = Path(__file__).resolve().parents[2]
cache = root / 'Library/Armoury'
art = root / 'Assets/Art/Armoury'
cache.mkdir(parents=True, exist_ok=True)


def bake(name, length, grip, shaft_x, model=None):
    model = model or name
    # The sabres have their cutting edge on the opposite side of the hilt.
    sign = -1 if model.startswith('Sabre_') else 1
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(source / (model + '.glb')))
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    mesh = obj.data
    mesh.transform(obj.matrix_world)
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    normals = mesh.corner_normals
    verts, indices = {}, []
    # Preserve split normals and texture seams. Unity's hand socket points down
    # local -Z. Put the broad cutting edge of the bill on +Y, hook on -Y.
    for tri in mesh.loop_triangles:
        for i in reversed(tri.loops):
            x, y, z = mesh.vertices[mesh.loops[i].vertex_index].co
            nx, ny, nz = normals[i].vector
            vertex = (sign*length*y, sign*length*(shaft_x-x), length*(grip-z),
                      sign*ny, -sign*nx, -nz, *uv[i].uv)
            indices.append(verts.setdefault(vertex, len(verts)))
    assert len(verts) < 65536 and len(indices) > 0
    with (cache / (name + '.heavy')).open('wb') as out:
        out.write(struct.pack('<II', len(verts), len(indices)))
        for v in verts:
            out.write(struct.pack('<8f', *v))
        out.write(struct.pack('<%dH' % len(indices), *indices))
    for channel in ('basecolor', 'normal', 'rm'):
        image, = [im for im in bpy.data.images if im.name.endswith('_' + channel)]
        assert image.packed_file and image.file_format == 'JPEG'
        (art / (name + '_' + channel + '.jpg')).write_bytes(image.packed_file.data)
    print(model, '->', name, len(verts), 'verts,', len(indices)//3, 'triangles')


bake('Watchspike', 1.49, .324, 0, 'Spear_Watchspike')
bake('Blackbriar', 1.57, .324, 0, 'Spear_Blackbriar')
bake('LongVigil', 1.70, .30, 0, 'Spear_LongVigil')
bake('Reed', .92, .15, -.12, 'Sabre_Reed')
bake('Gloamhook', .95, .18, -.134, 'Sabre_Gloamhook')
bake('NamelessIron', 1.09, .151, 0, 'Sword_LastOath')
bake('Greatsword', 1.55, .257, 0)
bake('Halberd', 2.05, .416, .0036)


def restored(key, model):
    """Keep all rigid parts in one mesh. A final block holds the repaired metal,
    the linear draw deltas or one joint per link for the equipped version.
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(root / 'ArtSource/Armoury/Restored' / (model + '.glb')))
    parts = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    flail = key == 'Chapel'
    bow = key == 'Siege'
    if flail:
        parts.sort(key=lambda o: o.matrix_world.translation.z)
        assert len(parts) == 15 and parts[-1].name.endswith('Crown')

    def axes(p):
        x, y, z = p
        return (-y, z, x) if bow else (y, -x, -z)

    verts, indices = {}, []
    for joint, obj in enumerate(parts):
        mesh = obj.data
        mesh.calc_loop_triangles()
        normal = obj.matrix_world.to_3x3().inverted().transposed()
        draw = mesh.shape_keys.key_blocks.get('Draw') if mesh.shape_keys else None
        tint = mesh.color_attributes.active_color
        uv = mesh.uv_layers.active.data
        for tri in mesh.loop_triangles:
            repair = mesh.materials[tri.material_index].name.startswith('Patinated')
            for i in reversed(tri.loops):
                j = mesh.loops[i].vertex_index
                point = mesh.vertices[j].co
                v = axes(obj.matrix_world @ point)
                n = axes((normal @ mesh.corner_normals[i].vector).normalized())
                color = (0, 0, 0, 0)
                if repair:
                    rgb = tint.data[i if tint.domain == 'CORNER' else j].color
                    color = (*[round(255 * min(1, max(0, c))) for c in rgb[:3]], 255)
                delta = axes(obj.matrix_world.to_3x3() @ (draw.data[j].co - point)) if draw else (0, 0, 0)
                vertex = (*v, *n, *uv[i].uv, *color, joint if flail else 0, *delta)
                indices.append(verts.setdefault(vertex, len(verts)))
    assert len(verts) < 65536 and indices
    with (cache / (key + '.heavy')).open('wb') as out:
        out.write(struct.pack('<II', len(verts), len(indices)))
        for v in verts:
            out.write(struct.pack('<8f', *v[:8]))
        out.write(struct.pack('<%dH' % len(indices), *indices))
        out.write(struct.pack('<II', len(parts) if flail else 0, int(bow)))
        if flail:
            for obj in parts:
                out.write(struct.pack('<3f', *axes(obj.matrix_world.translation)))
        for v in verts:
            out.write(struct.pack('<4B', *v[8:12]))
            if flail:
                out.write(struct.pack('<B', v[12]))
            if bow:
                out.write(struct.pack('<3f', *v[13:]))
    for channel in ('basecolor', 'normal', 'rm'):
        image, = [im for im in bpy.data.images if im.name.endswith('_' + channel)]
        assert image.packed_file and image.file_format == 'JPEG'
        (art / (key + '_' + channel + '.jpg')).write_bytes(image.packed_file.data)
    print(model, '->', key, len(verts), 'verts,', len(indices)//3, 'triangles')


restored('Siege', 'Crossbow_Siege')
restored('Chapel', 'Flail_Chapel')
restored('Exile', 'Rapier_Exile')
restored('BeardedAxe', 'Axe_Bearded')

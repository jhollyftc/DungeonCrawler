"""Run with Blender 5.1 from the Unity root. Retain the original picture sheets.
Outputs self-contained GLBs as well as individual Unity meshes with two submeshes.
The UV windows below are in source pixels (left, top, right, bottom).
"""
from pathlib import Path
from shutil import copyfile
import bpy
import bmesh
import sys
from mathutils import Vector

source = Path.home() / 'Downloads'
art = Path.cwd() / 'Assets/Art/Paintings'
review = Path.cwd() / 'AssetReview/Paintings'
art.mkdir(parents=True, exist_ok=True)
review.mkdir(parents=True, exist_ok=True)

# Apertures measured at the back of each moulding. Fit the rails to the
# proportions of the canvas so figures and the central halo keep their shape.
windows = [
    (.165, .106, .836, .880), (.101, .159, .900, .815),
    (.161, .128, .844, .879), (.088, .116, .920, .881),
    (.052, .097, .948, .869)]
sets = {
    'Barracks': ('Four Unframed Paintings from Forgotten Barracks.png', [
        ('TheCommander', (88, 42, 419, 547)),
        ('Homecoming', (533, 95, 1193, 491)),
        ('TheVigil', (86, 614, 415, 1207)),
        ('ArmsOfTheWatch', (527, 679, 1190, 1141))]),
    'Library': ('Unframed Forgotten Library Paintings.png', [
        ('TheArchivist', (90, 45, 407, 548)),
        ('TheRuinedAbbey', (531, 92, 1185, 497)),
        ('Candlebearer', (84, 616, 413, 1203)),
        ('TheAstronomer', (531, 683, 1183, 1144))]),
    # These masters live in the project. Never replace the new mural with
    # the first draft from Downloads when rebuilding the original pictures.
    'HoodedFlame': (None, [('HoodedFlame', (0, 0, 1774, 887), 4)]),
    'Moss': (None, [('ThomasMoss', (12, 11, 708, 1075), 0),
                    ('AdaMoss', (744, 11, 1440, 1075), 0)]),
    'Venn': (None, [('EleanorVenn', (12, 11, 708, 1075), 2),
                    ('EliasVenn', (740, 11, 1436, 1075), 2)]),
    'Dawn': (None, [('KingsVigil', (10, 6, 758, 505), 3),
                    ('ChapelOfTheUnnamed', (778, 6, 1526, 505), 3),
                    ('WardensPromise', (10, 520, 758, 1019), 3),
                    ('FirstLight', (778, 520, 1526, 1019), 3)])}


def make_picture(donor, material, style, name, region):
    # The four pieces in PictureFrames.glb are islands on opposite sides
    # of x=-.12 and z=.535. Preserve the authored UV seams, trim and normals.
    mesh = donor.data.copy()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if style != 4:
        outside = [v for v in bm.verts if
                   (v.co.x > -.12) != bool(style % 2) or
                   (v.co.z < .535) != (style >= 2)]
        bmesh.ops.delete(bm, geom=outside, context='VERTS')
    lo, hi = (Vector(func(v.co[i] for v in bm.verts) for i in range(3)) for func in (min, max))
    extent = hi - lo
    left, bottom, right, top = windows[style]
    x0, y0, x1, y1 = region
    aspect = (x1 - x0) / (y1 - y0)
    proportion = aspect * (top - bottom) / (right - left)
    if style in (0, 2):
        height = 1.44 if style == 0 else 1.56
        width = height * proportion
    else:
        width = 8.12 if style == 4 else 1.78
        height = width / proportion
    depth = .275 if style == 4 else .123
    # Bottom centre, planar back at Y=0. Set the canvas into the inner rebate.
    def place(u, y, v):
        return Vector(((u - .5) * width, (y - hi.y) / extent.y * depth, v * height))

    for vert in bm.verts:
        p = vert.co
        vert.co = place((p.x - lo.x) / extent.x, p.y, (p.z - lo.z) / extent.z)
    outline = [(left-.012, bottom-.014), (right+.012, bottom-.014)]
    if style == 2:
        # Follow the pointed arch under the star. A rectangular insert would
        # stick out behind the carved shoulders when viewed from the side.
        outline += [(.856,.739), (.829,.79), (.772,.838), (.69,.874),
                    (.58,.897), (.5,.906), (.42,.897), (.312,.874),
                    (.232,.838), (.176,.79), (.149,.739)]
    else:
        outline += [(right+.012, top+.014), (left-.012, top+.014)]
    canvas = bm.faces.new([bm.verts.new(place(u, .007, v)) for u, v in outline])
    mesh.materials.append(material)
    canvas.material_index = 1
    uv = bm.loops.layers.uv.active
    sw, sh = material.node_tree.nodes['Pigment'].image.size
    for loop, (u, v) in zip(canvas.loops, outline):
        fx = (u - left) / (right - left)
        fy = (v - bottom) / (top - bottom)
        loop[uv].uv = ((x0 + fx * (x1 - x0)) / sw, 1 - (y1 - fy * (y1 - y0)) / sh)
    bmesh.ops.triangulate(bm, faces=[canvas])
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.name = name
    frame = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(frame)
    return frame


for group, (sheet, subjects) in sets.items():
    if sheet and '--story' in sys.argv:
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wide = group == 'HoodedFlame'
    kit = 'largeWideFrame' if wide else 'PictureFrames'
    bpy.ops.import_scene.gltf(filepath=str(source / (kit + '.glb')))
    donor = bpy.context.object
    donor.active_material.name = kit
    for suffix in ['normal', 'basecolor', 'rm']:
        image = bpy.data.images[kit + '_' + suffix]
        if sheet:
            (art / (image.name + '.jpg')).write_bytes(image.packed_file.data)
    if sheet:
        copyfile(source / sheet, art / (group + '.png'))
    material = bpy.data.materials.new(group + ' oils')
    material.use_nodes = True
    bsdf = material.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Roughness'].default_value = .88
    pigment = material.node_tree.nodes.new('ShaderNodeTexImage')
    pigment.name = 'Pigment'
    pigment.extension = 'EXTEND'
    pigment.image = bpy.data.images.load(str(art / (group + '.png')))
    material.node_tree.links.new(pigment.outputs[0], bsdf.inputs['Base Color'])
    frames = []
    for i, (name, region, *style) in enumerate(subjects):
        piece = make_picture(donor, material, style[0] if style else i, name, region)
        frames.append(piece)
        bpy.ops.object.select_all(action='DESELECT')
        piece.select_set(True)
        bpy.context.view_layer.objects.active = piece
        # The eight story prefabs reuse the existing Unity meshes with
        # material tiling/offset. Bake equivalent windows for portable GLBs.
        if sheet or (wide and not (art / (name + '.fbx')).exists()):
            bpy.ops.export_scene.fbx(filepath=str(art / (name + '.fbx')), use_selection=True,
                                     object_types={'MESH'}, path_mode='STRIP', bake_space_transform=True,
                                     bake_anim=False)
        if not sheet and not wide:
            piece.location.x = (1 if i % 2 else -1) * (1 if group == 'Dawn' else .67)
            piece.location.z = (.76 if i < 2 else -.76) - piece.dimensions.z * .5
        elif not wide:
            piece.location.x = .61 if i % 2 else -.98
            piece.location.z = (1.01 if i < 2 else -.71) - piece.dimensions.z * .5
    bpy.data.objects.remove(donor, do_unlink=True)
    bpy.ops.export_scene.gltf(filepath=str(review / (group + '.glb')), export_format='GLB',
                              export_yup=True, export_tangents=True, export_keep_originals=False)


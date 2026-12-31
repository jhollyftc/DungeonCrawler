"""Rebuild the shared portcullis. Run with Blender 5.1 in background mode.
The original FBX supplies only the carved arch. Wall_04 is the dungeon wall.
All construction dimensions below are metres in Blender's Z-up world.
"""
from pathlib import Path
from math import pi, sin, cos
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Assets/Art'
ARCHWAYS = ART / 'Models/Archways'
HALF_GAP, GUIDE, ROOF = .170, 1.072, 2.895
SPRING = 1.533
STONE, IRON, ARCH = range(3)
bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    bpy.ops.import_scene.fbx(filepath=str(path), use_image_search=False)
    return bpy.context.selected_objects[0]


wall = load(ART / 'Kit/Wall_04.fbx')
frame = load(Path(__file__).with_name('PortcullisOriginal.fbx'))
leaf = load(ARCHWAYS / 'Portcullis_Gate.fbx')
# Gate and frame have different transforms. Keep both pivots and original FBX
# axis conventions so existing Unity prefab instances keep their animation.
to_local = frame.matrix_world.inverted()
to_normal = frame.matrix_world.to_3x3().transposed()
points = [leaf.matrix_world @ v.co for v in leaf.data.vertices]
assert max(abs(p.x) for p in points) < GUIDE - .02
assert max(abs(p.y) for p in points) < HALF_GAP - .01
assert max(p.z for p in points) < ROOF
faces = [[], [], []]


def source(obj, slot):
    mesh = obj.data
    mesh.calc_loop_triangles()
    normals = obj.matrix_world.to_3x3().inverted().transposed()
    uv = mesh.uv_layers.active.data
    data = [(obj.matrix_world @ mesh.vertices[loop.vertex_index].co,
             uv[i].uv.copy(), (normals @ mesh.corner_normals[i].vector).normalized())
            for i, loop in enumerate(mesh.loops)]
    for tri in mesh.loop_triangles:
        if tri.material_index == slot:
            yield [data[i] for i in tri.loops]


def split(poly, distance):
    """Clip a triangle or convex fragment, preserving UVs and split normals."""
    inside, outside = [], []
    last = poly[-1]
    a = distance(last[0])
    for pt in poly:
        b = distance(pt[0])
        if a*b < 0:
            cut = tuple(x.lerp(y, a/(a-b)) for x, y in zip(last, pt))
            inside.append(cut)
            outside.append(cut)
        if b <= 0:
            inside.append(pt)
        if b >= 0:
            outside.append(pt)
        last, a = pt, b
    return inside, outside


def emit(slot, poly):
    for i in range(1, len(poly)-1):
        tri = (poly[0], poly[i], poly[i+1])
        a, b, c = (p for p, uv, n in tri)
        if (b-a).cross(c-a).length_squared > 1e-16:
            faces[slot].append(tri)


def clipped_wall(poly):
    # Subtract a horseshoe opening which ends underneath the arch blocks.
    for i in range(17):
        x, z = cos(pi*i/16), sin(pi*i/16)
        poly, cut = split(poly, lambda p: x*p.x + z*(p.z-SPRING) - 1.205)
        if len(cut) >= 3:
            yield cut
        if len(poly) < 3:
            return


def housing(x, depth):
    # Only thicken the masonry immediately above the concealed gate pocket.
    f = min(1, max(0, (1.37-abs(x))/(1.37-1.08)))
    return depth + f*(HALF_GAP + .013 - .65*depth)


def courses(poly, side):
    # Two outward-facing copies. The plain back of Wall_04 is never exposed.
    for edge in (-1.37, -1.08, 1.08, 1.37, 2):
        slab, poly = split(poly, lambda p: p.x-edge)
        if len(slab) >= 3:
            emit(STONE, [(Vector((side*p.x, -side*housing(p.x, -p.y), p.z)), uv,
                          Vector((side*n.x, side*n.y, n.z))) for p, uv, n in slab])
        if len(poly) < 3:
            return


# Match the floor-centred pivot used for a plain wall in OfficeDetails.
# Each polygon corner can belong to two triangles. Leave the source untouched.
offset = Vector((-.006069, .009911, 0))
for triangle in source(wall, 0):
    poly = [(p+offset, uv, n) for p, uv, n in triangle]
    # Discard the flat back and clip the remaining relief against the opening.
    front, _ = split(poly, lambda p: p.y+.015)
    if len(front) >= 3:
        for piece in clipped_wall(front):
            for side in (-1, 1):
                courses(piece, side)


# Separate the two dressed stone cheeks. Preserve both original carved faces
# and the UV islands all the way around the underside of each voussoir.
for poly in source(frame, ARCH):
    for side, half in zip((-1, 1), split(poly, lambda p: p.y)):
        if len(half) < 3:
            continue
        emit(ARCH, [(Vector((p.x, side*HALF_GAP + .60*p.y, p.z)), uv,
                     Vector((n.x, n.y/.60, n.z)).normalized()) for p, uv, n in half])


def plate(a, b, c, d, toward):
    # A strip of blackened iron from the dungeon's cell-door texture.
    v = list(map(Vector, (a, b, c, d)))
    n = (v[1]-v[0]).cross(v[2]-v[0]).normalized()
    if n.dot(Vector(toward)) < 0:
        v.reverse()
        n.negate()
    uv = ((.034,.647),(.312,.647),(.312,.69),(.034,.69))
    emit(IRON, [(p, Vector(t), n) for p, t in zip(v, uv)])


# Inner jamb guides and the deep overhead return. The leaf's highest visible
# point is 2.82 m. Its entire swept volume stays inside these three planes.
for s in (-1, 1):
    x = s*GUIDE
    plate((x,-HALF_GAP,0), (x,HALF_GAP,0), (x,HALF_GAP,ROOF),
          (x,-HALF_GAP,ROOF), (-s,0,0))
plate((-GUIDE,-HALF_GAP,ROOF), (GUIDE,-HALF_GAP,ROOF),
      (GUIDE,HALF_GAP,ROOF), (-GUIDE,HALF_GAP,ROOF), (0,0,-1))

# Line both cheeks and make a narrow folded lip along the opening. Back the
# cut stones up to the coursing above, including the joints at both tile ends.
profile = [(-1,0,0)] + [(-cos(i*pi/32),sin(i*pi/32),SPRING) for i in range(33)] + [(1,0,0)]
for s in (-1, 1):
    def edge(k, radius, depth):
        a, b, base = k
        return (a*radius, s*depth, base+b*radius)
    for a, b in zip(profile, profile[1:]):
        p, q = edge(a,.979,HALF_GAP), edge(b,.979,HALF_GAP)
        inward = (-a[0]-b[0],0,-a[1]-b[1])
        plate(p,q,edge(b,.992,.195),edge(a,.992,.195),inward)
        l, r = edge(a,1.08,HALF_GAP), edge(b,1.08,HALF_GAP)
        plate(p,q,r,l,(0,-s,0))
        if a[2] and b[2]:
            plate(l,r,(r[0],r[1],3),(l[0],l[1],3),(0,-s,0))
    for sign in (-1,1):
        a, b, c = sign*1.08, sign*1.37, sign*1.50
        y = s*.015
        plate((a,s*HALF_GAP,0),(b,y,0),(b,y,3),(a,s*HALF_GAP,3),(0,s,0))
        plate((b,y,0),(c,y,0),(c,y,3),(b,y,3),(0,s,0))
        plate((c,y,0),(c,0,0),(c,0,3),(c,y,3),(sign,0,0))


# Verify travel clearance on the actual triangles, including cut surfaces.
# The gate translates only in Z. Test the swept rectangle of its widest studs.
for group in faces:
    for tri in group:
        cut = tri
        for axis, sign, limit in ((1,1,.16),(1,-1,.16),(0,1,1.045),
                                  (0,-1,1.045),(2,1,2.83)):
            cut, _ = split(cut, lambda p: sign*p[axis]-limit)
            if not cut:
                break
        assert not cut, ('Obstruction in gate channel', cut)


# Keep the mesh name, pivot, ordering and smooth normals across FBX reimport.
mesh = bpy.data.meshes.new('New frame')
for mat in (wall.data.materials[0], bpy.data.materials.new('GateChannel'), frame.data.materials[ARCH]):
    mesh.materials.append(mat)
verts, indices, triangles, loops, normals, slots = [], {}, [], [], [], []
for slot, group in enumerate(faces):
    for tri in group:
        ids = []
        for p, uv, n in tri:
            key = p.to_tuple(6)
            if key not in indices:
                indices[key] = len(verts)
                verts.append(to_local @ p)
            ids.append(indices[key])
        if len(set(ids)) != 3:
            continue
        triangles.append(ids)
        slots.append(slot)
        for p, uv, n in tri:
            loops.append(uv)
            normals.append((to_normal @ n).normalized())
mesh.from_pydata(verts, [], triangles)
uvs = mesh.uv_layers.new(name='UVMap')
for loop, uv in zip(uvs.data, loops):
    loop.uv = uv
for poly, slot in zip(mesh.polygons, slots):
    poly.material_index = slot
    poly.use_smooth = True
mesh.update()
mesh.normals_split_custom_set(normals)
original = frame.data
frame.data = mesh
name = original.name
bpy.data.meshes.remove(original)
mesh.name = name
bpy.ops.object.select_all(action='DESELECT')
frame.select_set(True)
bpy.context.view_layer.objects.active = frame
bpy.context.view_layer.update()
out = ARCHWAYS/'Archway_Portcullis.fbx'
bpy.ops.export_scene.fbx(filepath=str(out), use_selection=True, object_types={'MESH'},
                         bake_anim=False, use_custom_props=False, use_mesh_modifiers=False,
                         add_leaf_bones=False, use_metadata=False, path_mode='STRIP')
check = load(out)
assert len(check.data.polygons) == len(mesh.polygons)
assert max((check.matrix_world @ v.co - p).length for v,p in
           zip(check.data.vertices, (frame.matrix_world @ v.co for v in mesh.vertices))) < 1e-4
print('Portcullis:', len(verts), 'verts,', len(triangles), 'triangles',
      frame.dimensions[:], 'axis-aligned lift clear to 2.83m')

"""Separate the crossed swords standard from the fused barracks wall in Blender 5.1.
Run in the project root. The exported origin coincides with the base of Wall_Basic_P.
"""
from pathlib import Path
import bpy
import bmesh

art = Path.cwd() / 'Assets/Art'
src = art / 'Prefabs/Walls/Barracks/Wall_Banner.fbx'
dest = art / 'RoomKit/CourtBanner.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(src), use_image_search=False)
obj, = (o for o in bpy.context.selected_objects if o.type == 'MESH')
bpy.context.view_layer.objects.active = obj
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
mesh = obj.data

# The original Tripo wall and banner share vertices behind the cloth. Take only
# the outward faces of the pennant, pole and end brackets with their atlas UVs.
def selected(p):
    x, y, z = p
    return ((abs(x) < .385 and .4 < z < 2.211 and y < -.272) or
            (abs(x) < .60 and 2.14 < z < 2.425 and y < -.245))

bm = bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not selected(v.co)], context='VERTS')
bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.00001)
bmesh.ops.delete(bm, geom=[e for e in bm.edges if e.is_wire], context='EDGES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
uv = bm.loops.layers.uv.active
assert len(bm.faces) == 403 and uv

# At each rod end a few points were embedded in a stone. Round those tips
# to the timber's diameter now they are visible from either side.
for vertex in bm.verts:
    p = vertex.co
    if abs(p.x) > .52:
        dy, dz = p.y + .314, p.z - 2.285
        radius = (dy * dy + dz * dz)**.5
        if radius > .073:
            p.y = -.314 + dy * .073 / radius
            p.z = 2.285 + dz * .073 / radius
# Close a small slit in the original cloth with the existing texels at the tear.
hole = [e for e in bm.edges if e.is_boundary and
        all(-.25 < v.co.x < -.21 and .91 < v.co.z < 1.01 for v in e.verts)]
assert len(hole) == 3
bmesh.ops.holes_fill(bm,edges=hole)
# Back the pennant with a shallower copy of the front. The mounting brackets
# extend into the masonry. The rest stands proud of its furthest +.172 m stone.
pairs = {}
for v in list(bm.verts):
    x, y, z = v.co
    if z < 2.14:
        back = y + .045
    elif .33 < abs(x) < .505:
        back = -.097 + .075 * (y + .30)
    else:
        back = -.213 + .075 * (y + .30)
    pairs[v] = bm.verts.new((x, back, z))
boundary = [e for e in bm.edges if e.is_boundary]
for face in list(bm.faces):
    loops = list(face.loops)[::-1]
    underside = bm.faces.new([pairs[l.vert] for l in loops])
    underside.smooth = face.smooth
    for target, source in zip(underside.loops, loops):
        target[uv].uv = source[uv].uv
for e in boundary:
    a, = e.link_loops
    b = a.link_loop_next
    side = bm.faces.new((b.vert,a.vert,pairs[a.vert],pairs[b.vert]))
    # Fold a narrow strip of the original fabric or metal over the return edge.
    c = a.link_loop_prev[uv].uv
    s, t = a[uv].uv,b[uv].uv
    for loop, co in zip(side.loops, (t,s,s.lerp(c,.10),t.lerp(c,.10))):
        loop[uv].uv = co
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
assert all(e.is_contiguous and e.is_manifold for e in bm.edges)
print('CourtBanner:',len(bm.verts),'vertices,',len(bm.faces),'faces.')
bm.to_mesh(mesh)
bm.free()
obj.name = mesh.name = 'CourtBanner'
mesh.materials.clear()
mesh.update()
bpy.ops.export_scene.fbx(filepath=str(dest),object_types={'MESH'},bake_space_transform=True,bake_anim=False)

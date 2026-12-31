"""Run with Blender 5.1 from the project root after making Rusk.blend."""
from math import cos, sin, tau
from pathlib import Path
import bpy, bmesh
from mathutils import Vector

root=Path.cwd()
bpy.ops.wm.open_mainfile(filepath=str(root/'ArtSource/Moss/Rusk.blend'))
body=bpy.data.objects['Rusk']
mesh=body.data
keys=body.vertex_groups['Keys'].index
chosen={v.index for v in mesh.vertices if any(g.group==keys for g in v.groups)}
bm=bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in chosen],context='VERTS')

# Keep the belt key's stem, collars, ring and painted UVs. Its original
# bit gives us the down axis, but its shallow cuts disappear in close-up.
free=set(bm.verts)
islands={}
while free:
    piece={free.pop()}
    todo=piece.copy()
    while todo:
        v=todo.pop()
        for edge in v.link_edges:
            p=edge.other_vert(v)
            if p in free:
                free.remove(p)
                todo.add(p)
                piece.add(p)
    islands[len(piece)]=piece
stem,bow,teeth=(islands[i] for i in (175,152,92))
bmesh.ops.delete(bm,geom=[v for v in bm.verts if v not in stem|bow|teeth],context='VERTS')

def center(vertices):
    return Vector([(min(a)+max(a))*.5 for a in zip(*(v.co for v in vertices))])

# In Unity +Z is insertion, -Y is the teeth. Pivot on the axis at the tip.
tip=center(v for v in stem if v.co.z<1.03)
axis=(tip-center(bow)).normalized()
side=axis.cross(center(teeth)-tip).normalized()
down=side.cross(axis).normalized()
tip+=axis*max((v.co-tip).dot(axis) for v in stem)
for v in bm.verts:
    d=v.co-tip
    v.co=(d.dot(side),-d.dot(axis),-d.dot(down))
assert len(bm.verts)==419 and bm.loops.layers.uv.active
bmesh.ops.delete(bm,geom=list(teeth),context='VERTS')
for v in stem:
    # At the office door the round opening is only 25 mm across.
    if v.co.y < .1:
        v.co.x*=.76
        v.co.z*=.76
for v in bow:
    # Present the ring and the cut edge in the same plane.
    v.co.x,v.co.z=v.co.z,-v.co.x*1.12

# Three unequal wards with open notches. Millimetres aft of the nose
# and below the axis. The entire bit seats before the key starts to turn.
profile=[(6,5),(6,22),(10,22),(10,30),(6,30),(6,43),(18,43),
         (18,21),(28,21),(28,33),(37,33),(37,18),(46,18),
         (46,40),(55,40),(55,5)]
bit=bmesh.new()
rims=[[bit.verts.new((x*.001,y*.001,-drop*.001)) for y,drop in profile]
      for x in (-5,5)]
for rim in rims:
    bit.faces.new(rim)
a,b=rims
for i in range(len(profile)):
    bit.faces.new((a[i-1],a[i],b[i],b[i-1]))
bmesh.ops.recalc_face_normals(bit,faces=list(bit.faces))
bmesh.ops.bevel(bit,geom=list(bit.edges),offset=.00125,segments=1,affect='EDGES')
bmesh.ops.triangulate(bit,faces=[f for f in bit.faces if len(f.verts)>4])
assert all(e.is_manifold for e in bit.edges)
uv=bm.loops.layers.uv.active
verts={v:bm.verts.new(v.co) for v in bit.verts}
for f in bit.faces:
    face=bm.faces.new([verts[v] for v in f.verts])
    for loop in face.loops:
        # Follow the patina into the stem, brighter at the worn edges.
        x,y,z=loop.vert.co
        loop[uv].uv=((1779+330*y+85*x)/2048,(1063+395*z+90*x)/2048)
bit.free()

# Turned ferrule just outside the escutcheon at full insertion (64 mm).
# Sample the highlights on the same brass as the bow.
previous=None
for y,r,v in [(69,9,1058),(71,13,1054),(72,14,1046),(77,14,1050),(80,10,1058),(80,8,1058)]:
    ring=[bm.verts.new((r*.001*cos(i*tau/16),y*.001,r*.001*sin(i*tau/16))) for i in range(16)]
    if previous:
        for i in range(16):
            face=bm.faces.new((previous[i-1],ring[i-1],ring[i],previous[i]))
            for loop in face.loops:
                level=v if loop.vert in ring else last_v
                loop[uv].uv=((1781+i+loop.vert.co.x*80)/2048,level/2048)
    previous,last_v=ring,v
bm.normal_update()
clean=bpy.data.meshes.new('RuskKey')
bm.to_mesh(clean)
bm.free()
clean.update()
bpy.ops.object.select_all(action='DESELECT')
obj=bpy.data.objects.new('RuskKey',clean)
bpy.context.scene.collection.objects.link(obj)
obj.select_set(True)
bpy.context.view_layer.objects.active=obj
print('Rusk key in metres',obj.dimensions[:])
bpy.ops.export_scene.fbx(filepath=str(root/'Assets/Art/Characters/Rusk/RuskKey.fbx'),
    object_types={'MESH'},use_selection=True,bake_space_transform=True,bake_anim=False)

"""Run with Blender 5.1 in the Unity project root. Use -- --repair to
re-export only the separated tools and the spring."""
import sys
import bpy,bmesh,numpy as np
from pathlib import Path
def source(index):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if index:
        names=['','Mortar and Pestle','stone wall fountain 3d model','rusty iron wheel 3d model','Smithing Hammer']
        bpy.ops.import_scene.gltf(filepath=str(Path.home()/'Documents/Forgotten/GLB Models'/(names[index]+'.glb')))
    else: bpy.ops.import_scene.fbx(filepath=str(Path.cwd()/'Assets/Art/Models/Shrine/AlchemyTable.fbx'))
    o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    bpy.context.view_layer.objects.active=o
    o.select_set(True)
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    return o

out=Path.cwd()/'Assets/Resources/Undercroft'
def base_map(o):
    # Read the image wired to this model before adding any donor geometry.
    tree=o.data.materials[0].node_tree
    shader=next(node for node in tree.nodes if node.type=='BSDF_PRINCIPLED')
    return shader.inputs['Base Color'].links[0].from_node.image

def save_paint(im,name):
    im.filepath_raw=str(out/(name+'.png'))
    im.file_format='PNG'
    im.save()

def export(o,name,paint=True,albedo=None):
    if paint:save_paint(albedo if albedo is not None else base_map(o),name)
    o.name=o.data.name=name
    if name!='AbbeySpring':o.data.materials.clear()
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},
        bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
    print('Exported',name,len(o.data.vertices))
def edit(o):
    b=bmesh.new()
    b.from_mesh(o.data)
    bmesh.ops.remove_doubles(b,verts=list(b.verts),dist=.000005)
    return b
def trim(b,cut):
    old=set(e for e in b.edges if e.is_boundary)
    bmesh.ops.delete(b,geom=cut,context='VERTS')
    bmesh.ops.delete(b,geom=[v for v in b.verts if not v.link_faces],context='VERTS')
    seam=[e for e in b.edges if e.is_boundary and e not in old]
    uv=b.loops.layers.uv.active
    for f in bmesh.ops.holes_fill(b,edges=seam)['faces']:
        near=max((n for e in f.edges for n in e.link_faces if n!=f),key=lambda n:n.normal.z,default=None)
        if near:
            anchor=near.loops[0][uv].uv.copy()
            for l in f.loops:l[uv].uv=anchor+l.vert.co.xy*.004
    bmesh.ops.triangulate(b,faces=[f for f in b.faces if len(f.verts)>3])
    bmesh.ops.recalc_face_normals(b,faces=list(b.faces))
def finish(b,o):
    b.to_mesh(o.data)
    b.free()
    o.data.update()

repair='--repair' in sys.argv
if not repair:
    # Remove both embedded pieces only on the Sanctuary copy.
    o=source(0)
    b=edit(o)
    trim(b,[v for v in b.verts for x,y,z in [v.co] if z>1.277 and
           ((.10<x<.36 and -.26<y<.017) or (-1.118<x<-.815 and -.003<y<.287))])
    finish(b,o)
    export(o,'ApothecaryDesk',False)

def unit(a):return a/np.linalg.norm(a)
# The GLB joins the pestle at both the floor and the lip of the bowl.
# Work along the measured shaft centre line to retain the pale ceramic UV island.
ball=np.array([-.034,.05,.323])
up=unit(np.array([.38,.22,.736])-ball)
side=unit(np.cross([0,1,0],up))
basis=np.array([side,np.cross(up,side),up])

def shell(o,shaft):
    # Both welds are on the same side of each part.
    # Slice on its own centre plane, isolate the intact
    # connected half and reflect that half, including the Tripo UVs.
    origin=ball if shaft else np.array([-.065,0,0])
    normal=unit(np.cross(up,np.cross([0,0,1],up))) if shaft else unit(np.array([-.76,-.62,0]))
    b=edit(o)
    bmesh.ops.bisect_plane(b,geom=list(b.verts)+list(b.edges)+list(b.faces),
        plane_co=origin,plane_no=normal,clear_inner=True,dist=.000002)
    seed=max(b.verts,key=lambda v:v.co.z) if shaft else min(b.verts,key=lambda v:v.co.z)
    keep={seed}
    queue=[seed]
    for v in queue:
        for edge in v.link_edges:
            w=edge.other_vert(v)
            if w not in keep:
                keep.add(w)
                queue.append(w)
    bmesh.ops.delete(b,geom=[v for v in b.verts if v not in keep],context='VERTS')
    seam={v for e in b.edges if e.is_boundary for v in e.verts}
    assert seam and all(abs((np.array(v.co)-origin)@normal)<.000004 for v in seam)
    copy=bmesh.ops.duplicate(b,geom=list(b.verts)+list(b.edges)+list(b.faces))
    for v in copy['geom']:
        if not isinstance(v,bmesh.types.BMVert):continue
        p=np.array(v.co)
        v.co=p-2*normal*((p-origin)@normal)
    bmesh.ops.reverse_faces(b,faces=[f for f in copy['geom'] if isinstance(f,bmesh.types.BMFace)])
    bmesh.ops.weld_verts(b,targetmap={copy['vert_map'][v]:v for v in seam})
    for v in b.verts:
        p=np.array(v.co)-origin
        v.co=.36*(basis@p if shaft else p)
    bmesh.ops.triangulate(b,faces=[f for f in b.faces if len(f.verts)>3])
    bmesh.ops.recalc_face_normals(b,faces=list(b.faces))
    assert all(e.is_manifold and e.is_contiguous for e in b.edges)
    assert all(v.is_manifold for v in b.verts)
    assert len(b.verts)-len(b.edges)+len(b.faces)==2
    b.normal_update()
    assert b.calc_volume(signed=True)>0
    print("shell",shaft,len(b.verts),len(b.faces),min(f.calc_area() for f in b.faces))
    finish(b,o)

for shaft in (False,True):
    o=source(1)
    shell(o,shaft)
    export(o,'PilgrimPestle' if shaft else 'PilgrimMortar',not shaft and not repair)

if not repair:
    o=source(3)
    for v in o.data.vertices:
        x,y,z=v.co
        v.co=(x*.405,(z-.5)*.405,(.117-y)*.405)
    export(o,'IronWheel')
    o=source(4)
    # Preserve the existing forge animation's striking plane and grip.
    p=np.array([v.co for v in o.data.vertices])
    axis=unit(np.array([.383,.107,.803]))
    d=np.array([1,-.17,-.47])
    face=unit(d-axis*(axis@d))
    edge=p@face
    center=p[edge>edge.max()-.008].mean(0)
    for v,q in zip(o.data.vertices,p-center):
        v.co=(-.211-.57*(q@axis),.57*(q@np.cross(axis,face)),-.0945-.57*(q@face))
    export(o,'SmithMallet')

o=source(2)
spring_paint=base_map(o)
for v in o.data.vertices:
    x,y,z=v.co
    v.co=(x*2,(y-.395)*2,z*2)
# Reuse the existing dungeon water surface and its separate material slot.
o.data.materials.clear()
o.data.materials.append(bpy.data.materials.new('Limestone'))
bpy.ops.import_scene.fbx(filepath=str(Path.cwd()/'Assets/Art/Models/Props/Fountain_Wall.fbx'))
pool=next(i for i in bpy.context.scene.objects if i.type=='MESH' and i!=o)
bpy.context.view_layer.objects.active=pool
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
b=edit(pool)
bmesh.ops.delete(b,geom=[f for f in b.faces if f.material_index!=1],context='FACES')
assert len(b.verts)>6
for f in b.faces:f.material_index=0
for v in b.verts:
    x,y,z=v.co
    # Match the new U-shaped basin. Tuck the surface under the lip
    # and back wall while keeping it inside the outer stone silhouette.
    radius=np.interp(abs(x),[0,.154,.302,.438,.557,.656,.729,.783],
                            [0,.195,.371,.522,.637,.684,.681,.66])
    depth=np.interp(-y,[.16,.29,.54,1.385],[.105,.28,.58,1.43])
    v.co=(np.copysign(radius,x),-depth,.427)
finish(b,pool)
pool.data.materials.clear()
pool.data.materials.append(bpy.data.materials.new('Water'))
o.select_set(True)
bpy.context.view_layer.objects.active=o
bpy.ops.object.join()
export(o,'AbbeySpring',albedo=spring_paint)

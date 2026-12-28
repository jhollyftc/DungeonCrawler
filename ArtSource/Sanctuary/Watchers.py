import bpy, bmesh
from pathlib import Path

# Unit-height, floor-centred statues. Retain the embedded stone colours.
root=Path(__file__).resolve().parents[2]/'Assets/Resources/Undercroft'
src=Path.home()/'Documents/Forgotten/GLB Models'
for key,file in [('Lamplighter','stone+statue+3d+model.glb'),('Oathguard','medieval+knight+statue+3d+model.glb')]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(src/file))
    obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
    im=next(n.image for n in obj.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE' and n.image.colorspace_settings.name=='sRGB')
    raw=im.packed_file.data
    (root/(key+('.jpg' if raw[:2]==b'\xff\xd8' else '.png'))).write_bytes(raw)
    obj.data.materials.clear()
    m=bmesh.new()
    m.from_mesh(obj.data)
    m.transform(obj.matrix_world)
    bmesh.ops.remove_doubles(m,verts=list(m.verts),dist=.000001)
    lo,hi=[ [fn(v.co[i] for v in m.verts) for i in range(3)] for fn in (min,max)]
    for v in m.verts:
        v.co.x-=(lo[0]+hi[0])/2
        v.co.y-=(lo[1]+hi[1])/2
        v.co.z-=lo[2]
        v.co/=hi[2]-lo[2]
    m.to_mesh(obj.data)
    m.free()
    obj.matrix_world.identity()
    obj.name=key
    obj.data.name=key
    bpy.context.view_layer.objects.active=obj
    mod=obj.modifiers.new('Stone relief','DECIMATE')
    mod.ratio=min(1,12600/len(obj.data.polygons))
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for p in obj.data.polygons:p.use_smooth=True
    obj.data.update()
    print('Statue',key,len(obj.data.polygons),obj.dimensions[:])
    bpy.ops.export_scene.fbx(filepath=str(root/(key+'.fbx')),object_types={'MESH'},use_selection=True,bake_space_transform=True,bake_anim=False,add_leaf_bones=False)

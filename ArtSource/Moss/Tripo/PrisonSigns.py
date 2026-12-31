"""Blender 5.1. Run from the project root, optionally supplying -- <source GLB>."""
from pathlib import Path
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix
from math import pi

source = Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else Path.home()/'Downloads/office and cell signs.glb'
dest = Path.cwd()/'Assets/Art/RoomKit'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(source),merge_vertices=True)
original, = (obj for obj in bpy.context.scene.objects if obj.type=='MESH')
for part,suffix in [('basecolor',''),('normal','Normal'),('rm','Mask')]:
    image, = [i for i in bpy.data.images if i.name.lower().endswith('_'+part)]
    (dest / ('PrisonSigns'+suffix+'.jpg')).write_bytes(image.packed_file.data)

# In the original Tripo export the two shells have a gap at 0.324 m.
for name,w,d,h,lower in [('OfficePlate',.667,.045,.204,True),('CellPlate',.66,.048,.21,False)]:
    mesh=original.data.copy()
    bm=bmesh.new()
    bm.from_mesh(mesh)
    assert not any((e.verts[0].co.z < .324)!=(e.verts[1].co.z < .324) for e in bm.edges)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if (v.co.z < .324)!=lower],context='VERTS')
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.update()
    center=sum((Vector(p) for p in obj.bound_box),Vector())/8
    scale=Vector((w/obj.dimensions.x,d/obj.dimensions.y,h/obj.dimensions.z,1))
    mesh.transform(Matrix.Diagonal(scale) @ Matrix.Translation(-center))
    mesh.name=name
    mesh.materials.clear()
    print(name,len(mesh.polygons),flush=True)
bpy.data.objects.remove(original,do_unlink=True)

# UV-mapped flush lettering for the inset. Use one blank plaque and a thin
# painted surface for each legend. No floating type or additive material.
font=bpy.data.fonts.load('C:/Windows/Fonts/timesbd.ttf')
for number in ('XV','XVI','XVII','XVIII','XIX'):
    bpy.ops.object.text_add()
    obj=bpy.context.object
    obj.name='Paint'+number
    obj.data.font=font
    obj.data.body=number
    obj.data.space_character=1.06
    obj.data.resolution_u=5
    bpy.ops.object.convert(target='MESH')
    bpy.context.view_layer.update()
    center=sum((Vector(p) for p in obj.bound_box),Vector())/8
    sy=.094/obj.dimensions.y
    sx=min(sy,.445/obj.dimensions.x)
    mesh=obj.data
    mesh.name=obj.name
    mesh.transform(Matrix.Rotation(pi/2,4,'X') @ Matrix.Diagonal(Vector((sx,sy,1,1))) @ Matrix.Translation(-center))
    uv=mesh.uv_layers.active or mesh.uv_layers.new()
    for loop in mesh.loops:
        p=mesh.vertices[loop.vertex_index].co
        uv.data[loop.index].uv=(.5+p.x*2,.5+p.z*10)
bpy.ops.export_scene.fbx(filepath=str(dest/'PrisonSigns.fbx'),object_types={'MESH'},bake_space_transform=True,bake_anim=False)

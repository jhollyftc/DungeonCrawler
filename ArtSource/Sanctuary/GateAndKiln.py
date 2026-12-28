# Blender 5.1. Run from the Unity project root with the three supplied GLBs.
from pathlib import Path
import bpy, bmesh, math, sys
from mathutils import Vector
src=Path.home()/'Documents/Forgotten/GLB Models'
out=Path.cwd()/'Assets/Resources/Undercroft'
out.mkdir(exist_ok=True)
for name,key in [('Sealed Gate 2','Porta'),('Sealed Gate Seals','Seals'),('stone forge','Kiln')]:
 if '--repair' in sys.argv and key!='Porta':continue
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(src/(name+' 3d model.glb')))
 obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
 bpy.context.view_layer.objects.active=obj
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 im=next(i for i in bpy.data.images if i.name.endswith('basecolor'))
 pixels=im.packed_file.data
 if not pixels.startswith(b'\xff\xd8'):
  raise ValueError(f"{key} needs the original packed JPEG")
 if '--repair' not in sys.argv:(out/(key+'.jpg')).write_bytes(pixels)
 obj.data.materials.clear()
 def section(label,cut):
  m=bmesh.new()
  m.from_mesh(obj.data)
  if key=='Porta':
   # Join the UV seams before cutting, otherwise every face island
   # produces an open edge along the inside of the swinging leaf.
   bmesh.ops.remove_doubles(m,verts=list(m.verts),dist=.00001)
   bmesh.ops.bisect_plane(m,geom=list(m.verts)+list(m.edges)+list(m.faces),plane_no=(1,0,0),plane_co=(0,0,0),clear_inner=cut>0,clear_outer=cut<0,dist=.000001)
   edges=[e for e in m.edges if abs(e.verts[0].co.x)<.00001 and abs(e.verts[1].co.x)<.00001 and e.is_boundary]
   # The exposed cut faces have no island in the original atlas.
   # Project the plank grain from the back panel down the depth of each leaf.
   caps=bmesh.ops.holes_fill(m,edges=edges,sides=0)['faces']
   uv=m.loops.layers.uv.active
   for face in caps:
    face.smooth=False
    for loop in face.loops:
     x,y,z=loop.vert.co
     loop[uv].uv=(.796+.46*y,.087+z*.115)
  if key=='Seals':
   def part(v):
    centers=[(0,.794,.206),(-.267,.5,.168),(.267,.5,.168),(-.267,.167,.168),(.267,.167,.168)]
    return min(range(5),key=lambda k: ((v.co.x-centers[k][0])**2+(v.co.z-centers[k][1])**2)/centers[k][2]**2)
   bmesh.ops.delete(m,geom=[v for v in m.verts if part(v)!=cut],context='VERTS')
  lo=Vector([min(v.co[i] for v in m.verts) for i in range(3)])
  hi=Vector([max(v.co[i] for v in m.verts) for i in range(3)])
  print(label,lo,hi)
  if key=='Seals':
   delta=(lo+hi)*.5
   for v in m.verts:v.co=(v.co-delta)/(hi.z-lo.z)
  if key=='Porta':
   for x,z in [(0,.755),(.205,.69),(.205,.15)]:
    a=[v.co.y for v in m.verts if abs(abs(v.co.x)-x)<.023 and abs(v.co.z-z)<.025]
    if a: print(x,z,'face',min(a),max(a))
  mesh=bpy.data.meshes.new(label)
  m.to_mesh(mesh)
  m.free()
  copy=bpy.data.objects.new(label,mesh)
  bpy.context.collection.objects.link(copy)
 if key=='Porta':
  section('DawnLeft',-1)
  section('DawnRight',1)
 elif key=='Seals':
  for i,k in enumerate(['Sun','Tree','Moon','Flame','Key']):section(k,i)
 else: section('Furnace',0)
 bpy.data.objects.remove(obj,do_unlink=True)
 bpy.ops.export_scene.fbx(filepath=str(out/(key+'.fbx')),object_types={'MESH'},bake_space_transform=True,bake_anim=False,add_leaf_bones=False)

import bpy,bmesh,math,sys
from pathlib import Path
from mathutils import Vector,Matrix
src=Path.home()/'Documents/Forgotten/GLB Models'
names=["Seal Door Archway","Pillars with vines","stone stairs","Soulbinding Shrine","blacksmith anvil","wooden trough","wooden blacksmith","foliage"]
def fetch(i):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(next(src.glob(names[i]+'*.glb'))))
 obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
 bpy.context.view_layer.objects.active=obj
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 return obj
def box(vs):
 return [Vector([f(v.co[i] for v in vs) for i in range(3)]) for f in [min,max]]
def islands(m):
 bmesh.ops.remove_doubles(m,verts=list(m.verts),dist=.00001)
 pool=set(m.verts)
 parts=[]
 while pool:
  a=pool.pop();todo=[a];vs=[a]
  while todo:
   v=todo.pop()
   for e in v.link_edges:
    n=e.other_vert(v)
    if n in pool:
     pool.remove(n);todo.append(n);vs.append(n)
  parts.append(vs)
 return sorted(parts,key=len,reverse=True)

out=Path.cwd()/'Assets/Resources/Undercroft'
# The GLBs split positions along UV seams. Collapse on joined geometry,
# keeping each island's texture coordinates on its own face corners.
def stitch(o):
 m=bmesh.new()
 m.from_mesh(o.data)
 bmesh.ops.remove_doubles(m,verts=list(m.verts),dist=.00001)
 m.to_mesh(o.data)
 m.free()
 o.data.update()

def export(o,model,limit):
 bpy.context.view_layer.objects.active=o
 o.select_set(True)
 if len(o.data.polygons)>limit:
  mod=o.modifiers.new('Silhouette','DECIMATE')
  mod.ratio=limit/len(o.data.polygons)
  bpy.ops.object.modifier_apply(modifier=mod.name)
 o.data.update()
 for p in o.data.polygons:p.use_smooth=True
 o.name=o.data.name=model
 print('READY',model,len(o.data.polygons),*box(o.data.vertices))
 bpy.ops.export_scene.fbx(filepath=str(out/(model+'.fbx')),object_types={'MESH'},use_selection=True,bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
 bpy.ops.object.select_all(action='DESELECT')
def part(name,m,limit):
 data=bpy.data.meshes.new(name)
 m.to_mesh(data)
 m.free()
 o=bpy.data.objects.new(name,data)
 bpy.context.collection.objects.link(o)
 export(o,name,limit)
for i,model in enumerate(['Crown','Piers','Flight','Reliquary','Iron','Quench','Bench','Garden']):
 if '--repair' in sys.argv and i in (1,3,7):continue
 o=fetch(i)
 if i not in (1,7):stitch(o)
 im=next(x for x in bpy.data.images if x.name.endswith('basecolor'))
 pixels=im.packed_file.data
 if '--repair' not in sys.argv:(out/(model+('.jpg' if pixels[:2]==b'\xff\xd8' else '.png'))).write_bytes(pixels)
 o.data.materials.clear()
 bpy.ops.object.select_all(action='DESELECT')
 if i in [1,7]:
  for j,label in enumerate(['Briar','Tendril'] if i==1 else ['Bracken','Brake','Sedge','Grass','Ivy','Sprig','Shoot']):
   m=bmesh.new()
   m.from_mesh(o.data)
   pieces=islands(m)
   keep=set(pieces[j])
   bmesh.ops.delete(m,geom=[v for v in m.verts if v not in keep],context='VERTS')
   lo,hi=box(m.verts)
   base=(lo+hi)*.5;base.z=lo.z
   for v in m.verts:
    v.co=(v.co-base)/(hi.z-lo.z if i==1 else max(hi-lo))
    if i==1:v.co.x*=.655;v.co.y*=.705
   part(label,m,12200 if i==1 else 4200 if not j else 1650)
 elif i==0:
  # Widen the gate springers for the pivoted doors. Arcade.py builds the separate vault.
  m=bmesh.new();m.from_mesh(o.data)
  for v in m.verts:
   x,y,z=v.co
   t=min(1,max(0,(z-.07)/.13))
   u=min(1,max(0,(z-.54)/.21))
   throat=.148+.073*t
   jamb=2.46*min(1,abs(x)/throat)+max(0,abs(x)-throat)*(6.14+t*1.53)
   v.co.x=(1-u)*math.copysign(jamb,x)+u*x*10.82
   v.co.z=(z*7.83 if z<.58 else 4.5414+(z-.58)*8.94)
   v.co.y=y*5.89
  part('Crown',m,35100)
 else:
  if i==2:
   # Extend the tread run to six metres, preserving the final landing.
   for v in o.data.vertices:
    v.co.x*=8.99
    v.co.y=(v.co.y+.36)*9.85
    v.co.z=(v.co.z-.024)*10.99
  export(o,model,[0,0,20600,35800,17100,14400,21500,0][i])

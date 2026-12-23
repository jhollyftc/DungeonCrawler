# Run with Blender 5.1 from the project root. Pass -- adult for the full resolution swimmer.
from pathlib import Path
import bpy,struct,sys
adult='--' in sys.argv and 'adult' in sys.argv[sys.argv.index('--')+1:]
nameplate='StoneToadSwimmer' if adult else 'Toadlet'
from mathutils import Vector,Matrix
from math import sin,cos,pi
base=Path.cwd()/'Tools/StoneToad'
bpy.ops.wm.open_mainfile(filepath=str(base/'StoneToad.blend'))
obj=bpy.data.objects['Riverstone']
old=obj.data
rig=obj.parent
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
for m in list(obj.modifiers):obj.modifiers.remove(m)
dec=obj.modifiers.new('Body reduction','DECIMATE')
dec.ratio=1 if adult else .124
dec.use_collapse_triangulate=True
src=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
src.calc_loop_triangles()
bones=[(g.name,-1,rig.data.bones[g.name].head_local.copy()) for g in obj.vertex_groups]
for i,(name,_,p) in enumerate(bones):
 parent=rig.data.bones[name].parent
 bones[i]=(name,obj.vertex_groups[parent.name].index if parent else -1,p)

verts=[];uv=[];weights=[];faces=[];mats=[]
def vertex(p,w,tex):
 i=len(verts);verts.append(tuple(p));uv.append(tuple(tex));weights.append(w);return i
def face(ids,mat=0):
 faces.append(ids);mats.append(mat)
hind={8,9,10,14,15,16}
lookup={}
for tri in src.loop_triangles:
 x,y,z=tri.center
 if y>-.002 and abs(x)>.242 and z<.416:continue
 ids=[]
 for loop in tri.loops:
  v=src.vertices[src.loops[loop].vertex_index]
  tex=tuple(src.uv_layers.active.data[loop].uv)
  key=(v.index,tex)
  if key not in lookup:
   w={}
   for g in v.groups:
    j=0 if g.group in hind else g.group
    w[j]=w.get(j,0)+g.weight
   lookup[key]=vertex(v.co,w,tex)
  ids.append(lookup[key])
 face(ids,tri.material_index)
# Rounded flank caps tucked inside the surviving dorsal shell.
def patch(u,v):
 return (.625+.049*u,.651+.060*v)
def tube(bone,a,b,profile,steps=12,flat=1,warts=False):
 if adult:steps+=4
 a,b=Vector(a),Vector(b)
 axis=(b-a).normalized()
 u=axis.cross(Vector((0,0,1))).normalized()
 v=axis.cross(u)
 rings=[]
 for t,r in profile:
  row=[]
  for j in range(steps):
   ang=j*2*pi/steps
   k=1+.048*cos(ang*3+t*3)
   if warts:k+=.14*max(0,sin(ang*5+2*t))**3*max(0,cos(t*12))**2
   p=a+(b-a)*t+(u*cos(ang)+v*flat*sin(ang))*r*k
   row.append(vertex(p,{bone:1},patch(.88*cos(ang),.94*sin(2.25*t-.94))))
  if rings:
   last=rings[-1]
   for j in range(steps):
    n=(j+1)%steps
    face((last[j],last[n],row[n],row[j]))
  rings.append(row)
 face(tuple(reversed(rings[0])));face(tuple(rings[-1]))
for side,k,label in [(-1,8,'L'),(1,14,'R')]:
 def loc(x,y,z):return Vector((x*side,y,z))
 hip=loc(.216,.247,.309);knee=loc(.375,.086,.269)
 heel=loc(.39,.365,.14);foot=loc(.392,.31,.055)
 toes=loc(.397,.113,.026)
 bones[k]=('Haunch.'+label,0,hip)
 bones[k+1]=('Knee.'+label,k,knee)
 bones[k+2]=('Hock.'+label,k+1,heel)
 web=len(bones);bones.append(('Web.'+label,k+2,foot))
 tube(0,loc(.153,-.043,.28),loc(.165,.43,.285),[(-.09,.018),(0,.09),(.18,.129),(.5,.153),(.8,.14),(1,.08),(1.06,.015)],16,1.18)
 tube(k,hip,knee,[(-.47,.018),(-.38,.073),(-.23,.115),(.02,.135),(.3,.142),(.52,.132),(.74,.115),(.96,.092),(1.17,.063),(1.28,.012)],16,.94,True)
 tube(k+1,knee,heel,[(-.22,.012),(-.14,.055),(0,.076),(.19,.084),(.4,.091),(.6,.079),(.79,.059),(1,.047),(1.13,.022),(1.16,.007)],12,.89)
 tube(k+2,heel,foot,[(-.35,.014),(-.16,.042),(.16,.047),(.57,.038),(.97,.039),(1.22,.02)],10)
 if adult:
  # Bony dorsal nodules fixed to the moving thigh, following the back plates.
  for x,y,z,r in [(.31,.225,.416,.054),(.362,.161,.386,.044),(.394,.216,.367,.036),(.403,.105,.345,.026)]:
   tube(k,loc(x,y,z-.024),loc(x+.01,y,z+.021),[(0,r*.69),(.37,r),(1,r*.80),(1.28,r*.38)],7)
 # A thin scalloped membrane, thickened toes, and rounded toe pads.
 tube(web,foot,toes,[(-.14,.012),(0,.04),(.33,.058),(.58,.075),(.72,.082),(.78,.062),(.82,.013)],14,.36)
 for j in range(4):
  dx=j-1.5
  tip=loc(.398+.069*dx,.094+.036*abs(dx),.021)
  tube(web,loc(.392+dx*.015,.275,.046),tip,[(0,.014),(.4,.019),(.78,.012),(.94,.015),(1,.014),(1.07,.006)],8,.82)
obj.modifiers.clear()
obj.vertex_groups.clear()
mesh=bpy.data.meshes.new('River pebble - articulated')
mesh.from_pydata(verts,[],faces)
for mat in old.materials:mesh.materials.append(mat)
obj.data=mesh
layer=mesh.uv_layers.new()
for l in mesh.loops:layer.data[l.index].uv=uv[l.vertex_index]
for f in mesh.polygons:f.material_index=mats[f.index];f.use_smooth=True
mesh.update()
obj.name=nameplate
rig.name=nameplate+' Rig'
bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
arm=rig.data
for b in list(arm.edit_bones):arm.edit_bones.remove(b)
for i,(name,parent,p) in enumerate(bones):
 b=arm.edit_bones.new(name);b.head=p;b.tail=p+Vector((0,0,.052))
 if i in hind:b.tail=bones[i+1 if i not in (10,16) else (18 if i==10 else 19)][2]
 if i>=18:b.tail=p+Vector((0,-.2,-.029))
 if parent>=0:b.parent=arm.edit_bones[bones[parent][0]]
bpy.ops.object.mode_set(mode='OBJECT')
for name,_,_ in bones:obj.vertex_groups.new(name=name)
for i,w in enumerate(weights):
 for k,v in w.items():
  if v>0:obj.vertex_groups[k].add([i],v,'REPLACE')
obj.modifiers.new('Kick','ARMATURE').object=rig
def unity(p):return (p[0],p[2],-p[1])
mesh.calc_loop_triangles()
with open(Path.cwd()/'Logs'/('StoneToadSwimmer.bytes' if adult else 'ToadletSwimmer.bytes'),'wb') as f:
 f.write(struct.pack('<ii',len(bones),len(verts)))
 for name,parent,p in bones:
  f.write(struct.pack('<B',len(name))+name.encode()+struct.pack('<i3f',parent,*unity(p)))
 for i,v in enumerate(mesh.vertices):
  w=sorted(weights[i].items(),key=lambda x:-x[1])[:4]
  total=sum(x[1] for x in w)
  w+=[(0,0)]*(4-len(w))
  f.write(struct.pack('<16f',*unity(v.co),*unity(v.normal),*uv[i],*[x[0] for x in w],*[x[1]/total for x in w]))
 for m in range(3):
  tris=[i for tri in mesh.loop_triangles if tri.material_index==m for i in tri.vertices]
  f.write(struct.pack('<i',len(tris))+struct.pack('<%di'%len(tris),*tris))
print(nameplate,len(verts),len(mesh.loop_triangles))
bpy.ops.wm.save_as_mainfile(filepath=str(base/(nameplate+'.blend')))


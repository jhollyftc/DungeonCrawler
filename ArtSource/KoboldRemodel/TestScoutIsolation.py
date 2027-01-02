import bpy,os,numpy as np
from mathutils import Quaternion
bpy.ops.wm.open_mainfile(filepath=os.path.abspath('ArtSource/KoboldRemodel/KoboldScout.blend'))
o=next(x for x in bpy.context.scene.objects if x.type=='MESH')
rig=o.parent
def coords():
 dg=bpy.context.evaluated_depsgraph_get()
 mesh=o.evaluated_get(dg).data
 out=np.empty(len(mesh.vertices)*3,'f')
 mesh.vertices.foreach_get('co',out)
 return out.reshape(-1,3)*1000
v=coords()
x,y,h=v.T
mouth=(abs(x)<110)&(-y>379)&(h<792)&(h>653)
# The loincloth overlaps this region, so isolate the connected body surface.
neighbors=[[] for _ in v]
for e in o.data.edges:
 a,b=e.vertices
 neighbors[a].append(b);neighbors[b].append(a)
skin=np.zeros(len(v),bool)
todo=[int(np.argmax(y))]
while todo:
 i=todo.pop()
 if skin[i]:continue
 skin[i]=True
 todo.extend(neighbors[i])
tail=skin&(-y<170)&(-y>8)&(abs(x)<80)&(h>300)&(h<475)
print('RESULT regions',sum(mouth),sum(tail))
rows=[]
def relative(name):
 m=rig.pose.bones[name].matrix.inverted()
 return np.array(m)
head=relative('Head')
pelvis=relative('Pelvis')
for b in rig.pose.bones:
 b.rotation_mode='QUATERNION'
 b.rotation_quaternion=Quaternion((1,.3,.5),.38)
 posed=coords()
 def compare(name,base,mask):
  mat=np.linalg.inv(base)@relative(name)
  return np.linalg.norm(posed[mask]@mat[:3,:3].T+1000*mat[:3,3]-v[mask],axis=1)
 dm=compare("Head",head,mouth)
 dt=compare("Pelvis",pelvis,tail)
 b.rotation_quaternion=Quaternion()
 row=[b.name,int(sum(dm>.01)),int(sum(dt>.01))]
 rows.append(','.join(map(str,row)))
 if any(row[1:]):print('RESULT',*row)
open('Logs/ScoutRelative.csv','w').write('Bone,MouthRelativeToHead,TailBaseRelativeToPelvis\n'+'\n'.join(rows))
for row in rows:
 name,movesLip,movesTail=row.split(',')
 assert int(movesLip)==0 or name in ('Jaw','Tongue'),name
 assert int(movesTail)==0 or name.startswith('Tail'),name
assert len(rows)==62 and sum(mouth)>2000 and sum(tail)>60
print('RESULT passed',len(rows))


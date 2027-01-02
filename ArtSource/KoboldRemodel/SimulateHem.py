import bpy,numpy as np,math
from pathlib import Path
from mathutils import Quaternion,Vector,Matrix
folder=Path.cwd()/'ArtSource/KoboldRemodel'
import sys
gait='--gait' in sys.argv
if gait:
 raw=np.fromfile(folder/'Gait.bin','<f4').reshape(-1,435)
 phase=raw[:,0];poses=raw[:,1:].reshape(-1,62,7)
else:
 poses=np.fromfile(folder/'Thrust.bin','<f4').reshape(-1,62,7)
length=len(poses) if gait else 100
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.fps=60
scene.frame_end=length+35
# Skin transforms in Unity metres, converted to Blender axes.
C=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
def transform(p):
 x,y,z,a,b,c,d=p
 m=(C@Quaternion((d,a,b,c)).to_matrix()@C.transposed()).to_4x4()
 m.translation=Vector((x,-z,y))
 return m
samples=np.array([[np.array(transform(b)) for b in p] for p in poses])
s=1.61035/.94
def point(x,h,z):return np.array([x,270-z,h])*s*.001
N=32
L=11
# The tattered skirt has longer panels at the front and back.
def hem(a):return 330-(86 if math.cos(a)>0 else 66)*abs(math.cos(a))**12
angles=np.arange(N)*2*math.pi/N
vertices=[];faces=[];guide=[]
for j in range(L+1):
 for i,a in enumerate(angles):
  u=j/L
  h=445+(hem(a)-445)*u
  x=math.sin(a)*(116+32*min(1,1.6*u))
  z=254+math.cos(a)*(106+8*u)
  v=point(x,h,z);vertices.append(v)
  turn=14 if x<0 else 17
  hip=point(0,412,254);leg=point(-83 if x<0 else 83,410,248)
  def follow(index,origin):
   mat=samples[:,index]
   return mat[:,:3,:3]@(v-origin)+mat[:,:3,3]
  influence=.75*min(1,max(0,(410-h)/120))*min(1,abs(x)/95)
  guide.append(follow(0,hip)*(1-influence)+follow(turn,leg)*influence)
  if j:
   t=(j-1)*N+i;k=(j-1)*N+(i+1)%N
   faces.append((t,k,k+N,t+N))
guide=np.array(guide).transpose(1,0,2)
mesh=bpy.data.meshes.new('Skirt simulation cage')
mesh.from_pydata(guide[0].tolist(),[],faces);mesh.update()
obj=bpy.data.objects.new('Pinned hide',mesh);scene.collection.objects.link(obj)
pin=obj.vertex_groups.new(name='Belt')
for j in range(L+1):
 pin.add(list(range(j*N,(j+1)*N)),max(.025,1-(j/L)**1.2),'REPLACE')
obj.shape_key_add(name='Basis')
for i,g in enumerate(guide[:length+2]):
 key=obj.shape_key_add(name=str(i),from_mix=False)
 key.data.foreach_set('co',g.astype('f').ravel())
 for k in (-1,0,1):
  key.value=float(k==0);key.keyframe_insert('value',frame=i+25+k)
for j in [14,17]:
 bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=10,radius=1)
 thigh=bpy.context.object;thigh.scale=(.083,.088,.164)
 thigh.rotation_mode='QUATERNION'
 for i,p in enumerate(samples[:length+2]):
  root=p[j,:3,3];end=p[j+1,:3,3]
  thigh.location=root*.56+end*.44
  thigh.rotation_quaternion=Vector(end-root).to_track_quat('Z','Y')
  for prop in ['location','rotation_quaternion']:thigh.keyframe_insert(prop,frame=i+25)
 thigh.modifiers.new('Leg contact','COLLISION')
 thigh.collision.thickness_outer=.005
cloth=obj.modifiers.new('Worn hide','CLOTH')
cfg=cloth.settings;cfg.quality=9;cfg.mass=.19;cfg.vertex_group_mass='Belt'
cfg.tension_stiffness=40;cfg.compression_stiffness=32;cfg.shear_stiffness=15;cfg.bending_stiffness=.55
cfg.air_damping=3;cfg.pin_stiffness=1
cloth.collision_settings.distance_min=.004
cloth.point_cache.frame_end=length+30
baked=[]
for i in range(1,length+25):
 scene.frame_set(i)
 dg=bpy.context.evaluated_depsgraph_get()
 pos=np.empty(len(vertices)*3,'f')
 obj.evaluated_get(dg).data.vertices.foreach_get('co',pos)
 if i>=25:baked.append(pos.reshape(-1,3)-guide[i-25])
baked=np.array(baked)
print("RESULT motion",np.percentile(np.linalg.norm(baked,axis=2),[25,50,90,99,100]))
if gait:
 # Resample steady strides on a circular phase axis. Average neighbouring
 # frames to close the cycle without a discontinuity at either footfall.
 cycles=[];poses=[]
 for start,end in [(61,136),(191,278),(381,430)]:
  for step in range(12):
   diff=(phase[start:end]-step/12+.5)%1-.5
   w=np.exp(-.5*(diff/.043)**2);w/=w.sum()
   cycles.append(np.tensordot(w,baked[start:end],axes=1))
   poses.append(samples[start+np.argmin(abs(diff))])
 np.savez('Logs/gait.npz',baked=cycles,samples=poses)
else:
 np.savez('Logs/cloth.npz',baked=baked,samples=samples)


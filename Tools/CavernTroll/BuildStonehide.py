import bpy,bmesh,numpy as np
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(Path.cwd()/'Tools/CavernTroll/TrollSource.glb'))
obj=bpy.context.object
me=obj.data
bm=bmesh.new()
bm.from_mesh(me)
print(len(bm.verts),len(bm.faces),'boundary',sum(e.is_boundary for e in bm.edges))
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
print(len(bm.verts),'boundary',sum(e.is_boundary for e in bm.edges),'nonmanifold',sum(not e.is_manifold for e in bm.edges))
todo=set(bm.verts)
parts=[]
partsByPoint={}
while todo:
 v=todo.pop()
 q=[v]
 for w in q:
  for e in w.link_edges:
   u=e.other_vert(w)
   if u in todo:todo.remove(u);q.append(u)
 parts.append(len(q))
 for v in q:partsByPoint[tuple(round(c,5) for c in v.co)]=len(q)
 pts=np.array([list(v.co) for v in q])
 print(len(q),pts.min(0).round(3),pts.max(0).round(3))
print('parts',len(parts),sorted(parts,reverse=True)[:10])
for im in bpy.data.images:print(im.name,list(im.size))
bm.free()
pos=np.array([v.co[:] for v in me.vertices])
part=np.array([partsByPoint.get(tuple(round(c,5) for c in v.co),0) for v in me.vertices])
assert not np.any(part==0)

import math,zipfile
from mathutils import Vector, Matrix, Quaternion
from math import radians
out=Path.cwd()/'Tools/CavernTroll'
obj.name='Cavern Troll'
obj.data.name='Troll | new surface'
for im in bpy.data.images:
 if not im.packed_file:im.pack()
C=Matrix(((-1,0,0),(0,0,-1),(0,1,0)))
def point(x,y,z):return C@Vector((x,y,z))
bones={}
def bone(i,name,parent,p,q):
 bones[i]=(name,parent,point(*p),point(*q))
bone(0,'Pelvis',None,(0,.299,-.047),(0,.365,-.043))
bone(1,'Waist',0,(0,.365,-.043),(0,.443,-.04))
bone(2,'Chest',1,(0,.443,-.04),(0,.55,-.033))
bone(3,'Head',2,(0,.529,.009),(0,.602,.061))
for i,side in enumerate(['L','R']):
 s=2*i-1
 l=14+3*i
 h=(.069*s,.298,-.048)
 k=(.085*s,.175,-.032)
 a=(.099*s,.073,-.025)
 bone(l,'Thigh.'+side,0,h,k)
 bone(l+1,'Shin.'+side,l,k,a)
 bone(l+2,'Foot.'+side,l+1,a,(.111*s,.026,.1))
 bone(22+i,'Knee.'+side,l,k,(.085*s,.175,.019))
 bone(24+i,'Hip.'+side,0,h,(.069*s,.295,.003))
 bone(26+i,'Leather.'+side,0,(.068*s,.297,-.045),(.091*s,.223,-.04))
 bone(20+i,'Eye.'+side,3,(.018*s,.589,.078),(.018*s,.589,.095))
 b=4+5*i
 p=(.054*s,.503,-.04)
 u=(.143*s,.507,-.054)
 e=(.26*s,.486,-.061)
 w=(.357*s,.486,-.055)
 bone(b,'Collar.'+side,2,p,u)
 bone(b+1,'Arm.'+side,b,u,e)
 bone(b+2,'Forearm.'+side,b+1,e,w)
 bone(30+3*i,'Deltoid.'+side,b,u,(.166*s,.503,-.054))
 bone(31+3*i,'Elbow.'+side,b+1,e,(.26*s,.453,-.061))
 bone(32+3*i,'Cuff.'+side,b+2,w,(.357*s,.452,-.055))
 bone(b+3,'Hand.'+side,b+2,w,(.47*s,.48,-.04))
bone(28,'Apron',0,(0,.32,.042),(0,.14,.052))
bone(29,'Back flap',0,(0,.32,-.126),(0,.163,-.128))
rig=bpy.data.armatures.new('Stonehide rig')
ob=bpy.data.objects.new('Stonehide',rig)
bpy.context.collection.objects.link(ob)
bpy.context.view_layer.objects.active=ob
ob.select_set(True)
obj.select_set(False)
bpy.ops.object.mode_set(mode='EDIT')
for i,(name,parent,h,t) in bones.items():
 b=rig.edit_bones.new(name)
 b.head=h;b.tail=t
 if parent is not None:b.parent=rig.edit_bones[bones[parent][0]]
bpy.ops.object.mode_set(mode='OBJECT')
rig.display_type='STICK'
groups={i:obj.vertex_groups.new(name=b[0]) for i,b in bones.items()}
def S(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)))
 return t*t*(3-2*t)
def skin(x,y,z,part):
 s=int(x>0);a=abs(x);l=14+3*s;b=4+5*s
 def pair(i,j,w):return {i:1-w,j:w}
 helper=30+3*s
 if part in (1817,1818):return {helper+2:1}
 if part==114:return {20+s:1}
 if part in (718,1270):return {3:1}
 if part in (10017,209,235,286):
  drape=S(.343,.249,y)
  outer=S(.018,.077,a)*S(-.126,-.073,z)
  return {0:1-drape,26+s:drape*outer,(28 if z>-.04 else 29):drape*(1-outer)}
 if y<.304:
  if y<.125:return pair(l+2,l+1,S(.053,.095,y))
  if y<.237:
   k=S(.131,.227,y-.18*(z+.03))
   return {l+1:(1-k)**2,22+s:2*k*(1-k),l:k*k}
  influence=S(.004,.042,a)
  flex=S(.245,.344,y+.11*(z+.045))
  return {0:1-influence+influence*flex**2,24+s:2*flex*(1-flex)*influence,l:influence*(1-flex)**2}
 if a>.104 and (y>.412 or a>.18) and (z<.03 or a>.18):
  if a<.209:
   # The armpit is below the shoulder pivot. Keep the low inner fold on the ribs.
   low=S(.516,.426,y)
   outer=a-.024*low
   collar=S(.104,.14,outer)*S(.412,.465,y)
   turn=S(.112,.198,outer)
   return {2:1-collar,b:collar*(1-turn)**2,helper:2*collar*turn*(1-turn),b+1:collar*turn**2}
  if a<.306:
   hinge=S(.213,.3,a)
   return {b+1:(1-hinge)**2,helper+1:2*hinge*(1-hinge),b+2:hinge**2}
  if a<.346:return pair(b+2,helper+2,S(.306,.346,a))
  return pair(helper+2,b+3,S(.346,.379,a))
 if y<.383:return pair(0,1,S(.304,.426,y))
 head=S(.476,.56,y+.46*z)*(1-S(.066,.115,a))
 chest=S(.383,.47,y)
 waist=S(.304,.426,y)
 return {0:(1-waist)*(1-chest),1:waist*(1-chest),2:chest*(1-head),3:head*chest}
weights=np.zeros((len(pos),36),dtype='f')
for j,(x,d,y) in enumerate(pos):
 for g,v in skin(-x,y,-d,part[j]).items():
  weights[j,g]=v
# Soften transitions around the neck and shoulders across UV cuts.
_,ids,idx=np.unique(pos.round(5),axis=0,return_index=True,return_inverse=True)
idx=idx.ravel()
edge=idx[np.array([e.vertices[:] for e in me.edges])]
a,b=np.vstack((edge,edge[:,::-1])).T
q=weights[ids]
factor=np.where((pos[ids,2]>.287)&(abs(pos[ids,0])<.238)&(part[ids]==12837),.62,0)[:,None]
count=np.bincount(a,minlength=len(q)).clip(1)
for it in range(12):
 smooth=np.array([np.bincount(a,q[b,j],minlength=len(q))/count for j in range(36)]).T
 blend=factor.copy()
 if it>=4:blend[abs(pos[ids,0])>.119]=0
 q=q*(1-blend)+smooth*blend
# Calibrate the shoulder fold across the 12 saved Unity poses. Keep vertices
# shared by UV islands together and enforce Unity's four-influence budget.
samples=np.fromfile(out/'ArmReference.bin','<f4')
bind,poses=np.split(samples,[len(pos)*3])
rest=bind.reshape(-1,3)[ids]
m=poses.reshape(-1,36,4,4)
transforms=(m[1:].transpose(0,1,3,2)@m[0])[:,:,:3,:].astype(float)
for side in range(2):
 joint=4+5*side
 joints=[2,joint,30+3*side,joint+1]
 offset=rest[:,0]*(side*2-1)
 region=(offset>.253)&(offset<.527)&(rest[:,1]>1.32)&(part[ids]==12837)&(q[:,joints].sum(1)>.985)
 rows,pairs=np.unique(edge[region[edge].any(axis=1)],return_inverse=True)
 a,b=pairs.reshape(-1,2).T
 x=rest[rows]
 valid=region[rows]
 length=np.linalg.norm(x[a]-x[b],axis=1)
 den=np.maximum(length,.017)
 base=q[rows].copy()
 base[valid]=0
 seed=q[rows][:,joints]
 seed[valid]/=seed[valid].sum(axis=1,keepdims=True)
 weights=seed.copy()
 H=np.c_[x,np.ones(len(x))]
 P=np.einsum('pbij,vj->pvbi',transforms[:,joints],H)
 P-=P[:,:,:1,:].copy()
 fixed=np.einsum('vb,pbij,vj->pvi',base,transforms,H,optimize=True)
 fixed[:,valid]=H[valid]@transforms[:,2].transpose(0,2,1)
 momentum=variance=0
 for step in range(140):
  y=fixed+np.einsum('pvbi,vb->pvi',P,weights*valid[:,None])
  diff=y[:,a]-y[:,b]
  L=np.linalg.norm(diff,axis=2)
  grad=diff*((L-length)/(den*den*np.maximum(L,.00001)))[:,:,None]
  force=np.zeros_like(y)
  for i in range(len(y)):
   for j in range(3):
    force[i,:,j]=np.bincount(a,grad[i,:,j],len(x))-np.bincount(b,grad[i,:,j],len(x))
  g=np.einsum('pvi,pvbi->vb',force,P)/len(y)+2.8*(weights-seed)
  reg=weights[a]-weights[b]
  np.add.at(g,a,.85*reg)
  np.add.at(g,b,-.85*reg)
  g-=g.mean(axis=1,keepdims=True)
  momentum=.9*momentum+.1*g
  variance=.96*variance+.04*g*g
  candidate=weights-momentum/(np.sqrt(variance)+1.e-8)*(.018*(1-step/140)+.0002)
  sorted_w=np.sort(candidate,axis=1)[:,::-1]
  bias=np.max((sorted_w.cumsum(axis=1)-1)/[1,2,3,4],axis=1)
  weights[valid]=np.maximum(0,candidate-bias[:,None])[valid]
  if step in (0,139):print('Shoulder',side,step,np.percentile(abs(L-length)/den,[95,99]))
 q[rows[valid]]=0
 q[rows[valid,None],joints]=weights[valid]

q=q[idx]
for j,row in enumerate(q):
 for g in np.flatnonzero(row>.00001):groups[g].add([j],float(row[g]),'REPLACE')
mod=obj.modifiers.new('Pose','ARMATURE')
mod.object=ob
mod.use_deform_preserve_volume=False
me.calc_loop_triangles()
tri=np.array([t.vertices[:] for t in me.loop_triangles],dtype='i')
uv=np.zeros((len(pos),2),dtype='f')
for loop in me.loops:uv[loop.vertex_index]=me.uv_layers.active.data[loop.index].uv
uv[:,1]=1-uv[:,1]
ref=zipfile.ZipFile('Tools/CavernTroll/HipReference.zip')
scene=bpy.context.scene
names=['stride','pass','strideR','dig','lap','rise','Hurl','coil','Hook','Slam','knee','Stomp']
def key(frame):
 for p in ob.pose.bones:
  p.keyframe_insert('rotation_quaternion',frame=frame)
  p.keyframe_insert('location',frame=frame)
key(1)
scene.timeline_markers.new('Rest',frame=1)
for j,name in enumerate(names):
 frame=11+j*10
 scene.timeline_markers.new(name,frame=frame)
 mat=np.frombuffer(ref.read('Hip'+name+'.bin'),'<f4')[-26*16:].reshape(-1,4,4).transpose(0,2,1)
 rot=[(C@Matrix(m[:3,:3].tolist())@C.transposed()).to_quaternion() for m in mat]
 for i in range(2):
  rot.append(rot[0].slerp(rot[14+3*i],.94))
 rot.append(rot[0]@Quaternion((1,0,0),radians(-7)))
 rot.append(rot[0]@Quaternion((1,0,0),radians(6)))
 for b in (4,9):
  for i in range(3):rot.append(rot[b+i].slerp(rot[b+i+1],.5))
 for i,(label,parent,h,t) in bones.items():
  p=ob.pose.bones[label]
  r=rig.bones[label].matrix_local.to_quaternion()
  delta=rot[parent].inverted()@rot[i] if parent!=None else rot[i]
  p.rotation_quaternion=r.inverted()@delta@r
  if i in (26,27):
   bulge=min(1,rot[0].rotation_difference(rot[i]).angle/.95)
   p.location=r.inverted()@point((2*(i-26)-1)*.016*bulge,.008*bulge,.009*bulge)
  if i==0:p.location=r.inverted()@(C@(Vector(mat[0,:3,3])-Vector((0,.95544,0)))*.31)
 key(frame)
 bpy.context.view_layer.update()

# Sculpt corrective shapes in the T-pose. Coordinates use local GLB units.
shapes=['JawOpen','BrowUpLeft','BrowUpRight','Scowl','Blink','CheekLift','LipCurl','Grin','Sneer','Fist.L','Fist.R','Stone.L','Stone.R','Half.L','Half.R']
keys=np.zeros((len(pos),len(shapes),3),dtype='f')
for j,(raw,d,y) in enumerate(pos):
 x=-raw; z=-d; a=abs(x); side=int(x>0); s=2*side-1
 if a>.355:
  # Local coordinates from the wrist, along the knuckles, across and into the palm.
  u=(a-.357)*2.38; v=(z+.052)*2.38; w=(.486-y)*2.38
  # The web above the index finger separates it from the thumb.
  thumb=S(-.011,.005,z)*S(.362,.4,a)
  tip=S(.07,.152,u)
  t=S(.01,.08,u)
  # Three phalanges rotate around successive knuckles. Keep the pinky shorter.
  pinky=S(.05,.099,-v)
  start=.128-.019*pinky
  scale=1-.17*pinky
  for k,curl in [(9,1.),(13,.5)]:
   fu,fw=u,w
   for offset,angle in ((.118,.94),(.067,1.44),(0,1.32)):
    pivot=start+offset*scale
    bend=angle*curl*S(pivot-.037,pivot+.04,u)
    c,sn=math.cos(bend),math.sin(bend)
    fu,fw=pivot+(fu-pivot)*c-fw*sn,(fu-pivot)*sn+fw*c
   fv=v*(1-.11*tip*curl)
   # Swivel the thumb pad toward the bent index with two rigid rotations.
   reach=u-.071
   b=curl*1.04
   tu=.071+math.cos(b)*reach-math.sin(b)*(w-.005)
   tw=.005+math.sin(b)*reach+math.cos(b)*(w-.005)
   b=curl*1.01
   tv=.086+math.cos(b)*(v-.086)-math.sin(b)*(tw-.015)
   tw=.015+math.sin(b)*(v-.086)+math.cos(b)*(tw-.015)
   fu+=thumb*(tu-fu)
   fv+=thumb*(tv-fv)
   fw+=thumb*(tw-fw)
   keys[j,k+side]=np.array([s*(fu-u),w-fw,fv-v])*t/2.38
  gu=u*(1-.09*tip)-.047*thumb
  gv=v*(1-.08*tip)+.019*thumb
  radius=math.sqrt(max(.008,.264**2-(gu-.14)**2-gv**2))
  gw=.302-radius-.037+w*.94-.009*thumb
  keys[j,11+side]=[s*(gu-u)*t,(w-gw)*t,(gv-v)*t]
  keys[j,11+side]/=2.38
 if y<.45 or a>.084 or z<.015:continue
 if part[j]==114:
  keys[j,4]=[0,(.589-y)*.98,-.012]
  continue
 def mask(cx,cy,wx,wy):
  return math.exp(-((a-cx)/wx)**2-((y-cy)/wy)**2)*S(.025,.063,z)
 # Lower teeth and tusks hinge as rigid pieces.
 jaw=S(.551,.534,y)*S(.019,.059,z)*(1-S(.041,.067,a))
 jaw=max(jaw,S(.015,.022,a)*(1-S(.032,.048,a))*S(.076,.094,z)*(1-S(.552,.564,y)))
 if part[j]==1270:jaw=1
 if part[j]==718:jaw=0
 theta=.43
 dy=y-.55;dz=z-.035
 keys[j,0]=[0,jaw*(dy*(math.cos(theta)-1)-dz*math.sin(theta)-.004),jaw*(dz*(math.cos(theta)-1)+dy*math.sin(theta))]
 brow=mask(.019,.601,.021,.011)
 keys[j,1+side,1]=.009*brow
 keys[j,3]=[-s*.004*brow,-.006*brow,.002*brow]
 keys[j,4,1]=(.589-y)*.86*mask(.018,.589,.014,.009)
 keys[j,5,1]=.005*mask(.03,.572,.016,.013)
 keys[j,6,1]=.004*mask(.013,.552,.015,.006)
 keys[j,7]=np.array([s*.004,.005,0])*mask(.02,.545,.01,.009)
 keys[j,8,1]=.004*mask(.018,.556,.013,.009)*(1 if side else -.5)
# Relax the opposing thumb and knuckles against the original edge lengths.
# Work across UV splits, with anchors at the wrist and fingertips.
reference=pos[ids]*[-1,1,-1]
links=np.unique(np.sort(edge,axis=1),axis=0)
for side in (0,1):
 active=reference[:,0]*(2*side-1)>.355
 a,b=links[active[links].any(axis=1)].T
 rest=np.linalg.norm(reference[a]-reference[b],axis=1)
 degree=np.bincount(np.r_[a,b],minlength=len(ids)).clip(1)[:,None]
 for k in (9+side,11+side,13+side):
  target=reference+keys[ids,k]
  moved=target.copy()
  for _ in range(85):
   delta=moved[a]-moved[b]
   diff=delta*(1-rest/np.maximum(1.e-7,np.linalg.norm(delta,axis=1)))[:,None]
   drive=np.zeros_like(target)
   np.add.at(drive,a,-diff)
   np.add.at(drive,b,diff)
   moved[active]+=(.81*drive/degree+.008*(target-moved))[active]
  # Alternate local rigid fits with position relaxation so pads and nails
  # keep their cross sections even at half curl.
  verts,indices=np.unique(np.stack((a,b)),return_inverse=True)
  aa,bb=indices.reshape(2,-1)
  rest_delta=reference[a]-reference[b]
  for _ in range(24):
   cov=np.zeros((len(verts),3,3))
   current=moved[a]-moved[b]
   outer=current[:,:,None]*rest_delta[:,None,:]
   np.add.at(cov,aa,outer)
   np.add.at(cov,bb,outer)
   u,_,vh=np.linalg.svd(cov)
   u[:,:,-1]*=np.sign(np.linalg.det(u@vh))[:,None]
   rotations=u@vh
   wanted=np.einsum('vij,vj->vi',.5*(rotations[aa]+rotations[bb]),rest_delta)
   drive=np.zeros_like(target)
   np.add.at(drive,a,wanted-current)
   np.add.at(drive,b,current-wanted)
   moved[active]+=(.78*drive/degree+.012*(target-moved))[active]
  keys[:,k]=(moved-reference)[idx]
# Solve the lift correctives in posed space, then invert each blended
# skin transform. The wrist and clavicle anchors remain on the original rig.
lift_mats=np.fromfile(out/'LiftReference.bin','<f4').reshape(3,36,4,4).transpose(0,1,3,2)@m[0]
rest_arm=bind.reshape(-1,3)[ids].astype(float)
skin_arm=q[ids].copy()
keep=np.argsort(-skin_arm,axis=1)[:,:4]
discarded=np.ones(skin_arm.shape,bool)
np.put_along_axis(discarded,keep,False,axis=1)
skin_arm[discarded]=0
skin_arm/=skin_arm.sum(axis=1,keepdims=True)
correctives=[]
for number,mats in enumerate(lift_mats):
 mask=(abs(rest_arm[:,0])>.122)&(abs(rest_arm[:,0])<.87)&(rest_arm[:,1]>1.12)&(part[ids]==12837)
 rows,pairs=np.unique(links[mask[links].any(axis=1)],return_inverse=True)
 a,b=pairs.reshape(-1,2).T
 X=rest_arm[rows]
 R=np.einsum('vb,bij->vij',skin_arm[rows],mats[:,:3],optimize=True)
 original=np.einsum('vij,vj->vi',R,np.c_[X,np.ones(len(X))])
 # Provide a soft ridge of muscle along the upper arm and round out the inner elbow.
 spread=np.zeros_like(original)
 for side in range(2):
  upper=5+side*5
  h,k=[(mats[j]@np.linalg.inv(m[0,j]))[:3,3] for j in [upper,upper+1]]
  axis=k-h
  u=((original-h)@axis)/(axis@axis)
  radial=original-h-u[:,None]*axis
  falloff=np.exp(-((u-.48)/.56)**2)*np.clip((X[:,0]*(2*side-1)-.225)/.17,0,1)
  spread+=radial*np.minimum(.39,.052/np.maximum(.02,np.linalg.norm(radial,axis=1)))[:,None]*falloff[:,None]
 goal=original+spread
 moved=goal.copy()
 delta=X[a]-X[b]
 length=np.linalg.norm(delta,axis=1)
 degree=np.bincount(np.r_[a,b],minlength=len(X))[:,None].clip(1)
 free=mask[rows]
 # Allow the axillary fold to borrow skin from the flank. Keep the chest,
 # elbow and wrist anchored with a gradual transition into the free region.
 x=np.abs(X[:,0])
 mobile=np.clip((x-.14)/.14,0,1)*np.clip((.83-x)/.17,0,1)*np.clip((X[:,1]-1.14)/.21,0,1)
 mobile=mobile*mobile*(3-2*mobile)
 pin=(.003+.12*(1-mobile)**2)[:,None]
 for step in range(180):
  diff=moved[a]-moved[b]
  outer=diff[:,:,None]*delta[:,None,:]
  cov=np.zeros((len(X),3,3))
  np.add.at(cov,a,outer)
  np.add.at(cov,b,outer)
  u,_,vh=np.linalg.svd(cov)
  u[:,:,-1]*=np.sign(np.linalg.det(u@vh))[:,None]
  rot=u@vh
  error=np.einsum('vij,vj->vi',.5*(rot[a]+rot[b]),delta)-diff
  # Resist stretching even on edges crossing the crease where adjacent
  # local rotations disagree, without expanding the compressed inner fold.
  size=np.linalg.norm(diff,axis=1)
  error-=.62*np.maximum(0,1-1.04*length/np.maximum(size,1e-7))[:,None]*diff
  force=np.zeros_like(X)
  np.add.at(force,a,error)
  np.add.at(force,b,-error)
  moved[free]+=(.55*force/degree+pin*(goal-moved))[free]
 out_delta=np.zeros_like(rest_arm)
 local=np.einsum('vij,vj->vi',np.linalg.pinv(R[:,:,:3],rcond=.15),moved-original)
 local*=np.minimum(1,.167/np.maximum(.001,np.linalg.norm(local,axis=1)))[:,None]
 out_delta[rows]=local
 correctives.append(out_delta[idx])
 print('Lift correction',number,np.linalg.norm(local,axis=1).max())
np.stack(correctives,axis=1).astype('<f4').tofile(out/'LiftShapes.bytes')
obj.shape_key_add(name='Basis')
for k,label in enumerate(shapes):
 key=obj.shape_key_add(name=label)
 key.data.foreach_set('co',(pos-keys[:,k,[0,2,1]]*[1,1,-1]).astype('f').ravel())
for i,label in enumerate(names):
 frame=11+i*10
 for j,key in enumerate(obj.data.shape_keys.key_blocks[1:]):
  if i==0:key.value=0;key.keyframe_insert('value',frame=1)
  lift=label in ('dig','lap','rise')
  key.value=(.94 if label in ('Slam','Hurl','Hook') else .19) if j==0 else (.7 if j==3 else (1 if lift else 0) if 11<=j<=12 else (0 if lift else .56) if j>=13 else (0 if lift else .44) if j>=9 else 0)
  key.keyframe_insert('value',frame=frame)
for i,label in enumerate(['Raise','Overhead','Release']):
 key=obj.shape_key_add(name=label)
 key.data.foreach_set('co',(pos-correctives[i][:,[0,2,1]]*[1,1,-1]/3.0).astype('f').ravel())
 for frame in (51,61,66,71,81):
  key.value=float(frame==[61,66,71][i])
  key.keyframe_insert('value',frame=frame)
# Export stream for the Unity editor importer, retaining UV split vertices.
import struct
normal=np.array([v.normal[:] for v in me.vertices])
with (out/'Stonehide.bytes').open('wb') as f:
 index=np.argsort(-q,axis=1)[:,:4]
 weights=np.take_along_axis(q,index,axis=1)
 weights/=weights.sum(axis=1,keepdims=True)
 included=tri[part[tri[:,0]]!=114]
 f.write(struct.pack('<ii',len(pos),included.size))
 np.c_[pos[:,[0,2,1]]*[-1,1,-1],normal[:,[0,2,1]]*[-1,1,-1],uv[:,0],1-uv[:,1],index,weights,keys.reshape(len(pos),-1)].astype('<f4').tofile(f)
 included[:,::-1].astype('<u2').tofile(f)
# Author the toon albedo, tangent relief and roughness from the supplied paint.
# Use a small deterministic grain and multiscale ridges so the broad color survives.
size=2048
paint=next(im for im in bpy.data.images if im.name.startswith('tripo_image'))
paint.scale(size,size)
raw=np.empty(size*size*4,dtype='f')
paint.pixels.foreach_get(raw)
color=raw.reshape(size,size,4)[:,:,:3].copy()
def blur(x,d):
 for axis in [0,1]:
  x=(np.roll(x,d,axis)+np.roll(x,-d,axis)+2*x)*.25
 return x
def save(name,pixels,linear):
 im=bpy.data.images.new('Stonehide '+name,size,size,alpha=False)
 if linear:im.colorspace_settings.name='Non-Color'
 rgba=np.ones((size,size,4),dtype='f')
 rgba[:,:,:3]=np.clip(pixels,0,1)
 im.pixels.foreach_set(rgba.ravel())
 im.filepath_raw=str(Path.cwd()/('Assets/Art/Characters/CavernTroll/Stonehide_'+name+'.png'))
 im.file_format='PNG'
 im.save()
 im.pack()
 return im
rng=np.random.default_rng(481)
noise=rng.standard_normal((size,size),dtype='f')
luma=color[:,:,0]*.28+color[:,:,1]*.6+color[:,:,2]*.12
fine=luma-blur(luma,2)
mids=blur(luma,2)-blur(blur(luma,4),8)
leather=np.clip((color[:,:,0]-color[:,:,1]-.056)*14,0,1)
grain=blur(noise,1)*.018+noise*.003
detail=np.clip(.38*fine+.28*mids,-.057,.057)+grain
color*=np.array([.78,.87,.73],dtype='f')
color+=detail[:,:,None]*.8
color[:,:,0]+=leather*.031
color[:,:,1]-=leather*.012
albedo=save('Hide',color,False)
relief=np.clip(fine,-.052,.052)*1.45+np.clip(mids,-.1,.1)*1.7+grain*1.9
dy,dx=np.gradient(relief)
vec=np.stack([-dx*3.2,-dy*3.2,np.ones_like(dx)],axis=2)
normalmap=save('Relief',.5+.5*vec/np.linalg.norm(vec,axis=2,keepdims=True),True)
rough=np.clip(.84-.19*luma+.08*leather-.49*mids+grain,.48,.98)
save('Surface',np.stack([np.ones_like(rough),rough,np.zeros_like(rough)],axis=2),True)
mat=me.materials[0]
tree=mat.node_tree
for node in tree.nodes:
 if node.type=='TEX_IMAGE':node.image=albedo
bump=tree.nodes.new('ShaderNodeNormalMap')
bump.inputs['Strength'].default_value=.72
img=tree.nodes.new('ShaderNodeTexImage')
img.image=normalmap
tree.links.new(img.outputs['Color'],bump.inputs['Color'])
tree.links.new(bump.outputs['Normal'],next(n for n in tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Normal'])
scene.frame_end=121
scene.frame_set(41)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Stonehide.blend'),compress=True)


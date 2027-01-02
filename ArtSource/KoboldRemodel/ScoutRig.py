import bpy,bmesh,math,os,collections,numpy as np
from mathutils import Vector,Matrix
b=bpy.ops
b.wm.open_mainfile(filepath=os.path.abspath('ArtSource/KoboldRemodel/Kobold4_Remodeled.blend'))
o=next(x for x in bpy.context.scene.objects if x.type=='MESH')
m=o.data
bm=bmesh.new();bm.from_mesh(m)
todo=set(bm.verts);parts=[]
while todo:
 q=[todo.pop()];part=[]
 while q:
  v=q.pop();part.append(v)
  for e in v.link_edges:
   w=e.other_vert(v)
   if w in todo:todo.remove(w);q.append(w)
 parts.append(part)
parts.sort(key=len,reverse=True)
from pathlib import Path
import struct
folder=Path.cwd()/'ArtSource/KoboldRemodel'
# Tripo space to millimetres with positive depth toward snout
def coord(v):
 x,y,z=v.co;return x*1000,z*1000,-y*1000
def P(x,y,z):return Vector((x,-z,y))*.001
partsByVert={v:j for j,part in enumerate(parts) for v in part}
surface=set(parts[0])
# Flatten the measured mouth crease only for the topological split.
def lip(d):return float(np.interp(d,[355,375,385,395,405,415,425,435,445,455,490],[776,778,776,774,770,766,762,758,754,750,748]))
eligible=[f for f in bm.faces if all(v in surface for v in f.verts) and any(v.co.y<-.354 and abs(v.co.x)<.084 for v in f.verts)]
es={e for f in eligible for e in f.edges}
vs={v for f in eligible for v in f.verts}
for v in vs:v.co.z-=(lip(-1000*v.co.y)-748)*.001
cut=bmesh.ops.bisect_plane(bm,geom=eligible+list(es)+list(vs),plane_co=(0,-.475,.748),plane_no=(0,0,1),dist=.0000001)
for v in vs.union({v for v in bm.verts if v not in partsByVert}):v.co.z+=(lip(-1000*v.co.y)-748)*.001
seam=[e for e in cut['geom_cut'] if isinstance(e,bmesh.types.BMEdge) and sum(v.co.y for v in e.verts)<-.748]
edges=set(seam)
vs={v for e in edges for v in e.verts}
print('RESULT seam',len(edges),len(vs))
for v in vs:
 if sum(e in edges for e in v.link_edges)!=2:print('RESULT end',coord(v))
v=min((v for v in vs if sum(e in edges for e in v.link_edges)==1),key=lambda v:v.co.x)
path=[v]
while edges:
 e=next(e for e in v.link_edges if e in edges);edges.remove(e)
 v=e.other_vert(v);path.append(v)
locations=[v.co.copy() for v in path]
bmesh.ops.split_edges(bm,edges=seam)
def lvl(p):return p.z-lip(-1000*p.y)*.001
upper=[];lower=[]
for p in locations:
 pair=[v for v in bm.verts if (v.co-p).length<.0000001]
 pair.sort(key=lambda v:sum(lvl(f.calc_center_median()) for f in v.link_faces))
 lower.append(pair[0]);upper.append(pair[-1])
jaw=set(lower[1:-1])
# Interior: taper palate and floor into back wall
def colorMat(name,rgb):
 mat=bpy.data.materials.new(name);mat.diffuse_color=(*rgb,1)
 mat.use_nodes=True;mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value=(*rgb,1);m.materials.append(mat);return len(m.materials)-1
inside=colorMat('Gums',(.058,.008,.012));throat=colorMat('Throat',(.017,.002,.006));pink=colorMat('Tongue',(.31,.054,.062))
def panel(vs,mat):
 face=bm.faces.new(list(dict.fromkeys(vs)));face.material_index=mat;face.smooth=True
for i,v in enumerate(lower):
 if v in jaw:v.co.z+=.00035
def bridge(first,last,mat):
 for k in range(len(first)-1):
  quad=list(dict.fromkeys([first[k],first[k+1],last[k+1],last[k]]))
  if len(quad)>2:panel(quad,mat)
# Thicken the underside behind the lip and soften the original folded crease.
for v in surface:
 x,h,d=coord(v)
 if 680<h<748+.03*(475-d) and d>330 and abs(x)<70 and v not in vs:
  f=min(1,(d-330)/65,max(0,(479-d)/35))*min(1,(h-680)/38)*min(1,(70-abs(x))/27)
  v.co.z-=.012*f*min(1,(748+.03*(475-d)-h)/11)
for _ in range(7):
 offsets=[(lower[i-1].co+lower[i+1].co-2*lower[i].co)*.32 for i in range(1,len(lower)-1)]
 for v,delta in zip(lower[1:-1],offsets):v.co+=delta
for v in jaw:
 v.co.y+=.003*max(0,min(1,(-v.co.y-.429)/.04))
for v in surface.union(jaw):
 if not v.is_valid:continue
 x,h,d=coord(v)
 if d>458 and h<748+.03*(475-d) or v in jaw and d>458:
  v.co.y+=.014*min(1,(d-458)/30)
# Fair the jaw skin into the lip rim without smoothing across the split.
patch=set(jaw)
for _ in range(4):
 patch.update({e.other_vert(v) for v in patch for e in v.link_edges if e.other_vert(v) not in upper})
for _ in range(7):
 updates={}
 for v in patch:
  x,h,d=coord(v)
  if d<385 or v in jaw:continue
  ns=[e.other_vert(v).co for e in v.link_edges]
  updates[v]=v.co.lerp(sum(ns,Vector())/len(ns),.38)
 for v,p in updates.items():v.co=p
layers=[lower]
# Rounded gum margins, palate, floor and deeply recessed pharynx.
for t,r,dz in [(0,.06,-.002),(0,.19,-.006),(0,.52,-.009),(0,.87,-.011),(.12,.98,-.008),(.42,1,0),(.85,.97,.009),(1,.84,.012),(1,.48,.009),(1,.18,.005),(1,.05,.002)]:
 row=[]
 for i,p in enumerate(locations):
  f=min(1,i/13,(len(path)-1-i)/13)
  a=(2*i/(len(path)-1)-1)*math.pi/2
  target=Vector((.022*math.sin(a),-.345-.012*math.cos(a),.762+dz))
  src=lower[i].co.lerp(upper[i].co,t)
  q=src.lerp(target,r*f);q.z+=dz*f*(1-r)
  v=bm.verts.new(q) if f else lower[i]
  if f:partsByVert[v]=40+t
  row.append(v)
 layers.append(row)
layers.append(upper)
for i in range(len(layers)-1):bridge(layers[i],layers[i+1],throat if 3<=i<=8 else inside)
tong=bmesh.ops.create_uvsphere(bm,u_segments=32,v_segments=16,radius=1)['verts']
for v in tong:
 x,y,z=v.co;v.co=P(x*21,746+z*6+y*1,412-y*42);partsByVert[v]=44
 for f in v.link_faces:f.material_index=pink;f.smooth=True
# Use the original game's iris map. UV centred on each forward-facing cornea.
raw=Path('Assets/Art/Characters/Kobold/Kobold_Iris.asset').read_text().split('_typelessdata: ')[1].splitlines()[0]
data=np.frombuffer(bytes.fromhex(raw),np.uint8)[:256*256*4].reshape(256,256,4)/255.
yy,xx=np.mgrid[-128:128,-128:128]
data[xx*xx+yy*yy<39**2,:3]=.04
data[:,:,3]=1
im=bpy.data.images.new('Original Kobold iris',width=256,height=256)
im.pixels.foreach_set(data.astype('f').ravel());im.pack()
eyeMat=colorMat('Kobold Iris',(.35,.16,.07))
mat=m.materials[-1];mat.use_nodes=True
node=mat.node_tree.nodes.new("ShaderNodeTexImage");node.image=im
mat.node_tree.links.new(node.outputs[0],mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
uv=bm.loops.layers.uv.active
for j in (3,4):
 s=1 if j==3 else -1
 bmesh.ops.delete(bm,geom=parts[j],context='VERTS')
 eye=bmesh.ops.create_uvsphere(bm,u_segments=40,v_segments=24,radius=1)['verts']
 for v in eye:
  x,y,z=v.co
  v.co=P(s*51+19*x,830+18*z,377-19*y)
  partsByVert[v]=j
  for l in v.link_loops:
   l.face.material_index=eyeMat;l.face.smooth=True
   l[uv].uv=(.5+(x*19-s*3)/47,.5+(z*18+1)/47)
# Stitch narrow open seams on the shoulders and palm before skinning.
boundary=[v for v in bm.verts if v.is_boundary and .06<abs(v.co.x) and .55<v.co.z<.73]
for i,v in enumerate(boundary):
 if not v.is_valid:continue
 for w in boundary[i+1:]:
  if w.is_valid and (v.co-w.co).length<.002:
   bmesh.ops.pointmerge(bm,verts=[v,w],merge_co=(v.co+w.co)*.5)
   break
assert not any(v.is_valid and v.is_boundary for v in boundary)
bm.normal_update()
bmesh.ops.recalc_face_normals(bm,faces=[f for f in bm.faces if f.material_index in (inside,throat)])
bm.verts.index_update()
tags=[-2 if v in upper else -1 if v in jaw else partsByVert.get(v,0) for v in bm.verts]
bm.to_mesh(m);bm.free();m.update()
bpy.context.view_layer.objects.active=o
o.select_set(True)
S=1.61035/.94
# pivots in bind space
spec=[]
def joint(name,parent,x,h,d):
 spec.append((name,parent,Vector((x,h,d))))
joint('Pelvis',-1,0,412,254)
joint('Spine',0,0,493,271)
joint('Chest',1,0,565,272)
joint('Head',2,0,729,292)
for s,L in [(-1,'Left'),(1,'Right')]:
 a=len(spec)
 joint(L+'Clavicle',2,s*78,652,269)
 joint(L+'Arm',a,s*147,655,266)
 joint(L+'Forearm',a+1,s*252,654,263)
 joint(L+'Hand',a+2,s*358,657,276)
 joint(L+'Fingers',a+3,s*411,658,279)
for s,L in [(-1,'Left'),(1,'Right')]:
 a=len(spec)
 joint(L+'Thigh',0,s*83,410,248)
 joint(L+'Shin',a,s*111,255,322)
 joint(L+'Foot',a+1,s*114,108,238)
for s,L in [(-1,'Left'),(1,'Right')]:joint(L+'Ear',3,s*93,849,283)
joint('Jaw',3,0,742,294)
joint('Tongue',22,0,742,370)
for s,L in [(-1,'Left'),(1,'Right')]:joint(L+'Eye',3,s*51,830,377)
for s,L in [(-1,'Left'),(1,'Right')]:joint(L+'Knee',14 if s<0 else 17,s*111,255,322)
for i in range(8):joint('Tail'+str(i),0 if not i else 27+i,0,436,171-83*i)
for s,L in [(-1,'Left'),(1,'Right')]:
 for k,(name,x,h,z) in enumerate([('Index',411,631,277),('Middle',411,662,280),('Outer',409,691,277),('Thumb',377,630,277)]):
  a=len(spec)
  joint(L+name,7 if s<0 else 12,s*x,h,z)
  joint(L+name+'Mid',a,s*(x+(22 if k<3 else 19)),h+[-3,3,9,-20][k],z)
  joint(L+name+'Tip',a+1,s*(x+(45 if k<3 else 34)),h+[-6,6,16,-32][k],z)
for i in [6,11]:joint(spec[i][0]+'Twist',i,*spec[i][2].lerp(spec[i+1][2],.62))
def smooth(x,a,b):
 t=min(1,max(0,(x-a)/(b-a)));return t*t*(3-2*t)
def mix(i,j,f):return {i:1-f,j:f}
def assign(v,tag):
 x,h,z=coord(v);p=int(x>0);x=abs(x);a=4+p*5;t=14+p*3
 if tag in (3,4):return {24+p:1}
 if 5<=tag<40 and h>710 and z>410:return {3:1}
 if tag==44:return mix(22,23,smooth(z,393,433))
 if tag>=40:return mix(3,22,(41-tag)*smooth(x,67,47)*smooth(z,332+36*smooth(x,23,52),400+11*smooth(x,23,52)))
 if tag==-2:return {3:1}
 if tag==-1:return mix(3,22,smooth(z,371,391))
 if tag in (1,2):
  f=.42*smooth(h,451,494)
  if h>415:return mix(0,1,f)
  return mix(0,t,smooth(h,410,290)*smooth(x,10,95)*.75)
 # Keep the entire projecting muzzle in head space, including the chin.
 if z>294 and h>660 and x<102:
  # Rotate the mandibular edge as a unit. Blend only into cheek and throat.
  if h<lip(z):
   edge=smooth(z,294,377)*smooth(x,94,61)*smooth(h,664,714)
   corner=smooth(z,365,395)
   return mix(3,22,edge*max(corner,smooth(lip(z)-h,0,30)))
 if z>327 and h>680 and x<102:
  lower=h<lip(z)
  return mix(3,22,smooth(z,327+47*smooth(x,25,55),402+9*smooth(x,25,55)) if lower else 0)
 if h>708 and x<205:
  if x>74 and z<335 and h>726 and z>209:
   ear=smooth(x,85,110)*smooth(z,211,236)*smooth(h,910,862)
   if ear>0:return mix(3,20+p,ear)
  if z>374 and h<744+(z-475)*(-.08):
   return mix(3,22,smooth(z,382,410)*smooth(h,703,733))
  return mix(2,3,smooth(h,710,775))
 if x>102 and 551<h<735:
  # Keep the chest anchored below the armpit, blend the deltoid
  # into the upper arm earlier along the top of the shoulder.
  cap=smooth(h,615,690)
  chest=smooth(x,82,127)
  arm=smooth(x,140-36*cap,176-14*cap)
  if x<201:return {2:1-chest,a:chest*(1-arm),a+1:chest*arm}
  if x<289:return mix(a+1,a+2,smooth(x,222,282))
  if x<334:return mix(a+2,60+p,smooth(x,288,327))
  if x<366:return mix(60+p,a+3,smooth(x,332,368))
  thumb=h<614 and x<444
  k=3 if thumb else 0 if h<646 else 1 if h<679 else 2
  r=36+p*12+k*3
  pos=(x-377)*.59+(630-h)*.81 if thumb else x-abs(spec[r][2].x)
  mid,end=(27,47) if thumb else (22,45)
  if pos<12:return mix(a+3,r,smooth(pos,-14,11))
  if pos<mid+11:return mix(r,r+1,smooth(pos,mid-10,mid+10))
  return mix(r+1,r+2,smooth(pos,end-9,end+9))
 if z<199 and 280<h<545 and x<80:
  f=max(0,min(7,(171-z)/83));k=int(f)
  if z>141:return mix(0,28,smooth(z,196,132))
  return mix(28+k,29+k,f-k) if k<7 else {35:1}
 if h<428:
  if h>315:return mix(0,t,smooth(h,425,339))
  if h>178:
   f=smooth(h,230,287);k=.85*smooth(z,314,355)*max(0,1-abs(h-260)/50)
   return {t:f*(1-k),t+1:(1-f)*(1-k),26+p:k}
  return mix(t+1,t+2,smooth(h,141,78))
 if h<555:return mix(0,1,smooth(h,429,516))
 return mix(1,2,smooth(h,555,612))
weights=[{k:f for k,f in assign(v,t).items() if f>0} for v,t in zip(m.vertices,tags)]
# Spread weights over the connected surface, leaving seams and claws rigid.
adj=[[] for _ in weights]
for e in m.edges:
 a,b1=e.vertices;adj[a].append(b1);adj[b1].append(a)
for step in range(4):
 newer=weights.copy()
 for i,v in enumerate(m.vertices):
  x,h,z=coord(v);x=abs(x)
  if tags[i]!=0 or not adj[i] or (z>374 and h>680 and x<98) or (z<169 and 300<h<485 and x<70) or (x>410 and h>540):continue
  g=collections.defaultdict(float)
  for j in [i]*3+adj[i]:
   for k,w in weights[j].items():g[k]+=w
  top=sorted(g,key=g.get,reverse=True)[:4];tot=sum(g[k] for k in top)
  newer[i]={k:g[k]/tot for k in top}
 weights=newer
# Relax the lower cheek, preserving the two independent lip margins.
for _ in range(6):
 new=weights.copy()
 for i,v in enumerate(m.vertices):
  x,h,d=coord(v)
  if tags[i] or not (350<d<417 and 710<h<lip(d) and abs(x)<72):continue
  if set(weights[i])-{3,22}:continue
  group=[i]*3+[j for j in adj[i] if tags[j] in (-1,0)]
  new[i]=mix(3,22,sum(weights[j].get(22,0) for j in group)/len(group))
 weights=new
# Diffuse shoulder transitions over neighbouring rings, across UV seams.
shoulders=[i for i,v in enumerate(m.vertices) if 96<abs(coord(v)[0])<211 and 568<coord(v)[1]<710 and adj[i] and tags[i]==0]
for _ in range(6):
 new=weights.copy()
 for i in shoulders:
  group=[i]*2+adj[i]
  keys=set().union(*(weights[j] for j in group))
  if len(keys)<=4:new[i]={k:sum(weights[j].get(k,0) for j in group)/len(group) for k in keys}
 weights=new
# Restore deltoid and biceps volume lost during the swing from T-pose.
for i in shoulders:
 v=m.vertices[i];x,h,d=coord(v);x=abs(x)
 f=smooth(x,108,158)*smooth(x,231,184)*smooth(h,571,612)
 v.co.z+=(h-654)*.00024*f
 v.co.y-=(d-266)*.00017*f
m.update()
assert all(len(w)<=4 and abs(sum(w.values())-1)<1e-6 and min(w.values())>=0 for w in weights)
for name,parent,pos in spec:o.vertex_groups.new(name=name)
for i,wt in enumerate(weights):
 for j,w in wt.items():o.vertex_groups[j].add([i],w,'REPLACE')
arm=bpy.data.armatures.new('Burrow scout')
rig=bpy.data.objects.new('Kobold Rig',arm);bpy.context.collection.objects.link(rig)
o.parent=rig;o.modifiers.new('Skin','ARMATURE').object=rig
bpy.context.view_layer.objects.active=rig
rig.select_set(True);o.select_set(False)
b.object.mode_set(mode='EDIT')
for j,(name,parent,pos) in enumerate(spec):
 bone=arm.edit_bones.new(name)
 x,h,z=pos
 bone.head=P(x,h,z)
 kids=[q for n,p,q in spec if p==j]
 if kids:bone.tail=P(*kids[0])
 else:bone.tail=P(x+(16 if x>0 else -16),h,z) if 36<=j<60 else P(x,h+12,z+(18 if j!=35 else -58))
 if name=='Head':bone.tail=P(0,886,302)
 if name=='Chest':bone.tail=P(0,702,281)
 if name=='Jaw':bone.tail=P(0,736,464)
 if name.endswith('Ear'):bone.tail=P(x*1.68,769,273)
 if name.endswith('Foot'):bone.tail=P(x,29,371)
 if name.endswith('Hand'):bone.tail=P(x*1.14,658,277)
 if name.endswith('Eye'):bone.tail=P(x*1.1,830,399)
 if parent>=0:bone.parent=arm.edit_bones[spec[parent][0]]
b.object.mode_set(mode='OBJECT')
arm.display_type='OCTAHEDRAL'
rig.show_in_front=True
o.shape_key_add(name='Basis')
for n in ['Blink','Brow','Snarl']:
 key=o.shape_key_add(name=n,from_mix=False);key.value=0
 for i,v in enumerate(m.vertices):
  x,h,z=coord(v);x=abs(x)
  if h<745 or z<352 or x>95:continue
  if n=='Blink':
   if tags[i] in (3,4):key.data[i].co.y+=.021
   else:
    f=smooth(abs(x-54),32,16)*smooth(abs(h-830),34,15)*smooth(z,360,381)
    key.data[i].co.z+=(830-h)*.001*f
    key.data[i].co.y-=.004*f
  if n=='Brow':key.data[i].co.z+=.008*smooth(abs(h-857),28,6)*smooth(abs(x-48),48,12)
  if n=='Snarl' and tags[i]==0:key.data[i].co.z+=.006*smooth(z,406,446)*smooth(abs(h-763),21,5)

# Save the editable controls and export split UV corners for the Unity rig importer.
rig.show_in_front=False
bpy.context.scene.render.fps=30
bpy.ops.file.pack_all()
b.wm.save_as_mainfile(filepath=str(folder/'KoboldScout.blend'))
dest=Path.cwd()/'Assets/Art/Characters/Kobold/Scout'
dest.mkdir(exist_ok=True)
for j,n in enumerate(['Body','Nape']):
 pic=m.materials[j].node_tree.nodes['Image Texture'].image
 pic.filepath_raw=str(dest/(n+'.png'));pic.file_format='PNG';pic.save()
m.calc_loop_triangles()
def axis(vec):return (vec.x,vec.z,-vec.y)
def bind(v):
 x,h,z=coord(v);return (x*S*.001,h*S*.001,(z-270)*S*.001)
with open(folder/'Scout.bin','wb') as f:
 def write(fmt,*vals):f.write(struct.pack('<'+fmt,*vals))
 write('i',len(spec))
 for name,p,pos in spec:
  write('B',len(name));f.write(name.encode());write('i3f',p,pos.x*S*.001,pos.y*S*.001,(pos.z-270)*S*.001)
 indices={};tris=[];uv=m.uv_layers.active
 for tri in m.loop_triangles:
  ids=[]
  for l in tri.loops:
   v=m.loops[l].vertex_index
   ids.append(indices.setdefault((v,*uv.data[l].uv),len(indices)))
  tris.append(([0,2,3,4,5,1][tri.material_index],*ids))
 write('i',len(indices))
 for v,u,w in indices:
  wt=sorted(weights[v].items(),key=lambda t:-t[1])
  wt+= [(0,0)]*(4-len(wt))
  write('8f4B4f',*bind(m.vertices[v]),*axis(m.vertices[v].normal),u,w,*[a for a,bw in wt],*[bw for a,bw in wt])
  for shape in list(m.shape_keys.key_blocks)[1:]:
   write('3f',*axis((shape.data[v].co-m.vertices[v].co)*S))
 write('i',len(tris))
 for tri in tris:write('4i',*tri)
print("RESULT rigged",len(indices),len(tris))

# Transfer the cage's secondary motion to the original ragged hems in bind space.
sim=np.load("Logs/cloth.npz")
baked=sim["baked"];samples=sim["samples"]
sel=np.array([i for i,t in enumerate(tags) if t==1 and coord(m.vertices[i])[1]<440])
clothIDs=np.full(len(tags),-1);clothIDs[sel]=np.arange(len(sel))
corners=np.array([(i,clothIDs[v]) for (v,u,w),i in indices.items() if clothIDs[v]>=0],dtype='i')
x,h,d=np.array([coord(m.vertices[i]) for i in sel]).T
a=np.arctan2(x/142,(d-254)/109)
u=np.clip((445-h)/(115+np.where(np.cos(a)>0,86,66)*np.cos(a)**12),0,1)
r=np.minimum(10.999,u*11)
c=np.mod(a*32/(2*np.pi),32)
j=r.astype(int);i=c.astype(int)
bindw=np.zeros((len(sel),62))
for k,v in enumerate(sel):
 for bone,w in weights[v].items():bindw[k,bone]=w
base=np.empty((len(m.vertices),3),'f')
m.vertices.foreach_get('co',base.ravel())
import sys
preview='--gait' in sys.argv
frames=list(range(3,99,3))
gait=np.load('Logs/gait.npz')
with open(folder/'Hem.bin','wb') as f:
 write('iii',len(indices),len(corners),len(frames)+36)
 f.write(corners[:,0].astype('<i4').tobytes())
 for frame in frames+list(range(101,137)):
  stride=frame>100
  source=frame-101 if stride else frame-1
  grid=(gait["baked"] if stride else baked)[source].reshape(12,32,3)
  disp=sum(grid[j+bj,(i+bi)%32]*((1-np.abs(c-i-bi))*(1-np.abs(r-j-bj)))[:,None] for bj in (0,1) for bi in (0,1))
  mat=(bindw@(gait["samples"] if stride else samples)[source,:,:3,:3].reshape(62,9)).reshape(-1,3,3)
  delta=np.linalg.solve(mat,disp[:,:,None])[:,:,0]
  # Restrain the thin cage for thick hide and preserve the belt seam.
  delta*=np.minimum(.60,.067/np.maximum(1e-5,np.linalg.norm(delta,axis=1)))[:,None]*np.clip((445-h)/98,0,1)[:,None]
  if stride==preview:
   name=('Walk','Run','Retreat')[source//12]+str(source%12).zfill(2) if stride else 'Hem%02d'%frame
   key=o.shape_key_add(name=name,from_mix=False)
   verts=base.copy();verts[sel]+=delta/S
   key.data.foreach_set('co',verts.ravel())
   if not stride:
    for t,val in [(-3,0),(0,1),(3,0)]:
     key.value=val;key.keyframe_insert('value',frame=frame+t)
  f.write((delta[corners[:,1]][:,[0,2,1]]*[1,1,-1]).astype('<f4').tobytes())
# Use current upper-body motion even when the lower body bake is unchanged.
poses=np.fromfile(folder/'Thrust.bin','<f4').reshape(-1,62,7)
if preview:
 raw=np.fromfile(folder/'Gait.bin','<f4').reshape(-1,435)
 poses=raw[:,1:].reshape(-1,62,7)
 for mode,first,last in [('Walk',30,162),('Run',162,312),('Retreat',354,432)]:
  bpy.context.scene.timeline_markers.new(mode,frame=first+1)
  for k in range(12):
   key=o.data.shape_keys.key_blocks[mode+str(k).zfill(2)]
   for i,phase in enumerate(raw[:,0]):
    strength=min(1,max(0,(i-first)/10),max(0,(last+12-i)/12))
    key.value=strength*max(0,1-abs((phase*12-k+6)%12-6))
    key.keyframe_insert('value',frame=i+1)
from mathutils import Quaternion
C=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
def transform(p):
 x,y,z,a,b,c,d=p
 m=(C@Quaternion((d,a,b,c)).to_matrix()@C.transposed()).to_4x4()
 m.translation=Vector((x,-z,y))
 return m
samples=np.array([[np.array(transform(b)) for b in p] for p in poses])

scene=bpy.context.scene
scene.render.fps=60;scene.frame_start=1;scene.frame_end=len(poses) if preview else 99
for frame in range(1,scene.frame_end+1):
 transforms=[]
 for number,(name,parent,pos) in enumerate(spec):
  pb=rig.pose.bones[name]
  rest=pb.bone.matrix_local
  pose=Matrix(samples[frame-1,number].tolist())
  pose.translation=pose.translation/S+Vector((0,-.27,0))
  pose=pose@rest.to_3x3().to_4x4()
  transforms.append(pose)
  pb.matrix_basis=rest.inverted()@(transforms[parent]@rig.pose.bones[spec[parent][0]].bone.matrix_local.inverted()).inverted()@pose if parent>=0 else rest.inverted()@pose
  pb.keyframe_insert("rotation_quaternion",frame=frame);pb.keyframe_insert("location",frame=frame)
scene.frame_set(1)
# The right wrist drives the same socket as the game's lead palm.
spearPath=Path.cwd()/'Assets/Art/Characters/Kobold/Spear'
b.import_scene.fbx(filepath=str(spearPath/'Spear.fbx'))
spear=next(obj for obj in bpy.context.selected_objects if obj.type=='MESH')
spear.data.transform(spear.matrix_world)
spear.matrix_world=Matrix.Identity(4)
spear.scale=(1/S,)*3
mat=bpy.data.materials.new('Burrowthorn')
mat.use_nodes=True
tex=mat.node_tree.nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(str(spearPath/'Spear.jpg'));tex.image.pack()
mat.node_tree.links.new(tex.outputs[0],mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
spear.data.materials.clear();spear.data.materials.append(mat)
spear.rotation_mode='QUATERNION'
for frame in range(1,scene.frame_end+1):
 hand=Matrix(samples[frame-1,12].tolist())
 spear.location=(hand@Vector((.059,-.061,0)))/S+Vector((0,-.27,0))
 shaft=hand.to_3x3()@Vector((.104528,0,.994522))
 spear.rotation_quaternion=shaft.to_track_quat('Z','Y')
 for channel in ['location','rotation_quaternion']:spear.keyframe_insert(channel,frame=frame)
scene.frame_set(1)
b.wm.save_as_mainfile(filepath=str(folder/('KoboldGait.blend' if preview else 'KoboldThrust.blend')))
print('RESULT baked',len(corners),len(frames))


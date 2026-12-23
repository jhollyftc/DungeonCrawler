import bpy,numpy as np, sys
from pathlib import Path
from mathutils import Vector
from collections import Counter
root=Path.cwd()
out=root/'AssetReview/StoneToad'
out.mkdir(parents=True,exist_ok=True)
src=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else Path.home()/'Downloads/stone toad 3d model.glb'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(src))
frog=next(o for o in bpy.context.scene.objects if o.type=='MESH')
mesh=frog.data
X=np.array([frog.matrix_world@v.co for v in mesh.vertices])
P,ids=np.unique(X.round(5),axis=0,return_inverse=True)
ids=ids.flatten()
E=ids[np.array([e.vertices[:] for e in mesh.edges])]
adj=[set() for _ in P]
for a,b in E:adj[a].add(b);adj[b].add(a)
parts=np.full(len(P),-1)
for i in range(len(P)):
 if parts[i]>=0:continue
 stack=[i]
 while stack:
  u=stack.pop()
  if parts[u]!=-1:continue
  parts[u]=i
  stack.extend(adj[u])
print('MODEL',len(X),len(P),len(mesh.polygons),frog.matrix_world)
for i,n in Counter(parts).most_common(12):
 A=P[parts==i]
 print('PART',i,n,A.min(0),A.max(0))
print('EDGES',Counter(Counter(tuple(sorted(e)) for poly in mesh.polygons for e in [(ids[a],ids[b]) for a,b in poly.edge_keys]).values()))
scene=bpy.context.scene
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.light='STUDIO'
scene.display.shading.color_type='TEXTURE'
scene.display.shading.show_cavity=True
scene.display.shading.cavity_type='WORLD'
scene.display.shading.background_type='WORLD'
scene.world=bpy.data.worlds.new('Slate')
scene.world.color=(.075,.09,.11)
scene.render.resolution_x=scene.render.resolution_y=640
scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard'
bpy.ops.object.camera_add()
camera=bpy.context.object
scene.camera=camera
camera.data.type='ORTHO'
def shot(name,direction,target=(0,0,.32),width=1.15):
 camera.data.ortho_scale=width
 camera.location=Vector(target)+Vector(direction).normalized()*4
 camera.rotation_euler=(-Vector(direction)).to_track_quat('-Z','Y').to_euler()
 scene.render.filepath=str(out/(name+'.png'))
 bpy.ops.render.render(write_still=True)

import heapq,struct
from mathutils import Matrix
from math import radians
base=root/'Tools/StoneToad'
# Coordinates in Blender metres. Flex the throat separately from the face.
bones=[]
def joint(name,parent,at):
 bones.append((name,parent,np.array(at)))
joint('Back',-1,(0,.12,.30))
joint('Skull',0,(0,-.18,.346))
joint('Throat',1,(0,-.284,.281))
for side,label in [(-1,'L'),(1,'R')]:
 joint('Eye.'+label,1,(side*.109,-.313,.431))
for side,label in [(-1,'L'),(1,'R')]:
 k=len(bones)
 joint('Shoulder.'+label,0,(side*.194,-.135,.295))
 joint('Elbow.'+label,k,(side*.247,-.173,.182))
 joint('Palm.'+label,k+1,(side*.225,-.312,.072))
 joint('Haunch.'+label,0,(side*.235,.262,.323))
 joint('Knee.'+label,k+3,(side*.38,.09,.267))
 joint('Heel.'+label,k+4,(side*.357,.377,.177))
# Compute limb weights along the surface. Seeds are restricted to exposed
# anatomy so folded calves and touching toes cannot capture belly vertices.
x,y,z=P.T
a=np.abs(x)
core=(parts==0)
D=np.full((len(P),len(bones)),10.)
graph=[[(int(j),float(np.linalg.norm(P[i]-P[j]))) for j in row] for i,row in enumerate(adj)]
def seed(k,mask):
 queue=[(0,int(i)) for i in np.where(core & mask)[0]]
 for d,i in queue:D[i,k]=0
 while queue:
  d,i=heapq.heappop(queue)
  if d>D[i,k] or d>.62:continue
  for j,c in graph[i]:
   if d+c<D[j,k]:
    D[j,k]=d+c
    heapq.heappush(queue,(d+c,j))
seed(0,((y>-.075)&((a<.227)|(z>.41)))|((a<.145)&(y>-.26)&(z<.187))|((z>.43)&(y>-.145))|((a<.289)&(z>.33)&(y<.06)&(y>-.13)))
seed(1,((y<-.255)&(z>.33))|((y<-.32)&(z>.281))|((y<-.248)&(z>.237)&(a>.148)))
seed(2,(y<-.35)&(a<.139)&(z<.253)&(z>.115))
for side,k in [(-1,5),(1,11)]:
 s=(x*side>.12)
 seed(k,s&(y<-.108)&(y>-.23)&(a>.223)&(z>.18)&(z<.297))
 seed(k+1,s&(y<-.211)&(y>-.295)&(a>.169)&(z>.084)&(z<.166))
 seed(k+2,s&(y<-.336)&(z<.105))
 seed(k+3,s&(a>.31)&(z>.27)&(y>.018)&(y<.344))
 seed(k+4,s&(a>.327)&(z<.24)&(z>.158)&(y>.056)&(y<.31))
 seed(k+5,s&(a>.261)&(z<.147)&(y>.18))
ids4=np.argsort(D,axis=1)[:,:4]
W=np.exp(-((D-D.min(axis=1)[:,None])/.084)**2)
W[~core]=0
W[(~core)&(x<0),3]=1
W[(~core)&(x>0),4]=1
W/=W.sum(axis=1)[:,None]
aa,bb=np.unique(np.sort(E,axis=1),axis=0).T
deg=np.bincount(np.r_[aa,bb],minlength=len(P))[:,None]
for i in range(15):
 T=np.zeros_like(W)
 np.add.at(T,aa,W[bb]);np.add.at(T,bb,W[aa])
 W=.28*W+.72*T/np.maximum(deg,1)
W[~core]=0
W[(~core)&(x<0),3]=1
W[(~core)&(x>0),4]=1
best=np.argsort(-W,axis=1)[:,:4]
limited=np.zeros_like(W)
np.put_along_axis(limited,best,np.take_along_axis(W,best,axis=1),axis=1)
W=limited/limited.sum(axis=1)[:,None]
assert np.isfinite(W).all()
# The source rear pads hover. Correct the rest geometry continuously across
# the ankle rather than forcing the whole body into the floor.
drop=np.clip((.205-z)/.11,0,1)*np.clip((a-.17)/.108,0,1)*np.clip((y-.12)/.075,0,1)
P[:,2]=np.maximum(.002,P[:,2]-drop*(.065+.07*(y-.23)))
for i,v in enumerate(mesh.vertices):v.co=P[ids[i]]
mesh.update()
bpy.ops.object.select_all(action='DESELECT')
arm=bpy.data.armatures.new('StoneToad')
rig=bpy.data.objects.new('StoneToad',arm)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
for name,parent,at in bones:
 b=arm.edit_bones.new(name);b.head=at;b.tail=at+[0,0,.084]
 if parent>=0:b.parent=arm.edit_bones[bones[parent][0]]
bpy.ops.object.mode_set(mode='OBJECT')
frog.parent=rig
for i,(name,_,_) in enumerate(bones):
 g=frog.vertex_groups.new(name=name)
 for j in np.where(W[ids,i]>.00001)[0]:g.add([int(j)],float(W[ids[j],i]),'REPLACE')
mod=frog.modifiers.new('Skin','ARMATURE')
mod.object=rig
frog.name='Riverstone'
for im in bpy.data.images:
 if im.source=='FILE' and im.size[0]:
  print('TEXTURE',im.name,im.size[:])
  im.pack()
# Root-local Unity bind data. Blender -Y is forward, Z is up.
def unity(V):return V[:,[0,2,1]]*[1,1,-1]
mesh.calc_loop_triangles()
loops=np.array([loop.vertex_index for loop in mesh.loops])
uv=np.zeros((len(X),2))
uv[loops]=np.array([l.uv[:] for l in mesh.uv_layers.active.data])
def pose(title,angles,throat):
 for i,(name,parent,at) in enumerate(bones):
  b=rig.pose.bones[name]
  a=angles.get(name.split('.')[0],0)
  mat=Matrix.Rotation(radians(a),4,'X')
  b.matrix_basis=b.bone.matrix_local.inverted().to_3x3().to_4x4()@mat@b.bone.matrix_local.to_3x3().to_4x4()
  if name=='Throat':b.scale=(throat,throat,throat)
 bpy.context.view_layer.update()
 dep=bpy.context.evaluated_depsgraph_get()
 deformed=frog.evaluated_get(dep).data
 pos=np.zeros_like(P)
 pos[ids]=np.array([v.co for v in deformed.vertices])
 ratio=np.linalg.norm(pos[aa]-pos[bb],axis=1)/np.maximum(.002,np.linalg.norm(P[aa]-P[bb],axis=1))
 print('POSE',title,np.percentile(ratio,[1,50,95,99,100]),'floor',pos[:,2].min())
 shot(title,(1,-.57,.26),width=1.55)
pose('Ready',{},1)
pose('Croak',dict(Skull=-9,Shoulder=9,Elbow=-12),1.36)
pose('Push',dict(Skull=-8,Haunch=25,Knee=-52,Heel=32,Shoulder=-16,Elbow=-14),1)
pose('Reach',dict(Haunch=13,Knee=-29,Heel=14,Shoulder=-29,Elbow=-7),1)
# Add a separate lower jaw while retaining the existing skull and throat.
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
jaw=arm.edit_bones.new('Jaw')
jaw.head=(0,-.229,.303);jaw.tail=(0,-.38,.303)
jaw.parent=arm.edit_bones['Skull']
bpy.ops.object.mode_set(mode='OBJECT')
joint('Jaw',1,(0,-.229,.303))
V=list(P[ids]);U=list(uv);weights=list(np.pad(W[ids],((0,0),(0,1))))
def seam(v):
 return v[2]-np.interp(abs(v[0]),[0,.06,.11,.15,.18,.205,.23],[.361,.358,.354,.344,.333,.316,.295])
def ramp(t):
 t=min(1,max(0,t))
 return t*t*(3-2*t)
def paint(v,w,lower):
 x,y,z=v
 strength=ramp((.218-abs(x))/.055)*ramp((-y-.211)/.107)*ramp((z-.10)/.176)
 if not lower:strength*=ramp(1-(seam(v)/.059))
 w=w*(1-strength)
 w[17 if lower else 1]+=strength
 return w
d=np.array([seam(v) for v in V])
for i,v in enumerate(V):
 if v[1]<-.269 and abs(v[0])<.218:weights[i]=paint(v,weights[i],d[i]<0)
# Follow one continuous path in the recessed lip fold. A height-plane
# cut crosses both sides of the curled lip and creates overlapping sheets.
tri=np.array([t.vertices[:] for t in mesh.loop_triangles])
from collections import defaultdict
links=defaultdict(list)
for i,face in enumerate(ids[tri]):
 for j in face:links[j].append(i)
start,end=[np.argmin(np.linalg.norm(P-[side*.211,-.301,.314],axis=1)) for side in [-1,1]]
cost=np.full(len(P),np.inf);cost[start]=0
prev={};queue=[(0,start)]
while queue:
 dist,i=heapq.heappop(queue)
 if i==end:break
 if cost[i]<dist:continue
 for j,length in graph[i]:
  v=P[j]
  # Prefer the dark groove under the top lip to the projecting rim.
  recessed=-v[1]-(.395-2.05*v[0]**2)
  penalty=(seam(v)/.012)**2+(recessed/.022)**2
  cand=dist+length*(1+penalty)
  if cand<cost[j]:
   cost[j]=cand;prev[j]=i
   heapq.heappush(queue,(cand,j))
path=[end]
while path[-1]!=start:path.append(prev[path[-1]])
path.reverse()
outer=tri.copy();inside=[]
def add(v,u,w):
 V.append(v);U.append(u);weights.append(w)
 return len(V)-1
curve=P[path].copy()
# Relax the interior, preserving both commissures and hide UV seams.
for _ in range(4):curve[1:-1]=.5*curve[1:-1]+.25*(curve[:-2]+curve[2:])
sources=[set(),set()]
for i,p in enumerate(path):
 v=curve[i]
 fade=ramp(min(i,len(path)-1-i)/6)
 top=np.zeros(len(bones));top[1]=1
 bottom=top.copy();bottom[1]=1-fade;bottom[17]=fade
 # Walk the one-ring from the downward facing side of the directed cut.
 low=set()
 if 0<i<len(path)-1:
  edge=path[i-1]
  while edge!=path[i+1]:
   found=False
   for f in links[p]:
    face=ids[tri[f]]
    k=list(face).index(p)
    if face[(k+1)%3]==edge and f not in low:
     low.add(f);edge=face[(k+2)%3];found=True;break
   if not found:raise RuntimeError(('Nonmanifold lip',i,p))
 copies={}
 for f in links[p]:
  if 0<i<len(path)-1:sources[int(f in low)].update(ids[tri[f]])
  k=list(ids[tri[f]]).index(p);idx=tri[f,k]
  V[idx]=v;weights[idx]=top
  if f in low:
   if idx not in copies:copies[idx]=add(v,U[idx],bottom)
   outer[f,k]=copies[idx]
 # A single ruled palate with gently ridged walls and shared normals.
 row=[]
 for j in range(19):
  s=j/18
  arch=np.sin(np.pi*s)
  inner=np.array([.72*v[0],-.294+.68*v[0]**2,.34-.60*v[0]**2])
  q=v+(inner-v)*arch**.86*fade
  q[2]-=.004*np.sin(4*np.pi*s)*fade
  k=add(q,np.array([i/(len(path)-1),s]),top*(1-s)+bottom*s)
  row.append(k)
  if i and j and i<len(path)-1:inside.append((previous[j-1],k,row[j-1]))
  if i>1 and j:inside.append((previous[j-1],previous[j],k))
 previous=row
# The hide folds back into itself. Classify each side along the surface,
# not by height, until clear of the curl.
cut=set(path)
for side in range(2):
 queue=[(0,int(i)) for i in sources[side]-cut]
 dist={i:0 for _,i in queue}
 heapq.heapify(queue)
 while queue:
  d0,i=heapq.heappop(queue)
  if d0>dist[i] or d0>.145:continue
  for j,length in graph[i]:
   if j in cut or d0+length>=dist.get(j,1):continue
   dist[j]=d0+length;heapq.heappush(queue,(d0+length,j))
 sources[side]=dist
for idx,p in enumerate(ids):
 if p in cut:continue
 distances=[m.get(p,1) for m in sources]
 side=int(distances[1]<distances[0])
 v=P[p]
 strength=ramp((.14-min(distances))/.052)*ramp((.215-abs(v[0]))/.045)
 if strength>0:
  w=weights[idx]*(1-strength)
  w[17 if side else 1]+=strength
  weights[idx]=w
print('LIP',len(path),curve[::6])
outer=outer.tolist()
# Replace both original low-resolution eye shells. Keep the hide UVs,
# open the brow slightly and seat each globe behind the lower lid.
outer=[f for f in outer if f[0]>=len(ids) or core[ids[f[0]]]]
for idx,p in enumerate(ids):
 if not core[p]:continue
 x,y,z=V[idx]
 if y>-.26 or z<.39:continue
 field=np.exp(-((abs(x)-.11)/.057)**4)*ramp((-y-.26)/.045)
 edge=.426+.12*(abs(x)-.106)
 lift=.019*np.exp(-((z-.447)/.042)**2) if z>edge else -.005*ramp((z-.39)/.028)
 V[idx]=V[idx]+np.array([0,0,lift*field])
eyes=[]
for eye in [3,4]:
 w=np.zeros(len(bones));w[eye]=1
 center=bones[eye][2]
 for i in range(25):
  theta=np.pi*i/24
  row=[]
  for j in range(40 if i not in (0,24) else 1):
   angle=2*np.pi*j/40
   dx,dz=np.sin(theta)*np.array([np.cos(angle),np.sin(angle)])
   forward=np.cos(theta)
   # Polar mapping avoids a seam through the iris.
   uv=np.array([dx,dz])*.49+.5
   if forward<0:uv=np.array([np.cos(angle),np.sin(angle)])*.49+.5
   v=center+.037*np.array([dx,-forward,dz])
   row.append(add(v,uv,w))
  if i:
   for j in range(40):
    a,b=previous[j%len(previous)],previous[(j+1)%len(previous)]
    c,d=row[j%len(row)],row[(j+1)%len(row)]
    if c!=d:eyes.append([a,c,d])
    if a!=b:eyes.append([a,d,b])
  previous=row
# Compact unused vertices of the replaced shells.
keep=np.unique(np.array(outer+inside+eyes))
remap=np.full(len(V),-1);remap[keep]=np.arange(len(keep))
outer,inside,eyes=[remap[f].tolist() for f in (outer,inside,eyes)]
V=np.array(V)[keep];U=np.array(U)[keep];weights=np.array(weights)[keep]
# Golden amphibian iris with a horizontal pupil and broken radial fibres.
size=512
yy,xx=np.mgrid[-1:1:complex(size),-1:1:complex(size)]
r=np.hypot(xx,yy);a=np.arctan2(yy,xx)
noise=np.random.default_rng(409).normal(size=r.shape)
fibres=.11*np.sin(a*83+np.sin(a*24)+r*6)+.09*np.sin(a*157-r*12)+noise*.08
value=np.clip(.89+fibres+.14*np.sin(19*a+2*r)-.31*yy,.18,1.28)
pupil=np.hypot(xx/.424,yy/.139)
value+=.36*np.exp(-((pupil-1.19)/.14)**2)
rgb=value[:,:,None]*np.array([1,.64,.17])
rgb[r>.632+.012*np.sin(26*a)]=[.17,.085,.029]
rgb[r>.70]=[.085,.055,.032]
rgb[pupil<1]=[.018,.013,.012]
rgb+=np.exp(-((xx+.20)**2+(yy-.115)**2)/.004)[:,:,None]*1.65
rgb+=np.exp(-((xx+.063)**2+(yy-.156)**2)/.00055)[:,:,None]*1.05
im=bpy.data.images.new('River amber',width=size,height=size)
im.pixels.foreach_set(np.dstack([np.clip(rgb,0,1),np.ones_like(r)]).astype('f').ravel())
im.filepath_raw=str(root/'Assets/Art/Characters/StoneToad/Amber.png')
im.file_format='PNG';im.save();im.pack()
iris=bpy.data.materials.new('River amber');iris.use_nodes=True
tex=iris.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im
iris.node_tree.links.new(tex.outputs[0],iris.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])

new=bpy.data.meshes.new('Split lips and recessed palate')
new.from_pydata(V.tolist(),[],outer+inside+eyes)
new.materials.append(mesh.materials[0])
flesh=bpy.data.materials.new('Palate');flesh.diffuse_color=(.23,.028,.04,1)
new.materials.append(flesh)
new.materials.append(iris)
layer=new.uv_layers.new()
for l in new.loops:layer.data[l.index].uv=U[l.vertex_index]
for poly in new.polygons:
 poly.use_smooth=True
 poly.material_index=int(poly.index>=len(outer))+int(poly.index>=len(outer)+len(inside))
frog.data=new
bpy.data.meshes.remove(mesh)
frog.vertex_groups.clear()
best=np.argsort(-weights,axis=1)[:,:4]
values=np.take_along_axis(weights,best,axis=1)
values/=values.sum(axis=1)[:,None]
for i,(name,_,_) in enumerate(bones):
 g=frog.vertex_groups.new(name=name)
 for j,k in zip(*np.where(best==i)):
  if values[j,k]>0:g.add([int(j)],float(values[j,k]),'REPLACE')
new.update()
norm=np.array([v.normal[:] for v in new.vertices])
with open(base/'Skin.bytes','wb') as f:
 f.write(struct.pack('<iii',len(bones),len(V),3*len(outer)))
 for name,parent,at in bones:
  f.write(struct.pack('<B',len(name))+name.encode()+struct.pack('<i3f',parent,at[0],at[2],-at[1]))
 np.c_[unity(V),unity(norm),U,best,values].astype('<f4').tofile(f)
 np.array(outer,'<i4').tofile(f)
 f.write(struct.pack('<i',3*len(inside)))
 np.array(inside,'<i4').tofile(f)
 f.write(struct.pack('<i',3*len(eyes)))
 np.array(eyes,'<i4').tofile(f)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(base/'StoneToad.blend'))
shot('Amber',(0,-1,.08),(0,-.31,.426),.49)
for name,degrees in [('Skull',-18),('Jaw',39)]:
 b=rig.pose.bones[name]
 basis=b.bone.matrix_local.to_3x3().to_4x4()
 b.matrix_basis=basis.inverted()@Matrix.Rotation(radians(degrees),4,'X')@basis
shot('Direct',(0,-1,0),(0,-.3,.365),.62)
shot('Gape',(.46,-1,.17),(0,-.3,.35),.76)


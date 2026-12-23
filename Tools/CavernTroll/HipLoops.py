"""Run Blender in background from the project root. HipReference.zip contains
the pre-cut mesh and the skinned positions and bone transforms of 12 Unity poses."""
from zipfile import ZipFile
import bpy, bmesh, re, struct
import numpy as np
from pathlib import Path

root = Path.cwd()
out = root/'Tools/CavernTroll'
reference = ZipFile(out/'HipReference.zip')
samples = sorted(name for name in reference.namelist() if name.endswith('.bin'))
src = reference.read('StonehideBeforeHip.asset').decode('utf-8')
n = 30696
data = bytes.fromhex(re.search(r'_typelessdata: (\w+)',src)[1])
xyz = np.frombuffer(data,'<f4',n*10).reshape(n,10)[:,:3].copy()
uv = np.frombuffer(data,'<f4',n*2,n*40).reshape(n,2)
skin = np.frombuffer(data, [('w','<4f'),('j','<4i')],n,n*48)
tri = np.frombuffer(bytes.fromhex(re.search(r'm_IndexBuffer: (\w+)',src)[1]),'<u2',149010).reshape(-1,3)
bind = np.array([float(a) for a in re.findall(r'e\d\d: ([^\n]+)',src.split('m_BindPose:')[1])][:26*16]).reshape(26,4,4)
weights = np.zeros((n,26))
np.add.at(weights,(np.arange(n)[:,None],skin['j']),skin['w'])
assert np.max(abs(weights.sum(1)-1))<.0001
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new('Stonehide')
me.from_pydata(xyz.tolist(),[],tri.tolist())
bm = bmesh.new()
bm.from_mesh(me)
bm.verts.index_update()
# Contours tilt up across the outer thigh, sweeping down at the groin.
# Keep every detail vertex and split the original polygons in their own planes.
birth = []
def level(v):
    x,y,z = v.co
    return y - .16*abs(x) + .08*z
for plane in [.633,.685,.737,.789,.841,.893,.945,.997]:
    band = [v for v in bm.verts if .54<v.co.y<1.17]
    f = {v:level(v)-plane for v in band}
    for v in band:
        if abs(f[v])<.004: f[v]=0.
    edges = [e for e in bm.edges if e.verts[0] in f and e.verts[1] in f and f[e.verts[0]]*f[e.verts[1]]<0]
    touched=set()
    for e in edges:
        a,b=e.verts
        t=f[a]/(f[a]-f[b])
        touched.update(e.link_faces)
        _,v=bmesh.utils.edge_split(e,a,t)
        v.index=n+len(birth)
        birth.append((a.index,b.index,t))
        f[v]=0.
    for face in touched:
        cut=[v for v in face.verts if f.get(v)==0]
        if len(cut)==2 and not bm.edges.get(cut):
            bmesh.utils.face_split(face,*cut)
# Preserve vertex order even when BMesh reorders its internal tables.
P=list(xyz)
W=list(weights)
U=list(uv)
for a,b,t in birth:
    for seq in (P,W,U): seq.append((1-t)*seq[a]+t*seq[b])
P=np.array(P)
W=np.array(W)
U=np.array(U)
print('cuts',len(birth),len(bm.faces),len(bm.verts))
assert max(np.linalg.norm(np.array(v.co)-P[v.index]) for v in bm.verts)<.00001
# Split remaining quads along the better diagonal for runtime.
editfaces=[[v.index for v in face.verts] for face in bm.faces]
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts)>3],quad_method='BEAUTY')
assert max(np.linalg.norm(np.array(v.co)-P[v.index]) for v in bm.verts)<.00001
T=np.array([[v.index for v in f.verts] for f in bm.faces],dtype=np.int32)
def area(v,t):
    a,b,c=v[t].transpose(1,0,2)
    return np.linalg.norm(np.cross(b-a,c-a),axis=1)*.5
print('areas',area(P,tri).sum(),area(P,T).sum(),'triangles',len(T))
assert abs(area(P,tri).sum()-area(P,T).sum())<.00002
bm.free()
poses=[]
for file in samples:
    raw=np.frombuffer(reference.read(file),'<f4')
    if len(raw)!=n*3+26*16: continue
    M=raw[n*3:].reshape(26,4,4).transpose(0,2,1)@bind
    poses.append(M[:,:3])
    predicted=np.einsum('vb,bij,vj->vi',weights,M[:,:3],np.c_[xyz,np.ones(n)],optimize=True)
    assert np.max(abs(predicted-raw[:n*3].reshape(n,3))[xyz[:,1]<1.13])<.0001
# Optimize a common skin solution across poses. Weld UV copies for the
# solve only. Limit changes to a three-bone hip blend per leg.
A = np.array(poses)
assert len(A)==12
ids,inv=np.unique(np.round(P,5),axis=0,return_index=True,return_inverse=True)[1:]
inv=inv.ravel()
edges=np.unique(np.sort(inv[T[:,[0,1,2,0]]].reshape(-1,4)[:,[0,1,1,2,2,3]].reshape(-1,2),axis=1),axis=0)
X=P[ids]
mask=(X[:,1]>.704)&(X[:,1]<1.04)&(abs(X[:,0])>.069)
edges=edges[mask[edges].any(axis=1)]
ix,ij=np.unique(edges,return_inverse=True)
a,b=ij.reshape(-1,2).T
x=X[ix]
joint=np.where((x[:,0]<0)[:,None],[0,14,24],[0,17,25])
w=W[ids[ix,None],joint]
valid=mask[ix] & (w.sum(axis=1)>.99999)
R=np.einsum('pvbij,vj->pvbi',A[:,joint],np.c_[x,np.ones(len(x))])
fixed=np.einsum('vb,pbij,vj->pvi',W[ids[ix]],A,np.c_[x,np.ones(len(x))],optimize=True)
D=R-fixed[:,:,None,:]
rest=np.linalg.norm(x[a]-x[b],axis=1)
base=w.copy()
print('Active',valid.sum(),len(a))
# Minimize changes in edge lengths. Very small edges are kept together
# by the neighboring weight penalty rather than amplified by division.
def solve(w):
    y=fixed+np.einsum('pvbi,vb->pvi',D,w-base)
    delta=y[:,a]-y[:,b]
    L=np.linalg.norm(delta,axis=2)
    err=(L-rest)/np.maximum(rest,.021)
    grad=delta*(err/np.maximum(rest,.021)/np.maximum(L,.00001))[:,:,None]
    g=np.zeros_like(y)
    for i in range(len(A)):
        for j in range(3):
            g[i,:,j]=np.bincount(a,grad[i,:,j],len(x))-np.bincount(b,grad[i,:,j],len(x))
    dw=w[a]-w[b]
    reg=np.zeros_like(w)
    np.add.at(reg,a,dw)
    np.add.at(reg,b,-dw)
    gw=np.einsum('pvi,pvbi->vb',g,D)/len(A)+1.3*reg+1.8*(w-base)
    gw-=gw.mean(axis=1,keepdims=True)
    gw[~valid]=0
    return gw, [round(q,5) for q in (np.sqrt((err**2).mean()),np.percentile(abs(err),95),np.percentile(abs(err),99))]
moment=variance=0
for i in range(121):
    g,stats=solve(w)
    if i in (0,60,120): print('strain RMS/p95/p99',stats)
    if i==120:break
    moment=.9*moment+.1*g
    variance=.98*variance+.02*g*g
    step=w-(.018*(1-i/120)+.0003)*moment/(np.sqrt(variance)+1e-7)
    s=np.sort(step,axis=1)[:,::-1]
    theta=np.max((s.cumsum(axis=1)-1)/[1,2,3],axis=1)
    w[valid]=np.maximum(0,step-theta[:,None])[valid]
print('max weight shift',abs(w-base).max())
# Restore seams with identical skin weights on either side.
mapping=np.full(len(ids),-1)
mapping[ix[valid]]=np.where(valid)[0]
k=mapping[inv]
active=np.flatnonzero(k>=0)
W[active]=0
W[active[:,None],joint[k[active]]]=w[k[active]]
assert np.max((W>1e-6).sum(axis=1))<=4
# Keep Unity's vertex streams and blendshapes intact. Only write instructions
# for new vertices plus the local weight changes and replacement body indices.
with (out/'HipLoops.bytes').open('wb') as f:
    f.write(struct.pack('<iii',len(birth),len(active),T.size))
    for record in birth: f.write(struct.pack('<iif',*record))
    for i in active: f.write(struct.pack('<i3i3f',i,*joint[k[i]],*w[k[i]]))
    T.astype('<u2').tofile(f)
# Editable Blender inspection model, Y up -> Z up. Include all submeshes.
all_tri=np.frombuffer(bytes.fromhex(re.search(r'm_IndexBuffer: (\w+)',src)[1]),'<u2').reshape(-1,3)
extra=all_tri[len(tri):]
me.clear_geometry()
def convert(p): return p[:,[0,2,1]]
me.from_pydata(convert(P).tolist(),[],[f[::-1] for f in editfaces]+extra[:,::-1].tolist())
assert not me.validate(verbose=True)
obj=bpy.data.objects.new('Stonehide | hip loops',me)
bpy.context.collection.objects.link(obj)
bpy.context.view_layer.objects.active=obj
obj.select_set(True)
layer=me.uv_layers.new()
for l in me.loops: layer.data[l.index].uv=U[l.vertex_index]
mat=bpy.data.materials.new('Stonehide')
mat.use_nodes=True
nodes=mat.node_tree.nodes
tex=nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(str(root/'Assets/Art/Characters/CavernTroll/cavern_troll_basecolor.jpg'))
tex.image.pack()
mat.node_tree.links.new(tex.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
me.materials.append(mat)
for j in range(26):
    group=obj.vertex_groups.new(name={0:'Pelvis',14:'Thigh.L',17:'Thigh.R',24:'Hip.L',25:'Hip.R'}.get(j,'Joint.%02d'%j))
    for i in np.flatnonzero(W[:,j]>0):group.add([int(i)],float(W[i,j]),'REPLACE')
obj.shape_key_add(name='Rest')
for pose,m in zip(samples,A):
    posed=np.einsum('vb,bij,vj->vi',W,m,np.c_[P,np.ones(len(P))],optimize=True)
    shape=obj.shape_key_add(name=Path(pose).stem[3:])
    shape.data.foreach_set('co',convert(posed).astype('f').ravel())
bpy.ops.wm.save_as_mainfile(filepath=str(out/'HipLoops.blend'),compress=True)


"""Run from the project root after ReadGarments.py. Blender 5.1."""
import bpy,numpy as np,math
from pathlib import Path
root=Path('ArtSource/DungeonCloth')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.fps=60
N=12
period=36
scene.frame_end=period*6
def panel(name,index,width,length,travel,twist,stiffness):
    # Pin the top row to an oscillating belt or upper arm. The local Y
    # direction points out from the body. Offset sheets to avoid contact.
    verts=[];faces=[]
    for j in range(N+1):
        for i in range(N+1):
            verts.append(((i/N-.5)*width,.13*length*j/N,1-length*j/N))
            if i and j:
                k=len(verts)-1
                faces.append((k-N-2,k-N-1,k,k-1))
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
    obj=bpy.data.objects.new(name,m);scene.collection.objects.link(obj)
    group=obj.vertex_groups.new(name='Seam')
    for j,w in enumerate([1,.89,.62,.34,.18,.11,.07,.05,.04,.03,.02,.015,.01]):
        group.add(list(range(j*(N+1),(j+1)*(N+1))),w,'REPLACE')
    for frame in range(1,scene.frame_end+1):
        a=2*math.pi*(frame-1)/period
        obj.location=(index*2+.018*math.sin(a),travel*math.sin(a+.35),.017*math.cos(2*a))
        obj.rotation_euler.z=twist*math.cos(a)
        for prop in ['location','rotation_euler']:obj.keyframe_insert(prop,frame=frame)
    mod=obj.modifiers.new('Hem physics','CLOTH')
    c=mod.settings;c.quality=8;c.mass=.18;c.vertex_group_mass='Seam'
    c.tension_stiffness=34;c.compression_stiffness=29;c.shear_stiffness=16
    c.air_damping=4;c.bending_stiffness=stiffness
    mod.point_cache.frame_end=scene.frame_end
    return obj,np.array(verts)
panels=[panel('Goblin hide',0,.43,.31,.045,.17,1.1)]
tracks=[[] for _ in panels]
for frame in range(1,scene.frame_end+1):
    scene.frame_set(frame)
    if frame<=period*3 or (frame-1)%3:continue
    dg=bpy.context.evaluated_depsgraph_get()
    for track,(obj,rest) in zip(tracks,panels):
        v=np.array([tuple(pt.co) for pt in obj.evaluated_get(dg).data.vertices])
        track.append((v-rest).reshape(N+1,N+1,3))
def cycle(track):
    a=np.mean(np.reshape(track,(3,12,N+1,N+1,3)),0)
    a-=a.mean(0)
    return (np.roll(a,1,0)+2*a+np.roll(a,-1,0))*.25
hide=cycle(tracks[0])
def smooth(t):
    t=np.clip(t,0,1);return t*t*(3-2*t)
def sample(grid,u,v):
    x=np.clip(u*N,0,N-.001);y=np.clip(v*N,0,N-.001)
    i=x.astype(int);j=y.astype(int)
    return sum(grid[:,j+b,i+a]*((1-abs(x-i-a))*(1-abs(y-j-b)))[:,None] for a in (0,1) for b in (0,1))
for typ in ('Goblin',):
    d=np.load('Logs/'+typ+'.npz');p=d['p'];x,y,z=p.T
    r,g,b=d['rgb'].astype(float).T
    side=np.sign(x);back=np.sign(y)
    # Belt cords are their own island. Keep the belt, boots and green skin fixed.
    u=(.45-z)/.226
    edge=np.sqrt((x/.217)**2+(y/.15)**2)
    mask=smooth(u*1.45)*smooth((z-.175)/.04)*smooth((edge-.73)/.22)*smooth((r-g-3)/7)
    mask*=np.maximum(smooth((abs(y)-.099)/.027),smooth((abs(x)-.191)/.025)*smooth((z-.275)/.035))
    mask*=d['labels']==d['largest'][0]
    delta=sample(hide,.5+x/.44,u)*mask[:,None]
    delta[:,:,1]*=back
    delta*=.58/1.38
    limit=.025
    # Weld UV duplicates and soften the edge of each mask.
    _,inv=np.unique(p.round(5),axis=0,return_inverse=True)
    inv=inv.ravel();count=np.bincount(inv)
    for f in delta:
        for k in range(3):f[:,k]=(np.bincount(inv,weights=f[:,k])/count)[inv]
    # Smooth only within fabric. Keep protected vertices at zero.
    fixed=np.max(np.linalg.norm(delta,axis=2),axis=0)<.0001
    pairs=d['idx'].astype(int);src=inv[pairs.ravel()];dst=inv[np.roll(pairs,1,1).ravel()]
    degree=np.maximum(1,np.bincount(src,minlength=len(count)))
    for _ in range(3):
        for f in delta:
            for k in range(3):f[:,k]=.5*f[:,k]+.5*(np.bincount(src,weights=f[:,k][pairs[:,[1,2,0]].ravel()],minlength=len(count))/degree)[inv]
        delta[:,fixed]=0
    delta*=np.minimum(1,limit/np.maximum(1e-6,np.linalg.norm(delta,axis=2).max(0)))[:,None]
    ids=np.where(np.linalg.norm(delta,axis=2).max(0)>.00035)[0]
    if typ=='Goblin':delta=delta[:,:,[1,0,2]]
    print('RESULT',typ,len(ids),np.percentile(np.linalg.norm(delta[:,ids],axis=2),[50,95,100]))
    assert len(ids)>100 and np.isfinite(delta).all()
    with open(root/(typ+'.bin'),'wb') as f:
        f.write(np.array([len(p),len(ids),12],'<i4').tobytes())
        f.write(ids.astype('<i4').tobytes())
        f.write((delta[:,ids]*d['height']).astype('<f4').tobytes())


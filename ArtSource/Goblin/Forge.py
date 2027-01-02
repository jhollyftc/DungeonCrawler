"""Run from the Unity root with Blender in background mode. Units are metres in Goblin_New's rest pose."""
import bpy, bmesh, math, numpy as np
from math import sin,cos,pi
from mathutils import Vector
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
out=Path.cwd()/'Assets/Art/Characters/Goblin'
# Single painted atlas: forged steel, warm trim, leather, rivet heads.
rng=np.random.default_rng(719)
n=512
y,x=np.mgrid[0:n,0:n]/n
def field(k):
    f=rng.standard_normal((k,k))
    i,j=(x*k).astype(int),(y*k).astype(int)
    u,v=x*k-i,y*k-j
    return (1-v)*((1-u)*f[i,j]+u*f[(i+1)%k,j])+v*((1-u)*f[i,(j+1)%k]+u*f[(i+1)%k,(j+1)%k])
hammer=np.ones_like(x)*10
second=hammer.copy()
# Warped hammer strikes with a dark hollow and thin, worn lips.
u,v=[axis*34+.17*field(24)+.07*field(94) for axis in (x,y)]
facet=np.zeros_like(x)
for i in range(-1,2):
 for j in range(-1,2):
    a,b=np.floor(u)+i,np.floor(v)+j
    dx=a+.5+.42*np.sin(77*a+33*b)-u
    dy=b+.5+.42*np.cos(11*a-23*b)-v
    d=np.hypot(dx,dy)
    facet=np.where(d<hammer,8*np.sin(53*a-89*b)+12*(dx-dy),facet)
    second=np.minimum(second,np.maximum(hammer,d))
    hammer=np.minimum(hammer,d)
gap=second-hammer
edge=np.exp(-21*gap)*(49+field(32)*14)-np.exp(-6*gap)*10
# Left half holds protected surfaces, right half the exposed peened bevels.
atlas=np.ones((1024,2048,4),dtype='f')
normals=atlas.copy()
mask=atlas.copy()
for k,tone in enumerate([[57,57,59],[79,70,59],[57,39,28],[101,95,84]]):
    leather=k==2
    oxide=field(8)
    grain=field(400)
    patina=field(13)*8+field(48)*5+grain*4
    # Short directional scuffs interrupted by islands of intact finish.
    scuff=np.zeros_like(x)
    for slope in (.34,-.72,1.6):
        line=(x+slope*y)*43+.085*field(27)
        scuff+=np.exp(-260*(line-np.round(line))**2)*np.clip(field(14)-.55,0,1)
    raw=patina+((field(180)*4+scuff*12) if leather else
                 (edge*.43+facet*.47-hammer*5+scuff*37))
    stain=np.clip(oxide-.34,0,1)
    rgb=np.array(tone)+raw[:,:,None]+stain[:,:,None]*np.array([8,-4,-13])
    relief=grain*.028+field(65)*.12+(.05*field(140) if leather else -.95*hammer-.19*scuff)
    dy,dx=np.gradient(relief)
    vec=np.stack((-dx,-dy,np.ones_like(dx)),axis=2)
    vec=.5+.5*vec/np.linalg.norm(vec,axis=2,keepdims=True)
    for exposed in (0,1):
        i=k//2*n
        j=k%2*n+1024*exposed
        region=np.s_[i:i+n,j:j+n,:3]
        wear=exposed*np.clip(.68+.26*field(25)+.15*grain,0,1)
        color=rgb+wear[:,:,None]*([24,18,12] if leather else [66,64,60])
        atlas[region]=np.clip(color/255,0,1)
        normals[region]=vec
        rough=(.82 if leather else .42)+patina*.005+stain*.19-wear*.23
        metal=np.zeros_like(x) if leather else .65+.23*wear-.38*stain
        mask[region]=np.clip(np.stack((np.zeros_like(x),rough,metal),axis=2),0,1)
def save(name,pixels):
    image=bpy.data.images.new(name,2048,1024)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw=str(out/(name+'.png'))
    image.file_format='PNG'
    image.save()
    return image
save('GoblinIronNormal',normals)
save('GoblinIronMask',mask)
image=save('GoblinIron',atlas)
mat=bpy.data.materials.new('Riveted iron')
mat.use_nodes=True
tex=mat.node_tree.nodes.new('ShaderNodeTexImage')
tex.image=image
mat.node_tree.links.new(tex.outputs['Color'],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
groups={}
def finish(o,k,bev=0,thick=0):
    bpy.context.view_layer.objects.active=o
    if thick:
        m=o.modifiers.new('Gauged plate','SOLIDIFY');m.thickness=thick;m.offset=0
        bpy.ops.object.modifier_apply(modifier=m.name)
    o.data.materials.append(mat)
    if bev:
        o.data.materials.append(mat)
        m=o.modifiers.new('Peened rim','BEVEL');m.material=1;m.width=bev;m.segments=1;m.angle_limit=.56
        bpy.ops.object.modifier_apply(modifier=m.name)
    me=o.data
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    # Share lighting across the curved faces, including UV splits. Keep
    # the exposed bevel independent so it catches a narrow line of light.
    bm.normal_update()
    for face in bm.faces:
        face.smooth=True
    for e in bm.edges:
        e.smooth=(e.is_manifold and
                  e.link_faces[0].material_index==e.link_faces[1].material_index and
                  e.calc_face_angle()<math.radians(43))
    bm.to_mesh(me);bm.free()
    uv=me.uv_layers.active or me.uv_layers.new()
    for f in me.polygons:
        axes=sorted(range(3),key=lambda i:abs(f.normal[i]))[:2]
        a,b=sorted(axes)
        pts=[o.matrix_world@me.vertices[me.loops[j].vertex_index].co for j in f.loop_indices]
        center=sum(pts,Vector())/len(pts)
        for j,p in zip(f.loop_indices,pts):
            def coord(axis):
                return .13+((center[axis]*.65)% .24)+(p[axis]-center[axis])*.65
            uv.data[j].uv=(.5*(f.material_index+.5*(k%2)+coord(a)),.5*(k//2)+coord(b))
        f.material_index=0
    if bev:me.materials.pop(index=1)
    groups.setdefault(bone,[]).append(o)
def grid(rows,k=0,thick=.012,bev=.003,closed=False,extensions=()):
    w=len(rows[0]);faces=[]
    for i in range(len(rows)-1):
        for j in range(w if closed else w-1):
            a=i*w+j;b=i*w+(j+1)%w
            faces.append((a,b,b+w,a+w))
    verts=sum(rows,[])
    # Continue the shell from existing rim indices before solidifying it.
    for indices,strip in extensions:
        for row in strip:
            lower=list(range(len(verts),len(verts)+len(row)))
            verts.extend(row)
            for j in range(len(row)-1):
                faces.append((indices[j+1],indices[j],lower[j],lower[j+1]))
            indices=lower
    me=bpy.data.meshes.new('Forge')
    me.from_pydata(verts,[],faces)
    o=bpy.data.objects.new('Plate',me);bpy.context.collection.objects.link(o)
    finish(o,k,bev,thick)
def stud(p,r=.011,k=3):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=r,location=p)
    finish(bpy.context.object,k)
def ring(rows,k=0,t=.012,b=.003):
    grid([[(rx*sin(a),y-ry*cos(a),z) for a in angles] for z,rx,ry,y in rows],k,t,b,True)
angles=[i*pi/12 for i in range(24)]
bone='Head'
# Scalloped rim, high over the helix of each ear, dipping behind the skull.
def rim(a):
    return 1.288+.012*cos(a)+.092*abs(sin(a))**6-.057*max(-cos(a),0)
def skull(a,z,rx=.254,ry=.276):
    return (rx*sin(a),-.236-ry*cos(a),z)
cheeks=[]
for s in [-1,1]:
    indices=[(s*i)%24 for i in (3,4,5)]
    top=[Vector(skull(angles[i],rim(angles[i]))) for i in indices]
    rows=[top,[v-Vector((0,0,.038)) for v in top]]
    rows.extend([[Vector((s*x,y,z)) for x,y in pts] for z,pts in [
        (1.245,[(.193,-.408),(.233,-.352),(.254,-.283)]),
        (1.123,[(.17,-.389),(.223,-.33),(.24,-.275)]),
        (1.085,[(.19,-.355),(.215,-.328),(.226,-.295)])]])
    cheeks.append((indices[::s],[row[::s] for row in rows[1:]]))
    # Bronze binding runs under the brow band and around the lower edge.
    offset=Vector((s*.008,-.005,0))
    trim=[[v+offset for v in (r[0],r[0].lerp(r[1],.36))] for r in rows]
    grid(trim,1,.012,.002)
    grid([[v+offset for v in (r[2],r[2].lerp(r[1],.23))] for r in rows],1,.011,.002)
    grid([[v+offset for v in r] for r in [rows[-1],[a.lerp(b,.38) for a,b in zip(rows[-1],rows[-2])]]],1,.013,.002)
    for i in (0,2,3):
        stud(trim[i][0].lerp(trim[i][1],.5)+offset+Vector((0,0,.009 if i==0 else 0)),.011)
grid([[skull(a,rim(a)) for a in angles]]+[[skull(a,z,rx,ry) for a in angles] for z,rx,ry in
    [(1.393,.21,.221),(1.441,.153,.161),(1.473,.086,.09),(1.486,.006,.006)]],0,.015,.003,True,cheeks)
grid([[skull(a,rim(a)+h,.258,.281) for a in angles] for h in [-.013,.035]],1,.016,.004,True)
for a in angles[::2]:stud(skull(a,rim(a)+.011,.267,.289),.013)
# Central nasal and crown strap with a pointed, short end.
spine=[(-.525,1.205,.003),(-.529,1.231,.031),(-.527,1.32,.032),(-.46,1.40,.031),(-.39,1.455,.03),(-.316,1.483,.03),(-.236,1.495,.03),(-.14,1.48,.03),(-.065,1.45,.03),(-.007,1.397,.03),(.049,1.265,.03)]
grid([[(-w,y,z),(w,y,z)] for y,z,w in spine],0,.014,.003)
for i in [1,2,4,6,8]:stud((0,spine[i][0]-.006,spine[i][1]+.004),.013)
# Lamellar breast, overlap at the waist, buckled baldric
bone='Spine2'
ring([(.715,.269,.25,-.022),(.802,.295,.274,-.035),(.88,.283,.278,-.023),(.967,.243,.248,-.009),(1.008,.178,.188,-.009)])
ring([(.978,.235,.242,-.009),(1.019,.184,.195,-.009)],1)
ring([(.69,.273,.255,-.026),(.719,.277,.26,-.026)],2)
ring([(.717,.276,.259,-.022),(.753,.285,.27,-.026)],1)
for a in angles[::2]:stud((.287*sin(a),-.026-.27*cos(a),.736))
strap=[(-.243,-.173,.73),(-.16,-.268,.758),(-.063,-.319,.798),(.047,-.322,.854),(.144,-.283,.912),(.218,-.18,.988),(.212,-.042,1.035)]
grid([[(x-.015,y,z+.025),(x+.015,y,z-.025)] for x,y,z in strap],2,.018,.003)
for x,y,z in strap[1:-1]:stud((x,y-.01,z),.009)
def buckle(x,y,z,w,h):
    for a,b in [(w,h),(-w,h)]:
        grid([[(x+a+u,y,z+v) for u in [-.007,.007]] for v in [-b,b]],3,.012,.002)
        grid([[(x+v,y,z+a*h/w+u) for v in [-w,w]] for u in [-.007,.007]],3,.012,.002)
buckle(.047,-.343,.854,.04,.038)
bone='Hips'
ring([(.595,.283,.256,-.022),(.659,.289,.26,-.023),(.705,.278,.253,-.024)],2,.022)
buckle(0,-.297,.651,.066,.043)
grid([[(x,-.306,z) for x in [-.011,.074]] for z in [.644,.658]],1,.01,.002)
for a in [-.62,-.43,.43,.62]:
    stud((.306*sin(a),-.024-.268*cos(a),.653),.009,0)
for a in angles[2:-1:2]:stud((.298*sin(a),-.023-.268*cos(a),.658))
for side,s in [('Left',1),('Right',-1)]:
    bone=side+'Arm'
    def shoulder(x,ry,rz):
        return [(s*x,.005-ry*cos(t),.91+rz*sin(t)) for t in np.linspace(-.18,pi+.18,13)]
    grid([shoulder(x,r,h) for x,r,h in [(.15,.153,.111),(.214,.203,.185),(.30,.208,.181),(.39,.175,.116)]])
    # A second overlapping shoulder lame with a folded brass edge.
    grid([shoulder(.183,.207,.177),shoulder(.237,.218,.201),shoulder(.301,.221,.194)],0,.013,.003)
    grid([shoulder(.28,.228,.201),shoulder(.305,.228,.199)],1,.012,.003)
    for p in shoulder(.294,.234,.208)[2::4]:stud(p,.01)
    grid([shoulder(.351,.199,.151),shoulder(.397,.186,.121)],1)
    for p in shoulder(.376,.2,.144)[1::2]:stud(p,.012)
    bone=side+'ForeArm'
    def cuff(x,r):
        return [(s*x,.017-r*.91*cos(a),.851-(x-.442)*.25+r*.9*sin(a)) for a in angles[::2]]
    for x,r in [(.476,.119),(.606,.10)]:
        grid([cuff(x,r),cuff(x,.078)],2,.014,.003,True)
    grid([cuff(.478,.123),cuff(.556,.126),cuff(.609,.105)],0,.012,.003,True)
    for x,r in [(.479,.13),(.59,.123)]:
        grid([cuff(x,r),cuff(x+.022,r-.005)],1,.014,.003,True)
        for p in cuff(x+.011,r+.004)[::3]:stud(p,.008)
    bone=side+'Leg'
    def shin(z,rx,ry,y):
        return [(s*(.201+rx*sin(a)),y-ry*cos(a),z) for a in angles[::2]]
    grid([shin(.142,.102,.128,.031),shin(.252,.121,.134,.017),shin(.302,.128,.145,.01)],0,.012,.003,True)
    for z,rx,ry,y in [(.145,.114,.139,.03),(.265,.133,.151,.013)]:
        grid([shin(z,rx,ry,y),shin(z+.026,rx,ry,y)],2,.012,.002,True)
    # Return each side of the knee cop to the binding below the knee.
    def knee(z,w,y):
        return [(s*(.19+w*u),y+min(.062,w*.49)*u*u,z) for u in [-1,-.5,0,.5,1]]
    cap=[knee(.227,.058,-.136),knee(.309,.122,-.181),knee(.366,.105,-.184),knee(.397,.052,-.164)]
    grid(cap,0,.016,.004)
    for j in [0,-1]:
        grid([[row[j],(row[j][0],-.018,row[j][2]-.026)] for row in cap[:3]],2,.013,.002)
    grid([cap[0],knee(.259,.081,-.164)],1,.022,.003)
    grid([shin(.25,.128,.139,.014),shin(.31,.126,.159,-.006)],2,.012,.003,True)
    for u in [-1,1]:stud((s*(.19+.094*u),-.154,.338),.015)
# Preserve one rigid mesh per joint and one draw material across the set.
bpy.ops.object.select_all(action='DESELECT')
finished=[]
for name,items in groups.items():
    for ob in items:ob.select_set(True)
    bpy.context.view_layer.objects.active=items[0]
    bpy.ops.object.join()
    ob=bpy.context.object
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    ob.name=ob.data.name=name
    finished.append(ob)
    bpy.ops.object.select_all(action='DESELECT')
for ob in finished:ob.select_set(True)
print('Forged',len(finished),sum(len(o.data.polygons) for o in finished),'faces')
bpy.ops.export_scene.fbx(filepath=str(out/'GoblinIron.fbx'),use_selection=True,bake_space_transform=True,bake_anim=False)


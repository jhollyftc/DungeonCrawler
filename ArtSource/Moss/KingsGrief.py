"""The King's Grief. Launch Blender 5.1 in the project root.
-- source              regenerate the editable .blend
-- preview 54 175 401  inspect selected frames at reduced scale
-- final 1 434         build and render the shot (Cycles)
-- wax                 render the lower candle as an optional pickup
See the Moss README for audio and finishing.
"""
import bpy as b, sys, math, random
from mathutils import Vector
from math import sin,cos,pi,exp,tau
from pathlib import Path
root=Path.cwd()
out=root/'Logs'/'KingsGrief'
out.mkdir(exist_ok=True,parents=True)
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if not args or args[0] not in ('source','preview','final','wax'):
    raise SystemExit(__doc__)
preview=args[0]=='preview'
R=random.Random(701)
b.ops.wm.read_factory_settings(use_empty=True)
b.context.preferences.filepaths.save_version=0
s=b.context.scene
s.frame_start=1
s.frame_end=456
s.render.engine='CYCLES'
prefs=b.context.preferences.addons['cycles'].preferences
try:
    prefs.compute_device_type='HIP'
    prefs.refresh_devices()
    for d in prefs.devices:d.use=d.type=='HIP' and '9070' in d.name
    if any(d.use for d in prefs.devices):s.cycles.device='GPU'
except (ValueError,TypeError):
    pass
print('Cycles',s.cycles.device,[(x.name,x.use)for x in prefs.devices],flush=True)
s.render.fps=24
s.render.resolution_x=1920
s.render.resolution_y=804
s.render.resolution_percentage=46 if preview else 100
s.render.image_settings.file_format='PNG'
s.render.image_settings.color_mode='RGB'
s.render.image_settings.color_depth='8'
s.cycles.samples=5 if preview else 11
s.cycles.use_adaptive_sampling=True
s.cycles.adaptive_min_samples=4
s.cycles.adaptive_threshold=.055
s.cycles.max_bounces=3
s.cycles.glossy_bounces=2
s.cycles.diffuse_bounces=1
s.cycles.sample_clamp_indirect=4
s.render.use_persistent_data=True
s.render.image_settings.compression=4
s.cycles.use_denoising=True
s.cycles.use_animated_seed=False
s.world=b.data.worlds.new('Deep winter')
s.world.color=(.006,.014,.03)
s.view_settings.exposure=-.72
s.view_settings.look='AgX - Medium High Contrast'
def group(name):
    global collection
    collection=b.data.collections.new(name)
    s.collection.children.link(collection)
def ob(name,data,at=(0,0,0),a=None,p=None):
    o=b.data.objects.new(name,data)
    collection.objects.link(o)
    if p:o.parent=p
    o.location=at
    if a:o.data.materials.append(a)
    return o
def mesh(name,v,faces,a,at=(0,0,0),p=None,smooth=True):
    d=b.data.meshes.new(name)
    d.from_pydata(v,[],faces)
    if smooth:
        for q in d.polygons:q.use_smooth=True
    return ob(name,d,at,a,p)
def k(o,path,f,val):
    setattr(o,path,val)
    o.keyframe_insert(data_path=path,frame=f)
def lathe(name,profile,a,at=(0,0,0),p=None,n=128,shape=None):
    v=[];faces=[]
    for j,(r,z) in enumerate(profile):
        for i in range(n):
            t=tau*i/n
            u,w=shape(t,r,z,j) if shape else (r,z)
            v.append((cos(t)*u,sin(t)*u,w))
            if j:
                a0=(j-1)*n+i;b0=(j-1)*n+(i+1)%n
                faces.append((a0,b0,b0+n,a0+n))
    return mesh(name,v,faces,a,at,p)
def ring(r,z,w,a,p=None,pos=(0,0,0),name='Milled bead',count=128):
    return lathe(name,[(r+w*cos(i*tau/12),z+w*sin(i*tau/12))for i in range(13)],a,pos,p,count)
def tube(v,w,a,p=None,loop=False,name='Chasing',radii=None):
    d=b.data.curves.new(name,'CURVE')
    d.dimensions='3D'
    d.bevel_depth=w
    d.bevel_resolution=2
    d.use_fill_caps=True
    sp=d.splines.new('POLY')
    sp.points.add(len(v)-1)
    sp.use_cyclic_u=loop
    for i,pt in enumerate(v):
        sp.points[i].co=(*pt,1)
        if radii:sp.points[i].radius=max(.005,radii[i])
    return ob(name,d,p=p,a=a)
def ball(at,r,a,p=None,name='Pearl',n=20):
    o=lathe(name,[(cos((i/12-.5)*pi),sin((i/12-.5)*pi))for i in range(13)],a,at,p,n)
    o.scale=(r,r,r) if isinstance(r,(int,float)) else r
    return o
def block(at,dim,a,w=0,p=None,name='Ashlar'):
    x,y,z=(v/2 for v in dim)
    o=mesh(name,[(i*x,j*y,h*z)for h in (-1,1)for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],
            [(0,3,2,1),(4,5,6,7)]+[(i,(i+1)%4,(i+1)%4+4,i+4) for i in range(4)],a,at,p,False)
    if w:
        m=o.modifiers.new('Soft edge','BEVEL');m.width=w;m.segments=3
        o.modifiers.new('Normals','WEIGHTED_NORMAL')
    return o
def mat(name,base,m=0,rough=.5):
    a=b.data.materials.new(name);a.use_nodes=True
    P=a.node_tree.nodes.get('Principled BSDF')
    P.inputs['Base Color'].default_value=(*base,1)
    P.inputs['Metallic'].default_value=m
    P.inputs['Roughness'].default_value=rough
    return a
def emit(name,c,power):
    a=mat(name,c)
    t=a.node_tree;t.nodes.clear()
    e=t.nodes.new('ShaderNodeEmission')
    e.inputs[0].default_value=(*c,1);e.inputs[1].default_value=power
    t.links.new(e.outputs[0],t.nodes.new('ShaderNodeOutputMaterial').inputs[0])
    return a
def worn(name,colors,m,rough,bump,f=60,grain=(1,1,1),aged=None):
    a=mat(name,colors[1],m,rough)
    t=a.node_tree
    def n(ty,x,y):
        node=t.nodes.new('ShaderNode'+ty);node.location=(x,y);return node
    def link(src,slot,dst,port):t.links.new(src.outputs[slot],dst.inputs[port])
    P=t.nodes.get('Principled BSDF')
    tex=n('TexCoord',-1440,70)
    mul=n('VectorMath',-1220,70);mul.operation='MULTIPLY';mul.inputs[1].default_value=grain
    link(tex,'Object',mul,0)
    def noise(y,scale,detail):
        q=n('TexNoise',-970,y)
        q.inputs['Scale'].default_value=scale;q.inputs['Detail'].default_value=detail;q.inputs['Roughness'].default_value=.72
        link(mul,0,q,0)
        return q
    q=noise(320,f,6)
    l=noise(-180,f*14,3)
    ramp=n('ValToRGB',-705,400)
    link(q,0,ramp,0)
    v=ramp.color_ramp
    v.elements[0].position=.31;v.elements[1].position=.69
    v.elements.new(.5)
    for cell,c in zip(v.elements,colors):
        cell.color=(*c,1)
    rm=n('MapRange',-385,102)
    for i,val in enumerate([.28,.7,rough+.22,max(rough-.145,.09)],1):rm.inputs[i].default_value=val
    if aged:
        for j,cell in enumerate(v.elements):
            k(cell,'color',136,(*colors[j],1));k(cell,'color',326,(*aged[j],1))
        for j in (3,4):
            v0=rm.inputs[j].default_value
            k(rm.inputs[j],'default_value',136,v0)
            k(rm.inputs[j],'default_value',326,v0+.18)
    link(q,0,rm,0);link(rm,0,P,'Roughness')
    link(ramp,0,P,'Base Color')
    for i,(tex,dist) in enumerate([(l,bump*.15),(q,bump)]):
        b1=n('Bump',-618+i*280,-230)
        b1.inputs['Distance'].default_value=dist;b1.inputs['Strength'].default_value=.51
        link(tex,0,b1,'Height')
        if i:link(b0,0,b1,'Normal')
        b0=b1
    link(b0,0,P,'Normal')
    return a
def light(name,at,c,power,w,to=None,ratio=1):
    data=b.data.lights.new(name,'AREA' if to else 'POINT')
    data.energy=power;data.color=c
    o=ob(name,data,at)
    if to:
        data.shape='RECTANGLE';data.size=w;data.size_y=w*ratio
        o.rotation_euler=(Vector(to)-Vector(at)).to_track_quat('-Z','Y').to_euler()
    else:data.shadow_soft_size=w
    return o

bronze=[(.074,.038,.016),(.367,.193,.056),(.72,.46,.172)]
patina=[(.01,.034,.032),(.036,.105,.088),(.186,.103,.04)]
brass=worn('Bell | old brass',bronze,.88,.286,.00063,69,aged=patina)
gold=worn('Flame gilt',[(.16,.084,.028),(.61,.348,.09),(.91,.694,.34)],.91,.25,.00028,114,
          aged=[(.02,.065,.049),(.23,.126,.043),(.55,.321,.097)])
lip=worn('Polished by a thousand answers',bronze,.92,.246,.00026,86,
          aged=[(.268,.146,.056),(.705,.42,.155),(.977,.714,.329)])
recess=worn('Oxidised recesses',[(.009,.015,.018),(.038,.052,.039),(.19,.11,.045)],.8,.45,.00052,94,
            aged=[(.007,.022,.021),(.022,.087,.085),(.046,.186,.158)])
coal=mat('Soot',(.004,.002,.002))
stone=worn('Crypt limestone',[(.009,.009,.017),(.054,.049,.043),(.131,.126,.112)],0,.73,.0043,26)
table=worn('Altar | dark slate',[(.009,.008,.014),(.016,.014,.017),(.084,.073,.056)],.071,.58,.0014,42,(1.2,1.3,.9))
group('01   The speaking pipe')
# Bell faces the absent king. Its tangent runs down the crook and into the chapel floor.
axis=Vector((-.585,-.802,.23)).normalized()
ctr=Vector((.078,-.032,.172))
horn=ob('The Listener | mouth',None,ctr)
horn.rotation_mode='QUATERNION';horn.rotation_quaternion=axis.to_track_quat('Z','Y')
def bell(t):return .026+.072*t**3.65
profile=[(bell(j/90),-.157+.157*j/90) for j in range(91)]
lathe('Spun trumpet',profile,brass,p=horn,n=192)
lathe('Bore',[(r-.004,z)for r,z in profile[::-1]]+[(.0001,-.157)],brass,p=horn,n=192)
lathe('The roll at the rim',[(.091,-.006),(.099,-.004),(.101,0),(.1,.004),(.095,.005),(.089,.001),(.084,-.006)],lip,p=horn,n=192)
for r,z,w,a in [(.099,.0005,.0034,lip),(.09,.0005,.00155,lip),(.085,-.005,.001,recess),(.072,-.0157,.0014,gold),(.081,-.0116,.0012,gold),(.063,-.022,.0011,recess),(.047,-.038,.0013,brass)]:
    ring(r,z,w,a,horn)
for t0 in [.04,.07,.15,.18,.48,.52,.82,.85,.946]:
    ring(bell(t0),-.157+t0*.157,.00165,gold,horn)
# Deeply carved band inside the bell.
def radial(t,r,z):return (cos(t)*r,sin(t)*r,z)
def zi(r):return .157*(((r-.022)/.072)**(1/3.65)-1)
for i in range(40):
    t=i*tau/40
    def glyph(u):
        r=.0755+.0098*cos(u)
        return radial(t+.056*sin(u)*(.68+.32*cos(u)),r,zi(r)+.00027)
    tube([glyph(tau*j/32) for j in range(32)],.00077,gold,horn,True,'Lotus inlay')
    ball(radial(t,.077,zi(.077)+.0005),.00156,recess,horn,n=10)
    ball(radial(t+pi/40,.082,zi(.082)+.0008),.00098,gold,horn,n=10)
    for j in range(3):
        a=t+(j/3)*tau/40
        tube([radial(a,.091,.003),radial(a+.009,.094,.0053),radial(a+.021,.098,.0046)],.00039,brass,horn,name='Knurl')
for i in range(24):
    t=i*tau/24
    for side in [-1,1]:
        tube([radial(t+side*.105*sin(pi*u),bell(.22+.705*u),-.157*(.78-.705*u)) for u in [j/50 for j in range(51)]],.00121,gold,horn,name='Trumpet fluting')
    u=.708
    ball(radial(t,bell(u),-.157*(1-u)),.0021,gold,horn)
for i in range(13):
    ring(.0213,-.108-.003*i,.0011,recess,horn)
# Quarter bend. Join the tangent to the upright stem without a seam.
end=ctr-axis*.152
flat=Vector((-axis.x,-axis.y,0)).normalized()
ang=math.asin(axis.z)
radius=.078
def bent(t):return end+radius*((sin(t)-sin(ang))*flat+Vector((0,0,cos(t)-cos(ang))))
tube([bent(ang+(pi/2-ang)*i/80) for i in range(81)],.025,brass,name='Crook')
foot=bent(pi/2)
stem=ob('Socket',None,(foot.x,foot.y,0))
lathe('Flanged foot',[(.067,0),(.067,.006),(.062,.01),(.048,.012),(.043,.019),(.034,.021),(.028,.036),(.026,.048),(.025,foot.z+.01)],brass,p=stem)
for z,r,w in [(.007,.064,.0024),(.018,.043,.002),(.028,.033,.0021),(.052,.027,.003),(.061,.028,.002),(.066,.026,.001)]:
    ring(r,z,w,gold,stem)
for i in range(9):
    ball(radial(i*tau/9,.054,.011),(.004,.004,.003),gold,stem)
for j in range(1,4):
    t=ang+(pi/2-ang)*j/4
    o=ring(.025,0,.002,gold,pos=bent(t))
    o.rotation_euler=(flat*cos(t)+Vector((0,0,-sin(t)))).to_track_quat('Z','Y').to_euler()


group('02   Crown laid aside')
block((0,0,-.036),(1.6,.94,.072),table,.005)
velvet=worn('Garnet velvet',[(.016,.001,.002),(.11,.004,.008),(.265,.012,.007)],.01,.79,.0009,80,
            aged=[(.012,.002,.005),(.039,.009,.011),(.091,.032,.026)])
velvet.node_tree.nodes.get('Principled BSDF').inputs['Sheen Weight'].default_value=.21
ruby=mat('Pigeon blood',(.3,.002,.009),.32,.11)
ruby.node_tree.nodes.get('Principled BSDF').inputs['Coat Weight'].default_value=.94
pearl=mat('Seed pearls',(.5,.35,.18),.16,.24)
red=ob('A fold of velvet',None,(-.302,.072,.003))
def hem(x,y):
    return .009+.004*cos(x*76+y*18+2*sin(y*32))+.0024*sin(y*91-x*29)+.007*exp(-((x-.074-.023*sin(y*25))/.02)**2)
v=[];q=[]
for j in range(101):
    y=-.235+.48*j/100
    for i in range(101):
        x=-.21+.346*i/100+.015*cos(y*35)
        v.append((x,y,hem(x,y)))
        h=j*101+i
        if i*j:q.append((h-102,h-101,h,h-1))
cloth=mesh('The fallen mantle',v,q,velvet,p=red)
cloth.modifiers.new('Lining','SOLIDIFY').thickness=.003
for margin in (.002,.007,.0095):
    tube([(.136-margin+.015*cos(y*35),y,hem(.136-margin+.015*cos(y*35),y)+.0006)for y in [-.235+.004*j for j in range(121)]],.00094,gold,red,name='Braid')
crown=ob('The abandoned crown',None,(-.284,.031,.015))
crown.rotation_euler.z=.18
lathe('Diadem',[(.093,0),(.097,.007),(.096,.042),(.099,.049),(.093,.048),(.09,.04),(.09,.004),(.093,0)],brass,p=crown)
for z,r,w in [(.005,.097,.003),(.013,.096,.0015),(.034,.096,.0014),(.042,.097,.0024),(.048,.099,.0016)]:
    ring(r,z,w,gold,crown)
for j in range(120):
    a=j*tau/120
    ball(radial(a,.097,.0095),.00164,pearl,crown,n=8)
for j in range(12):
    a=j*tau/12
    apex=.102+.024*(j%2)
    def leaf(u,side):
        return radial(a+side*(.238*(1-u)**3+.065*sin(u*pi)**2),.098+.013*u,.047+(apex-.047)*u)
    v=[leaf(i/32,d) for i in range(33)for d in [-1,1]]
    petal=mesh('Fleuron',v,[(i,i+1,i+3,i+2)for i in range(0,64,2)],brass,p=crown)
    petal.modifiers.new('Gilded plate','SOLIDIFY').thickness=.0022
    for d in [-1,1]:
        tube([leaf(i/32,d)for i in range(33)],.0016,gold,crown)
        tube([radial(a+d*(.106+.054*cos(t)),.104,.066+.012*sin(t)+.002*cos(t)) for t in [i*pi/24 for i in range(41)]],.002,gold,crown)
        ball(radial(a+d*.111,.104,.081),.0028,gold,crown)
    ball(radial(a,.111,apex),.0041,gold,crown)
    ball(radial(a,.104,.075),(.004,.004,.009),ruby,crown)
    for t in [a,a+pi/12]:
        ball(radial(t,.096,.024),.0091,gold,crown)
        ball(radial(t,.0985,.024),.0075,ruby if t==a else recess,crown)
        for d in (-1,1):ball(radial(t+d*.064,.097,.024),.0024,gold,crown)
group('03   Vespers')
bees=worn('Ivory beeswax',[(.45,.26,.109),(.632,.418,.195),(.755,.574,.308)],0,.41,.00023,74)
honey=worn('Hardened tallow',[(.39,.228,.106),(.612,.394,.176),(.751,.51,.273)],0,.315,.00029,72)
oldwax=honey.node_tree.nodes.get('Principled BSDF')
oldwax.inputs['Emission Color'].default_value=(1,.24,.01,1)
oldwax.inputs['Emission Strength'].default_value=.038
honey.cycles.emission_sampling='NONE'
molten=mat('Molten wax',(.75,.415,.109),0,.17)
waxshader=bees.node_tree.nodes.get('Principled BSDF')
waxshader.inputs['Emission Color'].default_value=(1,.187,.014,1)
# A backlit core below the melted lip.
t=bees.node_tree
g=t.nodes.new('ShaderNodeTexCoord');g.location=(-960,-680)
sep=t.nodes.new('ShaderNodeSeparateXYZ');sep.location=(-728,-680)
t.links.new(g.outputs['Generated'],sep.inputs[0])
scale=t.nodes.new('ShaderNodeMath');scale.operation='POWER';scale.location=(-521,-680)
scale.inputs[1].default_value=8
t.links.new(sep.outputs[2],scale.inputs[0])
factor=t.nodes.new('ShaderNodeMath');factor.operation='MULTIPLY_ADD';factor.location=(-306,-680)
factor.inputs[1].default_value=.97;factor.inputs[2].default_value=.012
t.links.new(scale.outputs[0],factor.inputs[0])
t.links.new(factor.outputs[0],waxshader.inputs['Emission Strength'])
bees.cycles.emission_sampling='NONE'
wax=ob('One vigil',None,(-.107,-.043,.001))
lathe('Saucer',[(.041,.0),(.049,.002),(.049,.007),(.036,.009),(.039,.014),(.058,.02),(.066,.028),(.066,.032),(.063,.032),(.053,.024),(.029,.019),(.0001,.019)],brass,p=wax)
for r,z in [(.048,.006),(.064,.026),(.065,.031)]:
    ring(r,z,.0019,gold,wax)
# All burn cycles retain a fixed wick depth. Replacements happen between frames.
timeline=[(1,.176),(119,.172),(182,.024),(183,.159),(226,.023),(227,.186),(257,.022),(258,.131),(280,.026),(281,.183),(296,.021),(297,.149),(307,.023),(308,.179),(316,.025),(317,.103),(339,.064),(446,.061),(456,.061)]

pillar=ob('The hours',None,(0,0,.019),p=wax)
def scallop(t,r,z,j):
    return r+.00053*sin(9*t+z*42)+.00032*sin(19*t+z*134),z
lathe('Taper',[(.029,.185*i/55)for i in range(56)],bees,p=pillar,shape=scallop)
wick=ob('At the wick',None,(0,0,0),p=wax)
for f,h in timeline:
    k(pillar,'scale',f,(1,1,h/.185))
    k(wick,'location',f,(0,0,.019+h))
lathe('Melted edge',[(.029,-.009),(.0296,-.002),(.028,.004),(.024,.005),(.019,.001),(.013,-.003),(.0001,-.003)],bees,p=wick,
      shape=lambda t,r,z,j:(r+.0005*sin(9*t),z+.0017*sin(5*t+.5)+.001*sin(11*t)) )
lathe('Pool',[(.013,-.002),(.011,-.0014),(.0001,-.0014)],molten,p=wick)
tube([(0,0,-.003),(.001,.001,.005),(-.001,0,.009),(.0004,0,.011)],.00112,coal,wick)
for j in range(32):
    t=tau*j/32+R.uniform(-.04,.04)
    w=R.uniform(.0014,.0031)
    d=.016+R.random()**2*.082
    path=[radial(t+.014*sin(u*pi*1.4+t),.028+.00053*sin(t+u*3),.001-d*u) for u in [i/19 for i in range(20)]]
    o=tube(path,w,bees,wick,name='Fresh spill',radii=[(1.14+.26*cos(i/4)+.4*exp(-((i-16)/2)**2))*(.025 if i==19 else .68 if i==18 else 1) for i in range(20)])
    for f,h in timeline:k(o,'scale',f,(1,1,min(1,(h-.001)/d)))
# Match the established flower and window layout, independently of the wax simulation.
for j in range(78):
    R.uniform(0,tau) if j%2 else R.gauss(.19,.52)
    R.uniform(.002,.0055);R.uniform(.008,.045);R.randint(8,20)
for j in range(22):
    R.uniform(0,tau);R.uniform(.042,.09);R.uniform(.003,.014)
# A continuous mesh with a rounded lip. At every angle, wax first fills the
# saucer and then finds a route down the outside before spreading on the stone.
import numpy as np
def wax_ring(name,build,ma,frames):
    N=480
    a=np.linspace(0,tau,N,endpoint=False)
    def shape(t):
        rows=[]
        for radius,height in build(a,t):
            rows.append(np.stack([np.cos(a)*radius,np.sin(a)*radius,height+0*a],axis=1))
        return np.ascontiguousarray(np.concatenate(rows),dtype=np.float32)
    points=shape(0)
    faces=[]
    for i in range(len(points)-N):
        u=i+1 if (i+1)%N else i+1-N
        faces.append((i,i+N,u+N,u))
    obj=mesh(name,points,faces,ma,p=wax)
    obj.shape_key_add(name='Unlit')
    # Relative keys crossfade adjacent snapshots, never accumulating displacement.
    for i in range(1,len(frames)):
        key=obj.shape_key_add(name='Vigil '+str(frames[i]),from_mix=False)
        key.data.foreach_set('co',shape(i/(len(frames)-1)).ravel())
        k(key,'value',frames[i-1],0)
        k(key,'value',frames[i],1)
        if i<len(frames)-1:k(key,'value',frames[i+1],0)
    for curve in obj.data.shape_keys.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
        for pt in curve.keyframe_points:pt.interpolation='LINEAR'
    return obj
def smooth(x):
    u=np.clip(x,0,1)
    return u*u*(3-2*u)
def shape_wax(a,t):
    # The front of the saucer faces -Y. Each run has its own time and width.
    u=a-1.5*pi
    wave=.0034*np.sin(6*u+2)+.0016*np.cos(17*u)+.0009*np.sin(31*u)+.0006*np.cos(44*u+1)
    d=np.zeros_like(a);bulge=d.copy()
    for pos,w,start,reach in [(-1.73,.23,.5,.94),(-1.2,.26,.41,.45),(-.85,.138,.18,1.12),(-.705,.083,.37,.73),(-.55,.22,.52,.88),(-.205,.1,.08,.48),(-.056,.23,.215,.85),(.1,.12,.38,.75),(.451,.185,.31,1.2),(.639,.134,.39,.63),(.818,.2,.58,.8),(1.4,.113,.21,1.2),(1.66,.22,.45,.83),(2.47,.49,.52,1),(3.28,.22,.65,.8)]:
        width=w*(.58+.42*t)
        mask=np.exp(-((np.sin((u-pos)*.5)*2/width)**2))
        weight=smooth((t-start)*7)
        d+=mask*reach*weight
        bulge+=mask*.0032*weight
    fine=.00143*np.sin(45*u)+.00059*np.cos(81*u)+.00048*np.sin(98*u)
    d=np.minimum(1.085,d+smooth((t-.46)/.8)*(.145+.11*np.sin(u*4))+.179*np.sin(u*30)*smooth((t-.2)/.5))
    lip=smooth((t-.03)/.16)*.008+.010*t
    wet=smooth((t-.07)/.17)
    high=.026+lip+wave*(.34+.25*t)+.005*t
    start=.020+.008*smooth(t*5.7)
    ridge=.061+wet*(.0058+bulge*.6)+.0024*t
    drip=.031-.029*d
    h=np.maximum(-.001,np.minimum(.031,drip+.003*np.sin(6*u)*t))
    rr=ridge+.002*wet+bulge+wave*.33+fine*smooth((t-.23)/.29)
    return [(.024,start),(.028,.022+.038*t+wave),(.033,high+.008*t),(.04,high+.006*t+wave*.51),
            (.047,high+.002*np.cos(11*u)),(.052,high+.0012*np.sin(15*u)),
            (ridge-.006,high+.0013*np.sin(14*u)),(ridge-.003,high+.0012*np.cos(11*u)),
            (ridge,high+.0004),(ridge+.0016,high-.0018),
            (rr-.0009,high*.75+.25*h),(rr-.0008,high*.55+.45*h),
            (rr+.0002+fine*.28,high*.33+.67*h),(rr+.0022,high*.19+.81*h),
            (rr+.002,high*.08+.92*h),(rr+.00035,h),(rr-.002,h-.0008),
            (rr-.004,h+.0001),(rr-.006,h+.002),(.059,h+.003),(.053,.02),(.024,.019)]
def puddle(a,t):
    u=a-1.5*pi
    r=.03+.054*smooth((t-.045)/.48)+t*(.015+.0073*np.sin(u*7)+.0072*np.sin(u*11+2)+.012*np.sin(u*4)-.0026*np.cos(u*23))
    r+=smooth((t-.37)/.28)*.009*np.cos(u+.8)
    z=(.002+.007*t)*(.92+.23*np.sin(u*13)+.13*np.sin(u*32))
    return [(.01,.001),(r*.33,.005*t),(r*.57,.006*t),(r*.69,z*.85),(r-.009,z*.61),
            (r-.003,z*.55),(r-.001,z*.45),(r,z*.22),(r,.0001),(r-.001,-.001)]
# Keep the first cup clean, then raise the spill into view inside its bowl.
drips=wax_ring('Hardened mantle',shape_wax,honey,list(range(118,329,6)))
for f,scale in [(116,.4),(130,.909),(146,1)]:
    k(drips,'scale',f,(scale,scale,scale))
pool=wax_ring('Pooled wax',puddle,honey,list(range(140,331,10)))
def topping(a,t):
    w=.5+.3*np.sin(7*a)+.17*np.cos(a*16)+.093*np.sin(25*a)+.039*np.cos(54*a)
    r=.022+(.013+.03*w)*t
    top=.019+.037*t
    z=top-.002-t*.008*w+.0013*np.cos(9*a)+.001*np.sin(21*a)
    return [(.019,top),(.026,top+.01*t),(.031,top+.005*t),(.031+.39*(r-.031),z+.003),
            (r-.005,z+.002),(r-.002,z+.001),(r,z-.0005),(r+.0001,z-.002),(r-.002,z-.004),(r-.004,z-.007),(.023,.017)]
fresh=mat('Yellow wax',(.803,.55,.284),0,.343)
fresh.node_tree.nodes.get('Principled BSDF').inputs['Emission Color'].default_value=(1,.205,.023,1)
fresh.node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].default_value=.138
fresh.cycles.emission_sampling='NONE'
wax_ring('Last spill',topping,fresh,list(range(188,339,10)))
RANDOM_WAX=random.Random(12)
for i in range(27):
    a=RANDOM_WAX.uniform(-pi,0)
    r=RANDOM_WAX.uniform(.072,.116)
    size=.0012+.0068*RANDOM_WAX.random()**2
    at=radial(a,r,.0003)
    o=ball(at,(size,size*.85,size*.27),honey,wax,'Beads of tallow')
    scale=o.scale.copy()
    f=int(144+2900*(r-.072)+RANDOM_WAX.uniform(0,34))
    k(o,'scale',f,(.00001,)*3)
    k(o,'scale',f+8,scale)
group('03b   Forget-me-nots')
# Five petals per bloom. The bundle settles under its own weight as it dries.
leafmat=worn('Dried leaves',[(.016,.032,.004),(.073,.136,.028),(.183,.263,.048)],.03,.57,.00027,127,
             aged=[(.043,.017,.003),(.11,.055,.014),(.196,.127,.049)])
blue=worn('Forget-me-not',[(.046,.09,.34),(.099,.259,.72),(.34,.629,.994)],.012,.45,.00016,180,
          aged=[(.064,.036,.019),(.16,.113,.087),(.231,.154,.096)])
heart=mat('Pollen',(.84,.483,.041),.01,.48)
def curved_leaf(a,p,length,w,phi,tilt,z,x0=0):
    v=[];qs=[]
    for i in range(15):
        u=i/14
        for j in range(7):
            y=(j-3)/3
            width=(.035+sin(u*pi)**.64)*w*(u+.6)
            v.append((x0+length*u,y*width,(.21*y*y+.1*sin(u*4+phi)+.18*sin(pi*u))*w))
            n=i*7+j
            if i*j:qs.append((n-8,n-1,n,n-7))
    o=mesh('Petal' if a==blue else 'Leaf',v,qs,a,(0,0,z),p)
    o.rotation_euler=(0,tilt,phi)
for j in range(6):
    tip=Vector((.059+(.029*j)+R.uniform(-.016,.016),-.111+R.uniform(-.023,.021),0))
    start=Vector((.303+R.uniform(-.04,.028),-.067+R.uniform(-.02,.028),.003))
    rise=R.uniform(.016,.041)
    sprig=ob('A memory',None)
    def point(u):
        return start.lerp(tip,u)+Vector((0,sin(pi*u)*.028*cos(j*4),rise*u*u+.007*sin(pi*u)))
    tube([point(u/36)for u in range(37)],.0012,leafmat,sprig,name='Stem')
    for u in [.49,.66,.83]:
        l=ob('A curled leaf',None,point(u),p=sprig)
        curved_leaf(leafmat,l,R.uniform(.028,.055),.007,R.uniform(1.68,4.78),-.18,0)
    k(sprig,'scale',133,(1,1,1));k(sprig,'scale',295,(1,1,.39))
    for m in range(3):
        bump=Vector((.017*cos(j+2.1*m),.018*sin(j+2.1*m),.006+R.uniform(-.005,.009)))
        o=ob('Bloom',None,point(1)+bump)
        tube([point(.92),point(1)+bump],.00078,leafmat,sprig,name='Bud stalk')
        for n in range(5):
            curved_leaf(blue,o,.0122,.00484,tau*n/5,-.135,0,.00071)
        ball((0,0,.002),(.0037,.0037,.0021),heart,o,name='Heart')
        ball((0,0,.00385),.0012,recess,o,name='Heart')
        k(o,'location',133,o.location.copy())
        k(o,'location',295,(o.location.x,o.location.y,o.location.z*.39))
        k(o,'scale',141,(1,1,1));k(o,'scale',280,(.768,.76,.74))
        k(o,'rotation_euler',133,(R.uniform(.45,1.13),R.uniform(-.58,.41),j))
        k(o,'rotation_euler',292,(R.uniform(.08,.59),R.uniform(-.31,.36),j+.48))
group('04   The chapel')
glass=emit('Blue glass',(.19,.5,.94),.205)
glass2=emit('Aqua glass',(.21,.64,.84),.104)
glint=emit('Old gold panes',(1,.554,.13),.109)
for j in range(-3,4):
    x=j*.51-.34
    block((x,1.52,.125),(.51,.12,2),stone,.018)
    for m in range(3):
        xx=x+(m-1)*.087
        for i in range(13):
            z=-.46+i*.079
            block((xx,1.45,z),(.063,.012,.056),R.choice([glass,glass2,glass2,glass,glint]),.006)
            tube([(xx-.04,1.43,z),(xx,1.43,z-.039),(xx+.04,1.43,z)],.007,stone)
        block((xx+.041,1.42,.07),(.015,.04,1.17),stone,.004)
    for dx in [-.196,.19]:
        lathe('Arcade',[(.05,-1),(.05,.64),(.072,.69)],stone,(x+dx,1.27,0),n=24)
for x in [-.62,-.25,.45,.63]:
    lathe('Pillar',[(.069,-.5),(.066,.178),(.088,.195),(.091,.211),(.071,.224),(.071,1.12)],stone,(x,.69,0),n=32)
fire=emit('Distant chapels',(1,.203,.026),4)
for x,y in [(-.552,.51),(-.368,.85),(.532,.74),(.595,.64),(.014,.79)]:
    for i in range(3):
        z=R.uniform(.062,.172) if i else R.uniform(.164,.22)
        xx=x+i*.028
        lathe('Offering',[(.009,-.15),(.009,z),(.0001,z)],stone,(xx,y,0),n=12)
        o=ball((xx,y,z+.009),(.0048,.0048,.010),fire,name='Votive')
        o.visible_diffuse=False;o.visible_glossy=False;o.visible_shadow=False
group('05   Light and camera')
target=(0,0,.13)
window=light('Through the rose',(.14,.32,.62),(.239,.54,1),11,.47,target,.51)
sky=light('Winter bounce',(-.33,-.47,.48),(.26,.51,.93),2.1,.42,target,.49)
key=light('Vesper light',(-.52,-.12,.4),(1,.56,.235),2.56,.18,target,1.78)
rim=light('Far window',(.51,-.05,.24),(.26,.48,1),2.7,.038,target,4.3)
book=light('Nave',(.255,-.45,.031),(1,.51,.158),1.1,.24,(.12,0,.166),.113)
torch=light('Candlelight',(0,0,.023),(1,.331,.055),.96,.013)
torch.parent=wick
# Two nested emissive shapes. The lens bloom is added in the print.
flame=emit('Flame',(1,.216,.022),12)
hot=emit('Inner flame',(1,.72,.341),29)
firetop=ob('Air',None,(0,0,.006),p=wick)
for size,a,dy in [(1,flame,0),(.47,hot,-.0034)]:
    o=lathe('Fire',[(.0001,0),(.0039,.002),(.0062,.006),(.0068,.009),(.0066,.012),(.0055,.016),(.0038,.021),(.0024,.026),(.0014,.031),(.00001,.039)],a,(0,dy,0),firetop,48)
    o.scale=(size,size*.58,size);o.visible_shadow=False;o.visible_diffuse=False
    for v in o.data.vertices:v.co.x+=.0029*sin(108*v.co.z)*v.co.z/.038
for f in range(1,459,2):
    w=.966+.04*sin(f*.26)+.046*sin(f*.778)+.037*cos(f*1.56)
    blow=exp(-((f-127)/5)**2)+exp(-((f-415)/7)**2)
    k(firetop,'rotation_euler',f,(.028*sin(f*.3),.105*sin(f*.33)+.068*sin(f*.52)-blow*.96,0))
    k(firetop,'scale',f,(1,1,w*(1-.51*blow)))
    k(torch.data,'energy',f,1.12*(w-.53*blow))
for L,energies in [(window,[4.1,3,13,1.8,12,2,14,1,8,3.2]),(sky,[2,2,4,1,3,1.5,4,1.5,4,1.5]),(key,[3.8,3.5,.8,1.8,1,.6,1.56,.52,.8,.44]),(book,[1.2,1.1,.8,.36,.68,.4,.72,.43,.6,.55])]:
    for f,w in zip([1,120,165,187,208,241,268,291,318,354],energies):k(L.data,'energy',f,w)
# Recessed repeating lights have no sampling weight in the foreground.
for ma in [fire,glass,glass2,glint,flame,hot]:ma.cycles.emission_sampling='NONE'
cam=ob('A fixed witness',b.data.cameras.new('Vigil'),(0,-.964,.326));s.camera=cam
cam.rotation_euler=(Vector((0,0,.129))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.lens=43.5;cam.data.clip_start=.01
cam.data.dof.use_dof=True;cam.data.dof.aperture_fstop=1.68
cam.data.dof.aperture_blades=9
for f,u in [(1,.913),(54,.914),(86,.965),(119,.965),(165,.928),(329,.931),(375,.963),(456,.963)]:
    k(cam.data.dof,'focus_distance',f,u)
for f,t in [(1,'The vigil'),(52,'One more minute, Father?'),(115,'Breath'),(137,'Cup'),(183,'A new candle'),(317,'Years later'),(346,'The same voice'),(428,'The same cup'),(434,'Cut to black')]:
    s.timeline_markers.new(t,frame=f)
s.frame_set(1)
s.render.filepath='//../../Logs/KingsGrief/F'
if args[0] in ('source','final'):
    b.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Moss/KingsGrief.blend'))
    if args[0]=='source':sys.exit(0)
    if len(args)>1:s.frame_start=int(args[1])
    if len(args)>2:s.frame_end=int(args[2])
    s.render.use_overwrite=False
if args[0] in ('final','preview','wax'):
    # Cache non-moving geometry by material for the renderer only.
    import bmesh
    from collections import defaultdict
    batches=defaultdict(list)
    dg=b.context.evaluated_depsgraph_get()
    def moving(o):
        return o.animation_data or o.data and o.data.animation_data or o.parent and moving(o.parent)
    for o in list(s.objects):
        if o.type in {'CURVE','MESH'} and not moving(o) and o.visible_shadow and o.active_material:
            batches[o.active_material].append(o)
    trash=[]
    for ma,objs in batches.items():
        if len(objs)<8:continue
        bm=bmesh.new()
        for o in objs:
            v=o.evaluated_get(dg)
            tmp=v.to_mesh()
            tmp.transform(v.matrix_world)
            bm.from_mesh(tmp)
            v.to_mesh_clear()
            trash.append(o)
        d=b.data.meshes.new(ma.name)
        bm.to_mesh(d)
        bm.free()
        ob(ma.name,d,a=ma)
    b.data.batch_remove(trash)
    print('Baked static reliefs',len(trash),flush=True)
if args[0]=='wax':
    s.cycles.device='CPU'
    s.render.threads_mode='FIXED'
    s.render.threads=9
    s.render.use_border=True
    s.render.use_crop_to_border=True
    s.render.border_min_x=352/1920
    s.render.border_max_x=1024/1920
    s.render.border_min_y=0
    s.render.border_max_y=346/804
    s.cycles.samples=9
    s.cycles.adaptive_min_samples=4
    s.render.use_overwrite=True
    s.frame_start=110
    s.frame_end=434
    s.render.filepath=str(out/'Wax')
    b.ops.render.render(animation=True)
elif preview:
    for f in map(int,args[1:]):
        s.frame_set(f);s.render.filepath=str(out/f'Test{f}.png')
        b.ops.render.render(write_still=True)
else:
    s.render.filepath=str(out/'F')
    b.ops.render.render(animation=True)


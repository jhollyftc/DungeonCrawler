"""Object study. Load ArtSource/Moss/WetInk.blend with Blender 5.1 from the project root.
--python ArtSource/Moss/LockStudy.py -- preview | final | still
The original film and the playable game scene are left untouched.
"""
import bpy as b, random, math, sys
from pathlib import Path
from math import pi, cos, sin, radians
from mathutils import Vector, Matrix
rng=random.Random(17)
s=b.context.scene
root=Path.cwd()
out=root/'Logs/LockStudy'
out.mkdir(exist_ok=True,parents=True)
mode=sys.argv[-1]
b.context.preferences.filepaths.save_version=0
prefs=b.context.preferences.addons['cycles'].preferences
prefs.compute_device_type='HIP'
prefs.refresh_devices()
for d in prefs.devices:
    d.use=d.type=='HIP' and ('9070' in d.name or not any('9070' in x.name for x in prefs.devices))
    print('Rendering device',d.name,d.use,flush=True)
s.cycles.device='GPU' if any(d.use for d in prefs.devices) else 'CPU'
s.render.engine='CYCLES'
s.cycles.use_denoising=True
s.cycles.max_bounces=3
s.cycles.diffuse_bounces=1
s.cycles.glossy_bounces=2
s.cycles.sample_clamp_indirect=3
s.render.use_persistent_data=True
s.render.fps=24
s.render.use_motion_blur=False
s.render.motion_blur_shutter=.42
s.cycles.use_animated_seed=False
s.frame_start=1;s.frame_end=96
s.render.resolution_x=1920
s.render.resolution_y=804
s.render.resolution_percentage=100
s.cycles.samples=20
s.cycles.use_adaptive_sampling=True
s.cycles.adaptive_threshold=.036
s.cycles.adaptive_min_samples=6
s.render.image_settings.file_format='PNG'
s.render.image_settings.color_mode='RGB'
s.render.image_settings.compression=16
if s.world.node_tree:
    s.world.node_tree.nodes.get("Background").inputs[0].default_value=(.004,.009,.016,1)
s.world.color=(.0004,.001,.004)
s.view_settings.exposure=-1.05
s.view_settings.look='AgX - Medium High Contrast'

# Preserve the lock, door and turned key shaft. Rebuild the bow and the face of the ward.
k=b.data.objects['One turn']
k.animation_data_clear()
for o in list(s.objects):
    if o==k: continue
    if o.parent==k:
        if o.location.z<.116:continue
    elif o.type=='MESH' and o.location.y>2.1:
        if o.location.z<.041: continue
    b.data.objects.remove(o,do_unlink=True)
for o in s.objects:
    if not o.parent:o.location.y-=3
k.rotation_euler=(0,0,0)
def finish(o,a,p=None):
    o.data.materials.append(a)
    if p:o.parent=p
    return o
def bevel(o,w):
    if w:
        m=o.modifiers.new('Worn edge','BEVEL');m.width=w;m.segments=3
        o.modifiers.new('Normals','WEIGHTED_NORMAL')
    return o
def tube(pts,r,a,p=None,loop=False):
    c=b.data.curves.new('Wire','CURVE');c.dimensions='3D';c.bevel_depth=r;c.bevel_resolution=2
    sp=c.splines.new('POLY');sp.points.add(len(pts)-1);sp.use_cyclic_u=loop
    for v,pt in zip(sp.points,pts):v.co=(*pt,1)
    o=b.data.objects.new('Filigree',c);s.collection.objects.link(o)
    return finish(o,a,p)
def box(at,dim,a,w=.0005,p=None):
    b.ops.mesh.primitive_cube_add(size=1,location=at)
    o=finish(b.context.object,a,p)
    for v in o.data.vertices:
        for i in range(3):v.co[i]*=dim[i]
    return bevel(o,w)
def stud(at,r,h,a,p=None,segments=48,top=.91):
    b.ops.mesh.primitive_cone_add(vertices=segments,radius1=r,radius2=top*r,depth=h,location=at)
    return bevel(finish(b.context.object,a,p),min(h*.22,.00052))
def anim(o,field,frame,v):
    setattr(o,field,v);o.keyframe_insert(data_path=field,frame=frame)
def metal(name,low,mid,high,grain,rough,depth,metallic):
    a=b.data.materials.get(name) or b.data.materials.new(name)
    if not a.node_tree:a.use_nodes=True
    nt=a.node_tree
    nt.nodes.clear()
    def node(t,x,y):
        n=nt.nodes.new('ShaderNode'+t);n.location=(x,y);return n
    def link(n,f,m,g):nt.links.new(n.outputs[f],m.inputs[g])
    p=node('BsdfPrincipled',540,0)
    link(p,0,node('OutputMaterial',850,0),0)
    p.inputs['Metallic'].default_value=metallic
    coords=node('TexCoord',-1170,10)
    scale=node('VectorMath',-960,10);scale.operation='MULTIPLY'
    scale.inputs[1].default_value=grain
    link(coords,'Object',scale,0)
    def noise(x,y,f,detail):
        n=node('TexNoise',x,y)
        n.inputs['Scale'].default_value=f;n.inputs['Detail'].default_value=detail
        n.inputs['Roughness'].default_value=.73
        link(scale,0,n,0)
        return n
    cloudy=noise(-720,140,51,5)
    pits=noise(-720,-210,680,2)
    patina=node('ValToRGB',-420,225)
    ramp=patina.color_ramp
    ramp.elements[0].position=.32;ramp.elements[0].color=(*low,1)
    ramp.elements[1].position=.68;ramp.elements[1].color=(*high,1)
    ramp.elements.new(.51).color=(*mid,1)
    link(cloudy,0,patina,0);link(patina,0,p,'Base Color')
    remap=node('MapRange',-115,-35)
    for idx,val in enumerate([.29,.68,rough+.28,rough-.14],1):remap.inputs[idx].default_value=val
    link(cloudy,0,remap,0);link(remap,0,p,'Roughness')
    fine=node('Bump',-127,-323);fine.inputs['Strength'].default_value=.56
    fine.inputs['Distance'].default_value=depth*.31
    link(pits,0,fine,'Height')
    broad=node('Bump',155,-213);broad.inputs['Strength'].default_value=.65
    broad.inputs['Distance'].default_value=depth
    link(cloudy,0,broad,'Height');link(fine,0,broad,'Normal');link(broad,0,p,'Normal')
    return a
wood=metal('Oak',(.013,.005,.003),(.072,.023,.009),(.21,.071,.021),(2.8,.16,1),.59,.0023,0)
iron=metal('Cast iron',(.018,.012,.01),(.032,.037,.047),(.087,.091,.107),(1,1,1),.39,.0016,.85)
brass=metal('Worn bronze',(.022,.074,.055),(.233,.112,.037),(.585,.325,.129),(1.42,1.42,1.42),.32,.00093,.87)
gold=metal('Gilt edges',(.092,.042,.009),(.6,.285,.055),(.96,.63,.205),(2,2,2),.24,.00029,.91)
black=b.data.materials['Lock']
black.node_tree.nodes.get("Principled BSDF").inputs['Specular IOR Level'].default_value=.015
# Recess the key hole in a raised ward, and add concentric chased lines.
stud((0,0,.042),.0168,.0021,black)
box((0,-.023,.042),(.014,.033,.002),black)
for rad,z,w,a in [(.088,.0283,.0008,brass),(.079,.0285,.0006,black),(.068,.0359,.0007,gold),(.048,.036,.0009,brass),(.036,.0415,.00069,gold),(.018,.0415,.0011,brass)]:
    tube([(rad*cos(i*pi/80),rad*sin(i*pi/80),z) for i in range(160)],w,a,loop=True)
for i in range(24):
    a=2*pi*(i+.5)/24
    for rad in [.055,.061]:
        stud((rad*sin(a),rad*cos(a),.0363),.0014,.0012,brass,segments=8)
for i in range(16):
    a=2*pi*i/16
    if i==8:continue
    tube([((.026+.008*cos(t))*sin(a+.095*sin(t)),(.026+.008*cos(t))*cos(a+.095*sin(t)),.04156) for t in [j*pi/16 for j in range(32)]],.00048,brass,loop=True)
for side in (-1,1):
    for x in (-1,1):
        for t in range(3):
            box((.091*x,.115*side+t*.006*side,.022),(.018,.0012,.0011),brass)
    tube([(.096*i/20,side*(.122-.022*cos(i*pi/40)),.022) for i in range(-20,21)],.0011,gold)
# Pierced quatrefoil key bow. A faceted green stone denotes the seal.
def rose(radius,r,a,depth=0):
    pts=[]
    for i in range(240):
        t=2*pi*i/240
        u=radius*(1+.19*cos(4*t))
        pts.append((u*sin(t),depth,.140+u*cos(t)))
    tube(pts,r,a,k,True)
rose(.030,.0044,brass)
for d in (-.0037,.0037):rose(.030,.00087,gold,d)
rose(.0238,.0014,gold)
for i in range(4):
    a=i*pi*.5
    for side in [-1,1]:
        tube([((.008+.021*j/30)*sin(a+side*.34*sin(pi*j/30)),0,.14+(.008+.021*j/30)*cos(a+side*.34*sin(pi*j/30))) for j in range(31)],.00142,brass,k)
    tube([(.008*sin(a+pi/4),0,.14+.008*cos(a+pi/4)),(.020*sin(a+pi/4),0,.14+.020*cos(a+pi/4))],.00135,gold,k)
for z,r,h,a in [(.102,.011,.007,iron),(.106,.014,.003,gold),(.11,.009,.006,brass),(.182,.005,.007,gold)]:
    stud((0,0,z),r,h,a,k)
# Thin bands and cut fluting around the shank
for z in [.032,.035,.062,.065]:
    stud((0,0,z),.0116,.0014,brass if z in [.035,.062] else gold,k,top=1)
for j in range(14):
    a=j*pi/7
    tube([(.01098*cos(a+.15*sin(t*pi/20)),.01098*sin(a+.15*sin(t*pi/20)),.036+t*.00126) for t in range(21)],.00029,iron,k)
def mount(y,r,h,m,top):
    o=stud((0,y,.14),r,h,m,k,8,top)
    o.rotation_euler.x=pi/2
jewel=metal('Well glass',(.003,.034,.022),(.006,.19,.097),(.069,.56,.26),(1,1,1),.18,.00003,.24)
jp=jewel.node_tree.nodes.get('Principled BSDF').inputs
jp['Coat Weight'].default_value=.87;jp['Coat Roughness'].default_value=.067
jp['Emission Color'].default_value=(.004,.078,.037,1);jp['Emission Strength'].default_value=.93
mount(0,.011,.008,brass,1)
mount(-.004,.009,.002,gold,.94)
mount(-.007,.0075,.005,jewel,.55)
for f,a in [(1,17),(26,17),(34,10),(40,14),(57,104),(60,110),(65,106),(96,106)]:
    anim(k,'rotation_euler',f,(0,0,radians(a)))

def area(at,c,watts,size,focus=(0,0,.08),aspect=1):
    b.ops.object.light_add(type='AREA',location=at)
    o=b.context.object
    o.data.shape='RECTANGLE';o.data.size=size;o.data.size_y=size*aspect
    o.data.color=c;o.data.energy=watts
    o.rotation_euler=(Vector(focus)-Vector(at)).to_track_quat('-Z','Y').to_euler()
    return o
flame=area((-.21,.13,.21),(1,.37,.097),5,.16,aspect=.48)
for f in range(1,98,4):anim(flame.data,'energy',f,2.08+rng.uniform(-.33,.33))
area((.077,.34,.08),(.16,.52,1),6.4,.18,aspect=.31)
area((.28,-.18,.24),(1,.54,.20),1.45,.21,aspect=.19)
rim=area((-.24,-.085,.45),(.18,.62,1),2.1,.076,aspect=2.8)
for f,w in [(1,1.2),(52,1.1),(66,3.85),(96,3.2)]:anim(rim.data,'energy',f,w)
# A narrow beam travels down the door as the bolt releases.
kick=area((.02,.25,.398),(.31,.66,1),1.4,.20,aspect=.15)
for f,h in [(1,1.8),(43,1.33),(53,4.2),(60,1.0),(96,1.5)]:anim(kick.data,'energy',f,h)
# Distant candle points down the aisle, out of focus behind the key.
def glow(name,color,intensity):
    m=b.data.materials.new(name)
    if not m.node_tree:m.use_nodes=True
    tree=m.node_tree;tree.nodes.clear()
    e=tree.nodes.new('ShaderNodeEmission');e.inputs[0].default_value=(*color,1);e.inputs[1].default_value=intensity
    tree.links.new(e.outputs[0],tree.nodes.new('ShaderNodeOutputMaterial').inputs[0])
    return m
def mote(at,size,a):
    b.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=size,location=at)
    o=finish(b.context.object,a)
    o.visible_shadow=False;o.visible_diffuse=False;o.visible_glossy=False
    return o
for j,x in enumerate([-.91,-1.43,-1.96]):
    for v in [-1,1]:
        z=.213+x*.271+.084*sin(11*x+2)
        box((x,.03,z-.42),(.07,1.4,.07),iron)
        for i in range(2):
            lamp=glow('Distant amber',(1,.21,.026),1.04 if i==0 else .5)
            o=mote((x,.137*v+.082+i*.038,z-i*.044),.015-i*.006,lamp)
            o.scale.y=1.43
for j in range(11):
    mote((-1.11,.39*rng.uniform(-1,1),.31*rng.uniform(-1,1)),rng.uniform(.006,.015),glow('Vespers',(.14,.35,.50),rng.uniform(.09,.32)))
dust=glow('Floating ash',(1,.65,.31),1.46)
for j in range(153):
    x,y,z=rng.uniform(-.32,.15),rng.uniform(-.17,.11),rng.uniform(.12,.31)
    if x>-.05 and abs(y)<.055:continue
    o=mote((x,y,z),rng.uniform(.00007,.00034),dust)
    anim(o,'location',1,(x,y,z))
    anim(o,'location',51,(x-.01,y+.022,z+.006))
    anim(o,'location',96,(x-.013,y+.05,z-.01))
b.ops.object.camera_add()
cam=b.context.object;s.camera=cam
cam.data.clip_start=.003;cam.data.lens=48
cam.data.dof.use_dof=True
cam.data.dof.aperture_blades=9
cam.data.dof.aperture_fstop=8.5
cam.rotation_mode='QUATERNION'
def shot(f,pos,target,focus):
    z=(Vector(pos)-Vector(target)).normalized()
    x=Vector((0,1,0)).cross(z).normalized()
    y=z.cross(x)
    anim(cam,'location',f,pos)
    anim(cam,'rotation_quaternion',f,Matrix((x,y,z)).transposed().to_quaternion())
    anim(cam.data.dof,'focus_distance',f,(Vector(pos)-Vector(focus)).dot(z))
shot(1,(.37,-.079,.359),(0,0,.093),(0,0,.053))
shot(31,(.351,-.049,.338),(0,0,.093),(0,0,.061))
shot(65,(.332,-.009,.309),(0,0,.112),(0,0,.18))
shot(96,(.309,.012,.296),(0,0,.115),(0,0,.18))
s.frame_set(1)
s.render.filepath='//../../Logs/LockStudy/F'
if mode=='preview':
    s.render.resolution_percentage=44;s.cycles.samples=4
    for f in [96,90,87,64,58,1]:
        s.frame_set(f);s.render.filepath=str(out/f'Preview{f}.png')
        b.ops.render.render(write_still=True)
elif mode=='still':
    s.cycles.samples=60;s.frame_set(77)
    s.render.filepath=str(root/'AssetReview/Moss/LockStudy.png')
    b.ops.render.render(write_still=True)
else:
    b.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Moss/LockStudy.blend'))
    s.render.filepath=str(out/'F')
    b.ops.render.render(animation=True)

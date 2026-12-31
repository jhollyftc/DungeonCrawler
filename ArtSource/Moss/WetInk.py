"""Blender 5.1. Run from project root. -- preview or -- render. 24fps."""
import bpy, math, random, sys
from pathlib import Path
from mathutils import Vector
from math import pi,sin,cos
B=bpy
B.ops.wm.read_factory_settings(use_empty=True)
s=B.context.scene
out=Path.cwd()/'Logs/Ink'
out.mkdir(exist_ok=True,parents=True)
s.render.engine='CYCLES'
prefs=B.context.preferences.addons['cycles'].preferences
try:
    prefs.compute_device_type='HIP'
    prefs.refresh_devices()
    for d in prefs.devices:
        d.use=d.type=='HIP'
        if d.use:s.cycles.device='GPU'
except Exception as e:print(e)
s.cycles.samples=4
s.cycles.max_bounces=3
s.cycles.use_denoising=True
s.render.use_persistent_data=True
s.render.resolution_x=1600
s.render.resolution_y=900
s.render.resolution_percentage=85
s.render.fps=24
s.frame_end=360
s.render.image_settings.file_format='JPEG'
s.render.image_settings.quality=96
s.world=B.data.worlds.new('Blue hour')
s.world.color=(.046,.055,.087)
s.view_settings.look='AgX - Medium High Contrast'
def mat(name,rgb,m=0,r=.6,n=0):
    a=B.data.materials.new(name)
    a.use_nodes=True
    nt=a.node_tree
    p=nt.nodes.get("Principled BSDF").inputs
    p['Base Color'].default_value=(*rgb,1)
    p['Roughness'].default_value=r
    p['Metallic'].default_value=m
    if n:
        def link(obj,k,to):nt.links.new(obj.outputs[k],to)
        no=nt.nodes.new('ShaderNodeTexNoise')
        no.inputs['Scale'].default_value=n
        no.inputs['Detail'].default_value=7
        no.inputs['Roughness'].default_value=.76
        vec=nt.nodes.new('ShaderNodeVectorMath')
        vec.operation='MULTIPLY'
        vec.inputs[1].default_value=(1,.16 if 'Oak' in name else 1,1)
        link(nt.nodes.new('ShaderNodeTexCoord'),'Object',vec.inputs[0])
        link(vec,0,no.inputs[0])
        ramp=nt.nodes.new('ShaderNodeValToRGB')
        link(no,'Fac',ramp.inputs[0])
        for e,j,f in zip(ramp.color_ramp.elements,[.26,.71],[.22,1.18]):
            e.position=j;e.color=(*(v*f for v in rgb),1)
        link(ramp,0,p['Base Color'])
        b=nt.nodes.new('ShaderNodeBump')
        b.inputs['Strength'].default_value=.38
        b.inputs['Distance'].default_value=.00042 if m==0 else .002
        link(no,'Fac',b.inputs['Height']);link(b,0,p['Normal'])
    return a
oak=mat("Oak",(.14,.048,.02),n=13)
iron=mat("Cast iron",(.075,.063,.05),.76,.45,49)
gold=mat("Worn bronze",(.64,.32,.083),.83,.32,62)
leaf=mat("Gilt edges",(.7,.45,.11),.68,.26)
dark=mat("Lock",(.002,.001,.002))
red=mat("Oxblood leather",(.125,.013,.007),n=120)
paper=mat("Vellum",(.86,.623,.37),n=48)
sepia=mat("Gall ink",(.048,.013,.006))
rust=mat("Rubric",(.32,.037,.011))
ink=mat("Wet",(.007,.002,.003),.27,.15)
quill=mat("Rook",(.06,.08,.11),.42,.35,150)
def finish(o,a,parent=None):
    o.data.materials.append(a)
    if parent:o.parent=parent
    return o
def box(at,dims,a,b=.002,p=None):
    B.ops.mesh.primitive_cube_add(size=1,location=at)
    o=finish(B.context.object,a,p)
    for v in o.data.vertices:
        for i in range(3):v.co[i]*=dims[i]
    if b:
        t=o.modifiers.new('Soft edge','BEVEL');t.width=b;t.segments=3
        o.modifiers.new('Face','WEIGHTED_NORMAL')
    return o
def rod(at,r,h,a,p=None,top=None):
    B.ops.mesh.primitive_cone_add(vertices=48,radius1=r,radius2=top if top!=None else r,depth=h,location=at)
    o=finish(B.context.object,a,p)
    t=o.modifiers.new('Edge','BEVEL');t.width=.00072;t.segments=2
    o.modifiers.new('Face','WEIGHTED_NORMAL')
    return o
def ring(at,r,w,a,p=None):
    B.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=w,location=at)
    return finish(B.context.object,a,p)
def parent(name,at):
    o=B.data.objects.new(name,None);s.collection.objects.link(o);o.location=at;return o
def curve(pts,r,a,group=None):
    c=B.data.curves.new('stroke','CURVE');c.dimensions='3D';c.bevel_depth=r;c.bevel_resolution=2
    sp=c.splines.new('POLY');sp.points.add(len(pts)-1)
    for k,pt in zip(sp.points,pts):k.co=(*pt,1)
    o=B.data.objects.new('stroke',c);s.collection.objects.link(o)
    return finish(o,a,group)
def key(o,field,frame,val):
    setattr(o,field,val);o.keyframe_insert(data_path=field,frame=frame)
def light(at,c,energy,sz,focus):
    B.ops.object.light_add(type='AREA',location=at)
    o=B.context.object;o.data.color=c;o.data.energy=energy;o.data.shape='DISK';o.data.size=sz
    o.rotation_euler=(Vector(focus)-Vector(at)).to_track_quat('-Z','Y').to_euler()
    return o
for x in range(-7,8):
    box((x*.145,0,-.03),(.144,1.6,.06),oak,.004)
for x in [-.29,.29]:
    box((x,0,.003),(.046,1.6,.009),iron)
    for y in range(-4,5):rod((x,y*.12,.011),.009,.009,gold,top=.007)
# Close-up of the lock, in its own pool of light
for x in range(-4,5):
    box((x*.109,3,-.04),(.107,1.6,.08),oak,.005)
for h,w,z,a in [(.41,.196,.005,iron),(.287,.222,.011,gold),(.278,.215,.016,iron)]:
    box((0,3,z),(w,h,.012),a,.005)
for x in [-1,1]:
    for y in [-1,1]:
        rod((x*.084,3+y*.115,.024),.009,.009,gold,top=.006)
        box((x*.084,3+y*.115,.029),(.011,.001,.001),dark,0)
for r,h,z,a in [(.091,.009,.024,iron),(.075,.012,.028,gold),(.07,.012,.03,iron),(.046,.013,.032,gold),(.04,.012,.035,iron)]:
    rod((0,3,z),r,h,a)
for i in range(24):
    t=i*pi/12
    box((.058*sin(t),3+.058*cos(t),.036),(.002,.009,.002),gold,.0003).rotation_euler.z=-t
rod((0,3,.042),.016,.002,dark)
box((0,2.974,.042),(.016,.04,.002),dark,.001)
k=parent('One turn',(0,3,.04))
rod((0,0,.047),.011,.12,gold,k)
for z,r in [(.019,.013),(.076,.016),(.081,.019),(.089,.014),(.099,.016)]:
    rod((0,0,z),r,.005,leaf,k)
for z,r in [(.132,.03),(.132,.023)]:
    ring((0,0,z),r,.0045,gold,k).rotation_euler.x=pi/2
for x in [-1,1]:ring((.028*x,0,.133),.011,.0038,gold,k).rotation_euler.x=pi/2
for frame,angle in [(1,0),(24,.02),(34,-.19),(53,1.56),(59,1.52),(101,1.54)]:
    key(k,'rotation_euler',frame,(0,0,angle))
light((-.27,3.18,.31),(1,.47,.17),5.4,.22,(0,3,0))
light((.28,2.95,.15),(.32,.62,1),3,.13,(0,3,0))
# Raised register, ruled page and pen
box((0,0,.019),(.487,.34,.034),red,.014)
for x in [-.115,.115]:
    box((x,0,.043),(.222,.324,.027),paper,.004)
    for i in range(7):box((x,0,.034+.003*i),(.223,.326,.00055),paper,0)
    for y in [-.138,.138]:
        for off in [0,.002]:
            box((x,y+off,.05661),(.191,.0004,.0001),rust,0)
    for i in range(8):
        box((x,.084-i*.031,.05662),(.19,.00027,.0001),sepia,0)
    for xx in [-.094,-.073,.032,.094]:
        box((x+xx,-.008,.05664),(.00035,.25,.0001),rust,0)
fonts=[B.data.fonts.load('C:/Windows/Fonts/'+f) for f in ['pala.ttf','palai.ttf']]
def lettering(x,y,t,size=.015,a=sepia,font=1):
    B.ops.object.text_add(location=(x,y,.05681))
    o=finish(B.context.object,a);o.data.body=t;o.data.font=fonts[font];o.data.size=size
lettering(.027,.12,'T H E    R O Y A L    G A O L',.012,rust,0)
lettering(.03,.096,'Cell           Prisoner                         Condition',.011,sepia,0)
for i,name in enumerate(['Hugh Reed','Giles Bell','Edith Dale','Matthias Grey','Bess Lamb','John Clay','Anne Finch']):
    y=.062-i*.031
    lettering(.024,y,str(i+14),.013,sepia,0)
    lettering(.049,y,name)
    if i!=3:lettering(.153,y,'Dead' if i in [1,2] else 'Living',.014,rust if i in [1,2] else sepia)
    lettering(-.18,y,'Transferred by order of the Crown',.011)
for r,z,h,a in [(.024,.064,.015,gold),(.022,.08,.034,iron),(.018,.098,.006,gold),(.015,.101,.002,ink)]:
    rod((.225,.084,z),r,h,a)
ring((.225,.084,.102),.016,.002,gold)
pen=parent('Quill tip',(.05,-.02,.057))
pen.rotation_euler=(.26,1.01,-.12)
rod((0,0,.009),.00035,.018,leaf,pen,.0022)
rod((0,0,.035),.0021,.036,quill,pen,.0028)
for z in [.019,.021,.023,.044,.046]:rod((0,0,z),.00265,.0008,gold,pen)
rod((0,0,.127),.002,.16,paper,pen,.0001)
rng=random.Random(4)
# Elias is a shadow. Only the nib, shaft and feather move over the paper.
for j in range(140):
    z=.053+j*.001
    for sign in [-1,1]:
        w=(.96+rng.random()*.06)*sin(pi*j/141)**.68*.016
        curve([(0,0,z),(sign*w*.72,0,z+.012),(sign*w,.002,z+.025)],.00065,quill,pen)
# Actual calligraphic strokes traced by the nib. Name remains legible.
def stroke(points,start,end,width=.00053):
    if len(points)>5:
        for _ in range(2):
            points=[points[0]]+[(a[0]*w+b[0]*(1-w),a[1]*w+b[1]*(1-w)) for a,b in zip(points,points[1:]) for w in [.75,.25]]+[points[-1]]
    c=curve([(x,y,.05684) for x,y in points],width*.88,ink).data
    key(c,'bevel_factor_end',start,0);key(c,'bevel_factor_end',end,1)
    dist=[0.]
    for a,b in zip(points,points[1:]):dist.append(dist[-1]+math.dist(a,b))
    for d,(x,y) in zip(dist,points):key(pen,'location',start+(end-start)*d/dist[-1],(x,y,.0571))
    for fc in c.animation_data.action.layers[0].strips[0].channelbag(c.animation_data.action_slot).fcurves:
        for pt in fc.keyframe_points:pt.interpolation='LINEAR'
key(pen,'location',85,(.26,-.04,.12))
key(pen,'location',102,(.095,-.038,.093))
stroke([(.046,-.028),(.09,-.026),(.14,-.024)],116,137,.00072)
key(pen,'location',147,(.151,-.022,.063))
def word(coords,a,b,w=.00046):
    stroke([(.152+x*.0012,-.032+y*.0012) for x,y in coords],a,b,w)
word([(0,-1),(2,0),(5,13)],155,162,.00072)
word([(-1,10),(2,13),(6,14),(10,13),(12,10),(12,7),(10,3),(7,1),(4,0),(1,0)],164,177)
word([(10,2),(14,4),(16,6),(16,7),(14,7),(12,5),(11,2),(12,0),(14,0),(17,2),(20,6),(22,7),(23,6),(20,7),(18,6),(16,3),(16,1),(17,0),(19,1),(23,7),(21,1),(22,0),(25,2),(28,6),(30,7),(31,6),(29,7),(26,6),(24,3),(24,1),(25,0),(27,1),(30,5),(34,14),(29,1),(30,0),(32,1),(38,4)],178,220)
key(pen,'location',230,(.211,-.018,.063))
key(pen,'location',248,(.31,-.06,.14))
for fc in pen.animation_data.action.layers[0].strips[0].channelbag(pen.animation_data.action_slot).fcurves:
    for pt in fc.keyframe_points:pt.interpolation='LINEAR'
light((-.20,.15,.24),(1,.57,.25),3,.16,(.11,0,0))
light((.29,-.14,.21),(.49,.66,1),.95,.13,(.11,0,0))
light((.12,.16,.21),(1,.73,.44),.78,.075,(.17,0,.056))
B.ops.object.camera_add()
cam=B.context.object;s.camera=cam;cam.data.clip_start=.003
cam.data.dof.use_dof=True
cam.data.dof.aperture_fstop=6.5
def shot(frame,at,target,lens=54):
    d=Vector(target)-Vector(at)
    key(cam,'location',frame,at);key(cam,'rotation_euler',frame,d.to_track_quat('-Z','Y').to_euler())
    key(cam.data.dof,'focus_distance',frame,d.length);key(cam.data,'lens',frame,lens)
shot(1,(.26,2.66,.299),(0,3,.09),48)
shot(84,(.124,2.69,.324),(0,3,.088),48)
shot(85,(.136,-.23,.40),(.108,.013,.056))
shot(155,(.13,-.158,.325),(.118,-.023,.056))
shot(235,(.129,-.15,.303),(.121,-.026,.056))
shot(360,(.154,-.14,.281),(.133,-.027,.056))
for obj in [cam,cam.data]:
    for fc in obj.animation_data.action.layers[0].strips[0].channelbag(obj.animation_data.action_slot).fcurves:
        for pt in fc.keyframe_points:pt.interpolation='LINEAR'
s.render.filepath=str(out/'Ink')
s.frame_set(178)
if sys.argv[-1]=='source':
    B.context.preferences.filepaths.save_version=0
    B.ops.wm.save_as_mainfile(filepath=str(Path.cwd()/'ArtSource/Moss/WetInk.blend'))
elif sys.argv[-1]=='render':
    B.ops.render.render(animation=True)
else:
    s.render.resolution_percentage=55
    for i in [30,110,184,280]:
        s.frame_set(i);s.render.filepath=str(out/f'test{i}.jpg');B.ops.render.render(write_still=True)

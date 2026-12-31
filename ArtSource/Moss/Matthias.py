"""Blender 5.1, from the project root, optionally -- <source GLB>.
Fit the living prisoner to the same origin as ChainedPrisoner (wall +Y).
"""
import sys, math
from pathlib import Path
import bpy
from mathutils import Vector, Matrix
from math import sin, cos, pi, radians
source = Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else Path.home()/'Downloads/prisoner character 3d model.glb'
dest = Path.cwd()/'Assets/Art/RoomKit'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.import_scene.gltf(filepath=str(source),merge_vertices=True)
body,=(o for o in bpy.context.scene.objects if o.type=='MESH')
bpy.context.view_layer.objects.active=body
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
body.name=body.data.name='Matthias'
for suffix,key in [('','basecolor'),('Normal','normal'),('Mask','rm')]:
    img,=[i for i in bpy.data.images if i.name.endswith('_'+key)]
    (dest/('Matthias'+suffix+'.jpg')).write_bytes(img.packed_file.data)

def ease(a,b,x):
    u=min(1,max(0,(x-a)/(b-a)))
    return u*u*(3-2*u)
def pivot(at,angle,axis='X'):
    p=Vector(at)
    r=Matrix.Rotation(radians(angle),3,axis)
    return lambda v:p+r@(v-p)

# Keep each foot rigid. Swing the shins away from the seat, blending at
# the hips and the two knee joints, while counter-rotating at each ankle.
def leg(hip,knee,ankle,thigh_angle,sign,foot_angle):
    thigh=pivot(hip,thigh_angle)
    ankle=Vector(ankle)
    knee=Vector(knee)
    def pose(angle):
        shin=pivot(knee,angle)
        knee_shift=thigh(knee)-knee
        heel_shift=shin(ankle)+knee_shift-ankle
        sole=pivot(ankle,foot_angle)
        def bend(v):
            x,y,z=v
            q=thigh(v)
            b=shin(v)+knee_shift
            f=sole(v)+heel_shift
            t=(v-knee).dot((ankle-knee).normalized())
            b=b.lerp(f,ease(.175,.105,z))
            q=q.lerp(b,ease(-.055,.059,t))
            a=ease(.21,-.035,y)*ease(.503,.39,z)
            return v.lerp(q,a)
        return bend
    foot=[v.co.copy() for v in body.data.vertices if v.co.x*sign>.13 and v.co.y<-.086 and v.co.z<.10]
    lo,hi=-80,0
    for _ in range(17):
        mid=(lo+hi)/2
        p=pose(mid)
        if min(p(v).z for v in foot)<.165: hi=mid
        else: lo=mid
    print('shin pitch',lo)
    return pose(lo)
left=leg((-.12,.161,.27),(-.218,-.065,.355),(-.234,-.147,.082),-4,-1,-3)
right=leg((.05,.165,.245),(.147,-.045,.248),(.174,-.139,.08),-10,1,-.5)
lift=pivot((.096,.212,.7),32,'Z')
def seat(v):
    x,y,z=v
    # Bring cuff within reach of the short wall chain. Lower the free hand.
    if z>.48:
        return v.lerp(lift(v),ease(.057,.213,x)*ease(.48,.57,z))
    if x<-.306 and z>.155:
        return v+Vector((-.017,.022,-.021))*ease(.418,.27,z)*ease(-.306,-.33,x)
    q=left(v).lerp(right(v),ease(-.103,.004,x))
    # Compress only the underside of the breeches where they bear weight.
    if q.z<.182 and q.y>-.068:
        q.z+=ease(-.068,.02,q.y)*max(0,.165-q.z)
    return q
def fitted(v):
    p=(seat(v)-Vector((.024,.35125,.165)))*1.22
    # The right flagstone sits 15 mm lower than the stone under the left heel.
    p.z-=.015*ease(.0,.113,p.x)*ease(-.395,-.62,p.y)
    return p
for v in body.data.vertices:v.co=fitted(v.co)
body.data.update()
if body.data.has_custom_normals:
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
assert min(v.co.z for v in body.data.vertices)>-.0151
eye=fitted(Vector((.354,.043,.828)))
print('wrist eye',eye)

# Riveted plate, eye, three interlocked forged links. Use the original
# skeleton's bolt pattern and match the tilt of the loop on the Tripo cuff.
pieces=[]
def piece(o):
    pieces.append(o)
    return o
def plate(loc,dims,bevel):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    part=piece(bpy.context.object)
    part.dimensions=dims
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=part.modifiers.new('Worn corners','BEVEL')
    mod.width=bevel
    mod.segments=2
    bpy.ops.object.modifier_apply(modifier=mod.name)
plate((.487,-.013,1.087),(.182,.06,.162),.009)
for x in [.422,.552]:
    for z in [1.038,1.136]:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=.014,location=(x,-.045,z))
        piece(bpy.context.object)
plate((.487,-.061,1.106),(.031,.064,.036),.005)
def link(center,axis,side,length,radius,gauge):
    # Closed stadium section swept with a round bar.
    axis.normalize()
    n=axis.cross(side).normalized()
    side=n.cross(axis)
    verts=[];faces=[]
    segments=10
    ring=2*(segments+1)
    for end in (1,-1):
        for j in range(segments+1):
            a=pi*j/segments
            out=(axis*sin(a)+side*cos(a))*end
            mid=center+axis*((length-radius)*end)+out*radius
            for i in range(8):
                angle=pi*i/4
                verts.append(mid+gauge*(out*cos(angle)+n*sin(angle)))
    for j in range(ring):
        k=(j+1)%ring
        for i in range(8):
            f=(i+1)%8
            faces.append((8*j+i,8*j+f,8*k+f,8*k+i))
    mesh=bpy.data.meshes.new('Forged link')
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    obj=piece(bpy.data.objects.new(mesh.name,mesh))
    bpy.context.collection.objects.link(obj)
    for f in mesh.polygons:f.use_smooth=True
top=Vector((.487,-.076,1.055))
link(top,Vector((0,0,1)),Vector((1,0,0)),.053,.046,.011)
end=top-Vector((0,0,.034))
axis=(end-eye).normalized()
step=(end-eye).length/3
for i in range(3):
    center=eye.lerp(end,(i+.5)/3)
    twist=radians(77+i*94)
    link(center,axis,Vector((cos(twist),sin(twist),0)),step*.5+.0098,.025,.009)
bpy.ops.object.select_all(action='DESELECT')
for o in pieces:o.select_set(True)
bpy.context.view_layer.objects.active=pieces[0]
bpy.ops.object.join()
hardware=bpy.context.object
hardware.name=hardware.data.name='IronTether'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.uv.smart_project(island_margin=.012)
bpy.ops.object.mode_set(mode='OBJECT')
metal=bpy.data.materials.new('Forged iron')
metal.diffuse_color=(.128,.09,.068,1)
hardware.data.materials.append(metal)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(Path.cwd()/'ArtSource/Moss/Matthias.blend'))
for obj in (body,hardware):obj.data.materials.clear()
bpy.ops.export_scene.fbx(filepath=str(dest/'Matthias.fbx'),object_types={'MESH'},bake_space_transform=True,bake_anim=False)

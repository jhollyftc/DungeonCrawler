"""Build the hinged rose cover in metres. Reuse the Tripo brass atlas."""
import bpy, bmesh
from math import cos,sin,pi
from mathutils import Vector
from pathlib import Path

bpy.ops.wm.read_factory_settings(use_empty=True)
mesh=bpy.data.meshes.new("Rose cover")
bm=bmesh.new()
uv=bm.loops.layers.uv.new()
# Use the uninterrupted patina on the neck and the brighter band for raised edges.
def piece(points, faces, bright=False):
    verts=[bm.verts.new(p) for p in points]
    for ids in faces:
        f=bm.faces.new([verts[i] for i in ids])
        for loop in f.loops:
            x,y,z=loop.vert.co
            # Match the midtone flare, with the brighter band on worn relief.
            if bright:
                loop[uv].uv=(.743+.039*x+.09*y,.584+.18*z-.13*y)
            else:
                loop[uv].uv=(.627+.250*x+.22*y,.582+.193*z-.17*y)

def turn(profile,n=48,bright=False,pin=False,ring=False):
    points=[]
    faces=[]
    for k,(d,r) in enumerate(profile):
        for i in range(n):
            a=i*2*pi/n
            x,z=r*cos(a),r*sin(a)
            points.append((.286+x,.016+z,d) if pin else (x,d,z))
            j=n*k+i
            q=n*k+(i+1)%n
            if k: faces.append([j-n,q-n,q,j])
    if ring:
        for i in range(n):
            j=(i+1)%n
            faces.append([i-n,j-n,j,i])
    else:
        faces += [list(range(n)),list(range(len(points)-1,len(points)-1-n,-1))]
    piece(points,faces,bright)

turn([(-.021,.272),(-.015,.287),(.009,.287),(.018,.282),(.024,.267),(.024,.248),(.013,.237),(.013,.218),(.021,.207),(.023,.04)])
# A lapped edge covers the last few millimetres of the uneven mouth.
turn([(-.017,.286),(-.044,.286),(-.048,.282),(-.048,.274),(-.016,.270)],ring=True)
turn([(.018,.232),(.026,.235),(.028,.229),(.018,.225)],bright=True,ring=True)
turn([(-.015,.252),(-.026,.246),(-.026,.233),(-.015,.23)],bright=True,ring=True)
turn([(-.016,.139),(-.023,.133),(-.023,.128),(-.016,.125)],bright=True,ring=True)
turn([(-.015,.039),(-.026,.031),(-.033,.014)],16,True)
for i in range(8):
    a=i*pi/4
    x,z=.192*cos(a),.192*sin(a)
    pts=[(x+.012*cos(j*pi/4),-.017,z+.012*sin(j*pi/4)) for j in range(8)]
    piece(pts+[(x,-.032,z)],[(j,(j+1)%8,8) for j in range(8)],True)
turn([(.021,.057),(.031,.05),(.04,.035),(.052,.023)],24,True)
for i in range(8):
    a=i*pi/4
    def petal(r,w,h):
        return (r*cos(a)-w*sin(a),h,r*sin(a)+w*cos(a))
    piece([petal(*p) for p in [(.035,0,.021),(.091,.037,.019),(.17,0,.02),(.091,-.037,.019),(.09,0,.051)]],
          [(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,3,2,1)],True)
turn([(-.102,.014),(-.092,.025),(.092,.025),(.102,.014)],16,False,True)
for d in [-.08,-.026,.026,.08]:
    turn([(d-.007,.025),(d-.004,.031),(d+.004,.031),(d+.007,.025)],16,True,True)
bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
bm.to_mesh(mesh)
bm.free()
grain=mesh.uv_layers.new(name="Patina")
wear=mesh.color_attributes.new(name="Deposit",type="FLOAT_COLOR",domain="POINT")
mesh.color_attributes.active_color=wear
for v in mesh.vertices:
    x,y,z=v.co
    r=(x*x+z*z)**.5
    recess=max(0,1-abs(r-.235)/.025)
    wear.data[v.index].color=(max(recess,.8 if x>.263 or z<-.20 else 0),0,0,1)
for loop in mesh.loops:
    x,y,z=mesh.vertices[loop.vertex_index].co
    grain.data[loop.index].uv=(x+.72*y,z-.51*y)
mesh.uv_layers.active_index=0
obj=bpy.data.objects.new("Rose cover",mesh)
bpy.context.collection.objects.link(obj)
bpy.ops.export_scene.fbx(filepath=str(Path.cwd()/"Assets/Resources/Memories/PipeCover.fbx"),
                        object_types={"MESH"}, bake_space_transform=True,bake_anim=False)

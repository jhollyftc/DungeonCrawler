"""Blender 5.1, project root, --python ArtSource/Moss/ChainedPrisoner.py -- <GLB>"""
import sys, math, json, struct
from pathlib import Path
import bpy
from mathutils import Vector, Matrix

source=Path(sys.argv[sys.argv.index('--')+1])
dest=Path.cwd()/'Assets/Art/RoomKit'
name='ChainedPrisoner'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.import_scene.gltf(filepath=str(source))
obj,=(o for o in bpy.context.scene.objects if o.type=='MESH')
bpy.context.view_layer.objects.active=obj
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
obj.name=obj.data.name=name
verts=obj.data.vertices
seat=min(v.co.z for v in verts if v.co.y>.14 and abs(v.co.x)<.12)
def ramp(x,lo,hi):
    a=min(1,max(0,(x-lo)/(hi-lo)))
    return a*a*(3-2*a)
def pitch(angle):
    return Matrix.Rotation(math.radians(angle),3,'X')
def contact(points,pose):
    # Solve against the lowest point of each heel or fingertip, keeping toes relaxed.
    lo,hi=-80,0
    for i in range(16):
        mid=(lo+hi)/2
        fn=pose(mid)
        if min(fn(p).z for p in points)<seat: hi=mid
        else: lo=mid
    return pose(lo)

hand=[v for v in verts if v.co.x<-.265 and v.co.z<.355]
wrist=Vector((-.307,.133,.287))
def rest_hand(a):
    rot=pitch(a)
    return lambda p:p.lerp(wrist+rot@(p-wrist),ramp(.33-p.z,.005,.052))
lower=contact([v.co for v in hand],rest_hand)
for v in hand:v.co=lower(v.co)
# Single continuous Tripo surface. Rotate the long bones as rigid segments,
# blending just across the sockets so the UV seams stay joined.
def leg(sign,hip,knee,ankle,angle):
    hip,knee,ankle=map(Vector,(hip,knee,ankle))
    group=[v for v in verts if sign*v.co.x>0 and v.co.y<.184 and v.co.z<.336 and v.co.x>-.261]
    thigh=pitch(angle)
    knee2=hip+thigh@(knee-hip)
    shin=(ankle-knee).normalized()
    def pose(a):
        lower=pitch(a)
        foot=pitch(a-23)
        ankle2=knee2+lower@(ankle-knee)
        def move(p):
            q=hip+thigh@(p-hip)
            r=knee2+lower@(p-knee)
            s=ankle2+foot@(p-ankle)
            r=r.lerp(s,ramp((p-ankle).dot(shin),-.027,.017))
            q=q.lerp(r,ramp((p-knee).dot(shin),-.036,.027))
            return p.lerp(q,ramp(.184-p.y,0,.075)*ramp(.336-p.z,0,.034))
        return move
    ground=contact([v.co for v in group if v.co.z<.103],pose)
    for v in group:v.co=ground(v.co)
leg(-1,(-.128,.173,.299),(-.212,.002,.251),(-.113,-.125,.092),-39)
leg( 1,( .050,.169,.294),( .141,.000,.218),( .226,-.144,.082),-25)
# Wall flush to the back of the mounting plate. Floor at the pelvis.
origin=Vector((0,max(v.co.y for v in verts),seat))
for v in verts:v.co=(v.co-origin)*1.54
obj.data.update()
if obj.data.has_custom_normals:
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
print('bounds',[(min(v.co[i] for v in verts),max(v.co[i] for v in verts)) for i in range(3)])
print('hand',[(min(v.co[i] for v in hand),max(v.co[i] for v in hand)) for i in range(3)])
assert min(v.co.z for v in verts)>-.001
for lo,hi in [(-.61,-.51),(-.23,-.11),(-.1,.05),(.3,.4)]:
    assert min(v.co.z for v in verts if lo<v.co.x<hi)<.002, 'Missing floor contact'
# Copy the embedded JPEGs byte-for-byte.
raw=source.read_bytes()
size=struct.unpack_from('<I',raw,12)[0]
doc=json.loads(raw[20:20+size])
for image in doc['images']:
    view=doc['bufferViews'][image['bufferView']]
    start=size+28+view.get('byteOffset',0)
    suffix={'normal':'Normal','basecolor':'','rm':'Mask'}[image['name'].split('_')[-1]]
    (dest/(name+suffix+'.jpg')).write_bytes(raw[start:start+view['byteLength']])
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(Path.cwd()/'ArtSource/Moss/ChainedPrisoner.blend'))
obj.data.materials.clear()
bpy.ops.export_scene.fbx(filepath=str(dest/(name+'.fbx')),object_types={'MESH'},bake_space_transform=True,bake_anim=False)

# Run with Blender's background Python, after Descent.py exports the relief.
# Dimensions in metres. The same module meets the wall from either direction.
import bpy, bmesh, numpy as np
from pathlib import Path

project = Path(__file__).resolve().parents[2]
kit = project/'Assets/Resources/Undercroft'
out = kit
bpy.ops.wm.read_factory_settings(use_empty=True)

def read(file):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.fbx(filepath=str(file))
    obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
    m=bmesh.new()
    m.from_mesh(obj.data)
    m.transform(obj.matrix_world)
    bpy.data.objects.remove(obj,do_unlink=True)
    return m

def cut(m,point,normal,discard=False):
    bmesh.ops.bisect_plane(m,geom=m.verts[:]+m.edges[:]+m.faces[:],dist=.000002,
        plane_co=point,plane_no=normal,clear_outer=discard)

def both_sides(m,name):
    # Keep the carved surface, not the flat backing. Weld the mirrored soffit.
    part=bmesh.ops.duplicate(m,geom=m.verts[:]+m.edges[:]+m.faces[:])['geom']
    for v in part:
        if isinstance(v,bmesh.types.BMVert):v.co.y=-v.co.y
    bmesh.ops.reverse_faces(m,faces=[f for f in part if isinstance(f,bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(m,verts=[v for v in m.verts if abs(v.co.y)<.00001],dist=.00001)
    bmesh.ops.triangulate(m,faces=list(m.faces))
    m.normal_update()
    mesh=bpy.data.meshes.new(name)
    m.to_mesh(mesh)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    print('STONE',name,len(mesh.polygons),obj.dimensions[:])
    m.free()
    return obj

# Keep the exact wall UV islands on the surviving stones, including the bevels.
# A pointed relieving arch hidden inside the carved ring leaves a clear bore.
wall=read(project/'Assets/Art/Kit/Wall_04.fbx')
for v in wall.verts:
    v.co.y-=.018
    v.co.x*=1.006
    v.co.z=v.co.z*1.004-.005
cut(wall,(0,0,0),(0,1,0),True)
profile=[(0,2.595),(.43,2.424),(.76,2.18),(.975,1.91),(1.052,1.64)]
planes=[(1,0,1.052)]
for (x,z),(x1,z1) in zip(profile,profile[1:]):
    slope=(z-z1)/(x1-x)
    planes.append((slope,1,z+x*slope))
for a,b,h in planes:
    for s in (-1,1):cut(wall,(s*h/a,0,0),(s*a,0,b))
def inside(p):
    return all(a*abs(p.x)+b*p.z<h+.000001 for a,b,h in planes)
bmesh.ops.delete(wall,geom=[f for f in wall.faces if inside(f.calc_center_median())],context='FACES')
both_sides(wall,'Spandrels')

# Raise the hanging keystone to leave headroom for the standing capsule.
ring=read(kit/'Underway.fbx')
cut(ring,(0,.069,0),(0,1,0),True)
cut(ring,(0,0,.106),(0,0,-1),True)
for v in ring.verts:
    x,y,z=v.co
    v.co=(3.84*x, (y-.069)*3.64, min(z-.111,.569)*3.706+max(0,z-.68)*2.736)
for f in ring.faces:f.smooth=True
both_sides(ring,'Gargoyle')
bpy.context.view_layer.update()
bpy.ops.export_scene.fbx(filepath=str(out/'Crossing.fbx'),object_types={'MESH'},bake_space_transform=True,
                        add_leaf_bones=False,bake_anim=False,use_triangles=True)

# Bake a separate mineral albedo from the relief's crevices and the actual
# cobble palette. The dungeon shader adds its world-space patina in game.
def pixels(path):
    img=bpy.data.images.load(str(path))
    buf=np.zeros(img.size[0]*img.size[1]*4,dtype=np.float32)
    img.pixels.foreach_get(buf)
    return buf.reshape(img.size[1],img.size[0],4)[:,:,:3]
src=pixels(kit/'Underway.jpg')
stone=pixels(project/'Assets/Art/Models/Textures/Wall_Plain.002_Bake1_PBR_Diffuse.png')
palette=np.median(stone[stone.max(2)>.02],axis=0)
lum=src@np.array([.24,.64,.12])
wear=np.maximum(.001,lum/.23)
rng=np.random.default_rng(9204)
def noise(n):
    h,w=lum.shape
    values=rng.normal(size=(n,n))
    def grid(k):
        xs=np.arange(k)*n/k
        a=xs.astype(int)
        f=xs-a
        return a,(a+1)%n,f*f*(3-2*f)
    a,b,r=grid(w)
    c,d,t=grid(h)
    rows=values[:,a]*(1-r)+values[:,b]*r
    return rows[c]*(1-t[:,None])+rows[d]*t[:,None]
fleck=.046*noise(42)+.06*noise(164)+.06*noise(480)+.04*noise(1024)
tint=palette*1.59+np.clip((wear-.92)*.017,-.014,.022)[:,:,None]*np.array([1,.39,.02])
pigment=tint*(wear**1.11*(1+fleck))[:,:,None]
result=bpy.data.images.new('Fretted slate',width=src.shape[1],height=src.shape[0],alpha=False,float_buffer=True)
result.pixels.foreach_set(np.dstack([np.clip(pigment,0,1),np.ones_like(lum)]).astype(np.float32).ravel())
scene=bpy.context.scene
scene.view_settings.view_transform='Standard'
scene.render.image_settings.file_format='JPEG'
scene.render.image_settings.quality=97
scene.render.image_settings.color_mode='RGB'
result.save_render(str(out/'FrettedSlate.jpg'),scene=scene)

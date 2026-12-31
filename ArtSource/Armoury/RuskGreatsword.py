"""Blender 5.1, from the project root. Then run ArmouryBuilder.BuildRusk in Unity.
Lengths are metres along +Z, with the right hand at zero and a second grip
below it. The exported .heavy stream faces -Z like the other two-handed arms.
"""
from pathlib import Path
import math
import struct

import bpy
import bmesh
import numpy as np
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
art = root / 'Assets/Art/Armoury'
cache = root / 'Library/Armoury'
cache.mkdir(parents=True, exist_ok=True)
key = 'RuskGreatsword'
bpy.ops.wm.read_factory_settings(use_empty=True)
bm = bmesh.new()
steel, edge, iron, gold, glint, wrap, garnet, well = range(8)


def panel(points, finish):
    f = bm.faces.new(points)
    f.material_index = finish


def rings(sections, bands):
    """Swept solids. Each band is a separate finish around the same profile."""
    loops = [[bm.verts.new(p) for p in r] for r in sections]
    for a, b in zip(loops, loops[1:]):
        for j in range(len(a)):
            panel((a[j-1], a[j], b[j], b[j-1]), bands[(j-1) % len(bands)])
    panel(loops[0], bands[0])
    panel(loops[-1], bands[0])


def lathe(profile, finish, sides=12, shift=0., centre=None):
    def point(h, r, i):
        a = math.tau * (i + shift) / sides
        x, y = math.cos(a)*r, math.sin(a)*r
        return (x, y, h) if centre is None else (h, x, y + centre)
    rings([[point(h, r, i) for i in range(sides)] for h, r in profile], [finish])


# Hollow grind, silver edges and a double gilt thread through the fuller.
section = [(0, .0105), (.25, .0105), (.28, .014), (.32, .014), (.36, .018),
           (.67, .015), (.71, .014), (1, .0013)]
profile = [(-y, d) for y, d in section[:0:-1]] + section
bands = [iron, steel, gold, steel, steel, glint, edge]
blade = []
for z, half, bevel in [(.158,.055,1),(.253,.067,1),(.303,.061,1),(.377,.060,1),
                        (1.018,.050,.92),(1.145,.046,.85),(1.272,.009,.23),(1.293,.0007,.025)]:
    points = [(x*bevel,y*half,z) for y,x in profile]
    blade.append(points+[(-x,y,h) for x,y,h in reversed(points)])
rings(blade, bands[::-1]+bands+[edge])

# The guard rises into hooked, stepped teeth like a portcullis. Raised gilt
# ribs catch torchlight along both shoulders, over a burnished iron core.
for sign in (-1, 1):
    arm = []
    for x, z, thick, deep in [(0,.169,.031,.029),(.065,.169,.025,.027),
                              (.129,.184,.020,.022),(.151,.194,.019,.022),
                              (.155,.195,.023,.026),(.171,.206,.023,.026),
                              (.191,.233,.014,.016),(.205,.270,.002,.002)]:
        arm.append([(u*thick,x*sign,z+v*deep) for u,v in
            [(-.68,-1),(.68,-1),(1,-.58),(1,-.29),(1,.29),(1,.58),(.68,1),
             (-.68,1),(-1,.58),(-1,.29),(-1,-.29),(-1,-.58)]])
    rings(arm,[gold,glint,iron,gold,iron,glint,gold,glint,iron,gold,iron,glint])

lathe([(-.187,.019),(-.122,.017),(-.084,.022),(.002,.019),(.113,.023)],wrap)
for i in range(17):
    z = -.175 + i*.017
    # Rolled lips of overlapping wine red leather strips.
    r = .023-.004*abs(math.sin((z+.085)*19))
    lathe([(z-.009,r-.001),(z+.004,r+.001),(z+.008,r-.001)],wrap)
for h in [-.171,-.043,-.035,.101,.116]:
    lathe([(h-.005,.023),(h-.002,.026),(h+.003,.026),(h+.006,.023)],gold)
lathe([(.119,.022),(.137,.035),(.188,.041),(.215,.030)],iron)
lathe([(-.257,.012),(-.243,.033),(-.218,.043),(-.181,.033),(-.172,.023)],gold,8)
lathe([(-.237,.039),(-.218,.046),(-.202,.041)],iron,8)
for h in [-.239,-.199]:
    lathe([(h-.004,.036),(h,.041),(h+.004,.038)],glint,8)

# Coin medallion with raised rings and a recessed keyhole on both faces.
lathe([(-.037,.056),(-.023,.068),(.023,.068),(.037,.056)],gold,12,0,.174)
lathe([(-.040,.047),(-.036,.053),(.036,.053),(.040,.047)],iron,12,0,.174)
lathe([(-.044,.037),(-.039,.041),(.039,.041),(.044,.037)],glint,12,0,.174)
lathe([(-.046,.014),(.046,.014)],well,14,0,.184)
rings([[(x,y,z) for y,z in [(-.012,.146),(.012,.146),(.006,.180),(-.006,.180)]]
       for x in [-.046,.046]], [well])
lathe([(-.044,.018),(-.038,.024),(.038,.024),(.044,.018)],garnet,8,0,-.218)

# Mirror the acanthus on the Warden's breastplate. The tapered gold leaves
# sit in the recessed central channel rather than protruding through the grind.
def leaf(points):
    for sign in (-1,1):
        rings([[(d*sign,y-w,z),(d*sign,y+w,z),((d+.0017)*sign,y,z)]
               for y,z,w in points for d in [.01035]], [gold,glint, gold])


leaf([(0,.221,.0025),(0,.251,.007),(0,.274,.003),(0,.440,.0015),(0,.516,.00015)])
for side in [-1,1]:
    for j in range(4):
        z = .270+j*.044
        a = .84-j*.085
        leaf([(side*y*a,z+t,w*a) for y,t,w in
              [(.001,0,.001),(.007,.017,.0034),(.012,.030,.003),(.014,.046,.0003)]])
for z in [.525,.567,.695,.824,.944]:
    leaf([(0,z-.023,.0002),(0,z,.006),(0,z+.024,.0002)])

bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
bmesh.ops.triangulate(bm,faces=bm.faces[:])
mesh = bpy.data.meshes.new(key)
bm.to_mesh(mesh)
bm.free()
mesh.update()
uv = mesh.uv_layers.new()
# Project each face along its dominant axis. Material bands have generous
# gutters so even mip mapped metal edges stay clean at a distance.
for f in mesh.polygons:
    axes = sorted(range(3),key=lambda d:abs(f.normal[d]))[:2]
    a,b = sorted(axes)
    for i in f.loop_indices:
        v = mesh.vertices[mesh.loops[i].vertex_index].co
        u = .5+v[a]*(1.86 if a==1 else 8.)
        uv.data[i].uv=((f.material_index+u)/8,.5+(v[b]-.52)*.62 if b==2 else .5+2*v[b])

# A fine hammered grain, interrupted grind lines and darker low spots.
# Generate in sRGB byte space, with linear normal and metal/roughness maps.
rng = np.random.default_rng(9914)
h,w = 1024,1024
def noise(size):
    n = rng.normal(size=(h//size+1,w//size+1))
    i,j = np.indices((h,w))/size
    a,b = i.astype(int),j.astype(int)
    s,t = i-a,j-b
    s,t = s*s*(3-2*s),t*t*(3-2*t)
    return (1-s)*((1-t)*n[a,b]+t*n[a,b+1])+s*((1-t)*n[a+1,b]+t*n[a+1,b+1])

fine = noise(1)
grain = noise(4)
pits = np.maximum(0, -grain - .95)
blot = .6*noise(16)+.45*noise(32)
brush = rng.normal(size=(1,w))*.02
table = np.array([(112,123,143),(188,196,212),(49,45,57),(176,109,48),
                  (226,163,82),(92,27,29),(159,19,29),(29,16,14)])/255
base = table[np.arange(w)//128]
rgb = base[None,:,:]*(1.+.080*blot+.047*grain+.016*fine-.15*pits+brush)[:,:,None]
dy,dx = np.gradient(.026*fine+.060*grain-.13*pits+.22*blot)
norm = np.stack([-dx,-dy,np.ones_like(dx)],axis=-1)
norm = norm/np.linalg.norm(norm,axis=2)[:,:,None]*.5+.5
rm = np.ones_like(norm)
rm[:,:,1]=np.repeat([.44,.30,.65,.43,.36,.84,.23,.78],128)+.05*blot+.08*pits
rm[:,:,2]=np.repeat([.78,.84,.69,.80,.84,.05,.08,.12],128)
for channel,data in [('basecolor',rgb),('normal',norm),('rm',rm)]:
    img=bpy.data.images.new(key+'_'+channel,width=w,height=h,alpha=False)
    img.colorspace_settings.name='Non-Color'
    rgba = np.ones((h,w,4),dtype=np.float32)
    rgba[:,:,:3] = np.clip(data,0,1)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw=str(art/(key+'_'+channel+'.jpg'))
    img.file_format='JPEG'
    img.save()

verts,indices={},[]
for f in mesh.polygons:
    for i in reversed(f.loop_indices):
        x,y,z=mesh.vertices[mesh.loops[i].vertex_index].co
        nx,ny,nz=f.normal
        vertex=(x,y,-z,nx,ny,-nz,*uv.data[i].uv)
        indices.append(verts.setdefault(vertex,len(verts)))
assert 0<len(verts)<65536
with (cache/(key+'.heavy')).open('wb') as out:
    out.write(struct.pack('<II',len(verts),len(indices)))
    for v in verts:
        out.write(struct.pack('<8f',*v))
    out.write(struct.pack('<%dH' % len(indices),*indices))
print(key,len(verts),'verts,',len(indices)//3,'triangles')

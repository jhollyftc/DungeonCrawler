"""Blender 5.1 background, run from the Unity project root. Dimensions in metres."""
import bpy
from math import sin, cos, pi, tau
from mathutils import Vector, Euler
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
out = Path.cwd()/'Assets/Resources/Undercroft'
v, f, colors = [], [], []
bronze=(.55,.28,.105)
gold=(.89,.6,.24)
dark=(.085,.058,.05)
patina=(.115,.38,.325)
turquoise=(.35,.88,.79)
stone=(.33,.39,.39)
pale=(.65,.65,.56)
inside=(.116,.16,.16)

def lathe(rows, n=32, offset=(0,0,0), angle=(0,0,0), flute=0):
    rot=Euler(angle).to_matrix()
    prev=None
    for radius,h,col in rows:
        start=len(v)
        for i in range(n):
            a=tau*i/n
            r=radius*(1+flute*cos(8*a))
            v.append(Vector(offset)+rot@Vector((r*cos(a),r*sin(a),h)))
            if prev is None: continue
            j=(i+1)%n
            f.append((prev+i,prev+j,start+j,start+i))
            colors.append(tuple(min(1,x*(.95+.055*cos(7*a+.35))) for x in col)+(1,))
        prev=start

def rim(r,z,w,h,col):
    lathe([(r+w*cos(tau*i/8),z+h*sin(tau*i/8),col) for i in range(9)],40)

def jewel(x,y,z,r,c=turquoise):
    lathe([(r,0,bronze),(r,.004,gold),(.69*r,.006,gold),(0,.013,c)],6,(x,y,z))

def save(name):
    m=bpy.data.meshes.new(name)
    m.from_pydata(v,[],f)
    m.update()
    tint=m.color_attributes.new(name="Tint",type="BYTE_COLOR",domain='CORNER')
    for p in m.polygons:
        for i in p.loop_indices: tint.data[i].color_srgb=colors[p.index]
    bpy.context.collection.objects.link(bpy.data.objects.new(name,m))
    export(name)
    v.clear(); f.clear(); colors.clear()

def export(name):
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),object_types={'MESH'},bake_space_transform=True,bake_anim=False,colors_type='SRGB',add_leaf_bones=False)
    print(name,sum(len(o.data.vertices) for o in bpy.context.scene.objects if o.type=='MESH'),'vertices')
    bpy.ops.wm.read_factory_settings(use_empty=True)

# Fluted serpentine bowl, inlaid brass foot and a turned pestle resting against the lip.
lathe([(0,0,dark),(.116,0,dark),(.126,.011,bronze),(.126,.024,gold),(.097,.038,bronze),
       (.094,.05,patina),(.133,.097,stone),(.16,.167,stone),(.16,.19,patina),(.149,.205,gold),
       (.134,.199,pale),(.132,.17,inside),(.106,.107,inside),(.07,.078,inside),(0,.068,inside)],48,flute=.024)
for r,z,w,h,c in [(.104,.055,.009,.008,gold),(.159,.159,.007,.005,bronze),(.16,.188,.009,.009,gold)]:
    rim(r,z,w,h,c)
for i in range(12):
    a=tau*i/12
    lathe([(0,-.034,bronze),(.012,0,gold),(0,.034,gold)],5,(.14*cos(a),.14*sin(a),.119),(0,.37,a))
lathe([(0,0,inside),(.038,.009,stone),(.05,.04,pale),(.031,.083,stone),(.022,.23,pale),
       (.029,.234,bronze),(.029,.249,gold),(.024,.252,patina),(.031,.36,patina),(.039,.366,bronze),
       (.039,.381,gold),(.024,.394,bronze),(0,.4,pale)],16,(-.047,.005,.07),(0,.77,-.21))
save('ApothecaryMortar')

# A salvaged water valve. Three inlaid rings around a pierced, square drive.
rim(.209,.038,.025,.023,bronze)
rim(.206,.058,.012,.006,patina)
for r in [.193,.222]: rim(r,.053,.005,.006,gold)
lathe([(.03,.001,dark),(.071,.001,dark),(.081,.038,bronze),(.074,.071,gold),(.062,.073,patina),
       (.056,.088,bronze),(.03,.088,gold),(.03,.001,dark)],16)
for i in range(8):
    a=tau*i/8
    lathe([(.023,.057,bronze),(.024,.086,gold),(.015,.096,bronze),(.012,.157,patina),(.024,.184,gold),
           (.025,.206,bronze)],8,(0,0,.037),(0,pi/2,a))
    jewel(.208*cos(a),.208*sin(a),.061,.016)
    if i%2==0: jewel(.064*cos(a),.064*sin(a),.073,.009)
save('SluiceWheel')

# Repeated fitting on the bench, scales, spring and anvil.
lathe([(0,0,dark),(.132,0,dark),(.136,.01,bronze),(.124,.02,gold),(.11,.018,bronze),(.105,.011,inside),(0,.011,dark)],12)
rim(.089,.011,.004,.003,bronze)
for i in range(4):
    a=tau*i/4
    jewel(.118*cos(a),.118*sin(a),.018,.01,gold)
save('Fitting')
lathe([(0,.011,dark),(.083,.011,dark),(.083,.035,bronze),(.073,.041,gold),(.065,.041,patina),(0,.041,patina)],12)
for i in range(8):
    a=tau*i/8
    jewel(.052*cos(a),.052*sin(a),.042,.01,gold)
jewel(0,0,.042,.031)
save('AssayDie')

# The Sanctuary desk and recovered tools are now exported by Alchemy.py.

# Lift the low pan, lower its opposite number. Keep the pans horizontal,
# the hanging chains vertical and the fulcrum in the same place.
bpy.ops.import_scene.fbx(filepath=str(out/'Balance.fbx'))
scale=next(o for o in bpy.context.scene.objects if o.type=='MESH')
world=scale.matrix_world
for vertex in scale.data.vertices:
    p=world@vertex.co
    if abs(p.x)>.07 and p.z>.17:
        weight=min(1,abs(p.x)/.305) if p.z>.536 else 1
        p.z+=.044*weight*(1 if p.x>0 else -1)
        vertex.co=world.inverted()@p
# Swapping the mesh in Unity reuses the original object's transform.
# Apply the FBX centimetre conversion before the second export.
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
export('TrueBalance')

# Iron reinforcing straps on the stationary case. Leave the lid clear.
for x in (-.212,.212):
    first=len(v)
    for depth,width,height,col in [(.215,.054,.165,inside),(.273,.054,.165,bronze),
                                   (.282,.041,.151,gold),(.285,.034,.143,stone)]:
        start=len(v)
        for u,w in [(-1,-.75),(-.64,-1),(.64,-1),(1,-.75),(1,.75),(.64,1),(-.64,1),(-1,.75)]:
            v.append((x+u*width,-depth,.236+w*height))
        if start!=first:
            for i in range(8):
                j=(i+1)%8
                f.append((start-8+i,start-8+j,start+j,start+i))
                colors.append(col+(1,))
    f.append(tuple(range(start,start+8)))
    colors.append((.19,.2,.23,1))
    for z in (.132,.236,.34):
        lathe([(.022,0,dark),(.022,.005,bronze),(.015,.012,gold),(0,.016,patina if z==.236 else gold)],
              6,(x,-.285,z),(pi/2,0,0))
save('CacheBands')

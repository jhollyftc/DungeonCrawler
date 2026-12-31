"""Blender 5.1 from the project root. Optionally append -- <textured GLB>.
Blender looks down +Y at the character. Fit to the armored guard's original
skin bind, which differs from both its serialized stance and humanoid avatar.
"""
import bpy, bmesh, sys
from pathlib import Path
from mathutils import Vector
from math import radians

root=Path.cwd()
folder=root/'ArtSource/Moss'
out=root/'Assets/Art/Characters/Rusk'
out.mkdir(parents=True, exist_ok=True)
source=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else Path.home()/'Downloads/Rusk.glb'
sys.path.insert(0,str(folder))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.import_scene.gltf(filepath=str(source),merge_vertices=True)
body,=(o for o in bpy.context.scene.objects if o.type=='MESH')
body.name=body.data.name="Rusk"
bpy.context.view_layer.objects.active=body
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
color,=(im for im in bpy.data.images if 'basecolor' in im.name.lower())
(out/'Rusk.png').write_bytes(color.packed_file.data)
base=Vector([(min(c)+max(c))*.5 if i<2 else min(c) for i,c in enumerate(zip(*body.bound_box))])
height=body.dimensions.z
for v in body.data.vertices:v.co=(v.co-base)/height
body.data.update()

# Split by connected part before fitting. The three keys, rolled rims, clasp,
# shoulder lames and knee shells must rotate as metal, not stretch like cloth.
bm=bmesh.new()
bm.from_mesh(body.data)
bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=1e-6)
def components():
    for v in bm.verts:
        if v.tag:continue
        todo=[v]
        v.tag=True
        group=[]
        while todo:
            p=todo.pop()
            group.append(p)
            for e in p.link_edges:
                other=e.other_vert(p)
                if not other.tag:
                    other.tag=True
                    todo.append(other)
        yield group
def region(group):
    pts=[p.co for p in group]
    a,b,c=[(min(col),max(col)) for col in zip(*pts)]
    x,y,z=[sum(col)*.5 for col in (a,b,c)]
    ax=abs(x)
    if ax>.407 and min(abs(a[0]),abs(a[1]))>.38:return 'grip'
    if c[0]>.866:return 'skull'
    if c[1]>.90:return 'neck'
    if c[1]<.15:return 'boot'
    if c[1]<.42 and c[0]>.26 and ax>.034:return 'knee'
    if a[0]<-.12 and a[1]>.12:return 'torso' if c[0]>.50 else 'legs'
    if x>.01 and b[1]<-.039 and c[0]>.47 and c[1]<.61:return 'keys'
    if c[1]<.62:
        if ax>.068 and a[0]*a[1]>0 and b[1]-b[0]>.11:return 'tasset'
        return 'skirt' if c[0]<.46 else 'belt'
    if c[1]<.67:return 'belt'
    if c[1]>.83 and y<-.019 and ax<.091:return 'clasp'
    if c[1]>.818 and ax>.10 and b[1]-b[0]>.10:return 'pauldron'
    if ax>.29:return 'bracer'
    if ax>.15:return 'upperarm'
    return 'chest'
parts=[(region(group),group) for group in components()]
# Use the two pre-curled hand meshes from the armed character. These grips
# already fit the exact sword and shield handles and stay on the dropped rig.
bmesh.ops.delete(bm,geom=[p for kind,g in parts if kind=='grip' for p in g],context='VERTS')
bm.verts.index_update()
regions={p.index:kind for kind,g in parts if kind!='grip' for p in g}
bm.to_mesh(body.data)
bm.free()
bpy.context.view_layer.update()
print('bbox',base,body.dimensions,body.bound_box[0][:])
from RuskCape import build_cape
cape=build_cape(body,out)

def sat(t):return max(0,min(1,t))
def ease(a,b,x):
    t=sat((x-a)/(b-a))
    return t*t*(3-2*t)
def curve(z,points):
    for (a,low),(b,high) in zip(points,points[1:]):
        if z<=b:return low+(high-low)*sat((z-a)/(b-a))
    return points[-1][1]
def mix(a,b,f):
    return {a:1-f,b:f}

# The target has slightly flexed knees, a curved spine and wrists in front
# of the elbows. Rest positions in metres, negative Y towards the player.
joints={}
def joint(name,parent,x,y,z):joints[name]=(parent,Vector((x,y,z)))
joint('Hips',None,.007,.047,.984)
joint('Spine','Hips',.007,.075,1.150)
joint('Spine1','Spine',.007,.083,1.298)
joint('Spine2','Spine1',.007,.140,1.439)
joint('Neck','Spine2',.007,.114,1.633)
joint('Head','Neck',.007,.088,1.733)
for side,s in [('Left',1),('Right',-1)]:
    joint(side+'Arm','Spine2',.013+s*.213,.098,1.613)
    joint(side+'ForeArm',side+'Arm',.007+s*.521,.107,1.573)
    joint(side+'Hand',side+'ForeArm',.004+s*.800,.03,1.571)
    joint(side+'UpLeg','Hips',.007+s*.152,.04,.99)
    joint(side+'Leg',side+'UpLeg',.007+s*.137,-.099,.599)
    joint(side+'Foot',side+'Leg',.007+s*.142,.055,.155)
    joint(side+'ToeBase',side+'Foot',.007+s*.152,-.113,.019)
    joint(side+'Plate','Spine2',.013+s*.213,.098,1.613)
joint('Keys','Hips',.127,-.163,1.111)
for col in range(3):
    for row in range(5):
        parent='Spine2' if row==0 else f'Fold{col}{row-1}'
        joint(f'Fold{col}{row}',parent,.007+(col-1)*.32,.29,1.48-.243*row)

def upper(v):
    x,y,z=v
    return Vector((.007+2.05*x,2*y+.022,1.571+1.97*(z-.772)))
def mapping(v,kind):
    x,y,z=v
    ax=abs(x)
    s=1 if x>0 else -1
    side='Left' if s>0 else 'Right'
    p=upper(v)
    if kind=='skull':
        p.y-=.041
        p.z+=.007
        return p,{'Head':1}
    if kind=='neck':
        p.y-=.041*ease(.82,.90,z)
        return p,mix('Neck','Head',ease(.825,.885,z))
    if kind=='pauldron':
        return p,{side+'Plate':1}
    if kind=='clasp':
        return p,{'Spine2':1}
    if kind in ('bracer','upperarm') or kind=='torso' and ax>.105 and z>.696:
        # Match the guard's wrist socket, extending the bracer rim perceptibly
        # beyond the wrist so the existing weapon grip can flex inside it.
        p.x=.007+s*curve(ax,[(0,0),(.115,.235),(.265,.521),(.404,.835),(.43,.86)])
        p.z-=.019*ease(.142,.254,ax)
        p.y+=.009*ease(.135,.236,ax)-.079*ease(.26,.399,ax)
        if kind=='bracer':return p,{side+'ForeArm':1}
        if kind=='upperarm':return p,{side+'Arm':1}
        return p,mix('Spine2',side+'Arm',ease(.107,.183,ax)*ease(.696,.744,z))
    if kind in ('torso','chest'):
        if z>.717:return p,{'Spine2':1}
        p.z-=.018*ease(.712,.599,z)
        if z>.664:return p,mix('Spine1','Spine2',ease(.664,.717,z))
        return p,mix('Spine','Spine1',ease(.596,.664,z))
    if kind=='belt':return p-Vector((0,0,.018)),{'Spine':1}
    if kind in ('keys','skirt','tasset'):
        p.z-=.018
        if kind=='keys':
            p.y-=.045
            return p,{'Keys':1}
        if kind=='tasset':
            return p,mix('Hips',side+'UpLeg',.49)
        return p,{'Hips':1}
    # Lower body shell includes both legs. Map each side to its own
    # knee and ankle pivot, sharing the pelvis only above the hip crease.
    p.z=curve(z,[(0,.005),(.091,.1547),(.348,.599),(.553,.991),(.6,1.214)])
    p.y=curve(z,[(0,.047),(.092,.055),(.348,-.099),(.553,.040),(.60,.048)])+1.9*(y-.019)
    p.x=.007+s*(1.89*ax-.035*ease(.347,.092,z))
    if kind=='boot':
        p.z+=.08*y
        p.y=.055+1.74*(y-.019)
        return p,mix(side+'Foot',side+'ToeBase',ease(-.048,-.108,y))
    if kind=='knee':return p,mix(side+'UpLeg',side+'Leg',.66)
    if z>.451:return p,mix(side+'UpLeg','Hips',ease(.46,.55,z))
    if z<.18:return p,mix(side+'Foot',side+'Leg',ease(.074,.127,z))
    return p,mix(side+'UpLeg',side+'Leg',ease(.389,.317,z))

def mantle(v):
    p=upper(v)
    x,y,z=v
    if z>.771:
        # Front gathers follow the clasp. Only the outer folds ride the
        # independently pivoted pauldrons.
        side='Left' if x>0 else 'Right'
        return p,mix('Spine2',side+'Plate',ease(.087,.147,abs(x))*(1-ease(.036,.137,y)))
    # Bilinear skinning over five rows and three independently trailing edges.
    u=sat(.5+p.x/.65)*2
    t=sat((1.538-p.z)/1.19)*5
    col=min(1,int(u))
    row=min(4,int(t))
    weights={}
    for c,a in [(col,1-(u-col)),(col+1,u-col)]:
        for r,b in [(row,1-(t-row)),(row+1,t-row)]:
            name=f'Fold{c}{r-1}' if r else 'Spine2'
            weights[name]=weights.get(name,0)+a*b
    return p,weights

bpy.ops.object.select_all(action='DESELECT')
rig=bpy.data.armatures.new('Rusk')
arm=bpy.data.objects.new('RuskRig',rig)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active=arm
arm.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for name,(parent,anchor) in joints.items():
    bone=rig.edit_bones.new(name)
    bone.head=anchor
    tip=next((point for child,(n,point) in joints.items() if n==name),None)
    bone.tail=tip if tip else anchor+Vector((0,0,-.10 if name.startswith('Fold') else .06))
    if parent:bone.parent=rig.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')
for obj in (body,cape):
    groups={name:obj.vertex_groups.new(name=name) for name in joints}
    for v in obj.data.vertices:
        position,weights=mapping(v.co,regions[v.index]) if obj==body else mantle(v.co)
        v.co=position
        for name,weight in weights.items():
            if weight>0:groups[name].add([v.index],weight,'REPLACE')
    obj.data.update()
    obj.parent=arm
    obj.modifiers.new('Armor' if obj==body else 'Drape','ARMATURE').object=arm
    obj.select_set(True)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Rusk.blend'))
for obj in (body,cape):obj.data.materials.clear()
bpy.ops.export_scene.fbx(filepath=str(out/'RuskRig.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},
    add_leaf_bones=False,bake_anim=False,axis_up='Y',axis_forward='-Z',use_armature_deform_only=True)

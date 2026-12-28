import bpy, os, mathutils as mu
from pathlib import Path
root=Path(__file__).resolve().parents[2]/"AssetReview/Armoury/Tripo"
root.mkdir(exist_ok=True,parents=True)
if not bpy.app.background: raise RuntimeError("Run this script in background Blender.")
src=Path(os.getenv("FORGOTTEN_GLB",Path.home()/"Documents/Forgotten/GLB Models"))
out=Path(__file__).resolve().parent/"Restored"
def openprop(key,old=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str((src if old else out)/(key+'.glb')))
    return [o for o in bpy.context.scene.objects if o.type=='MESH']
def render(name,centre,eye,width,w,h,up=None,samples=3):
    sc=bpy.context.scene
    sc.render.engine='CYCLES';sc.cycles.samples=samples;sc.cycles.max_bounces=2
    sc.cycles.use_denoising=True;sc.render.resolution_percentage=100
    sc.render.resolution_x=w;sc.render.resolution_y=h;sc.render.filepath=str(root/(name+'.png'))
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
    world=bpy.data.worlds.new("Studio");sc.world=world
    if not world.node_tree:world.use_nodes=True
    bg=world.node_tree.nodes.get("Background"); bg.inputs[0].default_value=(.58,.66,.84,1);bg.inputs[1].default_value=.65
    nt=world.node_tree;nodes=nt.nodes
    mix=nodes.new('ShaderNodeMixShader')
    nt.links.new(nodes.new('ShaderNodeLightPath').outputs[0],mix.inputs[0])
    nt.links.new(bg.outputs[0],mix.inputs[1])
    bg2=nodes.new('ShaderNodeBackground');bg2.inputs[0].default_value=(.035,.045,.064,1)
    nt.links.new(bg2.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],nodes.get('World Output').inputs['Surface'])
    eye=mu.Vector(eye).normalized()
    if up:
        x=mu.Vector(up).cross(eye).normalized()
        rot=mu.Matrix([x,eye.cross(x),eye]).transposed().to_quaternion()
    else: rot=(-eye).to_track_quat('-Z','Y')
    centre=mu.Vector(centre)
    bpy.ops.object.camera_add(location=centre+eye*3)
    cam=bpy.context.object;cam.rotation_euler=rot.to_euler()
    sc.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=width*max(1,h/w)
    lights=[]
    for pos,power,tint,size in [((-1,1.35,1.3),72,(1,.87,.73),1.6),((1,-.35,.8),24,(.67,.84,1),1.0),((.6,.6,-1.25),60,(.84,.92,1),.8)]:
        pt=rot@mu.Vector(pos)
        bpy.ops.object.light_add(type='AREA',location=centre+pt)
        L=bpy.context.object;L.rotation_euler=(-pt).to_track_quat('-Z','Y').to_euler()
        L.data.energy=power;L.data.color=tint;L.data.shape='DISK';L.data.size=size;lights.append(L)
    bpy.ops.render.render(write_still=True)
    for l in lights+[cam]:bpy.data.objects.remove(l,do_unlink=True)

def render_campaign_sources(restored_only=False):
    # Show the complete original model next to each Unity first-person capture.
    original=['Sword_LastOath','Spear_Watchspike','Spear_Blackbriar','Spear_LongVigil',
              'Sabre_Reed','Sabre_Gloamhook','Greatsword','Halberd']
    repaired=['Axe_Bearded','Flail_Chapel','Rapier_Exile','Crossbow_Siege']
    for key in (repaired if restored_only else original+repaired):
        parts=openprop(key,key in original)
        bow=key=='Crossbow_Siege'
        eye=mu.Vector((-.44,-1,.43) if bow else (.19,-1,.035)).normalized()
        up=mu.Vector((-.12,0,1) if bow else (-1,0,.42 if key.startswith('Sabre') else .24))
        x=up.cross(eye).normalized()
        y=eye.cross(x)
        pts=[ob.matrix_world @ v.co for ob in parts for v in ob.data.vertices]
        def span(axis):
            return min(v.dot(axis) for v in pts),max(v.dot(axis) for v in pts)
        a,b=span(x)
        c,d=span(y)
        centre=(a+b)*.5*x+(c+d)*.5*y+sum(span(eye))*.5*eye
        render(key,centre,eye,max(b-a,(d-c)*2.45)*1.09,882,360,up=up,samples=5)

def showcase():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    def place(name,location,eye,up=(0,0,1)):
        bpy.ops.import_scene.gltf(filepath=str(out/(name+'.glb')))
        o,=[o for o in bpy.context.selected_objects if not o.parent]
        eye=mu.Vector(eye).normalized()
        x=mu.Vector(up).cross(eye).normalized()
        R=mu.Matrix([x,-eye,eye.cross(x)])
        o.rotation_mode="QUATERNION"
        o.rotation_quaternion=R.to_quaternion()
        bpy.context.view_layer.update()
        verts=[obj.matrix_world@v.co for obj in bpy.context.selected_objects if obj.type=='MESH' for v in obj.data.vertices]
        mid=mu.Vector([(min(v[i] for v in verts)+max(v[i] for v in verts))/2 for i in range(3)])
        o.location+=mu.Vector((location,0,0))-mid
    place("Crossbow_Siege",-.493,(-.62,-.66,1.30))
    place("Rapier_Exile",.085,(.31,-1,.05))
    place("Flail_Chapel",.398,(.32,-1,.04))
    place("Axe_Bearded",.772,(.24,-1,.045))
    render("Armoury",(0,0,0),(0,-1,.0),1.97,1670,1050,samples=10)
import sys
if '--campaign' in sys.argv:
    render_campaign_sources('--restored-only' in sys.argv)
    sys.exit(0)
showcase()
openprop('Crossbow_Siege')
render('BowAbove',(0,0,.20),(0,0,1),1.11,820,800,(0,1,0))
render('BowSide',(0,0,.20),(0,-1,.02),1.1,1000,435)
openprop('Rapier_Exile')
render('RapierSide',(0,0,.5),(1,0,0),.73,576,848)
openprop('Crossbow_Siege',False)
render('top',(.174,0,.052),(0,0,1),.955,900,800,(0,1,0))
render('side',(.174,0,-.008),(0,-1,.02),.955,1000,360)
render('Stock',(.174,0,.046),(-1,.02,.245),.86,900,590)
render('three',(.195,0,.01),(-.62,-.66,1.3),1.03,1024,840,samples=8)
obs=list(bpy.context.scene.objects)
for o in obs:
    if o.type=='MESH' and o.data.shape_keys:
        o.data.shape_keys.key_blocks['Draw'].value=1
bpy.context.view_layer.update()
render("Draw",(.195,0,.01),(-.62,-.66,1.3),1.03,1024,840,samples=8)
openprop('Rapier_Exile',False)
render('rapier',(.005,0,.44),(.16,-1,.025),.31,360,1380)
render('basket',(.005,0,.033),(.21,-1,.13),.284,700,748,samples=8)
render('basketback',(.005,0,.005),(.73,1,.36),.255,600,560,samples=8)
openprop('Flail_Chapel',False)
render('Flail',(.0,0,.312),(.24,-1,.12),.28,320,1160)
openprop('Axe_Bearded',False)
render('Axe',(-.054,0,.165),(.24,-1,.03),.39,454,970)

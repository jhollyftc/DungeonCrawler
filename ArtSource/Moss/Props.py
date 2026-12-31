"""Assemble the small movable parts in their rest poses for editing in Blender."""
from pathlib import Path
import bpy as b
from math import radians
b.ops.wm.read_factory_settings(use_empty=True)
b.context.preferences.filepaths.save_version=0
root=Path.cwd()
def setpiece(label,position):
    c=b.data.collections.new(label)
    b.context.scene.collection.children.link(c)
    parent=b.data.objects.new(label,None)
    c.objects.link(parent)
    parent.location=position
    def piece(name,local,roll=0):
        b.ops.import_scene.fbx(filepath=str(root/'Assets/Resources/Moss'/(name+'.fbx')))
        for obj in list(b.context.selected_objects):
            if obj.type!='MESH':continue
            for prev in list(obj.users_collection):prev.objects.unlink(obj)
            c.objects.link(obj)
            obj.parent=parent
            obj.location=local
            obj.rotation_euler.y+=radians(roll)
            obj.name=name
            mat=b.data.materials.new(name+' tint')
            mat.use_nodes=True
            graph=mat.node_tree
            tint=graph.nodes.new('ShaderNodeVertexColor')
            tint.layer_name=obj.data.color_attributes[0].name
            tint.location=(-510,330)
            graph.links.new(tint.outputs[0],graph.nodes.get('Principled BSDF').inputs[0])
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    return piece
piece=setpiece('The unnamed guard',(-2,0,1.13))
piece('Wicket',(0,0,0))
piece('PassageBolt',(0,0,0))
piece=setpiece('Orra',(-.94,0,0))
piece('AssayPost',(0,0,0))
piece('Pans',(0,0,1.115),14)
piece('Impression',(0,-.17,.641))
piece=setpiece('Tovin',(.25,0,0))
piece('ServingHatch',(0,0,0))
for x in [-.214,.214]:piece('PottersBowl',(x,0,.752))
piece=setpiece('Merrit',(.28,-.78,0))
piece('Manacle',(-.21,0,0))
piece('TinCup',(.43,0,0))
piece=setpiece('Tom and Ada',(1.65,0,0))
piece('TransferRail',(0,0,1.2))
b.ops.object.select_all(action='DESELECT')
for area in b.context.screen.areas:
    if area.type=='VIEW_3D':
        v=area.spaces.active
        v.shading.color_type='VERTEX'
        v.region_3d.view_distance=5
        v.region_3d.view_location=(0,0,.78)
        v.overlay.show_extras=False
b.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Moss/StoryProps.blend'))

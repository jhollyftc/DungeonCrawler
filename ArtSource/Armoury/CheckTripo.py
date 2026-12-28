"""Round-trip checks for the four repaired GLB exports. Run in background Blender."""
import bpy, bmesh, sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from itertools import combinations

root=Path(__file__).resolve().parent / 'Restored'
def load(key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(root/(key+'.glb')))
    meshes={o.name.split(' | ')[-1]:o for o in bpy.context.scene.objects if o.type=='MESH'}
    assert len([img for img in bpy.data.images if img.packed_file and img.size[0]])>=3
    return meshes

def topology(obj):
    # glTF duplicates positions at UV, hard edge, colour and normal seams.
    bm=bmesh.new();bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-8)
    bm.faces.ensure_lookup_table();bm.faces.index_update()
    tree=BVHTree.FromBMesh(bm)
    bad=sum(not v.is_manifold for v in bm.verts)
    crossing=[(i,j) for i,j in tree.overlap(tree) if i<j and
              not set(bm.faces[i].verts).intersection(bm.faces[j].verts)]
    for v in bm.verts:v.tag=False
    q=[next(iter(bm.verts))]
    q[0].tag=True
    for v in q:
        for e in v.link_edges:
            u=e.other_vert(v)
            if not u.tag:q.append(u);u.tag=True
    if bad or crossing or len(q)!=len(bm.verts):
        print("Problem",obj.name,bad,len(crossing),len(bm.verts)-len(q))
    assert obj.data.uv_layers and bm.calc_volume(signed=True)>0
    assert bad==0 and not crossing and len(q)==len(bm.verts),obj.name
    bm.free()

def check():
    for key,expected in [('Crossbow_Siege',8),('Rapier_Exile',3),('Flail_Chapel',15),('Axe_Bearded',1)]:
        meshes=load(key)
        assert len(meshes)==expected
        for obj in meshes.values():topology(obj)
        trees={}
        for name,o in meshes.items():
            verts=[o.matrix_world@v.co for v in o.data.vertices]
            trees[name]=BVHTree.FromPolygons(verts,[p.vertices[:] for p in o.data.polygons])
        coords=[o.matrix_world@v.co for o in meshes.values() for v in o.data.vertices]
        size=[max(v[k] for v in coords)-min(v[k] for v in coords) for k in range(3)]
        print('Test',key,expected,'closed meshes, dimensions in mm',*[round(x*1000,2) for x in size])
        if key=='Crossbow_Siege':
            assert abs(size[0]-.85)<.01 and abs(size[1]-.75)<.01
            for y in (-.006,0,.006):
                for z in (.052,.056,.060):
                    for name in ['Stock','Crown','Rail saddle']:
                        assert trees[name].ray_cast((.224,y,z),(1,0,0))[0] is None,(name,y,z)
            for t in [0,.25,.50,.75,1]:
                for name in ['Left','Right','String']:
                    meshes[name].data.shape_keys.key_blocks['Draw'].value=t
                bpy.context.view_layer.update()
                dg=bpy.context.evaluated_depsgraph_get()
                for name in ['Left','Right','String']:
                    o=meshes[name].evaluated_get(dg)
                    verts=[o.matrix_world@v.co for v in o.data.vertices]
                    trees[name]=BVHTree.FromPolygons(verts,[p.vertices[:] for p in o.data.polygons])
                for arm,shoe in [('Left','Shoe L'),('Right','Shoe R')]:
                    assert trees['String'].overlap(trees[arm]),(t,arm)
                    assert trees[arm].overlap(trees[shoe]) and trees[shoe].overlap(trees['Crown'])
                assert not trees['String'].overlap(trees['Rail saddle'])
            print('Test crossbow channel and draw in five poses passed')
        if key=='Rapier_Exile':
            assert abs(size[2]-1.10)<.001
            assert trees['Diamond blade'].overlap(trees['Gilt throat'])
            assert trees['Gilt throat'].overlap(trees['Swept basket and hilt'])
        if key=='Flail_Chapel':
            chain=[meshes['Grip swivel']]+[meshes[f'Link {i:02d}'] for i in range(1,12)]+[meshes['Head swivel']]
            assert all(b.parent==a for a,b in zip([meshes['Grip']]+chain,chain+[meshes['Crown']]))
            links=[trees[x.name.split(' | ')[-1]] for x in chain]
            assert all(not a.overlap(b) for a,b in combinations(links,2))
            assert trees['Grip'].overlap(links[0]) and trees['Crown'].overlap(links[-1])
            print('Test 13 interlocking rings with no rest-pose collisions passed')
        if key=='Axe_Bearded': assert abs(size[2]-.74)<.001
    print('Test complete')
if __name__=='__main__':
    if not bpy.app.background: raise RuntimeError("Run this script in background Blender.")
    check()

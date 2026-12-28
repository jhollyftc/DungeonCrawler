"""Run from project root with Blender 5 in background mode. Keep both source FBXs."""
from pathlib import Path
import bpy
import bmesh

MODELS = Path('Assets/Art/Models').resolve()
for source, label in [('collapsed_wall', 'Left'), ('collapsed_wall_2', 'Right')]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(MODELS / (source + '.fbx')))
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv = bm.loops.layers.uv.active
    # Names describe the main cut in Blender local X. Unity mirrors this axis.
    # Even the short end crosses the next module, so trim both to the same datum.
    for side in (-1, 1):
        x = 1.5 * side
        bmesh.ops.bisect_plane(bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                               dist=1e-6, plane_co=(x,0,0), plane_no=(side,0,0), clear_outer=True)
        rim = [e for e in bm.edges if e.is_boundary and all(abs(v.co.x-x)<1e-5 for v in e.verts)]
        caps = bmesh.ops.holes_fill(bm, edges=rim)['faces']
        assert rim and all(e.is_manifold for e in rim)
        for face in caps:
            face.normal_update()
            if face.normal.x * side < 0:
                face.normal_flip()
            face.smooth = False
            # Project the sawn end onto a nearby stone swatch, retaining all original UV islands.
            center = face.calc_center_median()
            anchor = next(l for v in face.verts for l in v.link_loops if l.face not in caps)
            base = anchor[uv].uv.copy()
            for loop in face.loops:
                d = loop.vert.co - center
                loop[uv].uv = (base.x + side*d.z*.025, base.y + d.y*.025)
                loop.edge.smooth = False
        print(source, 'plane', x, 'closed sections', len(caps))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts)>3])
    bm.normal_update()
    assert max(abs(v.co.x) for v in bm.verts)<1.50001
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj.name = mesh.name = 'CollapsedDig_' + label
    bpy.ops.export_scene.fbx(filepath=str(MODELS / (obj.name + '.fbx')), object_types={'MESH'},
                             use_mesh_modifiers=False, axis_forward='-Z', axis_up='Y', bake_anim=False)
    print(obj.name, len(mesh.vertices), len(mesh.polygons))

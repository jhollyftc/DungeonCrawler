"""Run in Blender 5.1 from the project root. Preserve the Tripo meshes, UVs and embedded maps."""
from pathlib import Path
from math import atan2
import bpy
import bmesh
import sys
import numpy as np
from mathutils import Matrix

source = Path.home() / 'Documents/Forgotten/GLB Models'
dest = Path.cwd() / 'Assets/Art/RoomKit'
dest.mkdir(exist_ok=True, parents=True)
# Width, front to back, height (m). Forward -Y maps to +Z after FBX import.
props = [
    ('wooden bookshelf 3d model', 'AisleShelf', (2.2, .42, 1.44)),
    ('wooden book wheel 3d model', 'BookWheel', (2.04, 1.34, 2.38)),
    ('Armillary_01', 'LibraryArmillary', (.88, .88, 1.35)),
    ('Armillary_02', 'StudyArmillary', (.88, .88, 1.35)),
    ('01-Abbey-Wall-Map', 'AbbeyMap', (1.8, .14, 1.18)),
    ('02-Unfolded-Survey-Chart', 'SurveyChart', (.78, .52, .045)),
    ('03-Bound-Map-Tubes', 'MapTubes', (.66, .216, .205)),
    ('01-Empty-Sword-Rack', 'SwordRack', (1.55, .58, .97)),
    ('05-Watch-Armor-Stand', 'WatchArmor', (.92, .93, 1.68)),
]
if '--organic' in sys.argv:
    props = [
        ('wooden bunk bed','WatchBunkFrame',(2.18,1.16,2.04)),
        ('under bunk footlocker','Footlocker',(.98,.49,.235)),
        ('wooden wardrobe','UniformLocker',(1.14,.72,2.06)),
        ('dark cloak','WatchCloak',(.47,.39,1.19)),
        ('worn marching boot','MarchingBoot',(.308,.155,.318)),
        ('watch gauntlet','WatchGauntlet',(.35,.16,.138)),
        ('wall watch bell','WatchBell',(.46,.34,.86)),
        ('hearth crane','HearthCrane',(1.28,.195,.54)),
        ('hanging cauldron','HangingPot',(.65,.64,.79)),
        ('stone washbasin','StoneBasin',(1.61,.96,.87)),
        ('hanging garlic braid','GarlicBraid',(.21,.17,.74)),
        ('cut cheese wheel','CutWheel',(.34,.34,.11)),
        ('olive preserve crock','OliveCrock',(.233,.23,.37)),
        ('clay preserve crock','ClayCrock',(.36,.36,.33)),
        ('willow pantry basket','WillowBasket',(.68,.49,.22)),
        ('Stored roots insert','StoredRoots',(.53,.38,.264)),
    ]
if '--scholars' in sys.argv:
    props = [('library ladder hook', 'LibraryHook', (.21, .12, .45))]

if '--wings' in sys.argv:
    props = [
        ('empty shield cradle','ShieldCradle',(1.46,.78,.48)),
        ('chainmail shirt','FoldedMail',(.62,.4,.35)),
        ('timber stall shutter','StallShutter',(1.68,.19,1.15)),
        ('appraisal tray','AppraisalTray',(.52,.4,.055)),
        ('balance counter cloth','CounterDrape',(.75,1.14,.84)),
        ('brass scale weight','ScaleWeight',(.109,.1,.133)),
        ('broken ring altar cloth','AltarDrape',(.58,.67,.78)),
        ('hooded monk','HoodedWatcher',(.57,.4,1.52)),
        ('empty guardian niche','GuardArch',(1.25,.62,2.51)),
        ('votive pedestal','PrayerStand',(.54,.54,1.04)),
        ('hanging censer','Censer',(.28,.28,.45)),
        ('Gabled Reliquary','RelicCanopy',(1.22,.81,1.07)),
        ('vigil relic tube','ReliquaryTube',(.66,.23,.175)),
        ('sloping votive display','VotiveDesk',(1.34,.9,.78)),
        ('wine velvet cushion','RelicCushion',(.83,.38,.11)),
        ('gargoyle statue','Gargoyle',(.79,.8,1.13)),
        ('court fire bowl','FireBowl',(.64,.61,.5)),
        ('torn lion runner','LionCloth',(1.48,.063,2.28)),
        ('royal lion plaque','LionPlaque',(.83,.12,1.14)),
        ('fallen royal standard','FallenColors',(1.48,1.11,.116)),
        ('skull plinth','SkullBase',(.81,.85,.78)),
        ('royal coronet','Coronet',(.34,.34,.17)),
        ('ironbound ingot tray','IronTray',(.7,.47,.095)),
        ('stacked ingot insert','StackedBars',(.525,.32,.146)),
        ('crown stamped ingot','StampedBar',(.205,.118,.055)),
    ]

if '--lock' in sys.argv:
    # A single close-up prop. Keep the full mesh and both painted faces.
    props = [('Treasury Lock', 'TreasuryLock', (.248, .081, .305))]


def clean_junctions(mesh):
    # A few source parts have tiny doubled fins. Blender can keep both
    # triangles after a collapse, but the FBX reader discards one of them.
    # Remove only fins that branch off an otherwise closed surface.
    for e in [edge for edge in mesh.edges if len(edge.link_faces) > 2]:
        if not e.is_valid:
            continue
        fins = [f for f in e.link_faces if f.calc_area() < 1e-7 and
                all(set(side.link_faces).issubset(e.link_faces) for side in f.edges if side != e)]
        if fins and len(e.link_faces) - len(fins) == 2:
            bmesh.ops.delete(mesh, geom=fins, context='FACES')


def check_shell(mesh, name):
    if any(e.is_boundary or e.is_wire for e in mesh.edges):
        raise ValueError(f'{name}: open edges in room mesh')
    if any(e.is_manifold and not e.is_contiguous for e in mesh.edges):
        raise ValueError(f'{name}: inconsistent face winding')
    return sum(not e.is_manifold for e in mesh.edges)


def weld_for_reduction(obj, name):
    # glTF merge_vertices still splits points with different normals. Collapsing
    # each side independently pulls these seams apart. At the native GLB scale
    # only weld coincident points. UVs and hard normals stay on face corners.
    mesh = bmesh.new()
    try:
        mesh.from_mesh(obj.data)
        bmesh.ops.remove_doubles(mesh, verts=list(mesh.verts), dist=1e-7)
        clean_junctions(mesh)
        joints = check_shell(mesh, name)
        mesh.to_mesh(obj.data)
        obj.data.update()
        return joints
    finally:
        mesh.free()


def fit_counter_drape(mesh):
    # Work in the measured TradingDesk frame (width, height, depth), with the
    # origin at the middle of the top board's front lip. Straighten the skew
    # in the scan before fitting the two thicknesses independently. Stretching
    # the entire cloth would also shorten the overhang and the table runner.
    axes = np.array([[-1,0,0], [0,0,1], [0,-1,0]], dtype=float)
    level = Matrix.Rotation(np.deg2rad(-8.8), 3, 'X') @ Matrix.Rotation(np.deg2rad(-11.8), 3, 'Y')
    shear = np.array([[1,0,0], [-.018,1,-.008], [.115,.117,1]])
    linear = shear @ np.asarray(level) @ axes
    xyz = np.array([v.co[:] for v in mesh.vertices]) @ linear.T
    xyz += [.007, -.723, -.390]
    # Keep the woven relief and the original hem. Taper only the thick fold.
    limits = np.array([-np.inf, -.04, -.035])
    factors = np.array([1., .46, .42])
    slopes = np.where(xyz > limits, factors, 1.)
    xyz = xyz * factors + np.minimum(xyz - limits, 0.) * (1. - factors)
    normals = np.array([n.vector[:] for n in mesh.corner_normals])
    normals = (normals @ np.linalg.inv(linear)) / slopes[[loop.vertex_index for loop in mesh.loops]]
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)
    mesh.vertices.foreach_set('co', (xyz @ axes).astype(np.float32).ravel())
    mesh.update()
    mesh.normals_split_custom_set((normals @ axes).tolist())


for stem, name, size in props:
    if '--only' in sys.argv and name != sys.argv[sys.argv.index('--only') + 1]:
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    organic = any(batch in sys.argv for batch in ('--organic','--scholars','--wings'))
    bpy.ops.import_scene.gltf(filepath=str(source / (stem + '.glb')),merge_vertices=organic)
    obj, = (o for o in bpy.context.scene.objects if o.type=='MESH')
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if organic:
        # Keep the silhouette and texture seams. Small props repeat on several
        # beds, so give them a lower triangle budget than the full bunk.
        budget = 15500 if max(size)>1.5 else 8200 if max(size)>.6 else 4400
        joints = weld_for_reduction(obj, name)
        mod = obj.modifiers.new('Room detail','DECIMATE')
        mod.ratio = min(1.0, budget / len(obj.data.polygons))
        bpy.ops.object.modifier_apply(modifier=mod.name)
        reduced = bmesh.new()
        try:
            reduced.from_mesh(obj.data)
            if joints:
                clean_junctions(reduced)
                if name == 'WatchBunkFrame':
                    # Collapse the single pinched edge on the bunk (under 4 mm).
                    for edge in list(reduced.edges):
                        if edge.is_valid and len(edge.link_faces) == 4 and edge.calc_length() < .002:
                            bmesh.ops.pointmerge(reduced, verts=list(edge.verts),
                                                merge_co=(edge.verts[0].co + edge.verts[1].co) * .5)
                reduced.to_mesh(obj.data)
                obj.data.update()
            if check_shell(reduced, name):
                raise ValueError(f'{name}: non-manifold edges after reduction')
        finally:
            reduced.free()
        assert obj.data.uv_layers and len(obj.data.polygons)>100
    if name == 'TreasuryLock':
        # Square the key plate to the bars before measuring its depth.
        obj.data.transform(Matrix.Rotation(.165, 4, 'Z'))
    vs = obj.data.vertices
    coords = np.array([v.co[:] for v in vs])
    if name == 'SurveyChart':
        # This sheet was reconstructed at an angle. Resolve its long YZ axis
        # before normalising so it lies flat on a table, painted face upward.
        y,z = np.linalg.eigh(np.cov(coords[:,1:].T))[1][:,-1]
        pitch = -atan2(z, y) % np.pi
        if pitch > np.pi/2: pitch -= np.pi
        print('chart pitch', pitch)
        coords = coords @ np.asarray(Matrix.Rotation(pitch,3,'X')).T
    origin = (coords.max(axis=0) + coords.min(axis=0)) / 2
    origin[2] = coords[:,2].min()
    if name == 'AbbeyMap': origin[1] = coords[:,1].max()
    if name == 'TreasuryLock':
        # The finger bone rotates around the round opening in the front boss.
        origin = np.array((-.005, -.213, .594))
    scale = np.array(size)/np.ptp(coords,axis=0)
    # Transform split normals with the mesh under nonuniform scaling.
    if name == 'SurveyChart': obj.data.transform(Matrix.Rotation(pitch,4,'X'))
    from mathutils import Vector
    obj.data.transform(Matrix.Diagonal(Vector((*scale,1))) @ Matrix.Translation(Vector(-origin)))
    if name == 'CounterDrape':
        fit_counter_drape(obj.data)
    for part, suffix in [('basecolor',''), ('normal','Normal'), ('rm','Mask')]:
        image, = [i for i in bpy.data.images if i.name.lower().endswith('_'+part)]
        data = image.packed_file.data
        ext = '.jpg' if data[:2] == b'\xff\xd8' else '.png'
        (dest / (name + suffix + ext)).write_bytes(data)
    obj.name = obj.data.name = name
    obj.data.materials.clear()
    bpy.ops.export_scene.fbx(filepath=str(dest / (name + '.fbx')),use_selection=True, object_types={'MESH'},
                             bake_space_transform=True,bake_anim=False)
    print('EXPORTED',name,len(vs),obj.dimensions[:],flush=True)

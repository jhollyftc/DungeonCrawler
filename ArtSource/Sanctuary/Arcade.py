"""Rebuild the Sanctuary vault from the project root with Blender 5.1.
blender -b --factory-startup --python-exit-code 1 -P ArtSource/Sanctuary/Arcade.py
Blender Z is up. Both exports have their origin at the midpoint of the pier axes,
5.81 metres above the floor. The .blend shows a full set with linked instances.
"""
import math
from math import sin, cos, pi, acos, sqrt
from pathlib import Path
import random
import bpy
import bmesh
from mathutils import Vector
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Resources/Undercroft'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
rng = random.Random(4132)
uniform = rng.uniform
TAU = 2*pi
SPRING = .46
# The pieces share a 1K palette. The first two rows are individual blocks.
# A border on each swatch serves as mip padding. All colours here are sRGB.
STONE, LIGHT, RECESS, MORTAR, METAL, JADE, BARK, MOSS, LEAF = 0,8,9,10,11,12,13,14,15

def paint():
    gen = np.random.default_rng(73)
    def noise(scale):
        a = gen.uniform(-1,1,(scale+1,scale+1))
        t = np.arange(256)*scale/256
        i = t.astype(int)
        f = t-i
        f = f*f*(3-2*f)
        b = a[:,i]*(1-f)+a[:,i+1]*f
        return (b[i].T*(1-f)+b[i+1].T*f).T
    def clamp(x):
        return np.clip(x,0,1)
    y,x = np.indices((256,256))/255
    d = np.minimum(.5-abs(x-.5),.5-abs(y-.5))
    rgb = np.zeros((1024,1024,4),dtype=np.float32)
    colours = [(119,94,80),(103,82,74),(121,92,80),(105,87,80),
               (111,85,74),(127,99,85),(106,84,71),(114,96,87),
               (171,138,108),(73,56,48),(45,35,34),(184,125,60),
               (53,120,114),(87,64,39),(68,77,35),(110,118,50)]
    for k,base in enumerate(colours):
        cloud,sed,grain,dirt,fine = [noise(i) for i in (3,9,25,68,176)]
        pits = clamp((-fine-.49-grain*.29)*4)
        lines = (x+.46*y+.12*cloud+.043*sed+.014*grain+.006*dirt)
        edge = d+.019*grain+.013*dirt+.004*fine
        tone = 1+.135*cloud+.081*sed+.05*grain+.044*dirt+.05*fine-.14*pits
        if k<8:
            # Stained beds and light, chipped arrises. Broken calcite veins branch
            # through a few of the blocks but never run the full length of the rib.
            tone += .041*np.sin(23*lines)
            tone -= .31*clamp((.16-edge)*9)
            tone += .58*clamp(1-abs(edge-.085)*34)
            if k in (0,2,4,6,7):
                crack = lines-.35-k*.049
                fade = clamp((.91-x-y*.44)*2)
                tone += (.21*clamp(1-abs(crack+.013)*72)-.66*clamp(1-abs(crack)*110))*fade
        elif k==METAL:
            tone += .18*cloud+.12*dirt+.32*clamp(1-abs(y-.42)*6)
        elif k==BARK:
            tone += .17*np.sin(41*y+sed*3+grain)
        col = tone[:,:,None]*base
        if k<=9 or k==METAL:
            oxide = clamp((noise(5)+.41*dirt+.2*fine-.54)*3)
            if k!=METAL:
                oxide *= clamp((.32-d)*4.2)
            patina = (50,79,68) if k==METAL else (61,64,37)
            col += (patina-col)*(.84*oxide[:,:,None])
        u,v = 256*(k%4),256*(k//4)
        rgb[v:v+256,u:u+256,:3] = np.clip(col,4,248)/255
    rgb[:,:,3] = 1
    im = bpy.data.images.new('Sanctuary • cut stone and tarnished bronze',1024,1024,alpha=False)
    im.pixels.foreach_set(rgb.ravel())
    im.filepath_raw = str(OUT/'Arcade.png')
    im.file_format = 'PNG'
    im.save()
    return im

def finish(name,im):
    m = bpy.data.materials.new(name)
    if not m.node_tree:
        m.use_nodes = True
    nodes = m.node_tree.nodes
    tex = nodes.new('ShaderNodeTexImage')
    tex.location = (-430,200)
    tex.image = im
    shader = nodes.get('Principled BSDF')
    shader.inputs['Roughness'].default_value = .79
    m.node_tree.links.new(tex.outputs['Color'],shader.inputs['Base Color'])
    im.pack()
    return m

def swatch(k,u,v):
    return ((k%4+.051+.898*u)*.25,(k//4+.051+.898*v)*.25)

def octagon(a,b,c):
    return [(a-c,b),(c-a,b),(-a,b-c),(-a,c-b),(c-a,-b),(a-c,-b),(a,c-b),(a,b-c)]

class Masonry:
    def __init__(self):
        self.points, self.faces, self.uv = [], [], []
        self.parts = {}

    def layer(self, name):
        self.current = name

    def face(self,idx,tile,coords):
        self.faces.append(idx)
        self.uv.extend(swatch(tile,*pair) for pair in coords)

    def loft(self,rings,tile,profile=None):
        """Cap both ends. Each ring follows an arris or a change in moulding."""
        start = len(self.points)
        n = len(rings[0])
        for ring in rings:
            assert len(ring)==n
            self.points.extend(ring)
        self.parts.setdefault(self.current,[]).extend(range(start,len(self.points)))
        disc = [(.5+.41*cos(i*TAU/n),.5+.41*sin(i*TAU/n)) for i in range(n)]
        self.face(list(range(start,start+n)),tile,disc)
        for j in range(len(rings)-1):
            for i in range(n):
                a = start+j*n+i
                b = start+j*n+(i+1)%n
                k = profile(j,i) if profile else tile
                u,v = (j/(len(rings)-1),(j+1)/(len(rings)-1)) if k==tile else (.02,.98)
                self.face([a,b,b+n,a+n],k,[(u,0),(u,1),(v,1),(v,0)])
        end = start+n*(len(rings)-1)
        self.face(list(range(end,end+n)),tile,disc)

    def export(self,name,mat):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points,[],self.faces)
        uv = mesh.uv_layers.new(name='Stone')
        uv.uv.foreach_set('vector',np.asarray(self.uv,dtype=np.float32).ravel())
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
        bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
        assert min(f.calc_area() for f in bm.faces)>1e-9
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        ob = bpy.data.objects.new(name,mesh)
        scene.collection.objects.link(ob)
        for group,indices in self.parts.items():
            ob.vertex_groups.new(name=group).add(indices,1,'REPLACE')
        bpy.ops.object.select_all(action='DESELECT')
        bpy.context.view_layer.objects.active = ob
        ob.select_set(True)
        # Material is assigned at runtime in Unity. Export no embedded textures.
        bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),object_types={'MESH'},
            use_selection=True,bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
        print('ARCH',name,len(mesh.polygons),'triangles, closed solids, dimensions',ob.dimensions[:])
        if mat:mesh.materials.append(mat)
        return ob
def ivy(work,point,s,length,side,face,extent,seed):
    """A root follows the stone face from the joint. Use a separate seed so
    changes to foliage cannot alter the cut or colour of the surrounding stone."""
    work.layer('Creepers')
    plant = random.Random(seed)
    roll = plant.uniform
    phase = roll(0,TAU)
    up = Vector((0,0,1))
    out = Vector((0,face,0))
    def leaf(o,direction,size):
        u = (Vector((direction,0,-roll(.12,1.35)))+out*roll(.22,.76)).normalized()
        v = out.cross(u).normalized()
        n = u.cross(v)
        # Two folded faces on each lobe, a central ridge and a turned-down tip.
        start = len(work.points)
        outline = [(-.075,.26),(.15,.36),(.24,.62),(.45,.335),(.43,.22),
                   (1,0),(.43,-.22),(.45,-.335),(.24,-.62),(.15,-.36),(-.075,-.26),(0,0)]
        work.points.extend(o+size*(u*x+v*y-n*(abs(y)*.13+.2*max(x-.55,0))) for x,y in outline)
        work.points.extend([o+size*(.34*u+.18*n),o+size*(.34*u-.073*n)])
        work.parts['Creepers'].extend(range(start,start+14))
        bright = roll(0,1)>.34
        for i in range(12):
            j = (i+1)%12
            uv = [(outline[l][0]*.68+.18,outline[l][1]*.68+.5) for l in (i,j)]+[(.38,.5)]
            work.face([start+i,start+j,start+12],LEAF if (bright and i<5) else MOSS,uv)
            work.face([start+i,start+j,start+13],MOSS,uv)

    def stalk(spine,r0):
        rings = []
        for i,p in enumerate(spine):
            t = i/(len(spine)-1)
            a = (spine[min(i+1,len(spine)-1)]-spine[max(i-1,0)]).normalized()
            b = out.cross(a).normalized()
            n = a.cross(b)
            r = s*r0*(1-.85*t)*roll(.84,1.2)
            rings.append([p+r*(b*cos(j*TAU/5+t*2.5)+n*sin(j*TAU/5+t*2.5)) for j in range(5)])
        work.loft(rings,BARK,lambda j,i: BARK if i!=2 else RECESS)
    count = round(extent*8)
    path = []
    for i in range(count+1):
        t = i/count
        h = extent*t
        r = -.035 + .16*sin(3.5*h+phase)+.049*sin(8*h+phase)+.038*cos(14*h)
        p = point(side,h/length,r,face*(.368+.026*cos(h*5)-.03*t))
        if i==0:
            p-=.065*up
        path.append(p)
    stalk(path,.069)
    for i in range(2,count):
        if i%5 in (0,1) or roll(0,1)<.22:
            continue
        leaf(path[i],(-1)**i,s*roll(.172,.293))
    # Split away along a seam and let a short tip trail over the springing.
    vine = [path[1]]
    for i in range(1,9):
        vine.append(vine[-1]+s*(out*(.141 if i<6 else .028)+
                    Vector((side*.055*sin(i),0,-(.018 if i<5 else .146)))))
    stalk(vine,.03)
    for i in range(4,len(vine)):
        leaf(vine[i],(-1)**i,s*roll(.186,.314))

def bed(work,x):
    # One stepped impost for all branches. Inset under the existing capital lip.
    work.layer('Imposts')
    def course(rows,tile,band):
        work.loft([[(x+dx,y,z) for dx,y in octagon(a,b,c)] for z,a,b,c in rows],
                  tile,lambda j,i: band[j] if band[j]!=None else tile)
    course([(-.076,.64,.58,.135),(.065,.69,.64,.14),(.115,.78,.72,.17),
            (.162,.78,.72,.17),(.191,.74,.69,.158)],3,[9,3,8,9])
    course([(.181,.73,.67,.17),(.209,.764,.711,.164),(.254,.77,.72,.161),
            (.285,.82,.77,.19),(.339,.94,.90,.207),(.45,.94,.90,.207),
            (.489,.913,.87,.174)],0,[9,11,9,0,0,8])
    # The tapered octagonal heart fills the crotch between the three dressed feet.
    course([(.48,.389,.38,.19),(.53,.407,.402,.196),(.94,.352,.34,.18),
            (1.32,.264,.261,.16),(1.37,.273,.27,.16),(1.45,.188,.18,.098)],
           1,[9,1,1,9,8])

def relief(work,scale,h,sign):
    # Radial sunburst on the two faces. A separate short pendant on the soffit
    # keeps the ornament visible from directly below.
    s = scale
    def disc(centre,axis,rings,n,k,trim):
        u = Vector((1,0,0))
        v = u.cross(axis)
        work.loft([[centre+s*(axis*z+r*(u*cos(a*TAU/n)+v*sin(a*TAU/n)))
                    for a in range(n)] for z,r in rings],k,lambda j,i:trim[j])
    c = Vector((0,sign*.422*s,h-.045*s))
    normal = Vector((0,sign,0))
    disc(c,normal,[(0,.27),(.062,.295),(.089,.269),(.105,.23)],12,RECESS,[9,8,11])
    for i in range(8):
        a = TAU*i/8
        u = Vector((cos(a),0,sin(a)))
        v = Vector((-sin(a),0,cos(a)))
        l = .26 if i%2==0 else .206
        work.loft([[c+s*(normal*d+u*b+v*w) for b,w in [(.021,0),(.115,f),(l*g,0),(.115,-f)]]
                   for d,f,g in [(.095,.057,1),(.144,.013,.85)]],METAL)
    disc(c,normal,[(.132,.076),(.155,.081),(.184,.056)],8,JADE,[11,12])
    if sign==1:
        disc(Vector((0,0,h-.478*s)),Vector((0,0,-1)),
             [(0,.253),(.085,.257),(.137,.204),(.182,.208),(.234,.127),(.286,.065)],
             8,JADE,[9,8,11,9,12])

def vault(span,rise,count,scale,mat):
    work = Masonry()
    s = scale
    pitch = span/2
    run = pitch-.457*s
    c = (rise*rise-run*run)/(2*run)
    radius = c+run
    length = radius*acos(c/radius)
    # The two centres differ between nave and aisles. Meeting angles are
    # computed per radial offset so every course meets precisely at the apex.
    def point(sign,t,r,y):
        R = radius+r*s
        a = acos(c/R)*t
        x = R*cos(a)-c
        # Mitre the shoulder returns along the diagonal of each shared seat.
        y *= s
        if abs(y)>pitch-x-.007:
            y = math.copysign(max(.015,pitch-x-.007),y)
        return Vector((sign*x,y,SPRING+R*sin(a)))
    def ring(sign,t,r,w,d,corner):
        return [point(sign,t,r+a,y) for a,y in octagon(w,d,corner)]
    stop = 1-.366*s/length
    for side in (-1,1):
        if span==9:
            bed(work,side*pitch)
        # Only one face of each nave arch is overgrown. The adjoining arch and
        # alternating orientation of the transverse bays vary the silhouette.
        if span==9:
            ivy(work,point,s,length,side,1,3.62 if side==1 else 1.94,21+side)
        elif side==1:
            ivy(work,point,s,length,side,1,2.54,5)
        work.layer('Masonry beds')
        work.loft([ring(side,stop*i/(count*2),0,.272,.268,.062) for i in range(2*count+1)],10)
        cuts = [0]+[(i+uniform(-.108,.108))*stop/count for i in range(1,count)]+[stop]
        for i in range(count):
            a = cuts[i] + (.006*s/length if i else 0)
            b = cuts[i+1] - .006*s/length
            key = rng.randrange(8)
            work.layer('Voussoirs')
            w = .323+uniform(-.012,.014)
            depth = .34+uniform(-.009,.012)
            # The arrises step back slightly at the joints and catch the light.
            def edge(t,delta,chip):
                return ring(side,t,0,w-delta,depth-delta,chip)
            bevel = uniform(.023,.043)
            work.loft([edge(a,bevel,.043),edge(a+bevel*s/length,0,uniform(.038,.068)),
                       edge((a+b)/2,0,uniform(.044,.067)),edge(b-bevel*s/length,0,.05),
                       edge(b,bevel,.055)],key,
                       lambda j,k: (9 if j==0 else 8) if j in (0,3) else (8 if k%2 else key))
            work.layer('Archivolts')
            # Deep inner roll and a smaller outer drip mould, both with dark reveals.
            for r,w,d,cut in [(-.358,.089,.392,.044),(.332,.069,.37,.036)]:
                tile = rng.choice([0,3,4,6,7])
                work.loft([ring(side,t,r,w-inset,d-inset,cut) for t,inset in
                           [(a,.019),(a+.023*s/length,0),(b-.023*s/length,0),(b,.019)]],
                           tile,lambda j,k: 9 if j!=1 else (8 if k%2 else tile))
        work.layer('Inlaid fillets')
        for sy in (-1,1):
            # A narrow, discontinuously tarnished brass thread set into the stone.
            work.loft([[point(side,stop*i/(count*2),r,sy*y) for r,y in
                       [(-.38,.385),(-.372,.404),(-.342,.404),(-.334,.385)]]
                       for i in range(count*2+1)],11)
    work.layer('Keystone and pendant')
    # Single tapered stone locking both halves, broad head and underslung finial.
    def keyring(sign,t,d):
        return ring(sign,t,-.01,.552-d,.461-d,.084)
    key = [keyring(-1,stop-.004,.041),keyring(-1,stop+.005,0),
           keyring(-1,(1+stop)/2,0),keyring(1,1,0),keyring(1,(1+stop)/2,0),
           keyring(1,stop+.005,0),keyring(1,stop-.004,.041)]
    work.loft(key,2,lambda j,k: 9 if j in (0,5) else (8 if k%2 else 2))
    for sign in (-1,1):
        relief(work,s,SPRING+rise,sign)
    return work.export('HighRib' if span==9 else 'AisleRib',mat)

def assembly(nave,aisle):
    mat = finish('Old pillars • ivy',bpy.data.images.load(str(OUT/'Piers.jpg')))
    piers = []
    for name in ('Briar','Tendril'):
        bpy.ops.import_scene.fbx(filepath=str(OUT/(name+'.fbx')))
        ob = next(o for o in bpy.context.selected_objects if o.type=='MESH')
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        ob.scale *= 5.97
        piers.append(ob)
    used = set()
    def instance(original,x,y,z,spin=0):
        ob = original
        if original in used:
            ob = original.copy()
            scene.collection.objects.link(ob)
        used.add(original)
        ob.location = x,y,z
        ob.rotation_euler.z = spin
    for j in range(4):
        y = 9-j*6
        instance(nave,0,y,5.81,(j%2)*pi)
        for side in (-1,1):
            x = -4.5*side
            instance(piers[(j+(side==1))%2],x,y,.005)
            if j<3:
                instance(aisle,x,y-3,5.81,-pi*.5*side)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = nave
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space = area.spaces.active
            space.overlay.show_overlays=False
            space.shading.color_type='TEXTURE'
            view = space.region_3d
            view.view_distance = 22
            view.view_location = (0,0,6)
            view.view_rotation = Vector((-.32,.93,-.22)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'ArtSource/Sanctuary/Arcade.blend'),compress=True)

def stairwork():
    """One six-metre run. Unity advances along -X in the source mesh."""
    work = Masonry()
    work.layer('Steps')
    def block(x,y,z,w,d,h,edge):
        tile = rng.randrange(8)
        rings = []
        for a,b in [(-h,.012),(-h+.022,0),(-edge,0),(0,edge)]:
            rings.append([(-x+u,y+v,z+a) for u,v in octagon(w/2-b,d/2-b,.034)])
        work.loft(rings,tile,lambda j,i: (8 if j==2 else 9 if j==0 else tile))
    for i in range(16):
        x,z = .375*(i+.5),-(i+.5)*.1875
        split = uniform(-.58,-.12) * (1 if i%2 else -1)
        for a,b in [(-1.322,split),(split,1.322)]:
            block(x,(a+b)/2,z,.403,b-a-.003,.288,uniform(.017,.032))
        if i%2==0:
            for side in (-1,1):
                block(x+.1875,side*1.385,z+.116,.746,.246,.52,.026)
    work.export('Descent',None)
    work=Masonry()
    work.layer('Dressed rubble')
    block(0,0,.216,1,.652,.468,.061)
    work.export('FallenAshlar',None)

if __name__=='__main__':
    stone = finish('Sanctuary • limestone, bronze and moss',paint())
    assembly(vault(9,5.18,10,1,stone),vault(6,4.28,8,.83,stone))
    stairwork()

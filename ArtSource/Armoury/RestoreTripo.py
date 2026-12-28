"""Rebuild the last four Forgotten armoury references in Blender 5.1.
Run with blender -b --factory-startup -P RestoreTripo.py -- [file stem ...]
Input originals are read only. Outputs use metres and local, useful pivots.
"""
from pathlib import Path
from math import cos, sin, pi
import os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

SOURCE = Path(os.getenv("FORGOTTEN_GLB", Path.home() / "Documents/Forgotten/GLB Models"))
OUT = Path(__file__).resolve().parent / "Restored"
OUT.mkdir(exist_ok=True)
X,Y,Z = (1,0,0),(0,1,0),(0,0,1)
V=Vector

# All modelling operations work in the Tripo coordinate frame scaled by 1000.
def source(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.import_scene.gltf(filepath=str(SOURCE/(name+".glb")))
    o,=[o for o in bpy.context.scene.objects if o.type=='MESH']
    global paint, forge
    paint=o.data.materials[0]
    paint.name=name+" | Tripo"
    forge=None
    bm=bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(Matrix.Scale(1000,4) @ o.matrix_world)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.002)
    bpy.data.objects.remove(o,do_unlink=True)
    return bm

def clip(bm,axis,at,below=True,fill=True):
    co=V(axis)*at
    bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],
        dist=.0001,plane_co=co,plane_no=axis,clear_outer=below,clear_inner=not below)
    if fill:
        edges=[e for e in bm.edges if e.is_boundary]
        if edges:
            caps=bmesh.ops.holes_fill(bm,edges=edges,sides=0)['faces']
            for f in caps: f.smooth=False
            bmesh.ops.triangulate(bm,faces=caps)

def remove(bm,predicate):
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if predicate(*v.co)],context='VERTS')

def largest(bm):
    for v in bm.verts: v.tag=False
    groups=[]
    for v in bm.verts:
        if v.tag:continue
        q=[v]; v.tag=True
        for u in q:
            for e in u.link_edges:
                w=e.other_vert(u)
                if not w.tag: w.tag=True;q.append(w)
        groups.append(q)
    groups.sort(key=len,reverse=True)
    bmesh.ops.delete(bm,geom=[v for g in groups[1:] for v in g],context='VERTS')

def object_for(name, mesh, pivot, mat):
    mesh.materials.append(mat)
    mesh.transform(Matrix.Scale(.001,4)@Matrix.Translation(-V(pivot)))
    mesh.update()
    o=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(o)
    o.location=V(pivot)*.001
    return o

def part(name,bm,pivot=(0,0,0)):
    bmesh.ops.dissolve_degenerate(bm,dist=.0005,edges=bm.edges[:])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    assert all(e.is_manifold for e in bm.edges), (name,sum(not e.is_manifold for e in bm.edges))
    m=bpy.data.meshes.new(name)
    bm.to_mesh(m);bm.free()
    return object_for(name,m,pivot,paint)

def metal():
    global forge
    if forge:return forge
    forge=bpy.data.materials.new("Patinated steel and brass")
    if not forge.node_tree:forge.use_nodes=True
    n=forge.node_tree
    p=n.nodes.get("Principled BSDF")
    p.inputs['Metallic'].default_value=.65
    p.inputs['Roughness'].default_value=.365
    c=n.nodes.new("ShaderNodeVertexColor"); c.layer_name="Tint";c.location=(-260,270)
    n.links.new(c.outputs[0],p.inputs['Base Color'])
    return forge

def built(name,verts,faces,colors,pivot=(0,0,0),uvs=None,smooth=False):
    m=bpy.data.meshes.new(name)
    m.from_pydata(verts,[],faces)
    t=m.color_attributes.new(name='Tint',type='BYTE_COLOR',domain='CORNER')
    uv=m.uv_layers.new(name='UVMap')
    for f,c in zip(m.polygons,colors,strict=True):
        f.use_smooth=smooth
        for j,li in enumerate(f.loop_indices):
            v=m.loops[li].vertex_index
            rgb=c[j] if type(c)==list else c
            t.data[li].color_srgb=tuple(x/255 for x in bytes.fromhex(rgb))+(1,)
            uv.data[li].uv=uvs[f.index][j] if uvs else (verts[v][0]*.01+.5,verts[v][1]*.01+.5)
    bm=bmesh.new();bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    assert all(e.is_manifold for e in bm.edges), name
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    bm.to_mesh(m);bm.free()
    return object_for(name,m,pivot,metal())

def lerp(t,*pairs):
    for (a,v),(b,w) in zip(pairs,pairs[1:]):
        if t<b:return v+(w-v)*max(0,(t-a)/(b-a))
    return pairs[-1][1]

def clean_scan(go):
    # Remove folded faces buried inside the leather and nocks.
    bpy.context.view_layer.objects.active=go
    mod=go.modifiers.new("Cleanup","BOOLEAN")
    mod.operation='UNION';mod.solver='EXACT';mod.operand_type='COLLECTION';mod.use_self=True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bm=bmesh.new();bm.from_mesh(go.data)
    start=max(bm.faces,key=lambda f:f.calc_area())
    for f in bm.faces:f.tag=False
    start.tag=True; q=[start]
    for f in q:
        for e in f.edges:
            if not e.is_manifold:continue
            for g in e.link_faces:
                if not g.tag:
                    g.tag=True;q.append(g)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if not f.tag],context='FACES')
    close_cuts(bm)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    for v in list(bm.verts):
        if v.is_manifold:continue
        q=bmesh.utils.vert_separate(v,[])
        bmesh.ops.smooth_vert(bm,verts=list(q),factor=.3,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    assert all(v.is_manifold for v in bm.verts)
    bm.to_mesh(go.data);bm.free()
    go.data.update()

def rapier(bm):
    # Keep the detailed garnet face on the -Y side. The two central
    # floating slivers and the other whole sword are independent shells.
    remove(bm,lambda x,y,z:y>-100)
    clip(bm,Z,193)
    for v in bm.verts:
        x,y,z=v.co
        # The scan gave the ricasso the depth of the entire grip.
        k=lerp(z,(156,1),(166,.78),(176,.48),(188,.225),(193,.20))
        # Bring the off-axis knuckle return into the plane of the tang.
        lateral=lerp(z,(37,0),(41,18),(44,22),(50,16),(65,9.8),(90,5),(118,2),(148,0))
        t=lerp(x,(6,0),(17,1))*lerp(y+225.92,(-30,0),(-16,1),(34,1),(60,0))
        y-=lateral*t
        v.co=((x-lerp(z,(0,3.15),(150,2.83),(193,2.75)))*1.1,(y+225.92)*k*1.1,(z-.24)*1.1)
    # The generated reverse has two dangling cut ribbons. Fold the clean
    # basket around the grip and weld the two sides at the mid-plane.
    clip(bm,Y,0,True,False)
    bmesh.ops.mirror(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],matrix=Matrix.Identity(4),merge_dist=.001,axis='Y')
    # Land the two returns of the inner basket against the guard and pommel.
    start=min(bm.verts,key=lambda v:v.co.z)
    for v in bm.verts:v.tag=False
    start.tag=True; q=[start]
    for v in q:
        for e in v.link_edges:
            other=e.other_vert(v)
            if not other.tag: other.tag=True;q.append(other)
    for v in bm.verts:
        if v.tag: continue
        x,y,z=v.co
        t=lerp(abs(y),(0,1),(9,.96),(39,0))
        v.co.x+=t*lerp(z,(55,11),(89,0))
        v.co.z+=t*lerp(z,(55,0),(88,0),(143,15))
    hilt=part("Exile | Swept basket and hilt",bm,(0,0,110))
    clean_scan(hilt)
    # A straight diamond midrib, narrow honed edges and ample shoulder taper.
    # Closed solid, with the heel buried in the reshaped ricasso.
    stations=[(202,10.7,3.3),(212,11.9,4.7),(231,11.4,4.42),(260,10.9,4.25),
              (341,10.4,4.0),(540,9.7,3.8),(730,8.7,3.4),(900,7.0,2.95),
              (993,5.8,2.44),(1052,4.2,1.88),(1082,2.2,1.24),(1098,.42,.32)]
    cross=[(1,0),(.84,.34),(.1,.95),(0,1),(-.10,.95),(-.84,.34),(-1,0),
           (-.84,-.34),(-.1,-.95),(0,-1),(.10,-.95),(.84,-.34)]
    light=['e4ded0','a4a9b4','c1c8d0','939cad','798496','ced4da']
    dark=['75634e','504e4f','686668','4c494e','3e3a3f','867455']
    patina=['bdb7ae','888d94','a7acb7','7c8493','666e80','a9acb0']
    verts=[];faces=[];colors=[];uv=[]
    for i,(z,w,d) in enumerate(stations):
        verts.extend((x*w,y*d,z) for x,y in cross)
        if not i:continue
        for j in range(12):
            a=12*(i-1)+j;b=12*(i-1)+(j+1)%12
            faces.append((a,b,b+12,a+12))
            k=j%6
            def tint(r):
                return (dark if r==0 else patina if r in (1,5,8) else light)[k]
            colors.append([tint(i-1)]*2+[tint(i)]*2)
            lo=(stations[i-1][0]-202)/898;hi=(z-202)/898
            uv.append([(j/12,lo),((j+1)/12,lo),((j+1)/12,hi),(j/12,hi)])
    end=len(verts);verts.append((0,0,1100))
    for j in range(12):
        faces.append((end-12+j,end-12+(j+1)%12,end));colors.append(light[j%6])
        uv.append([(j/12,hi),((j+1)/12,hi),((j+.5)/12,1)])
    faces.append(tuple(range(12)));colors.append(dark[1]);uv.append([(.5+x*.1,.01+y*.005) for x,y in cross])
    blade=built("Exile | Diamond blade",verts,faces,colors,(0,0,202),uv)
    # Frame the junction of old and new steel with a two-tone raised throat.
    collar=[(1,0),(.86,.38),(.35,.91),(0,1),(-.35,.91),(-.86,.38),(-1,0),
            (-.86,-.38),(-.35,-.91),(0,-1),(.35,-.91),(.86,-.38)]
    rings=[[(x*w,y*d) for x,y in collar] for w,d in [(12,6.8),(13,7),(13.2,6.6),(12.9,6),(12.1,5),(11.5,4.6)]]
    throat=extrusion("Exile | Gilt throat",Z,[205,207,210,213,215,216],rings,['695438'],(0,0,210))
    trim(throat,12,['57442e','b39366','735838','c8a777','5a4c3b'])
    return hilt,[blade,throat]

def axe(bm):
    for v in bm.verts:
        x,y,z=v.co; v.co=(.74*(x-78),.74*y,.74*z)
    # Preserve the continuous painted socket, studs, straps and haft.
    return part("Bearded axe | Haft and head",bm,(0,0,207)),[]


def ring_link(name,z,radius,straight,wire,twist,color,pivot):
    # A stadium centreline and round section leave an open slot at each end.
    verts=[];faces=[];colors=[];uv=[]
    steps=12;n=10
    N=2*(steps+1)
    for i in range(N):
        k=i//(steps+1)
        a=(i%(steps+1)/steps+k)*pi
        for j in range(n):
            t=j*2*pi/n
            x=(radius+wire*cos(t))*cos(a)
            y=wire*sin(t)
            h=(radius+wire*cos(t))*sin(a)+straight*(1-2*k)
            verts.append((x*cos(twist)-y*sin(twist),x*sin(twist)+y*cos(twist),z+h))
            faces.append(tuple((u%N)*n+v%n for u,v in [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]))
            colors.append(color if j not in (4,5) else ('765533' if color=='bf924d' else '59545a'))
            uv.append([(i/N,j/n),((i+1)/N,j/n),((i+1)/N,(j+1)/n),(i/N,(j+1)/n)])
    return built(name,verts,faces,colors,(0,0,pivot),uv,True)

def flail(bm):
    head=bm.copy()
    clip(bm,Z,503)
    clip(head,Z,817,False)
    for v in bm.verts:
        x,y,z=v.co; v.co=(x*.9,y*.9,z*480/503)
    for v in head.verts:
        x,y,z=v.co;v.co=(x*.8,y*.73,800+(z-817)*.77)
    handle=part("Chapel | Grip",bm,(0,0,162))
    # Adjacent eyes interlock with clearance in the extended pose.
    chain=[]
    for i in range(13):
        eye=i in (0,12)
        name="Chapel | "+("Grip swivel" if i==0 else "Head swivel" if i==12 else f"Link {i:02d}")
        z=486.4+25.6*i
        chain.append(ring_link(name,z,12.5,5,4.45,i%2*pi/2+pi/2,'bf924d' if eye else '6a6463',z-12.8))
    chain.append(part("Chapel | Crown",head,(0,0,800)))
    return handle,chain

def draw_rig(arms):
    # Drive all three shape keys with one normalized value. Each nock remains
    # rigid and moves the same amount as the end of the string.
    stops=[-314,-150,-28,-7,0,7,28,150,314]
    profile=[(108+3.3*cos(i*pi/6),8+3.3*sin(i*pi/6)) for i in range(12)]
    string=extrusion("Siege | String",Y,stops,[profile]*len(stops),
                     ["88654a","b99a72","997451","74573e"],(108,0,8))
    for f in string.data.polygons:f.use_smooth=len(f.vertices)==4
    for obj in arms+[string]:
        obj.shape_key_add(name="Basis")
        key=obj.shape_key_add(name="Draw")
        for p in key.data:
            y=(obj.location.y+p.co.y)*1000
            t=min(1,max(0,(abs(y)-98)/195))
            if obj==string:
                span=abs(y)/314
                pull=129-100*span
                p.co.x-=pull*.001
                p.co.y-=y/314*.017
                p.co.z+=.003*(1-span)
            else:
                p.co.x-=.029*t*t
                p.co.y-=(1 if y>0 else -1)*.017*t*t
    return string

def close_cuts(bm):
    edges=[e for e in bm.edges if e.is_boundary]
    if not edges:return
    caps=bmesh.ops.holes_fill(bm,edges=edges,sides=0)['faces']
    bmesh.ops.triangulate(bm,faces=caps)

def extrusion(name,axis,sections,profiles,palette,origin):
    # profile is a closed round of points. Vary it along a series of cuts.
    verts=[];faces=[];colors=[];uv=[]
    n=len(profiles[0])
    for i,(d,profile) in enumerate(zip(sections,profiles,strict=True)):
        verts.extend((d,a,b) if axis==X else (a,d,b) if axis==Y else (a,b,d) for a,b in profile)
        if not i:continue
        for j in range(n):
            p=(i-1)*n+j;q=(i-1)*n+(j+1)%n
            faces.append((p,q,q+n,p+n))
            colors.append(palette[j%len(palette)])
            v0=(i-1)/(len(sections)-1);v1=i/(len(sections)-1)
            uv.append([(j/n,v0),((j+1)/n,v0),((j+1)/n,v1),(j/n,v1)])
    for i in [0,len(sections)-1]:
        faces.append(tuple(range(i*n,(i+1)*n)));colors.append(palette[0])
        uv.append([(.5+.44*cos(j*2*pi/n),.5+.44*sin(j*2*pi/n)) for j in range(n)])
    return built(name,verts,faces,colors,origin,uv)

def tunnel(stock):
    # The original cap was solid. Keep the embossed roof above a real opening.
    profile=[(-12,-6),(12,-6),(12,6),(10,11),(6,14),(0,16),(-6,14),(-10,11),(-12,6)]
    cutter=extrusion("Temporary vault",X,[251,386],[profile]*2,['4a3627'],(0,0,0))
    stock.data.materials.append(metal())
    cutter.data.materials.clear()
    cutter.data.materials.append(paint);cutter.data.materials.append(metal())
    for f in cutter.data.polygons:f.material_index=1
    mod=stock.modifiers.new("Through arch","BOOLEAN")
    mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
    bpy.context.view_layer.objects.active=stock
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter,do_unlink=True)
    assert len(stock.data.polygons)>1400
    t=stock.data.color_attributes.get('Tint') or stock.data.color_attributes.new(name='Tint',type='BYTE_COLOR',domain='CORNER')
    for elem in t.data:elem.color_srgb=(1,1,1,1)
    for f in stock.data.polygons:
        if f.material_index==1:
            for li in f.loop_indices:t.data[li].color_srgb=(.22,.178,.15,1)
    bm=bmesh.new();bm.from_mesh(stock.data)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    bm.to_mesh(stock.data);bm.free()
    return stock

def trim(obj,n,colors):
    t=obj.data.color_attributes.get('Tint')
    for f in obj.data.polygons:
        i=f.index//n
        if i>=len(colors):continue
        for li in f.loop_indices:
            v=obj.data.loops[li].vertex_index
            col=colors[i]
            value=1 if v//n==i else .83
            t.data[li].color_srgb=tuple(value*x/255 for x in bytes.fromhex(col))+(1,)

def rail_binding():
    # A continuous saddle over the original string welds. Taper towards the
    # underside so the ferrule follows the wood rather than cutting it off.
    half=[(8,-6.4),(10,0),(12,1.6),(17.5,1.6),(19,0),(28,-3.3),
          (33,-9),(36,-14),(38,-23),(39,-29),(39,-81),(37,-90),(31,-96)]
    profile=half+[(-y,z) for y,z in reversed(half)]
    cuts=[-1,-.88,-.71,-.61,.61,.71,.88,1]
    w=[.92,.98,1,.984,.984,1,.98,.92]
    profiles=[[(y*k,z-abs(y)*.03+(1-k)*(-36-z)) for y,z in profile] for k in w]
    colors=['826045','b49266','eed4a0','977241','635547','575058','453e40','6f573c',
            'b18852','755336','4a3834','382c2a']
    band=extrusion("Siege | Rail saddle",X,cuts,profiles,colors+['514239']+colors[::-1]+['442d22'],(0,0,0))
    for v in band.data.vertices:
        y,z=v.co.y*1000,v.co.z*1000
        taper=lerp(z,(-90,8),(-34,8),(-17,14),(-6,21),(2,24))
        v.co.x=(107+taper*v.co.x*1000+lerp(z,(-90,-13),(-58,0)))*.001
        if z<-40:v.co.z-=lerp(z,(-90,1),(-65,0))*(107-v.co.x*1000)*.00068
    tint=band.data.color_attributes['Tint']
    for f in band.data.polygons:
        m=f.index//len(profile)
        if m>=len(w)-1:continue
        side=f.index%len(profile)
        for li in f.loop_indices:
            if side in (0,1,2,3,21,22,23,24,25):continue
            if m in (1,2,4,5):
                c='a57b48' if m in (1,5) else '483625'
                tint.data[li].color_srgb=tuple(x/255 for x in bytes.fromhex(c))+(1,)
    band.data.update()
    return band

def crossbow(bm):
    # Use the more detailed limb and its original texture island on both sides.
    # Clip the socket, then discard the fused string up to its end nock.
    wing=bm.copy()
    clip(wing,Y,146,False)
    remove(wing,lambda x,y,z:x<116 and y<367)
    largest(wing)
    close_cuts(wing)
    for v in wing.verts:
        x,y,z=v.co
        # Remove the twist in the scanned limb as it sweeps back to the tips.
        dx=lerp(y,(146,0),(225,10),(330,24),(400,36),(481,42))
        dz=lerp(y,(146,271),(240,287),(330,289),(405,265),(481,260))
        v.co=((x+dx)*.85,(y-12)*.8-lerp(y,(146,28),(375,0)),(z-dz)*.76-lerp(y,(146,14),(290,0)))
    arms=[]
    for s,label in [(1,"Left"),(-1,"Right")]:
        side=wing.copy()
        if s<0:
            for v in side.verts:v.co.y*=-1
        arms.append(part("Siege | "+label,side,(216,s*84,-13)))
    wing.free()
    # Trim just inside the limb sockets. Remove the scan's string bridge and
    # close the two little weld scars on the rail before levelling the channel.
    clip(bm,Y,136)
    clip(bm,Y,-108,False)
    remove(bm,lambda x,y,z:85<x<193 and z>259 and (y>47 or y<-33 or
        abs(x-(124-.117*y))<7.35 and z>271+.034*y))
    largest(bm)
    close_cuts(bm)
    for v in bm.verts:
        x,y,z=v.co
        rail=lerp(x,(-500,194),(-225,210),(-160,218),(-100,235),(0,257),(45,262),(120,274),(180,281),(280,287),(308,287),(400,315),(500,362))
        centre=lerp(x,(-500,-10),(-210,-2),(-60,1),(0,4.8),(120,8.1),(275,12),(310,17),(410,34),(500,56))
        blend=lerp(x,(235,0),(330,1))
        # Baked perspective runs through the central cathedral ornament.
        # Blend into a common, flat rail without shearing the wing mounts.
        shift=lerp(abs(y-18),(0,1),(55,.97),(100,.38),(128,0))
        yy=y-((centre-14)*shift+14 if x>275 else centre)
        xx=x+blend*(y-18)*.164+lerp(x,(-495,1),(-305,0))*(99-z)*.065
        zz=z-rail-blend*(y-18)*.088
        if x>200:
            zz+=lerp(abs(yy),(80,0),(130,1))*lerp(x,(230,0),(300,-5),(360,-14),(440,-12))
        if 105<x<147 and abs(yy)<36 and zz>0: zz*=.08
        if x>238:
            zz+=lerp(abs(yy),(55,0),(106,-10))
        v.co=(xx*.85,yy*.8,zz*.85)
    # The generated sides of the frontpiece diverge significantly.
    # Keep the side with the teal inset, reflecting it at the actual crest.
    arch=bm.copy()
    clip(bm,X,110)
    clip(arch,X,106,False)
    for v in arch.verts:
        x,y,z=v.co
        shift=lerp(x,(240,0),(267,2.3),(320,2.5),(380,4),(402,1.8),(432,1.7))
        v.co.y-=shift*lerp(abs(y),(5,1),(58,0))
        v.co.z+=lerp(x,(335,0),(400,9),(432,11))
    clip(arch,Y,-87,False)
    clip(arch,Y,0,True,False)
    bmesh.ops.mirror(arch,geom=arch.verts[:]+arch.edges[:]+arch.faces[:],
                     matrix=Matrix.Identity(4),merge_dist=.002,axis='Y')
    crown=part("Siege | Crown",arch,(219,0,-31))
    stock=part("Siege | Stock",bm,(-174,0,-52))
    for o in [stock]+arms:clean_scan(o)
    string=draw_rig(arms)
    tunnel(crown)
    parts=arms+[string,crown,rail_binding()]
    for s in (1,-1):
        profile=[(159,-23),(163,-43),(195,-56),(235,-56),(269,-28),(276,-5),(275,17),(259,23),(224,17),(190,12),(165,4),(159,-4)]
        # A shaped binding around the arm joint with an inset brass band.
        sections=[s*v for v in (74,77,79,86,88,91)]
        profiles=[[(216+(x-216)*k,-14+(z+14)*k) for x,z in profile] for k in (.89,.96,1,1,.96,.89)]
        shoe=extrusion("Siege | Shoe L" if s==1 else "Siege | Shoe R",Y,sections,profiles,
                     ['37303a','3a3740','534330','5b4c3a','545260','686266','a38d78','837267','746a60','4e4c53','514c51','423d44'],(216,s*84,-13))
        trim(shoe,len(profile),['413632','c69658','574027','c39c62','514337'])
        parts.append(shoe)
    return stock,parts

BUILDERS={'Rapier_Exile':rapier,'Crossbow_Siege':crossbow,'Flail_Chapel':flail,'Axe_Bearded':axe}

def build(key):
    root,children=BUILDERS[key](source(key))
    prev=root
    for child in children:
        parent=prev if key=='Flail_Chapel' else root
        bpy.context.view_layer.update()
        pos=child.matrix_world.translation.copy()
        child.parent=parent
        child.location=pos-parent.matrix_world.translation
        prev=child
    # Keep the main grip at the origin.
    root.location=(0,0,0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True);bpy.context.view_layer.objects.active=root
    for a in bpy.context.screen.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.overlay.show_overlays=False
            a.spaces.active.shading.color_type='TEXTURE'
            r=a.spaces.active.region_3d
            r.view_perspective='ORTHO'
            r.view_distance=1.58
            r.view_rotation=V((0,1,0)).to_track_quat('-Z','Y')
            r.view_location=(0,0,.32)
            if key=='Crossbow_Siege':
                r.view_rotation=V((.6,.7,-1)).to_track_quat('-Z','Y')
                r.view_location=(.18,0,.02)
    bpy.context.preferences.filepaths.file_preview_type='NONE'
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(key+'.blend')),compress=True)
    bpy.ops.export_scene.gltf(filepath=str(OUT/(key+'.glb')),export_format='GLB',
        export_tangents=True,export_yup=True,export_cameras=False,export_lights=False)
    print('Exported',key,len(children)+1)

if __name__=='__main__':
    if not bpy.app.background: raise RuntimeError("Run this script in background Blender.")
    for key in sys.argv[sys.argv.index('--')+1:] or BUILDERS:
        build(key)

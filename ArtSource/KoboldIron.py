import bpy, bmesh, math, struct
from math import sin,cos,pi
from mathutils import Vector as V
from pathlib import Path
from collections import defaultdict
bpy.ops.wm.read_factory_settings(use_empty=True)
groups=defaultdict(list)
# source coordinates are Unity bind space, Y up and +Z toward the viewer
def part(pts,faces,k,bevel=0):
    me=bpy.data.meshes.new('Hand beaten')
    me.from_pydata([(x,-z,y) for x,y,z in pts],[],faces)
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if bevel:
        edges=[e for e in bm.edges if e.is_manifold and e.calc_face_angle()>.58]
        if edges:bmesh.ops.bevel(bm,geom=edges,offset=bevel,segments=1,affect='EDGES',clamp_overlap=True)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.normal_update();bm.to_mesh(me);bm.free()
    uv=me.uv_layers.new(name='Hammered')
    for p in me.polygons:
        axis=max(range(3),key=lambda i:abs(p.normal[i]))
        for j in p.loop_indices:
            co=me.vertices[me.loops[j].vertex_index].co
            a,b=[co[i] for i in range(3) if i!=axis]
            uv.data[j].uv=(.5+.25*(k%2)+.125+.114*sin(7*a),.5*(k//2)+.25+.228*sin(7*b))
    ob=bpy.data.objects.new('forge',me);bpy.context.collection.objects.link(ob)
    groups[bone].append(ob)
def loft(rows,k,bev=0,closed=True):
    n=len(rows[0]);pts=sum(rows,[])
    f=[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(rows)-1) for j in range(n)]
    if closed:f.extend([tuple(reversed(range(n))),tuple(range(len(pts)-n,len(pts)))])
    part(pts,f,k,bev)
def tube(path,r,k,n=6):
    rows=[]
    for i,p in enumerate(path):
        d=(V(path[min(len(path)-1,i+1)])-V(path[max(0,i-1)])).normalized()
        u=d.cross(V((0,0,1)) if abs(d.z)<.88 else V((0,1,0))).normalized()
        v=u.cross(d)
        rows.append([V(p)+r*(u*cos(j*2*pi/n)+v*sin(j*2*pi/n)) for j in range(n)])
    loft(rows,k)
def stud(c,r=.012):
    loft([[V(c)+V((r*a*cos(j*pi/4),r*a*sin(j*pi/4),r*h)) for j in range(8)] for a,h in [(1,-.6),(1,.2),(.64,.8)]],3)
def ring(c,rx,rz,h,k,n=16):
    x,y,z=c
    loft([[(x+rx*sin(i*2*pi/n),y+t,z+rz*cos(i*2*pi/n)) for i in range(n)] for t in [-h,h]],k,.002)
def plate(border,mid,k,depth=.018):
    front=[V(p) for p in border];back=[p-V((0,0,depth)) for p in front]
    n=len(front)
    pts=back+front+[mid]
    faces=[tuple(reversed(range(n)))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]+[(n+i,n+(i+1)%n,2*n) for i in range(n)]
    part(pts,faces,k,.004)
bone=3
def helm(y,x,z):
    return [(x*sin(i*pi/10),y+.026*sin(i*pi/10)**4-.014*cos(i*pi/10)**5,z*cos(i*pi/10)-.017) for i in range(20)]
loft([helm(*p) for p in [(1.492,.18,.199),(1.541,.174,.19),(1.602,.132,.133),(1.634,.066,.071),(1.64,.016,.019)]],0,.003)
loft([helm(*p) for p in [(1.493,.187,.207),(1.502,.193,.209),(1.54,.186,.2),(1.545,.176,.193)]],1,.002)
for j in range(0,20,2):stud(helm(1.518,.19,.207)[j],.013)
tube([(0,1.5,.189),(0,1.554,.17),(0,1.604,.119),(0,1.639,.047),(0,1.646,-.028),(0,1.63,-.12),(0,1.562,-.194)],.013,1,8)
bone=2
loft([[(x*sin(j*pi/8),y,z*cos(j*pi/8)-.098) for j in range(16)] for y,x,z in [(.86,.201,.18),(1,.23,.207),(1.12,.235,.213),(1.182,.14,.152)]],2,.005)
plate([(-.175,1.15,.078),(-.087,1.114,.13),(0,1.1,.141),(.09,1.116,.127),(.177,1.153,.076),(.193,1.032,.093),(.147,.91,.102),(.038,.87,.123),(0,.853,.122),(-.145,.905,.106),(-.19,1.014,.091)],(0,.995,.174),0,.026)
for side in [-1,1]:
    tube([(side*.13,1.092,.13),(side*.152,1.166,.087),(side*.177,1.204,-.067),(side*.163,1.17,-.229),(side*.132,1.052,-.28)],.029,2,6)
    stud((side*.132,1.113,.126),.017)
    for y in [.938,1,1.064]:
        tube([(side*.144,y,.127),(side*.187,y,.108),(side*.223,y,.041),(side*.226,y,-.023)],.007,1)
    stud((side*.092,.93,.142))
stud((0,.888,.142),.016)
bone=0
ring((0,.801,-.079),.21,.19,.047,2)
for j in range(3):
    path=[]
    for i in range(49):
        a=2*pi*i/48
        r=.013*sin(13*a+j*2*pi/3)
        path.append(((.219+r)*sin(a),.80+.014*cos(13*a+j*2*pi/3),-.079+(.197+r)*cos(a)))
    tube(path,.009,1,5)
plate([(-.122,.774,.114),(.084,.768,.117),(.105,.628,.102),(.054,.562,.118),(.019,.591,.126),(-.035,.532,.134),(-.107,.608,.109)],(0,.685,.151),2)
for i in range(6):tube([(-.089+i*.027,.755,.131),(-.078+i*.027,.751,.134)],.003,1,4)
plate([(.14,.784,.104),(.259,.744,.05),(.266,.607,.056),(.194,.577,.122),(.126,.624,.139)],(.195,.684,.172),2,.071)
plate([(.139,.767,.13),(.254,.739,.078),(.251,.676,.11),(.186,.653,.172),(.128,.682,.149)],(.19,.704,.182),2)
stud((.188,.675,.179),.013)
for s in [-1,1]:
    bone=5 if s<0 else 10
    for j in range(2 if s>0 else 1):
        x=.277+j*.054
        loft([[(s*(x+r*sin(i*pi/6)),y-.038*sin(i*pi/6)-j*.035,-.15+r*.93*cos(i*pi/6)) for i in range(12)] for r,y in [(.147,1.112),(.143,1.136),(.105,1.211),(.044,1.24)]],0 if j==0 else 2,.004)
    for a in [-.7,0,.7]:stud((s*(.277+.143*sin(a)),1.131-.038*sin(a),-.15+.135*cos(a)),.014)
    bone=6 if s<0 else 11
    def arm(x,r):return [(s*x,1.11+r*sin(i*pi/6),-.146+r*1.12*cos(i*pi/6)) for i in range(12)]
    loft([arm(.438,.09),arm(.535,.097),arm(.624,.078)],2,.003)
    for x in [.456,.598,.615]:loft([arm(x-.006,.099),arm(x+.006,.1)],1,.002)
    plate([(s*.462,1.155,-.041),(s*.545,1.19,-.062),(s*.595,1.156,-.051),(s*.586,1.054,-.046),(s*.474,1.05,-.045)],(s*.523,1.113,-.012),0)
    for x in [.48,.57]:stud((s*x,1.118,-.023))
    bone=15 if s<0 else 18
    x=s*.192
    def leg(y,r):return [(x+r*sin(i*pi/6),y,-.05+.66*(y-.31)+r*1.24*cos(i*pi/6)) for i in range(12)]
    loft([leg(.192,.077),leg(.32,.097),leg(.426,.099)],2,.004)
    for y in [.218,.239,.39]:loft([leg(y-.008,.103),leg(y+.008,.103)],1,.002)
    plate([(x-.079,.409,.115),(x,.455,.157),(x+.08,.408,.118),(x+.048,.241,.012),(x,.202,.012),(x-.05,.253,.027)],(x,.351,.143),0,.029)
    stud((x,.414,.159),.014);stud((x,.265,.074))
out=Path('ArtSource/KoboldIron')
out.mkdir(exist_ok=True)
with (out/'Plates.bin').open('wb') as f:
    for i,objects in groups.items():
        bpy.ops.object.select_all(action='DESELECT')
        for ob in objects:ob.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.object.join()
        ob=bpy.context.object;ob.name='Plate'+str(i)
        m=ob.data
        f.write(struct.pack('<ii',i,len(m.polygons)*3))
        for p in m.polygons:
            for j in p.loop_indices:
                x,y,z=m.vertices[m.loops[j].vertex_index].co
                f.write(struct.pack('<5f',x,z,-y,*m.uv_layers.active.data[j].uv))
bpy.ops.wm.save_as_mainfile(filepath=str((out/'KoboldIron.blend').resolve()))


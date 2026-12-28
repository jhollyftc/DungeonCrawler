"""Archived procedural prototypes for the short spears, sabres and oath sword.
Unity now reads the textured meshes produced by ImportHeavyArms.py.
This script writes only the old .arm files for reference.
"""
import bpy, math, struct, pathlib, bmesh
from math import sin,cos,pi
from mathutils import Vector
root=pathlib.Path(__file__).resolve().parent
cache=root.parents[1]/'Library'/'Armoury'
cache.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
iron='34303a'; gold='d99840'; bright='f7cf7a'; black='1e1929'; wrap='742e24'
edge='eee7d6'; steel='8394a2'; dark='434b5c'; copper='985522'
palette={}
def face(points,color):
    faces.append(tuple(range(len(verts),len(verts)+len(points))))
    verts.extend(points)
    colors.append(color)
def loft(sections,c):
    n=len(sections[0])
    face(sections[0][::-1],c[0])
    for a,b in zip(sections,sections[1:]):
        for i in range(n):
            j=(i+1)%n
            face([a[i],a[j],b[j],b[i]],c[i%len(c)])
    face(sections[-1],c[0])
def turned(profile,col,n=12):
    loft([[(r*cos(i*2*pi/n),r*sin(i*2*pi/n),z) for i in range(n)] for z,r in profile],[col])
def ring(z,r,h=.011,c=gold):
    turned([(z-h*.5,r*.85),(z-h*.32,r),(z+h*.32,r),(z+h*.5,r*.85)],c)
def bar(points,c):
    sections=[]
    for i,(y,z,r) in enumerate(points):
        d=Vector(points[min(len(points)-1,i+1)][:2])-Vector(points[max(0,i-1)][:2])
        a,b=d.normalized()
        sections.append([(r*cos(k*pi/4),y-r*b*sin(k*pi/4),z+r*a*sin(k*pi/4)) for k in range(8)])
    loft(sections,[c,c,c,c,c,c,c,c])
def jewel(y,z,r,c,depth=.028):
    for side in [-1,1]:
        def plate(rx,m):
            return [(side*rx,y+r*m*cos(i*pi/4),z+1.34*r*m*sin(i*pi/4)) for i in range(8)]
        loft([plate(0,1),plate(depth,.97),plate(depth+.006,.77)],[gold,copper,bright,gold])
        loft([plate(depth+.005,.75),plate(depth+.011,.63),plate(depth+.015,.28)],[c])
def grip(c):
    turned([(-.114,.021),(-.05,.019),(.04,.018),(.1,.021)],black)
    for k in range(14):
        z=-.11+k*.0145
        sections=[]
        for i in range(17):
            a=i*2*pi/16
            r=.021+.002*abs(k-7)/7
            sections.append([(cos(a)*(r+x),sin(a)*(r+x),z+.0145*i/16+y) for x,y in [(-.003,-.002),(0,0),(.001,.003),(0,.012),(-.002,.013)]])
        loft(sections,[black,c,c,iron,black])
    for z in [-.106,.092]:
        ring(z,.026,.018)
        ring(z+.01,.024,.004,bright)
def blade(rows,base,mid,accent):
    # The turned-in fuller, spine bevel and honed edge are separate facets.
    path=[(0,-1),(.55,-.68),(1,-.28),(.72,-.17),(.72,.17),(1,.28),(.55,.68),(0,1)]
    section=path+[(-x,y) for x,y in path[-2:0:-1]]
    t=[edge,base,mid,accent,mid,base,edge]
    loft([[(x*h,y*w+off,z) for x,y in section] for z,off,w,h in rows],t+t[::-1])
def spear(k):
    hue=['45658b','61b540','65e2e0'][k]
    wood=['78503a','56392d','34303b'][k]
    end=[.67,.73,.81][k]
    turned([(-.425,.016),(-.375,.019),(-.1,.018),(.19,.019),(end,.016)],wood)
    turned([(-.49,.002),(-.417,.024),(-.38,.02)],dark)
    grip(['673828','334337','2c405a'][k])
    for z in (-.397,-.373,.13,end-.17,end-.146,end-.036):
        ring(z,.022,.009,copper if k==0 else gold)
    turned([(end-.116,.019),(end-.067,.028),(end-.032,.024),(end+.042,.027)],iron)
    ring(end-.071,.031,.018)
    ring(end-.054,.026,.005,bright)
    if k==0:
        profile=[(0,.021),(.044,.052),(.104,.049),(.256,.019),(.325,.001)]
    elif k==1:
        profile=[(0,.021),(.036,.039),(.098,.055),(.15,.036),(.215,.035),(.35,.001)]
    else:
        profile=[(0,.032),(.06,.047),(.107,.043),(.247,.031),(.402,.001)]
    blade([(end+z,0,w,min(w*.72,.018)) for z,w in profile],[steel,'718585','97b3cd'][k],dark,iron if k==0 else gold)
    for s in [-1,1]:
        if k==0:
            bar([(0,end,.019),(s*.053,end-.012,.012),(s*.085,end+.016,.002)],dark)
        elif k==1:
            for h in [0,.076]:
                bar([(s*.019,end+.063+h,.017),(s*.058,end+.069+h,.016),(s*.079,end+.026+h,.009),(s*.082,end-.016+h,.0008)],'446952')
        else:
            for h in [0,.034]:
                bar([(0,end+h,.019),(s*.063,end+.04+h,.011),(s*.095,end+.145+h,.001)],gold if h else steel)
    jewel(0,end+.011,.026,hue)
def sword(k):
    grip(['74322c','322338','3e2924'][k])
    turned([(-.166,.006),(-.151,.028),(-.133,.032),(-.109,.02)],copper if k==0 else dark)
    ring(-.137,.033)
    hue=['2f9a9c','bc2441','3e9ddb'][k]
    jewel(0,-.136,.015,hue)
    if k==2:
        for s in [-1,1]:
            bar([(0,.115,.027),(s*.088,.11,.017),(s*.129,.134,.021),(s*.158,.195,.002)],gold)
            bar([(0,.11,.018),(s*.093,.086,.009),(s*.115,.098,.003)],dark)
        blade([(.112,0,.05,.018),(.201,0,.056,.016),(.226,0,.04,.014),(.592,0,.034,.012),(.743,0,.029,.009),(.92,0,.001,.001)],steel,dark,black)
        # Chevrons along the groove. The tarnish shader conceals them until restoration.
        for s in [-1,1]:
            for j in range(16):
                z=.24+j*.021
                x=s*(.0108-.000083*j)
                for d in (-1,1):
                    y=.006*d
                    dz=.004*(1 if j%3 else -1)
                    face([(x,0,z),(x,y,z+dz),(x,y,z+dz+.003),(x,0,z+.003)],bright)
    else:
        blade([(.1,0,.028,.013),(.21,0,.032,.014),(.33,.004,.03,.013),(.47,.023,.031,.012),
               (.57,.051,.034,.011),(.62,.073,.05 if k else .033,.011),(.684,.106,.046 if k else .028,.01),
               (.734,.154,.027,.006),(.788 if k else .756,.247 if k else .196,.001,.001)],
               '697e93' if not k else '554660',iron,gold if not k else 'aa243a')
        bar([(.126,.144,.002),(.084,.102,.013),(0,.113,.02),(-.089,.13,.015),(-.122,.108,.01),(-.123,.072,.001)],gold)
        bar([(-.072,.123,.015),(-.097,.056,.012),(-.092,-.052,.011),(-.056,-.126,.014),(0,-.135,.017)],copper if k else gold)
        if k:
            for j in range(3):
                bar([(-.098,.05-j*.038,.012),(-.13,.036-j*.038,.01),(-.153,.044-j*.038,.001)],steel)
            bar([(0,.16,.023),(.047,.227,.014),(.053,.298,.001)],gold)
    ring(.119,.037,.032,dark)
    jewel(0,.128,.034,hue,.035)
for idx,key in enumerate(['Watchspike','Blackbriar','LongVigil','Reed','Gloamhook','NamelessIron']):
    verts=[];faces=[];colors=[]
    if idx<3:spear(idx)
    else:sword(idx-3)
    mesh=bpy.data.meshes.new(key)
    mesh.from_pydata(verts,[],faces)
    obj=bpy.data.objects.new(key,mesh)
    bpy.context.collection.objects.link(obj)
    obj.location.y=idx*.5
    cs=mesh.color_attributes.new(name='Metal',type='BYTE_COLOR',domain='CORNER')
    for f,color in zip(mesh.polygons,colors):
        if color not in palette:
            mat=bpy.data.materials.new(color)
            mat.diffuse_color=tuple((b/255)**2.2 for b in bytes.fromhex(color))+(1,)
            palette[color]=mat
        if color not in mesh.materials:mesh.materials.append(palette[color])
        f.material_index=mesh.materials.find(color)
        for li in f.loop_indices:cs.data[li].color_srgb=[b/255 for b in bytes.fromhex(color)]+[1]
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00001)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    bm.to_mesh(mesh);bm.free()
    mesh.calc_loop_triangles()
    with open(cache/(key+'.arm'),'wb') as f:
        for tri in mesh.loop_triangles:
            color=bytes.fromhex(mesh.materials[tri.material_index].name)
            for vi in reversed(tri.vertices):
                v=mesh.vertices[vi].co
                f.write(struct.pack('<fff',v.x,v.y,-v.z)+color)
    print(key,len(mesh.loop_triangles),'triangles')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Arms.blend'),compress=True)

"""Run in Blender 5.1 from repository root. Keep hand edits in a separate blend."""
import bpy as b, math, random, sys
from pathlib import Path
from math import sin,cos,pi,exp
from mathutils import Vector,Euler
root=Path.cwd()
src=root/'ArtSource/Moss'
out=root/'Assets/Resources/Moss'
def empty():
    b.ops.wm.read_factory_settings(use_empty=True)
    b.context.preferences.filepaths.save_version=0
def export(name,save=True):
    if save:
        b.ops.file.pack_all()
        b.ops.wm.save_as_mainfile(filepath=str(src/(name+'.blend')))
    b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),object_types={'MESH'},bake_space_transform=True,bake_anim=False,colors_type='SRGB',add_leaf_bones=False,use_custom_props=False)
def mesh(name,vs,fs):
    m=b.data.meshes.new(name);m.from_pydata(vs,[],fs);m.update()
    o=b.data.objects.new(name,m);b.context.collection.objects.link(o)
    return o
def strip(faces,a,c):
    for i in range(len(a)):
        j=(i+1)%len(a)
        faces.append([a[i],a[j],c[j],c[i]])
def ramp(t):
    t=max(0,min(1,t))
    return t*t*(3-2*t)
def expression_keys(obj,uv,w,h,scale):
    # Sculpt on the curved portrait in its own tilted eye / lip coordinates.
    # The camera can move independently of the expression and the drifting veil.
    base=obj.shape_key_add(name='Basis')
    keys=[obj.shape_key_add(name=n) for n in
          ('Blink','Search','Concern','Ease','Smile','Breath','LowerEyes')]
    for i,(u,v) in enumerate(uv):
        x,y=u*w,(1-v)*h
        if x<475 or y<87 or base.data[i].co.y>=-.022:continue
        def move(index,dx,down,out=0):
            keys[index].data[i].co+=Vector((dx,-out,-down))*scale
        def area(cx,cy,rx,ry):
            return exp(-((x-cx)/rx)**2-((y-cy+.26*(x-cx))/ry)**2)
        # Upper lid travels farther than the lower lid. Compress the visible
        # iris into the lash line, tapering the arcs at the corners of each eye.
        left=x<573
        cx,cy,rx,ry=(543.6,151.8,17,6.8) if left else (598,137.8,13.5,6.1)
        dx=x-cx
        dy=y-cy+.26*dx
        arc=max(0,1-(dx/rx)**2)
        if arc>0:
            top=-ry*arc+.5
            bottom=ry*arc+.5
            shut=ry*.57*arc+.5
            lid=(shut-max(top,min(bottom,dy)))*ramp((dy+16)/(top+16))*ramp((16-dy)/(16-bottom))
            move(0,0,lid,.6*arc)
            gaze=area(cx-1.5,cy-1,9.5,5.8)*ramp(arc*2)
            move(1,3.1*gaze,-.8*gaze)
            move(6,.35*gaze,2.9*gaze)
        brow=area(550,133,23,10) if left else area(595,122,16,9)
        inner=area(559,131,12,13) if left else area(588,123,10,11)
        move(2,inner*(1 if left else -1),-3.8*inner-1.9*brow-1.3*area(cx,cy-6,13,5),1.2*inner)
        move(3,(-2 if left else 2)*brow,2.3*inner-.5*brow,.75*brow)
        cheek=area(543,169,23,16) if left else area(610,155,12,14)
        corner=area(569,207.5,11,10) if x<588 else area(608,197,9,9)
        move(4,corner*(-3.4 if x<588 else 2.1),-6.6*corner-4.1*cheek,2*cheek+corner)
        seam=202.3-.26*(x-588)
        jaw=ramp((y-seam+1.25)/2.5)*area(589,213,21,25)
        move(5,-1.6*jaw,7.6*jaw-1.0*area(588,199,14,6),-1.75*jaw)

def ada_keys(obj,uv,w,h,scale):
    base=obj.shape_key_add(name='Basis')
    blink,look,worry,ease,smile,breath,lower=[obj.shape_key_add(name=n) for n in
          ('Blink','Search','Concern','Ease','Smile','Breath','LowerEyes')]
    for i,(u,v) in enumerate(uv):
        x,y=u*w,(1-v)*h
        if x>565 or y<89 or y>264 or base.data[i].co.y>=-.025:continue
        def move(key,dx,down,out=0):
            key.data[i].co+=Vector((dx,-out,-down))*scale
        def area(cx,cy,rx,ry):
            return exp(-((x-cx)/rx)**2-((y-cy-.14*(x-cx))/ry)**2)
        # The farther eye is smaller. Shape each lid to the painted lash line.
        far=x<456
        cx,cy,rx,ry=(428.5,144,15,8.3) if far else (490,153,19,9.7)
        dx=x-cx
        dy=y-cy-.14*dx
        arc=max(0,1-(dx/rx)**2)
        if arc>0:
            top=-ry*arc
            bottom=ry*arc
            lid=(.61*bottom-max(top,min(bottom,dy)))*ramp((dy+20)/(20+top))*ramp((20-dy)/(20-bottom))
            move(blink,0,lid,arc*.46)
            iris=area(cx+3,cy,11,7)*ramp(arc*2)
            move(look,-4.5*iris,-1.1*iris)
            move(lower,-.8*iris,4.2*iris)
        brow=area(431,122,19,11) if far else area(492,130,27,12)
        inner=area(442,125,11,11) if far else area(475,127,14,12)
        move(worry,(1.3 if far else -1.3)*inner,-5.2*inner-1.6*brow,inner)
        move(ease,(-1 if far else 1)*brow,2.3*inner+1.1*brow)
        cheek=area(417,169,14,13) if far else area(494,186,27,19)
        corner=area(416,208,10,10) if x<441 else area(467,214,13,12)
        move(smile,corner*(-1.7 if x<441 else 3),-5*corner-3.4*cheek,1.6*cheek)
        move(worry,0,5.4*corner+1.2*area(446,218,25,14))
        seam=210+.123*(x-441)
        jaw=ramp((y-seam+1.3)/2.6)*area(442,222,30,29)
        move(breath,1.2*jaw,9*jaw-1.35*area(442,206,20,6),-1.9*jaw)

def sibling(tom):
    empty()
    name='ThomasEcho' if tom else 'AdaEcho'
    source=out/('Thomas.png' if tom else 'Ada.png')
    if source.exists():
        tex=b.data.images.load(str(source))
    else:
        with b.data.libraries.load(str(src/(name+'.blend'))) as (library,loaded):
            loaded.images=[source.name]
        tex=loaded.images[0]
    w,h=tex.size
    m=b.data.materials.new('Projected light')
    m.use_nodes=True
    nt=m.node_tree
    image=nt.nodes.new('ShaderNodeTexImage');image.image=tex
    nt.links.new(image.outputs[0],nt.nodes.get('Principled BSDF').inputs[0])
    x0,y0,scale=(510,1524,.001065) if tom else (501,1524,.000864)
    def loft(label,rows,offset=0,gesture=False):
        vs=[];fs=[];uv=[];fringe=[];last=None
        expressive=label=='Face'
        # Closely spaced rings support the moving eyelids and lip separation.
        angles=[j*pi/24 for j in range(48)]
        if expressive:
            angles=sorted([j*pi/24 for j in range(-12,36)]+[(1 if tom else -1)*j*.013 for j in range(-4,111) if j!=0])
        for r0,r1 in zip(rows,rows[1:]):
            spacing=1 if expressive and 100<r1[0]<=(223 if tom else 239) else 5 if expressive else 11
            n=math.ceil((r1[0]-r0[0])/spacing)
            for t in range(n+int(r1==rows[-1])):
                y,l,r,depth=[a+(c-a)*t/n for a,c in zip(r0,r1)]
                ring=[]
                for a in angles:
                    x=l+(r-l)*(.5+.5*sin(a))
                    d=depth*cos(a)
                    if expressive and not tom:
                        def relief(cx,cy,rx,ry):
                            return exp(-((x-cx)/rx)**2-((y-cy-.14*(x-cx))/ry)**2)
                        plane=96+8*relief(462,126,68,32)+10*relief(490,180,33,23)
                        plane+=19*relief(441,177,17,17)+8*relief(450,152,12,23)
                        plane+=7*relief(444,210,29,16)+6*relief(449,241,25,15)
                        plane-=4*relief(430,144,15,10)+4*relief(490,153,20,10)
                        mask=ramp((574-x)/54)*ramp((y-65)/43)*ramp((279-y)/36)
                        d=.36*d+.64*depth+mask*(plane-.93*depth)
                    elif expressive:
                        # This is a three-quarter view. Spanning the far eye all
                        # the way round an oval makes it roll away during a turn.
                        # Keep the face on a shallow relief, with deeper curls.
                        def mound(cx,cy,rx,ry):
                            return exp(-((x-cx)/rx)**2-((y-cy+.26*(x-cx))/ry)**2)
                        plane=89+8*mound(560,124,58,28)+9*mound(547,172,31,21)
                        plane+=16*mound(583,172,15,17)+7*mound(577,148,11,24)
                        plane+=5*mound(589,202,26,15)+5*mound(584,221,19,14)
                        plane-=3*mound(544,151,17,9)+3*mound(598,138,14,8)
                        relief=ramp((x-458)/63)*ramp((y-56)/49)*ramp((249-y)/36)
                        # Shift the entire section at the far cheek. A steep
                        # return to the centre here would hide the lip corner.
                        d=.36*d+.64*depth+relief*(plane-.93*depth)
                    if label=='Linen':
                        d=.56*d+.44*depth
                    if label=='Linen':d+=sin(a*11+y*.006)*(4 if tom else 8)
                    ring.append(len(vs));vs.append(((x-x0)*scale,-(d+offset)*scale,(y0-y)*scale))
                    uv.append((x/w,1-y/h))
                    # Second UV set is the distance to the projected edge of each
                    # volume. Feather overlaps without dimming the eyes or lips.
                    margin=15+9*ramp((170-y)/44) if expressive else 10
                    if label=='Linen':margin=23
                    if expressive:margin-=5*ramp((y-220)/26)
                    side=min(1,min(x-l,r-x)/margin)*ramp(cos(a)/.50)
                    top=(y-rows[0][0])/(9 if gesture else 20)
                    fringe.append((side,min(1,top,(rows[-1][0]-y)/(33 if expressive else 20))))
                if last:strip(fs,ring,last)
                last=ring
        obj=mesh(label,vs,fs);obj.data.materials.append(m)
        layer=obj.data.uv_layers.new()
        for l in obj.data.loops:layer.data[l.index].uv=uv[l.vertex_index]
        for p in obj.data.polygons:p.use_smooth=True
        edge=obj.data.uv_layers.new(name='Veil')
        for l in obj.data.loops:edge.data[l.index].uv=fringe[l.vertex_index]
        obj.data.uv_layers.active_index=0
        if expressive:(expression_keys if tom else ada_keys)(obj,uv,w,h,scale)
    if tom:
        # Keep the nape under the curls and sweep the jaw straight into the
        # collar. A separate feathered neck left two transparent edges here.
        loft('Face',[(8,497,576,19),(15,458,604,43),(26,437,631,62),(48,413,646,81),
                     (75,404,661,103),(104,395,664,111),(130,391,654,113),(151,392,639,110),
                     (167,398,630,104),(184,406,628,98),(202,423,625,89),(217,441,619,81),
                     (226,452,612,74),(233,468,605,65),(239,477,592,55),
                     (244,476,584,49),(255,460,580,44),(269,449,575,44),
                     (290,445,573,54),(322,436,584,65)],21)
        loft('Linen',[(241,432,487,44),(252,408,535,81),(275,372,571,119),(354,317,604,164),(387,316,611,174),(440,338,620,168),(546,320,625,160),(614,303,635,155),(641,337,623,141),(700,386,619,134),(936,314,645,163),(975,336,561,125)])
        loft('Sleeve',[(398,478,486,18),(430,433,532,50),(494,422,548,66),(566,444,562,62),(601,474,531,35)],133)
        loft('Knuckle',[(278,637,657,12),(284,619,670,20),(295,612,678,28),(317,608,681,32),
                        (331,607,675,32),(346,607,662,29),(363,607,655,27),(410,580,627,30),
                        (447,542,635,53),(538,469,588,57),(581,473,548,46),(599,491,521,17)],163,True)
        loft('Far sleeve',[(444,582,632,49),(654,596,662,47),(752,625,681,36),(800,641,682,25),(853,643,691,25),(890,648,682,18),(914,648,659,6)],-19)
        for i in range(2):
            loft('Boot',[(873,366,518,70),(1050,364,495,65),(1160,331,445,63),(1266,299,432,65),(1350,330,400,40),(1430,330,408,45),(1493,345,466,47),(1519,376,440,18)] if not i else [(895,508,618,71),(1050,485,593,61),(1180,459,561,56),(1318,453,551,58),(1429,459,536,46),(1460,463,636,53),(1480,490,576,14)],-35 if i else 19)
    else:
        loft('Face',[(31,453,527,27),(41,432,561,54),(65,406,592,86),(91,390,611,107),
                     (121,381,627,116),(149,385,633,120),(170,394,636,117),(200,393,633,111),
                     (227,398,608,96),(239,405,576,88),(250,411,553,80),(258,425,544,69),
                     (263,441,539,63),(291,450,548,58),(319,455,570,73),(365,444,530,71)],20)
        loft('Braid',[(200,553,609,23),(234,539,614,38),(276,551,630,40),(307,563,631,37),
                      (332,582,650,39),(377,603,662,34),(422,612,667,29),(461,617,670,25),
                      (508,616,664,23),(566,627,656,15),(584,626,655,14),(621,623,677,27),
                      (654,635,668,14),(679,646,655,6)],22)
        loft('Linen',[(306,508,566,37),(321,464,586,83),(347,417,601,102),(397,402,613,130),
                      (461,401,611,142),(567,407,597,119),(604,411,608,114),(701,380,652,152),
                      (907,349,689,175),(1175,302,716,197),(1287,281,734,222),(1311,310,696,177),
                      (1335,366,570,97)])
        loft('Upper sleeve',[(365,403,426,26),(407,377,445,44),(434,333,451,49),
                            (477,281,448,59),(517,275,426,55),(537,287,392,49),
                            (552,316,365,27),(557,328,348,14)],5)
        loft('Knuckle',[(246,205,237,10),(256,188,247,25),(272,179,258,32),(287,181,259,34),
                        (302,189,251,30),(328,189,242,28),(350,203,251,29),(371,212,271,35),
                        (403,220,299,47),(438,213,345,56),(465,215,368,61),
                        (479,226,377,63),(501,248,383,60),(522,265,382,49),
                        (541,290,372,37),(551,310,356,21),(554,325,347,14)],25,True)
        loft('Sleeve',[(342,532,560,20),(366,507,590,48),(423,487,615,70),
                       (574,490,609,62),(689,476,586,66),(767,462,562,59),(794,462,545,36),
                       (838,438,509,34),(874,434,496,29),(900,445,484,15)],114)
    export(name)
if sys.argv[-1]=='ada':
    sibling(False)
    sys.exit(0)
if sys.argv[-1]!='rations':
    sibling(True)
    if sys.argv[-1]=='thomas':sys.exit(0)
    sibling(False)
empty()
# Small carved furniture and story props, metres. Local front is -Y.
wood=(.42,.245,.141); sap=(.57,.33,.17); end=(.25,.15,.106)
gold=(.86,.57,.24); gilt=(1,.78,.4); steel=(.255,.247,.248); coal=(.09,.073,.07)
wine=(.53,.113,.08); tan=(.94,.795,.55); clay=(.75,.34,.17); sea=(.24,.56,.53)
vs=[];fs=[];cs=[]
def add(p,c,w=1):
    vs.append(p);cs.append(tuple(min(1,v*w) for v in c)+(1,));return len(vs)-1
def box(x,y,z,w,d,h,c,tilt=0,turn=0):
    m=Euler((0,tilt,turn)).to_matrix();mid=Vector((x,y,z));b=min(.009,min(w,d,h)*.16)
    last=None
    for level,u in [(-h/2,b),(-h/2+b,0),(h/2-b,0),(h/2,b)]:
        a=w/2-u;e=d/2-u
        row=[add(mid+m@Vector((i,j,level)),c,1.22 if u else 1) for i,j in [(-a+b,-e),(a-b,-e),(a,-e+b),(a,e-b),(a-b,e),(-a+b,e),(-a,e-b),(-a,-e+b)]]
        if last:strip(fs,last,row)
        else:fs.append(row[::-1])
        last=row
    fs.append(row)
def lathe(x,y,z,profile,c):
    last=None
    for r,d in profile:
        row=[add((x+r*sin(j*pi/12),y-r*cos(j*pi/12),z+d),c,1+.09*cos(j*pi/6)) for j in range(24)]
        if last:strip(fs,last,row)
        else:fs.append(row[::-1])
        last=row
    fs.append(row)
def line(points,width,c):
    last=None
    for i,v in enumerate(points):
        t=Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])
        a=t.cross(Vector((0,1,0))).normalized()
        if a.length<.1:a=Vector((1,0,0))
        b=t.cross(a).normalized()
        row=[add(Vector(v)+width*(a*cos(j*pi/4)+b*sin(j*pi/4)),c) for j in range(8)]
        if last:strip(fs,last,row)
        last=row
def loop(x,y,z,r,c,axis=0):
    line([(x+r*sin(j*pi/10)*(axis!=1),y+r*sin(j*pi/10)*(axis==1),z+r*cos(j*pi/10)) for j in range(21)],.005,c)
def output(name):
    o=mesh(name,vs,fs)
    a=o.data.color_attributes.new(name='Tint',type='BYTE_COLOR',domain='CORNER')
    for l in o.data.loops:a.data[l.index].color_srgb=cs[l.vertex_index]
    mat=b.data.materials.new('Lacquer')
    mat.use_nodes=True
    nt=mat.node_tree
    attr=nt.nodes.new('ShaderNodeVertexColor');attr.layer_name='Tint'
    nt.links.new(attr.outputs[0],nt.nodes.get('Principled BSDF').inputs[0])
    o.data.materials.append(mat)
    vs.clear();fs.clear();cs.clear()
    export(name,name=='DutyStation');empty()
def key(x,y,z):
    loop(x,y,z,.025,gilt)
    box(x,y,z-.068,.014,.014,.092,gold)
    box(x+.012,y,z-.104,.031,.014,.022,gold)
    for j in [.029,.078,.087]:box(x,y,z-j,.021,.021,.005,gilt)
def book(x,y,z):
    box(x,y,z+.015,.516,.348,.03,wine)
    for i in [-1,1]:
        xx=x+i*.125
        box(xx,y,z+.04,.244,.324,.033,tan)
        for j in range(8):
            box(xx,y-.12+.033*j,z+.057,.207,.002,.001,wood)
            box(xx-.013,y-.109+.033*j,z+.057,.112,.004,.001,end)
            box(xx+.075,y-.109+.033*j,z+.057,.044,.005,.001,wine)
        for k in [-.095,.039,.097]:box(xx+k,y,z+.057,.002,.282,.001,clay)
    box(x-.055,y-.081,z+.059,.017,.277,.003,wine)
def plank(x,y,z,w,d,h):
    box(x,y,z,w,d,h,wood)
    for j in range(6):
        box(x+sin(j*4)*w*.14,y-d*.43+j*d*.16,z+h*.5,w*(.35+.1*cos(j)),.002,.001,sap if j%2 else end,turn=.011*sin(j))
def feet(length,height,d):
    for i in [-1,1]:
        for j in [-1,1]:
            x=i*(length/2-.065);y=j*(d/2-.062)
            box(x,y,height/2,.081,.08,height,wood)
            for z in [.05,height-.088]:
                box(x,y,z,.103,.101,.056,steel)
                box(x,y,z+.025,.108,.106,.008,gold)
                box(x,y-.052,z,.018,.009,.018,gold,pi/4)
    box(0,d*.3,.16,length,.064,.08,end)
def evening_bread():
    # The same serving hatch as Tovin's, two differently sized empty bowls,
    # a pinned sheet and two strokes of iron gall ink. No new textures.
    feet(1.12,.7,.44)
    for j in [-1,0,1]:
        box(0,.153*j,.717,1.19,.151,.056,wood)
        for k in range(3):
            box(.16*sin(k*7+j),.153*j+.044*(k-1),.746,.373+.094*k,.002,.001,end,turn=.014)
    for i in range(7):
        box((i-3)*.136,.18,1.21,.134,.067,1.02,wood if i%2 else end)
    for side in [-1,1]:
        x=.508*side
        box(x,.158,1.199,.093,.115,1.068,wood)
        for z in [.88,1.58]:
            box(x,.137,z,.118,.133,.096,steel)
            box(x,.064,z,.04,.016,.04,gold,pi/4)
        scale=1 if side<0 else .84
        profile=[(.059,0),(.08,.016),(.079,.026),(.129,.060),(.16,.126),(.16,.136),
                 (.153,.143),(.142,.135),(.139,.125),(.111,.068),(.061,.037),(.001,.034)]
        lathe(side*.232,-.041,.745,[(r*scale,z*scale) for r,z in profile],clay)
        # Open rim, darken the inside so the bowl reads as empty even in flat light.
        for k in range(24):
            cs[len(cs)-24*7+k]=(*sap,1)
        for k in range(24*4):
            cs[len(cs)-1-k]=(*end,1)
    for z in [.787,1.72]:
        box(0,.13,z,1.153,.164,.083,sap)
        box(0,.046,z-.02,1.119,.014,.009,gold)
    box(0,.124,1.315,.824,.02,.644,(.62,.413,.24))
    box(.007,.11,1.32,.793,.015,.617,tan)
    for side in [-1,1]:
        for y in [-1,1]:
            box(side*.351,.094,1.32+y*.269,.035,.019,.035,gold,pi/4)
            box(side*.351,.084,1.32+y*.269,.016,.006,.016,end,pi/4)
    # Convert just these inscriptions to coloured mesh faces.
    def lettering(text,z,width,colour,italic=False):
        font=b.data.curves.new('Lettering','FONT')
        font.body=text
        font.resolution_u=3
        font.align_x='CENTER'
        font.align_y='CENTER'
        path=Path('C:/Windows/Fonts')/('georgiai.ttf' if italic else 'georgiab.ttf')
        if path.exists():font.font=b.data.fonts.load(str(path),check_existing=True)
        obj=b.data.objects.new('Lettering',font)
        b.context.collection.objects.link(obj)
        data=obj.evaluated_get(b.context.evaluated_depsgraph_get()).to_mesh()
        scale=width/(max(v.co.x for v in data.vertices)-min(v.co.x for v in data.vertices))
        ids=[add((v.co.x*scale,.099,z+v.co.y*scale),colour) for v in data.vertices]
        for face in data.polygons:fs.append([ids[i] for i in face.vertices])
        b.data.objects.remove(obj,do_unlink=True)
    lettering('EVENING BREAD',1.515,.526,end)
    box(0,.099,1.453,.65,.003,.005,wood)
    lettering('Thomas Moss',1.361,.531,coal,True)
    lettering('Ada Moss',1.203,.382,coal,True)
    box(0,.099,1.096,.605,.003,.003,wood)
    for z,angle in [(1.369,-.042),(1.21,.015)]:
        line([(x,.091,z+angle*x+.003*sin(j*1.1)) for j in range(17) for x in [(j-8)*.039]],.007,wine)
    output('EveningBread')
evening_bread()
if sys.argv[-1]=='rations':sys.exit(0)
def rail(z,w):
    box(0,.21,z,w,.053,.169,end)
    box(0,.21,z+.089,w+.046,.076,.027,sap)
    for x in [-.46,.46]:
        box(x,.18,z,.048,.027,.18,steel)
        for i in [-1,1]:box(x,.163,z+i*.056,.017,.012,.017,gold,pi/4)
    for x in [-.32,-.218,-.12,.27,.36]:
        box(x,.14,z+.029,.017,.111,.016,gold)
        if x!=-.12:key(x,.11,z+.013)
    for i in range(2):
        x=.006+.129*i
        box(x,.157,z-.013,.111,.022,.122,tan if i else wine)
        for j in range(2+i):box(x-.022+.021*j,.144,z-.016,.007,.003,.065,gilt if not i else end,.16)
feet(1.18,.84,.52)
for i in range(4):plank(0,-.213+i*.142,.844,1.26,.14,.068)
for x in [-.48,.48]:box(x,.212,1.057,.072,.079,.449,wood)
box(0,0,.765,1.1,.457,.095,end)
for x in [-.256,.256]:
    box(x,-.236,.754,.49,.039,.099,wood)
    box(x,-.262,.754,.064,.02,.062,gold,pi/4)
    loop(x,-.284,.74,.032,gilt)
book(-.04,-.059,.878)
rail(1.204,1.125)
lathe(.35,-.046,.878,[(.055,0),(.065,.062),(.043,.09),(.047,.097)],coal)
lathe(.35,-.046,.97,[(.048,0),(.044,.013)],gold)
line([(.35,-.045,.957),(.478,0,1.24)],.005,gilt)
for j in range(32):
    x=.388+.0026*j;z=1.042+.0058*j
    for i in [-1,1]:line([(x,-.028+j*.001,z),(x+i*.032*sin(j*.097)+.01,-.026+j*.001,z+.039)],.004,steel)
for j in range(3):
    x=-.476+.052*j;z=.878
    lathe(x,-.022,z,[(.036,0),(.034,.143-.031*j)],tan)
    lathe(x,-.022,z+.054,[(.037,0),(.037,.012)],wine)
output('DutyStation')
rail(0,1.06)
output('TransferRail')
lathe(0,0,0,[(.07,0),(.08,.019),(.16,.097),(.161,.116),(.147,.119),(.138,.091),(.066,.026),(.001,.022)],clay)
lathe(0,0,.084,[(.148,0),(.157,.011),(.142,.011),(.14,0)],sea)
output('PottersBowl')
lathe(0,0,0,[(.053,0),(.065,.012),(.073,.131),(.064,.133),(.055,.029),(.001,.021)],gold)
loop(.075,0,.069,.042,gold)
output('TinCup')
for i in range(12):loop(-.19+i*.034,0,.029,.025,steel,i%2)
loop(-.23,0,.074,.077,gold)
output('Manacle')
feet(1.12,.7,.44)
for j in [-1,0,1]:plank(0,.153*j,.717,1.19,.151,.056)
box(0,.177,.98,1.12,.06,.45,end)
for j in [-1,0,1]:box(.36*j,.14,.98,.049,.035,.45,steel)
box(0,.175,1.212,1.16,.075,.036,sap)
output('ServingHatch')
lathe(0,0,0,[(.235,0),(.23,.09),(.157,.147),(.143,.52),(.19,.561),(.23,.58),(.236,.64)],end)
for z in [.071,.14,.524,.62]:lathe(0,0,z,[(.215,0),(.214,.017)],gold)
lathe(0,0,.641,[(.109,0),(.106,.023),(.023,.052),(.018,.494),(.042,.511),(.003,.571)],gold)
output('AssayPost')
lathe(0,0,0,[(.055,0),(.063,.009),(.057,.019),(.047,.018),(.045,.013)],wine)
for i in [-1,1]:
    line([(i*.025,-.019,.016),(i*.025,.014,.016),(0,.029,.016)],.003,gold)
box(0,0,.016,.061,.004,.003,gilt)
output('Impression')
box(0,0,0,.61,.031,.028,gold)
for j in [-1,1]:
    x=j*.278
    for i in range(3):
        line([(x,0,0),(x+.12*sin(i*2*pi/3),.12*cos(i*2*pi/3),-.264)],.0038,gilt)
    lathe(x,0,0,[(.042,-.3),(.124,-.268),(.12,-.26),(.038,-.289)],gold)
output('Pans')
# Shuttered service wicket cut into the guard's side of the stair.
box(0,.119,-.28,1.17,.122,1.68,coal)
for i in range(8):
    x=(i-3.5)*.127
    h=1.57-.36*x*x
    box(x,.088,-1.092+h/2,.124,.065,h,end if i%3 else wood)
for x in [-.545,.545]:
    box(x,.065,-.282,.106,.128,1.672,steel)
for z in [-1.077,-.708,.32,.524]:
    box(0,.036,z,1.19,.063,.09,steel)
    for x in [-.531,-.42,-.34,.34,.42,.531]:
        box(x,0,z,.024,.016,.024,gold,pi/4)
for x in [-.36,.36]:
    box(x,.033,-.164,.256,.068,.074,steel)
    loop(x,0,-.15,.022,gold)
output('Wicket')
box(0,0,.06,.75,.105,.127,steel)
for x in [-.299,.299]:
    box(x,-.009,.06,.047,.138,.148,gold)
    box(x,-.08,.06,.027,.022,.027,gilt,pi/4)
loop(0,-.085,0,.061,gold)
output('PassageBolt')

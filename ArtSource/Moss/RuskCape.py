"""Warden Rusk’s paired velvet panels. Units are fractions of his standing height."""
from math import cos, sin, pi
from pathlib import Path
import struct
import zlib

import bpy
import numpy as np

# Each row runs from the collar or centre seam to the outside edge.
# The first three gather at the flower clasp, then unfold over the pauldrons.
_ROWS = np.array([
    [0,    .067,-.046,.819, .078,-.046,.811, .087,-.045,.801, .094,-.044,.795],
    [.022, .063,-.043,.834, .087,-.055,.827, .111,-.059,.815, .127,-.060,.799],
    [.052, .061,-.021,.858, .099,-.041,.852, .138,-.048,.831, .159,-.046,.795],
    [.091, .060, .012,.875, .104,-.012,.873, .146,-.024,.855, .182,-.035,.800],
    [.13,  .060, .052,.870, .102, .039,.881, .146, .027,.868, .194, .005,.830],
    [.17,  .048, .086,.853, .097, .088,.864, .149, .080,.858, .197, .059,.837],
    [.21,  .019, .099,.836, .077, .116,.839, .141, .115,.836, .200, .100,.810],
    [.25,  .000, .130,.813, .062, .136,.807, .132, .141,.801, .199, .128,.777],
    [.32,  .000, .142,.751, .063, .147,.742, .125, .155,.734, .191, .135,.711],
    [.50,  .000, .133,.588, .060, .144,.577, .123, .153,.569, .193, .144,.555],
    [.72,  .004, .152,.398, .076, .164,.392, .149, .181,.391, .214, .163,.376],
    [.92,  .010, .180,.220, .087, .198,.209, .164, .205,.207, .247, .188,.207],
    [1,    .013, .197,.149, .091, .214,.141, .171, .226,.147, .257, .201,.155],
])
_TAU = 2 * pi


def _curve(nodes, pos):
    """Catmull-Rom interpolation between nodes with irregular spacing."""
    i = max(0, min(len(nodes) - 2, np.searchsorted(nodes[:,0], pos)-1))
    a, b = nodes[i], nodes[i+1]
    c, d = nodes[max(0,i-1)], nodes[min(len(nodes)-1,i+2)]
    w = b[0]-a[0]
    t = (pos-a[0])/w
    p = (b-c)*w/(b[0]-c[0])
    q = (d-a)*w/(d[0]-a[0])
    return ((1-t)**2*((1+2*t)*a+t*p)+t*t*((3-2*t)*b-(1-t)*q))[1:]


def _fold(t, u, side):
    row = _curve(_ROWS,t).reshape((4,3))
    x,y,z = _curve(np.column_stack(([0,1/3,2/3,1],row)),u)
    # Idle silhouette: compressed pinches at the shoulder, broader flutes below it.
    drift = (.12*sin(8*t+2*u) + side*.055*sin(10*t+u))*sin(pi*u)
    count = np.interp(t,[0,.15,.34,.6,1],[3.15,3.15,3.02,2.87,2.66])
    phase = _TAU*(.75+count*u+drift)
    ridge = (.88*sin(phase)+.12*cos(phase*2)+.11*sin(phase*.57+1))
    radius = np.interp(t,[0,.042,.15,.25,.47,.81,1],[.0008,.006,.009,.010,.017,.020,.025])
    radius *= min(1, u*8)+.05
    # Round outer edge, flatter strip under the woven goldwork.
    inset = max(0,(u-.68)/.32)
    radius *= 1-.54*inset
    pitch = np.interp(t,[0,.046,.107,.154,.206,.26,.66,1],[-1.42,-.91,-.43,.2,.66,1.53,1.57,1.8])
    y += sin(pitch)*ridge*radius
    z += cos(pitch)*ridge*radius
    x += .16*sin(phase+.3)*radius
    # The cloth tucks under the brass clasp. Only the left pauldron has a clasp.
    if t < .087 and side>0:
        d = ((x-.079)**2+(z-.805)**2)**.5
        y += max(0.,min(1.,(.037-d)/.013)) * max(0.,-.039-y)
    if t < .24:
        x -= .006*(1-u)**4*sin(pi*t/.24)
        z += .002*u**4*sin(pi*t/.24)
        y -= .003*u**4
    z += (.007*sin(10*u+side)+.004*cos(21*u))*t**4
    y += (.011*sin(4*u+side)+.006*cos(9*u+side))*t**3
    # A turned edge makes the hem catch the rim light in profile.
    roll = max(0,(u-.93)/.07)**2
    y += .010*roll*min(1,max(0,(t-.24)*4))
    return (side*x,y,z)


def _goldwork(u, t):
    """Acanthus scrolls built from tapering, overlapping strokes in the cloth UVs."""
    h,w = u.shape
    relief = np.zeros_like(u)
    def stroke(points, widths):
        a,b,c,d = np.array(points)*np.array([w-1,h-1])
        last = a
        for s in np.linspace(0,1,80):
            m=1-s
            x,y = a*m**3+3*b*m*m*s+3*c*m*s*s+d*s**3
            radius = np.interp(s,np.linspace(0,1,len(widths)),widths)
            x0,x1 = max(0,int(x-radius-2)),min(w,int(x+radius+3))
            y0,y1 = max(0,int(y-radius-2)),min(h,int(y+radius+3))
            dy,dx = np.ogrid[y0:y1,x0:x1]
            vx,vy = x-last[0],y-last[1]
            frac = np.clip(((dx-x)*vx+(dy-y)*vy)/max(vx*vx+vy*vy,1.e-5),-1,0)
            dist = np.hypot(dx-x-frac*vx,dy-y-frac*vy)
            q = relief[y0:y1,x0:x1]
            np.maximum(q,np.clip((radius+.75-dist)*.65,0,1)*(.51+.49*np.clip(1-dist/max(radius,.1),0,1)),out=q)
            last=(x,y)
    # The vine begins in the bottom corner and narrows towards the shoulder.
    vine = [
        [(.965,.970),(.695,.922),(.722,.877),(.845,.827)],
        [(.845,.827),(.958,.776),(.820,.759),(.790,.713)],
        [(.790,.713),(.745,.663),(.914,.645),(.833,.585)],
        [(.833,.585),(.762,.534),(.853,.515),(.802,.475)]]
    for curve, widths in zip(vine,[[1,5.5,6,5.5,4.5],[4.5,5.5,5,4],[4,4.5,3.5,3],[3,3.5,2,1.3]]):
        stroke(curve,widths)
    def leaf(at,dx,dy,r):
        index=int(at)
        s=at-index
        m=1-s
        a,b,c,d=np.array(vine[index])
        x,y = a*m**3 + b*3*m*m*s + c*3*m*s*s + d*s**3
        # Start slender, sweep out and turn back toward the base with a broad gold curl.
        stroke([(x,y),(x+.23*dx,y+.75*dy),(x+dx,y+1.15*dy),(x+.89*dx,y+.76*dy)],
               [1,r*.39,r*.73,r,r*.9,r*.57,.55])
        stroke([(x,y),(x+.23*dx,y+.75*dy),(x+.76*dx,y+.91*dy),(x+.61*dx,y+.68*dy)],
               [.2,r*.32,r*.52,r*.4,.1])
    for at,dx,dy,r in [
        (.092,-.165,-.008,7.1),(.14,-.068,-.039,8.9),(.21,.043,-.064,8.4),
        (.30,.128,-.033,7.8),(.62,-.048,-.049,6.8),(.77,-.008,-.065,8.3),
        (.85,.147,-.018,7.4),(1.04,-.119,-.054,7.2),(1.13,.085,-.050,6.5),
        (1.32,.074,-.069,7.8),(1.53,-.141,-.029,6.6),(1.71,-.101,-.012,6.8),
        (1.80,.098,-.050,6.8),(1.91,.038,-.058,6.4),(2.13,-.054,-.059,6.2),
        (2.37,.121,-.022,5.9),(2.58,-.081,-.063,6.5),(2.72,.068,-.050,5.5),
        (2.94,-.106,-.046,5.3),(3.18,.067,-.059,5.6),(3.38,-.062,-.047,5.7),
        (3.60,.065,-.046,4.7),(3.86,-.043,-.049,4.5),(3.91,.039,-.033,4.3)]:
        leaf(at,dx,dy,r)
    stripe = np.minimum(np.abs((u-.697)*w),np.where(u>.697,np.abs((t-.981)*h),100.))
    band = np.clip((5-stripe)*.8,0,1)*(.65+.35*np.clip(1-stripe/5,0,1))
    band += .47*np.clip(1.65-np.abs(stripe-7.7),0,1)
    return np.maximum(relief,band*np.clip((t-.205)*17,0,1))


def _texture(path):
    w,h=512,2048
    u,t = np.meshgrid(np.linspace(-.008,1.008,w,dtype='f'),np.linspace(-.004,1.004,h,dtype='f'))
    rng = np.random.default_rng(123)
    def grain(n):
        n0 = max(2,w//n)
        n1 = max(2,h//n)
        base = rng.standard_normal((n1,n0),dtype='f')
        x=np.linspace(0,n0-1.001,w)
        y=np.linspace(0,n1-1.001,h)
        ix=x.astype('i')
        iy=y.astype('i')[:,None]
        xp=x-ix
        yp=y[:,None]-iy
        block = base[:,ix]*(1-xp)+base[:,ix+1]*xp
        return (block[iy,:]*(1-yp[...,None])+block[iy+1,:]*yp[...,None])[:,0].astype('f')
    g1,g4,g12,g27,g68 = (grain(i) for i in (1,4,12,27,68))
    # Broken diagonal weave, muted diamonds and light nibbling along the folded seams.
    a = _TAU*(u*10.2+.4*np.sin(t*13))+.1*g12
    b = _TAU*(t*32+.25*np.sin(u*10))+.12*g12
    weave = (np.sin(a+b)+np.sin(a-b))*.5
    brocade = np.clip(1-abs(weave-.22)*9,0,1)*np.clip(.61+.4*g12,0,1)
    velvet = (1+.078*g1+.083*g4+.044*g12+.05*g27+.046*g68+.12*brocade +
              .023*np.sin(t*2301+u*1353))
    hem = np.minimum(np.abs((u-.99)*w),np.abs((t-.993)*h))
    velvet += .15*np.exp(-hem*.31)
    velvet *= (1-.22*np.exp(-((t-.24)**2/.014)))
    # The compressed folds over both shoulders retain dark, worn seams.
    angle = _TAU*(.75+3.15*u+.12*np.sin(8*t+2*u)*np.sin(np.pi*u))
    velvet *= (1-np.clip((.32-t)*13,0,1)*(.11+.29*np.clip(-np.sin(angle),0,1)**2))
    color = velvet[...,None]*[108,32,28]+brocade[...,None]*[9,6,5]
    height = _goldwork(u,t)
    dy,dx = np.gradient(height)
    light = .65+.36*height+.047*g1+.07*g4+.04*g12+.17*(dx+dy)
    thread = light[...,None]*[214,148,63]+np.clip((dx+dy)*4,0,1)[...,None]*[34,36,33]
    edge = np.maximum.reduce([np.roll(height,(dy,dx),axis=(0,1)) for dy in (-2,2) for dx in (-2,2)])
    color *= (1-.41*edge[...,None])
    mask = np.clip(height*2.5,0,1)[...,None]
    pixels = np.uint8(np.clip(color*(1-mask)+thread*mask,0,255))
    def chunk(k,data):
        return struct.pack('>I',len(data))+k+data+struct.pack('>I',zlib.crc32(k+data))
    raw = b''.join(b'\x00'+row.tobytes() for row in pixels)
    header = struct.pack('>IIBBBBB',w,h,8,2,0,0,0)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',header)+chunk(b'IDAT',zlib.compress(raw,7))+chunk(b'IEND',b''))


def build_cape(body, out):
    """Build on a centered, Z-up Rusk in T pose with the face toward -Y."""
    tex=Path(out)/'RuskCape.png'
    _texture(tex)
    mat=bpy.data.materials.new('RuskCape')
    mat.use_nodes=True
    img=mat.node_tree.nodes.new('ShaderNodeTexImage')
    img.image=bpy.data.images.load(str(tex))
    bs=mat.node_tree.nodes.get('Principled BSDF')
    mat.node_tree.links.new(img.outputs[0],bs.inputs['Base Color'])
    bs.inputs['Roughness'].default_value=.79
    verts,uv,faces=[],[],[]
    ts=np.r_[np.linspace(0,.25,13),np.linspace(.29,1,14)]
    us=np.linspace(0,1,27)
    m,n = len(ts),len(us)
    for side in (-1,1):
        start=len(verts)
        p=np.array([[_fold(t,u,side) for u in us] for t in ts])
        dt,du=np.gradient(p,axis=(0,1))
        normal=np.cross(du,dt)*side
        normal/=np.linalg.norm(normal,axis=2,keepdims=True)
        for layer in (1,-1):
            for i,t in enumerate(ts):
                for j,u in enumerate(us):
                    verts.append(p[i,j]+.00145*layer*normal[i,j])
                    uv.append(((u+.008)/1.016,1-(t+.004)/1.008))
            for i in range(m-1):
                for j in range(n-1):
                    a=start+n*i+j+(0 if layer==1 else m*n)
                    f=(a,a+1,a+1+n,a+n)
                    faces.append(f if layer*side==1 else f[::-1])
        rim=[*range(n-1), *range(n-1,n*(m-1),n),*range(n*m-1,n*(m-1),-1),*range(n*(m-1),0,-n)]
        for i,j in zip(rim,rim[1:]+rim[:1]):
            a,b=start+i,start+j
            f=(b,a,a+n*m,b+n*m)
            faces.append(f if side==1 else f[::-1])
    mesh=bpy.data.meshes.new('RuskCape')
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    layer=mesh.uv_layers.new(name='UVMap')
    for loop in mesh.loops:
        layer.data[loop.index].uv=uv[loop.vertex_index]
    for poly in mesh.polygons:
        poly.use_smooth=True
    obj=bpy.data.objects.new('RuskCape',mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj

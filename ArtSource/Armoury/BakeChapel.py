"""Blender 5.1, background. Bake the Chapel strikes for the first person rig.
Camera coordinates in metres: +x right, +y up, +z along the view.
"""
from pathlib import Path
import math, struct
import bpy
from mathutils import Vector as V

# Grip swivel path only. No position keys on the weight or the chain.
# The start and end have zero velocity. The fourth interval ends at impact.
SWEEP = [
    (.49822,.29194,.67908), (.52176,.16407,.93006), (.28128,.13547,1.11054),
    (.06075,-.08856,1.09953), (-.23312,.04058,1.00769),
    (-.35,-.036,.825), (-.48,-.08,.705), (-.51,-.09,.658)]
CHOP = [
    (.45096,.3059,.73707), (.29909,.31146,.86244), (.12603,.37578,1.12224),
    (.15187,.03166,1.14509), (.0437,-.21357,1.0086),
    (0,-.30,.815), (-.025,-.38,.76), (-.035,-.4,.75)]
HEAVY = [
    (.45741,.30057,.72567), (.29245,.31802,.86006), (.13439,.38389,1.13591),
    (.15204,.02947,1.1548), (.0433,-.21496,1.00863),
    (0,-.30,.815), (-.025,-.38,.76), (-.035,-.4,.75)]

def path(keys, u):
    k=min(int(u),len(keys)-2)
    f=u-k
    a,b,c,d=[keys[min(max(0,i),len(keys)-1)] for i in range(k-1,k+3)]
    m=(c-a)*.5 if k else V()
    n=(d-b)*.5 if k+2<len(keys) else V()
    return b+(c-b)*(f*f*(3-2*f))+m*(f*(1-f)**2)-n*(f*f*(1-f))

def simulate(keys,seconds):
    # Four spans plus a short lever from the crown to the mass centre.
    lengths=[.0816]*4+[.085]
    step=seconds/120
    points=[keys[0].copy()]
    for l in lengths: points.append(points[-1]+V((0,-l,0)))
    old=[v.copy() for v in points]
    frames=[]
    for j in range(181):
        root=path(keys,j/30)
        points[0]=root
        for i in range(1,6):
            p=points[i]
            points[i]=p+(p-old[i])*math.exp(-1.4*step)+V((0,-9.81*step**2,0))
            old[i]=p
        # Pinned swivel, heavy last joint. Work outwards from the load.
        for _ in range(18):
            for i in range(5,0,-1):
                diff=points[i]-points[i-1]
                delta=diff-diff.normalized()*lengths[i-1]
                ratio=1 if i==1 else .10 if i==5 else .5
                points[i]-=delta*ratio
                points[i-1]+=delta*(1-ratio)
        if j%5==0:
            frames.append((root.copy(),[(b-a).normalized() for a,b in zip(points,points[1:])]))
    return frames

def rings(chain):
    p=0
    for i in range(14):
        length=.0256 if i<12 else .0192 if i==12 else .085
        u=4 if i==13 else max(0,(p+length*.5)/.0816-.5)
        k=min(3,int(u))
        yield chain[k].lerp(chain[k+1],u-k).normalized(),length
        p+=length
def head(root,chain):
    return sum((d*l for d,l in rings(chain)),root.copy())


def axis(i,number):
    # Point the handle through the arc, keeping it to the inside of the chain.
    keys = ([(.52,.54,.68),(.60,.24,.72),(.48,.3,.85),(.32,.16,.93),
             (.05,.29,.92),(-.29,.14,.92),(-.62,-.24,.8)] if i<2 else
            [(.55,.54,.72),(.22,.6,.76),(.03,.52,.92),(-.25,.15,.97),
             (-.35,.19,.95),(-.45,-.35,.86),(-.52,-.72,.65)])
    return path(list(map(V,keys)),number/6).normalized()

def author():
    here=Path(__file__).resolve().parent
    art=here/'Restored'
    bpy.ops.wm.open_mainfile(filepath=str(art/'Flail_Chapel.blend'))
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.render.fps=100
    handle=bpy.data.objects['Chapel | Grip']
    parts=[handle]
    for j in range(14):
        parts.append(parts[-1].children[0])
    for part in parts:
        part.parent=None
        part.rotation_mode='QUATERNION'
    def to_scene(p):
        return V((p.x,p.z,p.y))
    def key(obj,point,direction,frame):
        obj.location=to_scene(point)
        q=V((0,0,1)).rotation_difference(to_scene(direction))
        if q.dot(obj.rotation_quaternion)<0:q.negate()
        obj.rotation_quaternion=q
        obj.keyframe_insert('location',frame=frame)
        obj.keyframe_insert('rotation_quaternion',frame=frame)
    data=bytearray()
    for i,(pathkeys,duration,title) in enumerate([(SWEEP,.22,'Forehand'),(SWEEP,.22,'Return'),
                   (CHOP,.2485,'Overhead'),(HEAVY,.2944,'Charged')]):
        frames=simulate(list(map(V,pathkeys)),duration)
        start=i*65+1
        scene.timeline_markers.new(title,frame=start)
        scene.timeline_markers.new('Contact',frame=start+round(duration*100))
        lag=0
        closest=1
        for number,(root,chain) in enumerate(frames):
            aim=axis(i,number)
            if i==1:
                for vec in [root,aim]+chain:vec.x*=-1
            position=root-aim*.3116
            frame=start+number*(duration*100/24)
            key(handle,position,aim,frame)
            point=root.copy()
            for part,(direction,length) in zip(parts[1:],rings(chain)):
                key(part,point,direction,frame)
                point+=direction*length
            if number==24:
                print(title,'contact',tuple(round(x,4) for x in point))
                assert math.hypot(point.x,point.y)<.012
            if number<24:
                lead=point-root
                lag=max(lag,lead.y if i>1 else lead.x*(-1 if i==1 else 1))
            sep=(point-root-aim*min(0,(point-root).dot(aim))).length
            closest=min(closest,sep)
            for vec in [root,aim]+chain:
                data.extend(struct.pack('<3f',*vec))
        print(title,'lead %.3f m  clearance %.3f m' % (lag,closest))
    assert len(data)==4*37*7*12
    (here.parents[1]/'Assets/Resources/Armoury/ChapelMotion.bytes').write_bytes(data)
    scene.frame_start=1
    scene.frame_end=round(frame)
    scene.frame_set(1)
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            region=area.spaces.active.region_3d
            region.view_rotation=V((0,1,0)).to_track_quat('-Z','Y')
            region.view_location=(0,.8,0)
            region.view_distance=1.65
    bpy.context.preferences.filepaths.file_preview_type='NONE'
    bpy.ops.wm.save_as_mainfile(filepath=str(art/'ChapelMotion.blend'),compress=True)

if __name__=='__main__':
    author()


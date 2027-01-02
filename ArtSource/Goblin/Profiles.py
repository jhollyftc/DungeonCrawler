"""Append additive proportions to the original Unity text mesh. Run once after rebuilding the expression mesh."""
from pathlib import Path
import re,numpy as np
s=Path('Assets/Art/Characters/Goblin/Goblin_Expressions.asset').read_text()
b=bytes.fromhex(re.search(r'_typelessdata: (\w+)',s)[1])
p=np.frombuffer(b,'<f4',25888*10).reshape(-1,10)[:,:3]*1000
tri=np.frombuffer(bytes.fromhex(re.search('m_IndexBuffer: (\\w+)',s)[1]),'<u2').reshape(-1,3)

import zlib
from scipy.sparse.csgraph import connected_components
from scipy.sparse import coo_matrix
assert 'ProfileEarL' not in s and s.count('    - name:')==11
# Weld UV splits for finding the two projecting teeth, leaving the original indices intact.
_,w=np.unique(p.round(4),axis=0,return_inverse=True)
w=w.ravel()
a=w[tri].flatten()
_,island=connected_components(coo_matrix((np.ones(a.size),(a,np.roll(w[tri],1,axis=1).flatten()))),directed=False)
island=island[w]
x,y,z=p.T
def ramp(t):
    t=t.clip(0,1)
    return t*t*(3-2*t)
def normal(pos):
    a,b,c=pos[tri].transpose(1,0,2)
    out=np.zeros_like(pos)
    face=np.cross(b-a,c-a)
    for indices in tri.T: np.add.at(out,indices,face)
    return out/np.maximum(1e-9,np.linalg.norm(out,axis=1,keepdims=True))
orig=normal(p)
vertices=shapes=channels=weights=''
offset=s.count('      index: ')
assert offset==24788
def vector(v):
    return '{x: %.8g, y: %.8g, z: %.8g}'%tuple(v)
def morph(name,mask,origin,delta):
    global vertices,shapes,channels,weights,offset
    change=(p-origin)*delta*mask[:,None]
    normals=normal(p+change)-orig
    ids=np.flatnonzero(np.linalg.norm(change,axis=1)>1e-6)
    print(name,len(ids))
    assert 50<=len(ids)<3000
    for i in ids:
        vertices+=f'    - vertex: {vector(change[i]*.001)}\n      normal: {vector(normals[i])}\n      tangent: {{x: 0, y: 0, z: 0}}\n      index: {i}\n'
    shapes+=f'    - firstVertex: {offset}\n      vertexCount: {len(ids)}\n      hasNormals: 1\n      hasTangents: 0\n'
    offset+=len(ids)
    channels+=f'    - name: {name}\n      nameHash: {zlib.crc32(name.encode())}\n      frameIndex: {11+weights.count("100")}\n      frameCount: 1\n'
    weights+='    - 100\n'
for sign,side in [(1,'L'),(-1,'R')]:
    ear=ramp((sign*y-.85)/.42)*ramp((z-5.42)/.35)*ramp((.06-x)/.39)
    morph('ProfileEar'+side,ear,[-.8,sign*.86,5.87],[.13,.29,.23])
    tooth=island[np.argmin(np.linalg.norm(p-[-2.04,sign*.43,5.48],axis=1))]
    # Select by bounds if the closest point is on a lip.
    for k in np.unique(island):
        q=p[island==k]
        if 95<len(q)<115 and sign*q[:,1].mean()>.31 and 5.45<q[:,2].max()<5.5: tooth=k
    assert 95<(island==tooth).sum()<115
    morph('ProfileTusk'+side,island==tooth,[-1.96,sign*.41,5.16],[.19,.16,.39])
nose=ramp((-x-2.04)/.32)*ramp((.34-abs(y))/.17)*ramp((6.08-z)/.34)*ramp((z-5.16)/.14)
morph('ProfileNose',nose,[-2.09,0,5.79],[.26,.29,.14])
chin=ramp((-x-1.31)/.64)*ramp((5.19-z)/.31)*ramp((.86-abs(y))/.44)*ramp((z-4.38)/.18)
morph('ProfileChin',chin,[-1.65,0,5.06],[.22,.22,.3])
for token,data in [('    shapes:',vertices),('    channels:',shapes),('    fullWeights:',channels),('  m_BindPose:',weights)]:
    s=s.replace('\n'+token,'\n'+data+token,1)
# Bind-space skin coverage travels with the animation. Red permits the olive
# pigment test around garment edges. Green includes warm face highlights.
def skin_channels(s):
    side=abs(y)
    head=(z>5.46)|((x<-.99)&(z>4.59))
    arm=(side>1.45)&(z>3.17)&(z<4.72)
    neck=(z>4.15)&(side<.72)&(x<-.78)
    allowed=head|arm|neck|(z>5.24)|(z<1.99)
    solid=head|(side>3.36)|(z<.57)|((z>1.13)&(z<1.53)&(side>.59))
    # Ivory tusks and the mouth interior are distinct welded components.
    exclude=np.zeros(len(p),bool)
    for k in np.unique(island):
        q=p[island==k]
        if len(q)<150 and q[:,0].max()<-1.6 and q[:,2].min()>4.7:exclude[island==k]=True
    colors=np.column_stack([allowed&~exclude,solid&~exclude,np.ones((len(p),2))]).astype('uint8')*255
    n=len(p)
    assert len(b)==80*n
    uv=np.frombuffer(b,'u1',n*8,40*n).reshape(-1,8)
    stream=np.column_stack([colors,uv]).tobytes()
    packed=b[:40*n]+stream+b[48*n:]
    layout='    - stream: 0\n      offset: 0\n      format: 0\n      dimension: 0\n    - stream: 1\n      offset: 0\n'
    assert s.count(layout)==1
    s=s.replace(layout,'    - stream: 1\n      offset: 0\n      format: 2\n      dimension: 4\n    - stream: 1\n      offset: 4\n')
    s=s.replace('m_DataSize: '+str(len(b)), 'm_DataSize: '+str(len(packed)))
    return re.sub(r'_typelessdata: \w+', '_typelessdata: '+packed.hex(),s)
s=skin_channels(s)
Path('Assets/Art/Characters/Goblin/Goblin_Expressions.asset').write_text(s,encoding='utf8',newline='\n')


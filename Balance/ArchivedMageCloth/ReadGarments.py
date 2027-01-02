from pathlib import Path
import numpy as np,re
paths=['Assets/Art/Characters/Goblin/Goblin_Expressions.asset','Assets/Art/Characters/Skeleton/Orders/ShrineSkeleton.asset']
for typ,path in zip(['Goblin','Mage'],paths):
 s=Path(path).read_text()
 v=s.split('m_VertexData:')[-1];N=int(re.search(r'm_VertexCount: (\d+)',v)[1])
 channels=[tuple(map(int,x)) for x in re.findall(r'stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)',v)]
 data=bytes.fromhex(re.search(r'_typelessdata: (\w+)',v)[1])
 from scipy.sparse import coo_matrix
 from scipy.sparse.csgraph import connected_components
 xyz=np.frombuffer(data,'<f4',10*N).reshape(-1,10)[:,:3]
 p=xyz[:,[1,0,2] if typ=='Goblin' else [0,1,2]]/xyz[:,2].max()
 idx=np.frombuffer(bytes.fromhex(re.search('m_IndexBuffer: (\\w+)',s)[1]),'<u2' if 'm_IndexFormat: 0' in s else '<u4').reshape(-1,3)
 _,ids=np.unique(p.round(5),axis=0,return_inverse=True)
 ii=ids[idx]
 mat=coo_matrix((np.ones(ii.size),(ii.flatten(),np.roll(ii,1,1).flatten())),shape=(ids.max()+1,)*2)
 labels=connected_components(mat,directed=False)[1][ids]
 largest=np.bincount(labels).argsort()[::-1]
 from PIL import Image
 img=Image.open(next(Path(path).parent.glob('tripo*.jpg' if typ=='Goblin' else 'shrine*basecolor.jpg')))
 uv=np.frombuffer(data,'<f4',N*(3 if typ=='Goblin' else 2),offset=N*40).reshape(N,-1)[:,-2:]
 rgb=np.asarray(img)[((1-uv[:,1])*img.height).astype(int)%img.height,(uv[:,0]*img.width).astype(int)%img.width,:3]
 np.savez('Logs/'+typ+'.npz',p=p,labels=labels,largest=largest,idx=idx,rgb=rgb,height=xyz[:,2].max())


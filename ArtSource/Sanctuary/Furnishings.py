# Run with Blender 5.1 from the project root.
import bpy, math
from mathutils import Vector
from math import sin,cos,pi
from pathlib import Path
out=Path.cwd()/'Assets/Resources/Undercroft'
bpy.ops.wm.read_factory_settings(use_empty=True)
jade=(.145,.34,.33)
trim=(.91,.66,.28)
antique=(.56,.34,.16)
lining=(.29,.13,.145)
bone=(.83,.73,.54)
ebony=(.055,.037,.043)
brilliant=(.44,1,.97)
dark=(.065,.10,.117)
verts=[]; faces=[]; colors=[]
def point(p,c,w=1):
 verts.append(tuple(p));colors.append(tuple(min(1,v*w) for v in c)+(1,));return len(verts)-1
def band(n,fn,c):
 return [point(fn(2*pi*i/n),c) for i in range(n)]
def link(a,b,rev=False,closed=True):
 for i in range(len(a) if closed else len(a)-1):
  j=(i+1)%len(a)
  f=[a[i],a[j],b[j],b[i]]
  faces.append(f[::-1] if rev else f)
def lathe(rows,c,n=32,detail=lambda a,h:0,hem=lambda a,h:0):
 old=None
 for z,x,y,r,s in rows:
  cur=band(n,lambda a:(x+(r+detail(a,z))*sin(a),y-(s+detail(a,z))*cos(a),z+hem(a,z)),c)
  if old:link(old,cur)
  old=cur
def stone(center,size,col,n=10,k=6,tilt=0):
 x,y,z=center;r,s,t=size
 old=None
 for j in range(k+1):
  h=-pi/2+.007+(pi-.014)*j/k
  cur=band(n,lambda a:(x+r*cos(h)*sin(a),y-s*cos(h)*cos(a),z+t*sin(h)+tilt*cos(h)*sin(a)),col)
  if old:link(old,cur)
  old=cur
def cord(points,r,c,n=6):
 old=None
 for j,w in enumerate(points):
  p=Vector(w); tangent=(Vector(points[min(j+1,len(points)-1)])-Vector(points[max(0,j-1)])).normalized()
  x=tangent.cross(Vector((0,1,0))).normalized()
  if x.length<.01:x=Vector((1,0,0))
  y=tangent.cross(x).normalized()
  cur=band(n,lambda a:p+r*(x*cos(a)+y*sin(a)),c)
  if old:link(old,cur)
  old=cur
def finish(name):
 m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
 attr=m.color_attributes.new(name='Tint',type='BYTE_COLOR',domain='CORNER')
 for loop in m.loops:attr.data[loop.index].color_srgb=colors[loop.vertex_index]
 for f in m.polygons:f.use_smooth=True
 obj=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(obj)
 verts.clear();faces.clear();colors.clear()
import random
from mathutils import Euler
random.seed(477)
ice=(.34,1,.96)
hot=(1,.04,.01)
fire=(1,.97,.045)
steel=(.34,.38,.43)
nickel=(.62,.64,.61)
leather=(.38,.18,.095)
rust=(.54,.19,.08)
char=(.095,.078,.082)
iron=(.20,.21,.248)
umber=(.28,.153,.114)
copper=(.76,.386,.156)
def block(p,size,c,ang=0,b=.012,rx=0,ry=0):
 x,y,z=[a/2 for a in size];b=min(b,x*.4,y*.4,z*.42)
 rot=Euler((rx,ry,ang)).to_matrix()
 old=None
 for h,w in [(-z,b),(-z+b,0),(z-b,0),(z,b)]:
  a=x-w;d=y-w
  row=[point(Vector(p)+rot@Vector((i,j,h)),c,1 if not w else 1.14) for i,j in [(-a+b,-d),(a-b,-d),(a,-d+b),(a,d-b),(a-b,d),(-a+b,d),(-a,d-b),(-a,-d+b)]]
  if old:link(old,row)
  else:faces.append(row[::-1])
  old=row
 faces.append(row)
def plate(x,y,z,r,d,h,c):
 lathe([(z-h*.5,x,y,r*.84,d*.84),(z-h*.35,x,y,r,d),(z+h*.32,x,y,r,d),(z+h*.5,x,y,r*.82,d*.82)],c,18)
def ring(x,y,z,r,rad,c):
 cord([(x+sin(a*pi/12)*r,y,z+cos(a*pi/12)*r) for a in range(25)],rad,c)
def save(name):
 bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),object_types={'MESH'},bake_space_transform=True,bake_anim=False,colors_type='SRGB',add_leaf_bones=False)
 bpy.ops.wm.read_factory_settings(use_empty=True)
# Charred stump, steel bands, anvil with tapered horn
for i in range(14):
 a=i*pi/7
 block((.233*sin(a),.233*cos(a),.324),(.117,.118,.642),random.choice([umber,leather,(.31,.182,.118)]),-a)
stone((0,0,.63),(.294,.294,.037),leather,24,4)
for z in [.093,.522]:
 plate(0,0,z,.316,.316,.105,iron)
 for i in range(15):
  a=i*pi/7.5
  stone((.316*sin(a),.316*cos(a),z),(.021,.021,.023),antique,6,4)
block((0,0,.695),(.543,.45,.117),steel)
block((0,0,.757),(.431,.358,.048),iron)
lathe([(.76,0,0,.245,.181),(.838,0,0,.162,.1),(.904,0,0,.17,.105),(.995,0,0,.334,.149)],steel,12)
block((.062,0,1.033),(.712,.356,.152),steel,b=.022)
block((.067,0,1.114),(.736,.369,.053),nickel)
old=None
for u,h,r in [(-.276,1.045,.097),(-.386,1.054,.09),(-.537,1.076,.047),(-.701,1.13,.006)]:
 row=band(14,lambda a:(u,r*1.59*sin(a),h+r*cos(a)),steel)
 if old:link(old,row)
 old=row

finish('Stump')
save('Anvil')
block((0,0,.063),(.59,.073,.068),leather,b=.013)
block((-.218,0,.073),(.162,.171,.264),steel,b=.027)
for h in [-.074,.211]:
 block((-.218,0,h),(.184,.183,.041),nickel,b=.01)
for i in range(5):block((.241-i*.069,0,.063),(.023,.083,.08),copper if i==0 else iron)
finish('Head')
save('Hammer')
for j in range(4):
 block((0,-.203+j*.133,.447),(2.32,.128,.079),[umber,leather,(.359,.23,.116),umber][j],b=.016)
for j in range(15):
 x=-1.05+j*.15
 block((x,-.202,.691),(.148,.076,.49),random.choice([umber,leather,(.295,.167,.094)]),b=.009,rx=-.089)
for h in [.542,.886,.954]:
 block((0,-.223,h),(2.318,.103,.06),antique if h==.886 else umber,b=.01)
for side in [-1,1]:
 x=1.137*side
 for h,w,d,t in [(.109,.22,.67,.161),(.413,.139,.563,.482),(.7,.165,.626,.094),(.82,.151,.313,.195),(.943,.163,.327,.083),(1.043,.133,.127,.132)]:
  block((x,-.127 if h>.7 else 0,h),(w,d,t),antique if h==.7 else umber)
 stone((x,-.121,1.13),(.086,.086,.109),antique,8,4)
 for h in [.18,.64,.97]:block((x,-.121 if h>.7 else 0,h),(.172,.325 if h>.7 else .56,.021),copper)
for x in [-.72,0,.72]:
 for d in [-1,1]:block((x,-.28,.71),(.035,.016,.236),antique,b=.003,ry=.59*d)
finish('Stall')
save('Pew')

# Unequally weighted balance; worn bronze flange, missing signet socket.
for h,r,col in [(.021,.172,antique),(.049,.151,copper),(.087,.121,iron),(.113,.089,antique)]:
 plate(0,0,h,r,r,.04,col)
lathe([(.109,0,0,.09,.09),(.196,0,0,.038,.038),(.558,0,0,.023,.023),(.62,0,0,.034,.034)],antique,8)
for z in [.248,.514,.633]:plate(0,0,z,.047,.047,.023,copper)
stone((0,0,.687),(.037,.037,.094),trim,9,4)
for s in [-1,1]:
 p=s*.305
 y=.59-s*.044
 cord([(0,0,.61),(p*.54,0,y+.026),(p*.94,0,y),(p,0,y+.038)],.022,trim)
 ring(p,0,y,.03,.008,copper)
 if s<0:
  cord([(0,0,.605),(p*.73,0,y+.098),(p,0,y+.033)],.009,antique)
 else:
  cord([(0,0,.605),(p*.73,0,y+.065),(p,0,y+.033)],.009,antique)
 for i in range(3):
  a=i*2*pi/3
  cord([(p,0,y),(p+.139*cos(a),.139*sin(a),y-.306)],.0055,copper,4)
 lathe([(y-.36,p,0,.007,.007),(y-.331,p,0,.121,.121),(y-.309,p,0,.14,.14),(y-.303,p,0,.141,.141)],antique,20)
 plate(p,0,y-.31,.149,.149,.017,trim)
stone((0,-.03,.609),(.065,.025,.065),copper)
stone((0,-.044,.609),(.034,.024,.034),ebony)
ring(0,-.057,.61,.047,.011,trim)
finish('Scale')
save('Balance')

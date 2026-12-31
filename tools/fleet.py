"""blender -b --factory-startup -P tools/fleet.py (or open the saved blend instead to rebake edits)."""
import bpy,sys,struct,zlib
from pathlib import Path
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
from math import sin,cos,pi
root=Path(__file__).resolve().parents[1]
out=root/'src/Galaxy/Fleet'
out.mkdir(exist_ok=True)
palette=['343e49','62707c','a8b7bc','ebece1','875739','ca965d','ab4832','64daff','ffbb61','526251','718e9d','266a9a','b2a88c']
def rgb(c):return bytes.fromhex(palette[c])
def mesh(name,verts,faces,c,loc,spin=0):
 m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
 ob=bpy.data.objects.new(name,m);col.objects.link(ob);ob.location=Vector(loc)+origin
 ob['spin']=spin
 mat=bpy.data.materials.get(palette[c]) or bpy.data.materials.new(palette[c])
 mat.diffuse_color=(*(pow(v/255,2.2) for v in rgb(c)),1)
 m.materials.append(mat)
 return ob
def slab(x,y,z,points,h,c,name='Plate',t=1):
 n=len(points)
 v=[(a*k,b*k,i*h/2) for i,k in [(-1,1),(1,t)] for a,b in points]
 return mesh(name,v,[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],c,(x,y,z))
def box(x,y,z,l,w,h,c,name='Panel',t=1):
 a,b=l/2,w/2
 return slab(x,y,z,[(-a,-b),(a,-b),(a,b),(-a,b)],h,c,name,t)
def cyl(x,y,z,r,length,c,axis=1,name='Axle'):
 pts=[(r*cos(i*pi/6),r*sin(i*pi/6)) for i in range(12)]
 o=slab(x,y,z,pts,length,c,name)
 o.rotation_euler[1 if axis==0 else 0]=pi/2 if axis!=2 else 0
 return o
def wheel(x,y,r,s):
 cyl(x,y,r,r,1.3,0)
 cyl(x,y+.7*s,r,r*.74,.25,4)
 for i in range(3):
  o=box(x,y+s*.9,r,r*1.65,.3,.52,5 if i else 12,'Spoke');o.rotation_euler.y=i*pi/3;o['spin']=1
 cyl(x,y+s*1.1,r,.7,.5,1)
def land(e):
 if e<2:
  if e<1:
   box(-5,0,4,9,7,2,4)
   for s in (-1,1):
    wheel(-5,4*s,3,s)
    box(-5,3*s,6,8,1,3,5 if e<0 else 1)
    box(2,s*2,4,13,.6,.7,5)
    for x in [3,9]:box(x,1.1*s,2,1,.9,4,4)
   box(6,0,5,8,3,4,4,'Horse',.85)
   box(9,0,7,2,2.5,5,4).rotation_euler.y=.4
   box(11,0,9,4,2,2,5);box(8.8,0,8,.7,1.7,4,0).rotation_euler.y=.4
   box(-4,0,7,3,3,5,12,'Rider');cyl(-4,0,10,1.7,2,2,2)
   if e==0:box(-8,0,10,.6,.6,9,4);box(-10,0,13,4,.6,3,6,'Standard')
   else:box(2,0,8,13,.6,.6,1,'Lance')
  else:
   box(-4,0,3,14,3,2,4);cyl(4,0,6,1.7,15,1,0,'Cannon');cyl(11,0,6,2,2,0,0)
   for s in [-1,1]:wheel(0,s*3,4,s)
  return
 paint=[9,10,1,3][e-2]
 for s in [-1,1]:
  y=4*s
  if e<5:
   box(0,y,2,18,3,4,0,'Track')
   for x in range(-8,9,4):
    cyl(x,y+s*1.4,2,1.8,.7,1);cyl(x,y+s*1.8,2,.8,.3,2)
   for j in range(9):
    o=box(2*j-8,y,.4,1.15,3.7,.8,1 if j%2 else 2,'Tread');o['spin']=2
  else:
   box(0,y,3,20,3,3,1,'Hover pod',.89)
   for j in range(9):
    o=box(2*j-8,y+s*1.6,2.7,1.5,.6,.9,7,'Flux');o['spin']=3
  box(0,y,4.6,20,3,1.2,paint)
  box(9.7,y,4.7,.6,1.7,.8,8)
  box(-9.8,y,4.7,.5,1.5,1,6)
 box(0,0,5,21,9,3,paint,'Hull',.8)
 for x in range(-8,-4):box(x,0,6.6,.5,5,.35,0)
 if e==4:box(-6,0,8,4,9,3,10,'Capacitor')
 if e==2:cyl(-1,0,8,4,3,9,2,'Turret')
 else:box(-1,0,8,12 if e==3 else 10,8,3.4,paint,'Turret',.72)
 cyl(-2,1,10,2,.7,2,2,'Hatch')
 box(1,-2,10,3,1,.8,7 if e>=4 else 0)
 cyl(8,0,8.2,.84,13,1 if e!=2 else 0,0,'Gun')
 if e==3:box(-4,2,11,.4,.4,5,0)
 if e>=4:
  for s in [-1,1]:box(8,s,8.7,13,.65,.75,7,'Rail')
  box(-1,0,9.8,8,.8,.6,11)
def air(e):
 c=[5,10,2,3][e-2]
 box(-2,0,0,21,4,3,c,'Fuselage',.75)
 box(4,0,1.6,7,2.8,2,11,'Canopy',.65)
 box(5,0,2.7,3,1.3,.3,7)
 if e==2:
  for z in [-1,3.6]:box(1,0,z,6,25,.8,12,'Wing')
  for s in [-1,1]:box(1,9*s,1,1,.6,5,4)
  cyl(10,0,0,2,3,6,0)
  box(12,0,0,.5,.7,10,0,'Propeller').rotation_euler.x=.6
 else:
  slab(8,0,0,[(0,-2),(7,0),(0,2)],1.5,c,'Nose')
  for s in [-1,1]:
   tip=[-7,-10,-2][e-3]
   slab(0,0,0,[(8,1*s),(tip,13*s),(tip-3,13*s),(-7,s)],.9,c,'Wing')
   box(tip-1,12*s,.5,3,1,.5,6 if e==3 else 7)
   cyl(-6,2.3*s,0,1.45,13,1,0,'Engine')
   cyl(-13,2.3*s,0,1,.9,8 if e==3 else 7,0)
   if e==5:box(3,6*s,1,12,1.5,1.5,11,'Canard').rotation_euler.z=s*.48
   if e==4:box(-9,8*s,1,6,1,.7,7)
   if e>=4:box(-6,2.3*s,1.5,10,.8,.4,7)
 box(-10,0,0,4,12,.75,c,'Tail')
 for y in ([-2,2] if e>=4 else [0]):
  box(-10,y,2,4,.7,5,6 if e==2 else c,'Fin',.55).rotation_euler.y=-.38
if not bpy.data.filepath:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 for i,(name,e) in enumerate([('Land',j) for j in range(-1,6)]+[('Air',j) for j in range(2,6)]):
  col=bpy.data.collections.new(name+str(e+1));bpy.context.scene.collection.children.link(col)
  origin=Vector(((i%4)*38,(i//4)*38,0));col['base']=list(origin)
  (land if name=='Land' else air)(e)
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'dist/Galaxy-Fleet.blend'))
# Orthographic ray bake with flat, quantized lighting. Read editable mesh objects.
def chunk(k,d):return struct.pack('>I',len(d))+k+d+struct.pack('>I',zlib.crc32(k+d))
for col in bpy.context.scene.collection.children:
 if 'base' not in col:continue
 plane=col.name.startswith('Air')
 steps,views=(3,32) if plane else (8,16)
 size=48;w=size*steps;h=size*views;buf=bytearray(w*h*4)
 for step in range(steps):
  verts=[];faces=[];colors=[]
  for o in col.objects:
   if o.type!='MESH' or o.hide_render:continue
   mat=o.matrix_world.copy();mat.translation-=Vector(col['base'])
   spin=o.get('spin',0);c=palette.index(o.data.materials[0].name)
   if spin==1:mat=mat@Matrix.Rotation(step*pi/4,4,'Y')
   if spin==2:mat.translation.x=((mat.translation.x+9-step*.5)%18)-9
   if spin==3 and (round(mat.translation.x/2)+step)%4<2:c=11
   n=len(verts);verts.extend(mat@v.co for v in o.data.vertices)
   for p in o.data.polygons:
    faces.append([n+k for k in p.vertices]);colors.append(c)
  tree=BVHTree.FromPolygons(verts,faces)
  for view in range(views):
   rot=Matrix.Rotation(view*2*pi/views,3,'Z')@Matrix.Rotation((step-1)*.4 if plane else 0,3,'X')
   inv=(Matrix.Rotation(-.35 if plane else -1.05,3,'X')@rot).transposed()
   ray=inv@Vector((0,0,-1));light=inv@Vector((-.45,.55,.7))
   for y in range(size):
    start=inv@Vector((0,((24 if plane else 32)-y-.5)/1.42,60))
    right=inv@Vector((1/1.42,0,0))
    for x in range(size):
     hit,normal,index,d=tree.ray_cast(start+right*(x-23.5),ray)
     if index is None:continue
     c=colors[index];v=normal.dot(light)*(1 if normal.dot(ray)<0 else -1)
     shade=1 if c in (7,8) else (1.08 if v>.54 else .88 if v>.1 else .66)
     off=4*((view*size+y)*w+step*size+x)
     buf[off:off+4]=bytes([min(255,int(b*shade)) for b in rgb(c)]+[255])
 raw=b''.join(bytes(1)+buf[i:i+w*4] for i in range(0,len(buf),w*4))
 (out/(col.name+'.png')).write_bytes(bytes.fromhex('89504e470d0a1a0a')+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))


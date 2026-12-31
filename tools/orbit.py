"""blender -b --factory-startup -P tools/orbit.py or open Galaxy-Orbit.blend to export edits."""
from pathlib import Path
lib=Path(__file__).with_name('fleet.py').read_text()
exec(lib[:lib.index('def wheel')])
out=root/'src/Galaxy/Orbit'
out.mkdir(exist_ok=True)
names=['Satellite','Station','Probe','Collector','Crewed','Launch']
def panels(x,y,n):
 for s in [-1,1]:
  box(s*x/2,y,0,x,.095,.095,5)
  for j in range(n):
   a=s*(x+j*.44)
   box(a,y,0,.43,1.32,.065,2)
   for k in range(3):box(a,y+(k-1)*.42,0,.39,.39,.08,11)
def drum(x,y,r,l,c):
 cyl(x,y,0,r,l,c)
 for s in [-1,1]:cyl(x,y+s*l*.43,0,r*1.04,.065,1)
def motor(x,y,r):
 cyl(x,y,0,r,.38,0)
 cyl(x,y-.2,0,r*.76,.04,7)
def dish(x,y,z,r):
 for j in range(4):cyl(x,y+.07*j,z,r*(.4+.2*j),.08,3 if j==3 else 2)
 cyl(x,y+.33,z,.035,.42,0)
 cyl(x,y+.55,z,.09,.12,5)
if not bpy.data.filepath:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 for i,name in enumerate(names):
  col=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(col)
  origin=Vector(((i%3-1)*8,(i//3)*8,0))
  col['origin']=list(origin)
  if i==0:
   panels(.85,0,5);drum(0,0,.58,1.3,5);dish(0,.65,0,.76)
   box(0,0,.54,.68,.72,.2,3)
   for x in [-.25,.25]:cyl(x,-.94,0,.12,.9,0);cyl(x,-1.36,0,.08,.08,7)
  elif i==1:
   drum(0,0,.43,4,3)
   for s in [-1,1]:
    panels(1.65,s*1.12,4);drum(s*.96,0,.3,3,2)
    for y in [-1,0,1]:cyl(s*.52,y,0,.2,1.1,3,0)
    drum(0,2.08*s,.3,.4,5)
   cyl(0,0,.48,.55,.55,3,2);cyl(0,0,.8,.38,.18,11,2)
  elif i==2:
   drum(0,-.55,.55,1.2,5);dish(0,.12,0,1.25)
   for s in [-1,1]:
    cyl(s*.96,-.6,0,.05,1.6,2,0);drum(s*1.6,-.6,.22,.88,1)
   motor(0,-1.32,.25)
  elif i==3:
   drum(0,0,.49,3.1,1)
   for s in [-1,1]:
    box(s*.85,0,0,1.5,.36,.34,5)
    for j in [1,2]:
     x=s*j*.69
     drum(x,0,.36,2.45,3);motor(x,-1.4,.3)
     cyl(x,.2,0,.37,.4,5)
   for j in range(5):cyl(0,1.43+j*.14,0,.55+j*.14,.15,2)
   cyl(0,2.15,0,1,.06,0);cyl(0,2.19,0,.65,.045,7)
  elif i==4:
   slab(0,0,0,[(-2,-1.5),(0,-1.25),(2,-1.5),(1.95,-.9),(0,1.47),(-1.95,-.9)],.21,3)
   drum(0,0,.52,3,3)
   for j in range(5):cyl(0,1.58+.15*j,0,.48-.09*j,.16,3)
   box(0,.74,.45,.76,.75,.32,11,t=.62)
   for s in [-1,1]:
    drum(s*.74,-.86,.24,1.4,2);motor(s*.74,-1.73,.24)
    box(s*1.8,-1.12,.2,.12,.62,.65,11,t=.6)
   motor(0,-1.68,.43)
  else:
   drum(0,0,.43,4,3)
   for j in range(6):cyl(0,2+.13*j,0,.42-.066*j,.14,3)
   for s in [-1,1]:
    drum(s*.63,-.61,.22,2.76,5);motor(s*.63,-2.16,.21)
    cyl(s*.63,-2.58,0,.14,.56,8)
   motor(0,-2.14,.4);cyl(0,-2.73,0,.25,.84,8)
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'dist/Galaxy-Orbit.blend'))
for name in names:
 col=bpy.data.collections[name];origin=Vector(col['origin'])
 tris=[]
 for ob in col.all_objects:
  if ob.type!='MESH':continue
  m=ob.data;m.calc_loop_triangles()
  for tri in m.loop_triangles:
   color=ob.material_slots[tri.material_index].material.name[:6]
   verts=[ob.matrix_world@m.vertices[j].co-origin for j in reversed(tri.vertices)]
   tris.append(bytes.fromhex(color)+struct.pack('<9f',*(v[k] for v in verts for k in (0,2,1))))
 (out/(name+'.meshbin')).write_bytes(b''.join(tris))
 print(name,len(tris))

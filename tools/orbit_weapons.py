"""blender -b --factory-startup -P tools/orbit_weapons.py or open Galaxy-Weapons.blend to rebake."""
from pathlib import Path
source=Path(__file__).with_name('orbit.py').read_text()
exec(source[:source.index('if not bpy.data.filepath')])
names=['OrbitalCannon','OrbitalMissile','FlightMissile','FlightShell']
def socket(index,x,y,z):
 ob=bpy.data.objects.new('Outlet'+str(index),None)
 col.objects.link(ob);ob.location=origin+Vector((x,y,z))
 ob.empty_display_type='ARROWS';ob.empty_display_size=.25
def tube(x,z):
 cyl(x,.32,z,.335,1.85,2)
 for y in [-.48,.8,1.21]:cyl(x,y,z,.35,.12,0)
 cyl(x,1.3,z,.32,.08,7)
 cyl(x,1.35,z,.265,.05,0)
 cyl(x,1.39,z,.145,.04,3)
if not bpy.data.filepath:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 for i,name in enumerate(names):
  col=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(col)
  origin=Vector(((i%2)*8,-(i//2)*5,0))
  col['origin']=list(origin)
  if i<2:
   panels(1.28,-.72,4)
   drum(0,-.82,.72,1.45,3)
   motor(0,-1.65,.46)
   for s in [-1,1]:
    box(s*.77,-.62,0,.32,1.18,.65,1)
    for j in range(4):box(s*.77,-.99+j*.23,.34,.24,.12,.05,5)
  if i==0:
   drum(0,.23,.5,.87,1)
   cyl(0,1.25,0,.19,1.6,0)
   for j in range(5):cyl(0,.71+.19*j,0,.235,.09,2)
   for s in [-1,1]:
    box(s*.32,.86,0,.14,1.32,.29,3)
    box(s*.32,.92,.15,.08,.94,.035,8)
   cyl(0,1.97,0,.27,.36,1)
   cyl(0,2.16,0,.265,.06,8)
   cyl(0,2.2,0,.18,.04,0)
   socket(0,0,2.22,0)
  elif i==1:
   for j,(x,z) in enumerate([(-.38,.38),(.38,.38),(.38,-.38),(-.38,-.38)]):
    tube(x,z);socket(j,x,1.41,z)
  elif i==2:
   cyl(0,0,0,.14,1.08,3)
   for j in range(4):cyl(0,.57+j*.07,0,.135-.03*j,.08,1)
   for s in [-1,1]:box(s*.19,-.37,0,.12,.32,.055,11)
   cyl(0,-.58,0,.115,.12,7)
  else:
   cyl(0,0,0,.125,.54,5)
   cyl(0,.31,0,.095,.1,3)
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'dist/Galaxy-Weapons.blend'))
exec(source[source.index('for name in names:'):])
for name in names[:2]:
 col=bpy.data.collections[name];origin=Vector(col['origin'])
 with (out/(name+'.ports')).open('wb') as f:
  for ob in sorted(col.all_objects,key=lambda o:o.name):
   if ob.type=='EMPTY' and ob.name.startswith('Outlet'):
    v=ob.matrix_world.translation-origin
    f.write(struct.pack('<3f',v.x,v.z,v.y))
    print(name,ob.name,tuple(v))

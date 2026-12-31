"""Bake five original modular capital ships into the mod's shared flat-shaded mesh format.
blender -b --factory-startup -P tools/orbit_frontier.py
Re-open dist/Galaxy-Frontier.blend and run this script again to rebake hand edits.
"""
from pathlib import Path
source=Path(__file__).with_name('orbit.py').read_text()
exec(source[:source.index('if not bpy.data.filepath')])
names=['Freighter','Frigate','Cruiser','Battleship','LandingShip']
# x crosses the deck, +y points at the bow, z points out of the dorsal side.
def spine(x,z,sections,c,name='Armour'):
 pts=[]; faces=[]
 for y,w,h in sections:
  for u,v in [(1,.49),(.60,1),(-.60,1),(-1,.49),(-1,-.49),(-.60,-1),(.60,-1),(1,-.49)]:
   pts.append((w*u,y,h*v))
 faces.append(tuple(range(8)))
 for j in range(len(sections)-1):
  for i in range(8):
   a=j*8+i;b=j*8+(i+1)%8;faces.append((a,a+8,b+8,b))
 faces.append(tuple(reversed(range(len(pts)-8,len(pts)))))
 mesh(name,pts,faces,c,(x,0,z))
def bell(x,y,z,r):
 for i,(c,f,l) in enumerate([(0,1,.19),(2,1.04,.073),(0,.84,.085),(7,.71,.034),(3,.44,.021)]):
  cyl(x,y,z,r*f,l,c,1,'Drive')
  y-=l*.5+[.0365,.0425,.017,.0105,0][i]
def bridge(x,y,z,r):
 box(x,y,z,.84*r,.87*r,.34*r,0,'Bridge',.77)
 box(x,y+.11*r,z+.175*r,.82*r,.49*r,.105*r,7,'Viewports',.95)
 box(x,y,z+.29*r,.83*r,.73*r,.15*r,3,'Roof',.7)
 for s in [-1,1]:cyl(x+s*.34*r,y-.28*r,z+.265*r,.029*r,.59*r,5,2,'Aerial')
def turret(x,y,z,r,dual=True):
 cyl(x,y,z,r*.35,r*.17,0,2,'Swivel')
 box(x,y,z+.12*r,.68*r,.62*r,.28*r,1,'Casemate',.72)
 for side in ([-1,1] if dual else [0]):
  q=x+.138*side*r
  cyl(q,y+.50*r,z+.15*r,.066*r,1.02*r,0,1,'Barrel')
  cyl(q,y+.95*r,z+.15*r,.084*r,.18*r,2,1,'Muzzle')
  cyl(q,y+1.048*r,z+.15*r,.05*r,.029*r,8,1,'Bore')
def container(x,y,z,c):
 box(x,y,z,.66,.67,.58,c,'Container',.92)
 for a in [-1,1]:
  box(x,y+a*.24,z,.682,.061,.611,0,'Lock rail')
  box(x+a*.20,y,z+.299,.054,.40,.033,3,'Warning')
def hull(k):
 if k==0:
  spine(0,0,[(-2,.55,.35),(-1.7,.73,.4),(-1.32,.37,.27),(1.4,.37,.27),(1.53,.6,.4),(1.98,.50,.31),(2.16,.32,.16)],2)
  bridge(0,1.55,.32,.85)
  for s in [-1,1]:
   for i in range(4):container(s*.658,-.975+i*.69,.01,[5,1,5,4][i])
   bell(s*.375,-2.02,0,.293)
   box(s*.23,.06,.285,.1,2.82,.092,1,'Spine')
  for j in range(7):box(0,-1.22+.41*j,.315,.35,.16,.065,0,'Vent')
 elif k==4:
  spine(0,0,[(-1.62,.74,.42),(-.93,.91,.5),(.9,.84,.53),(1.61,.59,.34),(1.72,.55,.19)],2,'Drop hull')
  bridge(0,.44,.45,1)
  box(0,-.64,.528,.71,1.01,.17,1,'Hatch',.86)
  for s in [-1,1]:
   spine(1.02*s,0,[(-1.48,.18,.27),(-.98,.296,.41),(.76,.296,.41),(1.26,.19,.24)],1,'Landing pod')
   for y in [-1.05,.77]:cyl(s*1.03,y,-.4,.22,.31,0,2,'Landing foot')
   bell(s*.49,-1.68,0,.27)
   bell(s*1.02,-1.53,0,.17)
   for j in range(4):box(s*.68,-.97+j*.46,.434,.136,.21,.077,8,'Warning')
  for i in range(4):box(0,1.76-i*.067,-.18+i*.096,1.02,.073,.071,0 if i%2 else 5,'Ramp')
 else:
  cruiser=k==2; dread=k==3
  scale=[0,.78,.93,1.10][k]
  width=.61 if dread else .46 if cruiser else .32
  length=2.25*scale
  spine(0,0,[(-length,width,.325),(-length*.7,width*1.17,.39),(.03,width,.36),(length*.71,width*.72,.255),(length,width*.35,.13)],2,'Keel')
  spine(0,.16,[(-length*.88,width*.66,.28),(-.55,width*.98,.366),(.63,width*.65,.26),(length*.95,.095,.02)],1,'Dorsal stripe')
  bridge(0,-.57,.49,scale)
  for sign in [-1,1]:
   x=sign*(width+.21)
   bow=length*(.51 if dread else .16 if cruiser else -.05)
   spine(x,0,[(-length*.96,.243,.24),(-length*.69,.32,.345),(bow*.54,.256,.25),(bow+.28,.082,.123)],3,'Sponson')
   for j in range(4):
    y=-length*.81+.245*j
    box(x,y,.319,.337,.14,.073,0 if j!=3 else 1,'Heat exchanger')
   bell(x,-length*.98,0,.256)
   box(x*1.29,-length*.35,.08,.115,.83,.224,1,'Roundel')
   box(x*1.32,-length*.36,.205,.066,.42,.05,7,'Position light')
   for j in range(3):box(sign*width*.84,.23+j*.28,.253-j*.022,.122,.148,.074,8 if j==1 else 0,'Port')
   if dread or cruiser:
    turret(x,.04,.33,.61 if dread else .51,dread)
    spine(sign*.255,-.105,[(.73,.15,.12),(length*.87,.105,.115),(length+.245,.086,.08)],0,'Railgun')
    box(sign*.25,length+.23,-.1,.08,.07,.084,7,'Emitter')
   if dread:
    spine(sign*1.145,-.05,[(-2.11,.173,.23),(-1.4,.231,.31),(.31,.18,.24),(.85,.095,.1)],1,'Launch bay')
    for j in range(5):box(sign*1.151,-1.44+j*.285,.24,.225,.153,.065,3 if j%2 else 0,'Launch door')
    bell(sign*1.15,-2.21,-.05,.153)
  bell(0,-length-.07,0,width*.65)
  turret(0,.46,.433,scale,cruiser or dread)
  if dread:
   turret(0,1.22,.336,.81)
   turret(0,-1.57,.48,.72)
  elif not cruiser:
   for s in [-1,1]:
    obj=box(s*.73,-.66,.32,.082,.83,.61,1,'Vane',.66);obj.rotation_euler.y=s*.46
if not bpy.data.filepath:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 for k,name in enumerate(names):
  col=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(col)
  origin=Vector(((k-2)*4.8,0,0))
  col['origin']=list(origin)
  hull(k)
 bpy.ops.wm.save_as_mainfile(filepath=str(root/'dist/Galaxy-Frontier.blend'))
exec(source[source.index('for name in names:'):])


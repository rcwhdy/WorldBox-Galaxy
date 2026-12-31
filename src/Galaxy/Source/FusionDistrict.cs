using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Galaxy
{
    // A separate ground layer keeps WorldTile, biome simulation and saves untouched.
    internal static class FusionDistrict
    {
        static Tilemap layer, lanes;
        static readonly TileBase[] atlas=new TileBase[FusionPaving.Count];
        static readonly HashSet<long> kingdoms=new HashSet<long>();
        static readonly HashSet<City> cities=new HashSet<City>();
        static Dictionary<Vector3Int,int> current=new Dictionary<Vector3Int,int>(), next=new Dictionary<Vector3Int,int>();
        static readonly List<Vector3Int> positions=new List<Vector3Int>();
        static readonly List<TileBase> tiles=new List<TileBase>();
        static readonly List<TileBase> overlays=new List<TileBase>();
        static float timer;
        static bool warned;

        static void CreateLayer()
        {
            var root=World.world.tilemap;
            var road=root.GetComponentsInChildren<TilemapExtended>(true);
            foreach(var original in road)
            {
                if(original.z!=TopTileLibrary.road.render_z) continue;
                var source=original.GetComponent<TilemapRenderer>();
                var go=new GameObject("Galaxy Fusion District",typeof(Tilemap),typeof(TilemapRenderer));
                go.layer=original.gameObject.layer;
                go.transform.SetParent(original.transform.parent,false);
                go.transform.localPosition=original.transform.localPosition;
                go.transform.localScale=original.transform.localScale;
                go.transform.localRotation=original.transform.localRotation;
                var renderer=go.GetComponent<TilemapRenderer>();
                renderer.sharedMaterial=source.sharedMaterial;
                renderer.sortingLayerID=source.sortingLayerID;
                renderer.sortingOrder=(int)TileZIndexes.grey_goo+1;
                layer=go.GetComponent<Tilemap>();
                layer.tileAnchor=new Vector3(.5f,.5f,0);
                lanes=Object.Instantiate(layer,original.transform.parent);
                lanes.name="Galaxy Transit";
                lanes.GetComponent<TilemapRenderer>().sortingOrder=renderer.sortingOrder+1;
                current.Clear();
                return;
            }
        }

        static readonly Color32[] colors={
            new Color32(77,95,112,255), new Color32(106,126,142,255),
            new Color32(149,163,171,255), new Color32(177,187,189,255),
            new Color32(198,207,204,255), new Color32(98,216,255,255),
            new Color32(224,226,218,255), new Color32(255,184,103,255),
            new Color32(83,125,78,255), new Color32(0,0,0,0),
            new Color32(117,151,84,255), new Color32(60,100,72,255)
        };

        static Texture2D texture;

        static TileBase Get(int key)
        {
            if(atlas[key]!=null) return atlas[key];
            if(texture==null)
            {
                // Terrain is sampled at twice the previous scale, so share
                // each 2x2 pixel block. Road and apron sprites stay full-res.
                const int width=1024;
                const int split=(FusionPaving.Road+127)/128*8;
                const int atlasHeight=split+(FusionPaving.Count-FusionPaving.Road+63)/64*16;
                texture=new Texture2D(width,atlasHeight,TextureFormat.RGBA32,false);
                texture.filterMode=FilterMode.Point;
                texture.wrapMode=TextureWrapMode.Clamp;
                var pixels=new Color32[width*atlasHeight];
                for(int k=0;k<FusionPaving.Count;k++)
                {
                    bool ground=k<FusionPaving.Road;
                    int size=ground?8:16, col=width/size;
                    int index=ground?k:k-FusionPaving.Road;
                    int start=(ground?0:split)+index/col*size;
                    for(int y=0;y<size;y++)
                    for(int x=0;x<size;x++)
                        pixels[(start+y)*width+index%col*size+x]=colors[FusionPaving.Pixel(k,ground?2*x:x,ground?2*y:y)];
                }
                texture.SetPixels32(pixels);
                texture.Apply(false,true);
            }
            var tile=ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
            tile.colliderType=UnityEngine.Tilemaps.Tile.ColliderType.None;
            int n=key-FusionPaving.Road;
            Rect rect=n<0?new Rect(key%128*8,key/128*8,8,8):
                new Rect(n%64*16,(FusionPaving.Road+127)/128*8+n/64*16,16,16);
            tile.sprite=Sprite.Create(texture,rect,new Vector2(.5f,.5f),n<0?2:4,0,SpriteMeshType.FullRect);
            atlas[key]=tile;
            return tile;
        }

        static bool Safe(WorldTile t)
        {
            return t!=null && t.main_type!=null && t.main_type.soil && !t.isOnFire() &&
                   t.burned_stages==0;
        }

        static bool Ground(WorldTile t,City city)
        {
            return t!=null && t.zone_city==city && Safe(t) && (t.top_type==null ||
                (t.top_type.is_biome && !t.top_type.farm_field && !t.top_type.road));
        }

        static int Radius(Building b,City city)
        {
            if(b==null || b.asset==null || b.data==null || b.kingdom!=city.kingdom ||
               !b.isAlive() || !b.isUsable() || b.isAbandoned() || b.isUnderConstruction()) return 0;
            if(b.asset.id==FusionFood.Id) return 25;
            if(b.asset.id==SpaceTechBuildings.FusionLabId) return 30;
            string type=b.asset.type;
            if(!SpaceBuildingVisuals.IsCivicType(type) || CivicDevelopment.Level(b)!=5) return 0;
            return type=="type_hall" || type=="type_market"?30:25;
        }

        static bool NaturalResource(Building b)
        {
            if(b==null || b.asset==null || !b.isAlive() || b.isOnRemove() || b.asset.city_building ||
               b.asset.type=="type_crops") return false;
            switch(b.asset.building_type)
            {
                case BuildingType.Building_Tree:
                case BuildingType.Building_Mineral:
                case BuildingType.Building_Plant:
                case BuildingType.Building_Fruits: return true;
                default: return false;
            }
        }

        // Run on simulation surveys rather than camera updates. Finish the
        // zone enumeration before asking WorldBox to remove any resources.
        internal static void Expand(Kingdom kingdom)
        {
            if(Config.paused || SmoothLoader.isLoading() || PlanetSwitcher.Switching) return;
            var remove=new HashSet<Building>();
            foreach(var city in kingdom.cities)
            {
                if(city==null || city.buildings==null) continue;
                foreach(var b in city.buildings)
                {
                    int radius=Radius(b,city);
                    if(radius==0 || b.current_tile==null) continue;
                    var origin=b.current_tile.zone;
                    for(int x=origin.x-4;x<=origin.x+4;x++)
                    for(int y=origin.y-4;y<=origin.y+4;y++)
                    {
                        var z=World.world.zone_calculator.getZone(x,y);
                        if(z==null || z.city!=city) continue;
                        foreach(var resource in z.buildings_all)
                        {
                            if(!NaturalResource(resource) || remove.Contains(resource)) continue;
                            var tile=resource.current_tile;
                            if(!Ground(tile,city)) continue;
                            int dx=tile.pos.x-b.data.mainX,dy=tile.pos.y-b.data.mainY;
                            if(!FusionSpacing.Contains(dx,dy,radius==30)) continue;
                            bool allowed=true;
                            foreach(var part in resource.tiles)
                                if(part==null || part.zone_city!=city || part.Type.farm_field)
                                { allowed=false; break; }
                            if(allowed) remove.Add(resource);
                        }
                    }
                }
            }
            foreach(var resource in remove)
                if(NaturalResource(resource)) resource.startDestroyBuilding();
        }

        static bool Road(WorldTile t)
        {
            return t!=null && t.top_type==TopTileLibrary.road && t.zone_city!=null &&
                   t.zone_city.kingdom!=null && kingdoms.Contains(t.zone_city.kingdom.id) && Safe(t);
        }

        static bool Shoulder(WorldTile t,City city)
        {
            return Safe(t) && t.zone_city==city && t.building==null &&
                   (t.top_type==null || (t.top_type.is_biome && !t.top_type.farm_field));
        }

        const int LayerShift=14, NoGround=(1<<LayerShift)-1;

        static bool Through(int x,int y,int sx,int sy,City city)
        {
            var a=World.world.GetTile(x-sx,y-sy);
            var b=World.world.GetTile(x+2*sx,y+2*sy);
            return Road(a) && Road(b) && a.zone_city==city && b.zone_city==city;
        }

        // Derive the coast of the union of lots, never the edge of a
        // single building. Keep roads, entrances and intersections opaque.
        static readonly List<Vector3Int> boundary=new List<Vector3Int>();
        static bool Paved(Vector3Int pos)
        {
            int v;
            return next.TryGetValue(pos,out v) && (v&NoGround)!=NoGround;
        }

        static void BlendEdges()
        {
            boundary.Clear();
            foreach(var pair in next)
                if(pair.Value<FusionPaving.Road) boundary.Add(pair.Key);
            foreach(var pos in boundary)
            {
                int mask=0;
                for(int i=0;i<8;i++)
                    if(!Paved(new Vector3Int(pos.x+FusionPaving.DX[i],pos.y+FusionPaving.DY[i],0)))
                        mask|=1<<i;
                if(mask!=0) next[pos]=FusionPaving.Margin(mask,pos.x,pos.y);
            }
        }

        static readonly List<TileZone> overviewZones=new List<TileZone>();
        static readonly Color32[] coarse=new Color32[FusionPaving.Count];
        static Color32 Coarse(int key)
        {
            if(coarse[key].a!=0)return coarse[key];
            int r=0,g=0,b=0,n=0,green=0;
            for(int y=1;y<16;y+=3)for(int x=1;x<16;x+=3){
                int i=FusionPaving.Pixel(key,x,y);
                if(i==9)continue;
                if(i==8 || i>=10)green++;
                var c=colors[i];
                r+=c.r;g+=c.g;b+=c.b;n++;
            }
            if(n==0)return default(Color32);
            if(green*3>=n)return coarse[key]=colors[green*2>=n?8:10];
            return coarse[key]=new Color32((byte)(r/n),(byte)(g/n),(byte)(b/n),(byte)(n*255/25));
        }
        internal static void Overview(Dictionary<int,Color32> output,Dictionary<long,SpaceProgram> owners)
        {
            overviewZones.Clear();
            kingdoms.Clear();
            foreach(var pair in owners){
                if(SpaceTech.Stage(pair.Value)!=5)continue;
                var country=World.world.kingdoms.get(pair.Key);
                if(country==null || !country.isAlive())continue;
                kingdoms.Add(pair.Key);
                foreach(var city in country.cities)
                    if(city!=null)foreach(var zone in city.zones)overviewZones.Add(zone);
            }
            if(overviewZones.Count==0)return;
            next.Clear();
            Collect(true);
            foreach(var pair in next){
                var t=World.world.GetTile(pair.Key.x,pair.Key.y);
                if(t==null)continue;
                int top=pair.Value>>LayerShift,key=pair.Value&NoGround;
                Color32 c;
                if(top>=FusionPaving.Road && top<FusionPaving.Edge)c=new Color32(100,150,177,255);
                else if(top>=FusionPaving.Apron)c=colors[2];
                else if(key==NoGround)c=colors[3];
                else{
                    c=Coarse(key);
                    if(c.a==0)continue;
                    if(c.a<255){
                        c=Color32.Lerp(t.getColor(),c,c.a/255f);
                        c.a=255;
                    }
                }
                output[t.data.tile_id]=c;
            }
            next.Clear();
            overviewZones.Clear();
        }

        static void Collect(bool overview=false)
        {
            cities.Clear();
            var zones=overview?overviewZones:World.world.zone_camera.getVisibleZones();
            foreach(var zone in zones)
            {
                City city=zone.city;
                if(city==null || city.kingdom==null || !kingdoms.Contains(city.kingdom.id)) continue;
                cities.Add(city);
                foreach(var t in zone.tiles)
                {
                    if(!Road(t)) continue;
                    int mask=(Road(t.tile_left)?1:0)|(Road(t.tile_right)?2:0)|
                             (Road(t.tile_down)?4:0)|(Road(t.tile_up)?8:0);
                    int x=t.pos.x,y=t.pos.y;
                    for(int q=0;q<4;q++)
                    {
                        int sx=(q&1)==0?-1:1, sy=q<2?-1:1;

                        var other=World.world.GetTile(x+sx,y+sy);
                        if(!Road(other) || other.zone_city!=city) continue;
                        // Keep four consecutive diagonal cells straight across
                        // a junction, but don't shortcut an ordinary L bend.
                        int sides=(sx<0?1:2)|(sy<0?4:8);
                        if((mask&sides)!=0 && !Through(x,y,sx,sy,city)) continue;
                        mask|=16<<q;
                        // Carry the two triangular flanks across adjacent ground.
                        for(int side=0;side<2;side++)
                        {
                            int a=side==0?x+sx:x, b=side==0?y:y+sy;
                            if(!Shoulder(World.world.GetTile(a,b),city)) continue;
                            var corner=new Vector3Int(a,b,0);
                            int old;
                            if(!next.TryGetValue(corner,out old))
                                old=NoGround | (FusionPaving.Edge<<LayerShift);
                            next[corner]=old | (1<<(LayerShift+(q^(side+1))));
                        }
                    }
                    // Suppress one-cell spurs beside a diagonal crossing.
                    for(int dir=0;dir<4;dir++)
                    {
                        int bit=1<<dir;
                        if((mask&bit)==0) continue;
                        int dx=dir==0?-1:dir==1?1:0, dy=dir==2?-1:dir==3?1:0;
                        if(Road(World.world.GetTile(x-dx,y-dy)) || Road(World.world.GetTile(x+2*dx,y+2*dy))) continue;
                        int parallel=dx==0?1:0;
                        int side=dx==0?0:1;
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            int sx=dx+parallel*sign, sy=dy+side*sign;
                            if(Road(World.world.GetTile(x+sx,y+sy)) && Through(x,y,sx,sy,city) ||
                               Road(World.world.GetTile(x+dx-sx,y+dy-sy)) && Through(x+dx,y+dy,-sx,-sy,city))
                                mask&=~bit;
                        }
                    }
                    next[new Vector3Int(x,y,0)]=FusionPaving.Panel(x,y,false) | ((FusionPaving.Road+mask)<<LayerShift);
                }
            }
            foreach(var city in cities)
            foreach(Building b in city.buildings)
            {
                int radius=Radius(b,city);
                if(radius==0) continue;
                bool square=radius==30;
                bool compact=false;
                for(int col=-1;col<=1;col++)
                {
                    var front=World.world.GetTile(b.data.mainX+col,b.data.mainY-1);
                    if(!Safe(front) || front.zone_city!=city ||
                       (front.top_type!=null && !front.top_type.is_biome)) compact=true;
                }
                for(int i=-radius;i<=radius;i++)
                for(int j=-radius;j<=radius;j++)
                {
                    if(!FusionSpacing.Contains(i,j,square)) continue;
                    int x=b.data.mainX+i,y=b.data.mainY+j;
                    var t=World.world.GetTile(x,y);
                    if(!Ground(t,city) || (!overview && !t.zone.visible) ||
                       (t.building!=null && (!t.building.asset.city_building || t.building.asset.flora))) continue;
                    var pos=new Vector3Int(x,y,0);
                    int old;
                    bool exists=next.TryGetValue(pos,out old);
                    int overlay=old>>LayerShift;
                    // Preserve real roads and their diagonal shoulders. The
                    // closest building owns the apron when lots overlap.
                    if(System.Math.Abs(i)<=1 && System.Math.Abs(j)<=1 &&
                       (overlay==0 || (overlay>=FusionPaving.Apron &&
                        FusionPaving.Distance(overlay)>i*i+j*j)))
                        overlay=FusionPaving.Foundation(i,j,square,compact);
                    int ground=exists && !square && (old&NoGround)!=NoGround ? old&NoGround : FusionPaving.Panel(x,y,square);
                    next[pos]=ground | (overlay<<LayerShift);
                }
            }
            BlendEdges();
        }

        internal static void Shutdown()
        {
            Clear();
            if(layer!=null) Object.Destroy(layer.gameObject);
            if(lanes!=null) Object.Destroy(lanes.gameObject);
            lanes=null;
            layer=null;
            if(texture!=null) Object.Destroy(texture);
            texture=null;
            for(int i=0;i<atlas.Length;i++)
            {
                var tile=atlas[i] as UnityEngine.Tilemaps.Tile;
                if(tile==null) continue;

                Object.Destroy(tile.sprite);
                Object.Destroy(tile);
                atlas[i]=null;
            }
        }

        static void Clear()
        {
            if(layer!=null && current.Count!=0) layer.ClearAllTiles();
            if(lanes!=null && current.Count!=0) lanes.ClearAllTiles();
            current.Clear();
            next.Clear();
            cities.Clear();
        }

        public static void Pump()
        {
            if(GalaxyRuntime.Disabled || !Config.game_loaded || SmoothLoader.isLoading() ||
               PlanetSwitcher.Switching || !SpaceRuntime.Enabled || GalaxyView.Active)
            { Clear(); return; }
            if(Time.unscaledTime<timer) return;
            timer=Time.unscaledTime+.35f;
            try
            {
                var data=SpaceRuntime.Data;
                kingdoms.Clear();
                if(data!=null && !string.IsNullOrEmpty(GalaxyRuntime.LoadedPlanetId))
                    foreach(var p in data.programs)
                        if(p!=null && p.active && p.planetId==GalaxyRuntime.LoadedPlanetId && SpaceTech.Stage(p)==5)
                            kingdoms.Add(p.kingdomId);
                if(kingdoms.Count==0 || !MapBox.isRenderGameplay()) { Clear(); return; }
                next.Clear();
                Collect();
                if(layer==null && next.Count!=0) CreateLayer();
                if(layer==null) return;
                positions.Clear();
                tiles.Clear();
                overlays.Clear();
                foreach(var pair in current)
                    if(!next.ContainsKey(pair.Key)) { positions.Add(pair.Key); tiles.Add(null); overlays.Add(null); }
                foreach(var pair in next)
                {
                    int old;
                    if(current.TryGetValue(pair.Key,out old) && old==pair.Value) continue;
                    positions.Add(pair.Key);
                    tiles.Add((pair.Value & NoGround)==NoGround?null:Get(pair.Value & NoGround));
                    overlays.Add(pair.Value<=NoGround?null:Get(pair.Value>>LayerShift));
                }
                if(positions.Count!=0)
                {
                    var cells=positions.ToArray();
                    layer.SetTiles(cells,tiles.ToArray());
                    lanes.SetTiles(cells,overlays.ToArray());
                }
                var temp=current; current=next; next=temp;
            }
            catch(System.Exception e)
            {
                if(!warned) GalaxyLog.Warn("Fusion paving: "+e);
                warned=true;
                Clear();
            }
        }
    }
}

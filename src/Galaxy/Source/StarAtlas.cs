using System;
using System.Collections.Generic;

namespace Galaxy
{
    // Stable IDs are shared by the ephemeris, the map slots and the transfer rules.
    internal static class StarAtlas
    {
        internal const int Count=3, PlanetCount=15;
        internal static readonly string[] Extras={"aurora_salt","aurora_tide","aurora_crown","ember_forge","ember_dusk","ember_veil"};
        internal static int SystemOf(string id)
        {
            if(id==null)return 0;
            if(id.StartsWith("aurora_",StringComparison.Ordinal))return 1;
            if(id.StartsWith("ember_",StringComparison.Ordinal))return 2;
            return 0;
        }
        internal static bool Crossing(string from,string to){return SystemOf(from)!=SystemOf(to);}
        internal static string Climate(string id)
        {
            switch(id){
                case "aurora_tide":case "ember_dusk":return "earth";
                case "aurora_crown":return "neptune";
                case "ember_forge":return "venus";
                case "aurora_salt":case "ember_veil":return "mars";
                default:return id;
            }
        }
        internal static string Name(int index,bool en)
        {
            return index==1?(en?"Aurora":"曙光星系"):index==2?(en?"Ember":"余烬星系"):(en?"Sol":"太阳系");
        }
        internal static string Spectrum(int i){return i==1?"F3 V":i==2?"M2 V":"G2 V";}
        internal static string Tint(int i){return i==1?"#B8E5FF":i==2?"#FF935D":"#FFF2C4";}
        internal static float X(int i){return i==1?158f:i==2?-138f:0;}
        internal static float Z(int i){return i==1?67f:i==2?96f:0;}
        internal static double Separation(int a,int b)
        {
            if(a==b)return 0;
            if(a+b==3)return 9.2;
            return a+b==1?4.4:6.1;
        }
        internal static void Expand(GalaxySave save)
        {
            if(save==null || save.planets==null || save.planets.Count!=9)return;
            Add(save,0,"盐镜","Saltglass",PlanetType.Desert,5,12,48,.50f,"#D6BA90",false);
            Add(save,1,"潮汐","Tide",PlanetType.Ocean,7,22,104,.76f,"#3998A9",false);
            Add(save,2,"蓝冠","Blue Crown",PlanetType.IceGiant,8,39,266,1.18f,"#7CAAE7",true);
            Add(save,3,"熔炉","Forge",PlanetType.Rocky,4,9,38,.44f,"#BD5E41",false);
            Add(save,4,"暮野","Dusk",PlanetType.Rocky,6,17,83,.67f,"#7CAA85",false);
            Add(save,5,"霜帷","Rime",PlanetType.Rocky,5,31,196,.55f,"#B0CED5",true);
        }
        static void Add(GalaxySave save,int index,string name,string en,PlanetType type,int size,
            float orbit,float period,float radius,string color,bool rings)
        {
            var id=Extras[index];
            var rand=new Random(unchecked((int)save.seed+index*7919+3001));
            var p=new PlanetData{id=id,saveFolder=id,name=name,nameEn=en,type=type,
                mapSizeZones=size,visualRadius=radius,orbitRadius=orbit,orbitPeriod=period,
                orbitPhase=(float)rand.NextDouble(),inclination=2+index,axialTilt=12+index*5,
                colorHex=color,hasRing=rings,ringColorHex=rings?"#B0D6ED":null,
                rotationPeriod=17+index*3,moonCount=type==PlanetType.IceGiant?2:0};
            SolarSystemPreset.SetDimensions(p);
            save.planets.Add(p);
        }
    }
}

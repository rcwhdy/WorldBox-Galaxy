namespace Galaxy
{
    internal static class Arsenal
    {
        internal const string Factory="galaxy_vehicle_works";
        internal const int Weapon=0, Armor=1, Land=2, Air=3;
        static readonly string[,] Names={
            {"青铜长矛","青铜胸甲","双轮战车",null},
            {"骑士长剑","锁子甲","重型战车",null},
            {"火绳枪","板甲","牵引火炮",null},
            {"栓动步枪","钢制护甲","履带战车","双翼战斗机"},
            {"突击步枪","复合防弹衣","主战坦克","喷气战斗机"},
            {"电磁步枪","动力装甲","电磁炮车","空天战斗机"},
            {"等离子步枪","聚变外骨骼","悬浮战车","聚变截击机"}
        };
        static readonly string[,] English={
            {"Bronze spear","Bronze cuirass","Chariot",null},
            {"Knight sword","Chain mail","War wagon",null},
            {"Matchlock","Plate armour","Field cannon",null},
            {"Bolt rifle","Steel vest","Tracked tank","Biplane"},
            {"Assault rifle","Ballistic vest","Main battle tank","Jet fighter"},
            {"Rail rifle","Power armour","Railgun carrier","Aerospace fighter"},
            {"Plasma rifle","Fusion exosuit","Hover tank","Fusion interceptor"}
        };
        internal static string Name(int era,int kind,bool english)
        {
            return (english?English:Names)[era+1,kind];
        }
        internal static bool Allowed(int era,int kind,int unlocked)
        {
            return era>=-1 && era<=5 && era<=unlocked && kind>=0 && kind<=3 && Names[era+1,kind]!=null;
        }
        internal static int Limit(int era,int kind,int troops,int factories)
        {
            if(factories<=0 || troops<=0 || !Allowed(era,kind,era)) return 0;
            if(kind==Air) return troops<2?0:System.Math.Min(factories,(troops+7)/9);
            return System.Math.Min(2*factories,1+troops/6);
        }
        internal static int Parts(int era,int kind)
        {
            return era<2?0:kind==Air?3:2;
        }
        internal static string Id(int era,int kind){return "galaxy_arm_"+(era+1)+"_"+kind;}
    }
}

namespace Galaxy
{
    // Native type IDs are shared across species, architecture styles and upgrade tiers.
    public sealed class CivicChecklist
    {
        private static readonly string[] Types = { "type_bonfire", "type_stockpile", "type_house", "type_hall" };
        private static readonly string[] Chinese = { "篝火", "仓库", "民居", "议事厅" };
        private static readonly string[] English = { "Bonfire", "Stockpile", "Housing", "Hall" };
        private readonly bool[] built = new bool[Types.Length];

        public void Include(string type)
        {
            for (int i = 0; i < Types.Length; i++)
                if (type == Types[i]) built[i] = true;
        }

        public void Apply(SpaceProgram p, bool english)
        {
            p.medievalTotal = Types.Length;
            p.medievalComplete = 0;
            p.missingBuilding = null;
            for (int i = 0; i < Types.Length; i++)
            {
                if (built[i]) p.medievalComplete++;
                else if (p.missingBuilding == null) p.missingBuilding = english ? English[i] : Chinese[i];
            }
        }
    }
}

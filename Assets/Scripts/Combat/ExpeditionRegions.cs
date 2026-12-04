using UnityEngine;

namespace BerserkIdle.Combat
{
    public readonly struct ExpeditionRegion
    {
        public readonly string Name;
        public readonly string SceneryFolder;
        public readonly Color Sky, Mountains, Forest, Ground;
        public ExpeditionRegion(string name, Color sky, Color mountains, Color forest, Color ground, string sceneryFolder = "SideScroll/")
        {
            Name = name;
            SceneryFolder = sceneryFolder;
            Sky = sky;
            Mountains = mountains;
            Forest = forest;
            Ground = ground;
        }
    }

    public static class ExpeditionRegions
    {
        public const int StagesPerRegion = 10;
        public static int RegionIndex(int stage) => ((Mathf.Max(1, stage) - 1) / StagesPerRegion) % 3;
        public static ExpeditionRegion Get(int stage)
        {
            switch (RegionIndex(stage))
            {
                case 1:
                    return new ExpeditionRegion("DUSK FOREST", new Color(1f, 0.73f, 0.72f), new Color(0.85f, 0.7f, 0.85f),
                        new Color(0.92f, 0.65f, 0.71f), new Color(0.94f, 0.78f, 0.72f));
                case 2:
                    return new ExpeditionRegion("FROSTLANDS", Color.white, Color.white, Color.white, Color.white, "SideScroll/Frost/");
                default:
                    return new ExpeditionRegion("FRONTIER FOREST", Color.white, Color.white, Color.white, Color.white);
            }
        }

        public static string StageTitle(int stage) => $"STAGE {Mathf.Max(1, stage)} — {Get(stage).Name}";
    }
}

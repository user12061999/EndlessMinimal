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

    public readonly struct RegionalEnemyVariant
    {
        public readonly string Name;
        public readonly Color Tint;
        public readonly float HealthMultiplier, AttackMultiplier, SpeedMultiplier, AttackSpeedMultiplier, DamageReduction;

        public RegionalEnemyVariant(string name, Color tint, float health, float attack, float speed,
            float attackSpeed, float damageReduction)
        {
            Name = name;
            Tint = tint;
            HealthMultiplier = health;
            AttackMultiplier = attack;
            SpeedMultiplier = speed;
            AttackSpeedMultiplier = attackSpeed;
            DamageReduction = damageReduction;
        }

        public bool IsValid => !string.IsNullOrEmpty(Name);
    }

    public static class ExpeditionRegions
    {
        public const int StagesPerRegion = 10;
        public const int RegionCount = 5;
        public static int RegionIndex(int stage) => ((Mathf.Max(1, stage) - 1) / StagesPerRegion) % RegionCount;
        public static ExpeditionRegion Get(int stage)
        {
            switch (RegionIndex(stage))
            {
                case 1:
                    return new ExpeditionRegion("DUSK FOREST", new Color(1f, 0.73f, 0.72f), new Color(0.85f, 0.7f, 0.85f),
                        new Color(0.92f, 0.65f, 0.71f), new Color(0.94f, 0.78f, 0.72f));
                case 2:
                    return new ExpeditionRegion("FROSTLANDS", Color.white, Color.white, Color.white, Color.white, "SideScroll/Frost/");
                case 3:
                    return new ExpeditionRegion("ASHEN BADLANDS", Color.white, Color.white, Color.white, Color.white, "SideScroll/Ash/");
                case 4:
                    return new ExpeditionRegion("SUNKEN RUINS", Color.white, Color.white, Color.white, Color.white, "SideScroll/Sunken/");
                default:
                    return new ExpeditionRegion("FRONTIER FOREST", Color.white, Color.white, Color.white, Color.white);
            }
        }

        public static RegionalEnemyVariant GetEnemyVariant(int stage, bool skeleton)
        {
            switch (RegionIndex(stage))
            {
                case 1:
                    return skeleton
                        ? new RegionalEnemyVariant("THORN WARDEN", new Color(0.78f, 0.91f, 0.67f), 1.24f, 1.05f, 0.92f, 1f, 0.18f)
                        : new RegionalEnemyVariant("DUSK RAIDER", new Color(0.83f, 0.73f, 0.91f), 0.92f, 1.04f, 1.16f, 1.2f, 0f);
                case 2:
                    return skeleton
                        ? new RegionalEnemyVariant("FROSTGUARD", new Color(0.69f, 0.88f, 1f), 1.35f, 1.1f, 0.86f, 0.92f, 0.22f)
                        : new RegionalEnemyVariant("RIME STALKER", new Color(0.72f, 0.92f, 1f), 0.94f, 1.08f, 1.24f, 1.18f, 0f);
                case 3:
                    return skeleton
                        ? new RegionalEnemyVariant("ASHEN WARDEN", new Color(0.82f, 0.72f, 0.62f), 1.32f, 1.16f, 0.88f, 0.95f, 0.2f)
                        : new RegionalEnemyVariant("CINDER RAIDER", new Color(1f, 0.66f, 0.37f), 1.02f, 1.18f, 1.14f, 1.22f, 0f);
                case 4:
                    return skeleton
                        ? new RegionalEnemyVariant("TIDE SENTINEL", new Color(0.55f, 0.86f, 0.86f), 1.4f, 1.12f, 0.82f, 0.9f, 0.24f)
                        : new RegionalEnemyVariant("MIRE HUNTER", new Color(0.64f, 0.93f, 0.71f), 1.06f, 1.1f, 1.28f, 1.14f, 0f);
                default:
                    return default;
            }
        }

        public static string StageTitle(int stage) => $"STAGE {Mathf.Max(1, stage)} — {Get(stage).Name}";
    }
}

using UnityEngine;

namespace BerserkIdle.Combat
{
    public enum RegionalBossHazardShape { None, ShadowVeil, FrostShards, CinderFlames, TidalWaves }

    public readonly struct RegionalBossProfile
    {
        public readonly string Name, AttackName, HazardName, Hint;
        public readonly Color Color;
        public readonly float Scale, HazardDuration, DamagePerSecond, MovementMultiplier, AttackSpeedMultiplier;
        public readonly RegionalBossHazardShape HazardShape;
        public RegionalBossProfile(string name, string attack, string hazard, string hint, Color color,
            float scale = 1f, float duration = 0f, float damage = 0f, float movement = 1f, float attackSpeed = 1f,
            RegionalBossHazardShape hazardShape = RegionalBossHazardShape.None)
        {
            Name = name; AttackName = attack; HazardName = hazard; Hint = hint; Color = color;
            Scale = scale; HazardDuration = duration; DamagePerSecond = damage;
            MovementMultiplier = movement; AttackSpeedMultiplier = attackSpeed; HazardShape = hazardShape;
        }
    }

    public static class RegionalBosses
    {
        public const float HazardRadius = 2.2f;
        public static RegionalBossProfile AtStage(int stage)
        {
            switch (ExpeditionRegions.RegionIndex(stage))
            {
                case 1: return new RegionalBossProfile("DUSK REAPER", "SHADOW SLAM", "SHADOW VEIL",
                    "Shadow Veil slows sword attacks by 25%. Dodge or stun to clear it.",
                    new Color(0.75f, 0.5f, 0.95f), 0.94f, 3f, 0f, 1f, 0.75f, RegionalBossHazardShape.ShadowVeil);
                case 2: return new RegionalBossProfile("RIME TYRANT", "FROST SLAM", "FROZEN GROUND",
                    "Frozen Ground slows movement by 35% and swords by 20%. Dodge or stun.",
                    new Color(0.5f, 0.82f, 1f), 1.06f, 3f, 0f, 0.65f, 0.8f, RegionalBossHazardShape.FrostShards);
                case 3: return new RegionalBossProfile("CINDER COLOSSUS", "CINDER SLAM", "BURNING GROUND",
                    "Burning Ground deals 45% boss ATK per second. Dodge or stun to clear it.",
                    new Color(1f, 0.53f, 0.27f), 1.12f, 3f, 0.45f, 1f, 1f, RegionalBossHazardShape.CinderFlames);
                case 4: return new RegionalBossProfile("TIDE GUARDIAN", "TIDAL SLAM", "UNDERTOW",
                    "Undertow slows movement by 30% and deals 20% boss ATK per second. Dodge or stun.",
                    new Color(0.37f, 0.88f, 0.8f), 1.02f, 3f, 0.2f, 0.7f, 1f, RegionalBossHazardShape.TidalWaves);
                default: return new RegionalBossProfile("FOREST WARLORD", "GROUND SLAM", "",
                    "Dodge Ground Slam or interrupt it with a stun to expose the boss.", new Color(0.83f, 0.94f, 0.64f));
            }
        }
    }
}

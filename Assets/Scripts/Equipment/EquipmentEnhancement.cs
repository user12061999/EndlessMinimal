using System;
using BerserkIdle.Core;

namespace BerserkIdle.Equipment
{
    public static class EquipmentEnhancement
    {
        public const int MaxLevel = 20;

        public static double StatMultiplier(int level) => 1.0 + Math.Max(0, Math.Min(MaxLevel, level)) * 0.1;

        public static BigDouble Cost(Rarity rarity, int level)
        {
            if (level < 0 || level >= MaxLevel || rarity < Rarity.Common || rarity > Rarity.Mythic)
                return BigDouble.Zero;
            return 100 * ((int)rarity + 1) * BigDouble.Pow(1.6, level);
        }
    }

    public readonly struct EquipmentPreview
    {
        public readonly BigDouble Attack;
        public readonly BigDouble Health;
        public readonly float CritRate;

        public EquipmentPreview(BigDouble attack, BigDouble health, float critRate)
        {
            Attack = attack;
            Health = health;
            CritRate = critRate;
        }
    }
}

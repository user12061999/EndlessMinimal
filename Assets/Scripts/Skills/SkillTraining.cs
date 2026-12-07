using System;
using BerserkIdle.Core;

namespace BerserkIdle.Skills
{
    // Saved levels follow SkillType's order. Append new types without reordering existing entries.
    public static class SkillTraining
    {
        public const int Count = 6;
        public const int MaxLevel = 10;
        public static bool IsValid(SkillType type) => (int)type >= 0 && (int)type < Count;
        public static double DamageMultiplier(int level) => 1.0 + (Math.Max(1, Math.Min(MaxLevel, level)) - 1) * 0.1;
        public static float RushDurationBonus(int level) => (Math.Max(1, Math.Min(MaxLevel, level)) - 1) * 0.5f;
        public static BigDouble Cost(SkillType type, int level) => !IsValid(type) || level < 1 || level >= MaxLevel
            ? BigDouble.Zero : 150 * ((int)type + 1) * BigDouble.Pow(1.8, level - 1);
    }
}

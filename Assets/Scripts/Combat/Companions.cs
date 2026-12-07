using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Combat
{
    public enum CompanionRole { Ranger, Mage, Priest }

    public static class Companions
    {
        public const int Count = 3;
        public const int Capacity = 2;
        public const int MaxLevel = 99;
        public static bool IsValid(CompanionRole role) => (int)role >= 0 && (int)role < Count;
        public static string Name(CompanionRole role) => role == CompanionRole.Ranger ? "RANGER"
            : role == CompanionRole.Mage ? "MAGE" : "PRIEST";
        public static int UnlockStage(CompanionRole role) => role == CompanionRole.Ranger ? 1 : role == CompanionRole.Mage ? 3 : 5;
        public static float Interval(CompanionRole role) => role == CompanionRole.Ranger ? 1.2f : role == CompanionRole.Mage ? 2.4f : 4f;
        public static Color Color(CompanionRole role) => role == CompanionRole.Ranger ? new Color(0.45f, 0.9f, 0.55f)
            : role == CompanionRole.Mage ? new Color(0.65f, 0.55f, 1f) : new Color(1f, 0.85f, 0.45f);
        public static BigDouble Cost(CompanionRole role, int currentLevel) =>
            (role == CompanionRole.Ranger ? 100 : role == CompanionRole.Mage ? 500 : 1000) * BigDouble.Pow(1.35, Mathf.Max(0, currentLevel));
        public static float Power(CompanionRole role, int level) =>
            (role == CompanionRole.Ranger ? 0.45f : role == CompanionRole.Mage ? 0.65f : 0.04f)
            * (1f + Mathf.Max(0, level - 1) * 0.1f);
        public static float HealingFraction(int level) => level <= 0 ? 0f : Mathf.Min(0.15f, Power(CompanionRole.Priest, level));
        public static string Description(CompanionRole role) => role == CompanionRole.Ranger ? "Single-target shots · every 1.2s"
            : role == CompanionRole.Mage ? "Area magic around the target · every 2.4s" : "Heals the injured leader · every 4s";
    }
}

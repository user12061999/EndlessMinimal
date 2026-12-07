using UnityEngine;

namespace BerserkIdle.Equipment
{
    public static class BossMilestoneLoot
    {
        public const int Interval = 5;
        public static bool IsMilestone(int stage) => stage > 0 && stage % Interval == 0;
        public static Rarity Quality(int stage) => stage >= 30 ? Rarity.Mythic : stage >= 20 ? Rarity.Legendary
            : stage >= 10 ? Rarity.Epic : Rarity.Rare;
        public static long NextStage(int highestCleared) => ((long)Mathf.Max(0, highestCleared) / Interval + 1) * Interval;
    }
}

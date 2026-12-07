using System;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.Combat
{
    [Serializable]
    public struct BossRecoveryState
    {
        public string reason;
        public BigDouble attack;
        public BigDouble health;

        public bool IsActive => reason == "timeout" || reason == "hero_death";
        public bool HasImproved(StatManager stats) => IsActive && stats != null
            && (reason == "timeout" ? attack > 0 && stats.TotalAtk >= attack * 1.1
                : health > 0 && stats.TotalHp >= health * 1.1);

        public static BossRecoveryState Create(string reason, BigDouble attack, BigDouble health)
        {
            if ((reason != "timeout" && reason != "hero_death") || attack <= 0 || health <= 0
                || double.IsNaN(attack.Mantissa) || double.IsInfinity(attack.Mantissa)
                || double.IsNaN(health.Mantissa) || double.IsInfinity(health.Mantissa)) return default;
            return new BossRecoveryState { reason = reason, attack = attack, health = health };
        }
    }
}

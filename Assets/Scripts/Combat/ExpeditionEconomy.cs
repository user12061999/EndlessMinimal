using BerserkIdle.Core;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using UnityEngine;

namespace BerserkIdle.Combat
{
    /// <summary>Shared rewards and a conservative, build-aware estimate of sustainable farming.</summary>
    public static class ExpeditionEconomy
    {
        public const float OfflineEfficiency = 0.6f;
        public const float SpawnInterval = 0.85f;
        private static readonly CompanionRole[] DamageCompanions = { CompanionRole.Ranger, CompanionRole.Mage };
        public static BigDouble MobGold(int stage) => 5 * BigDouble.Pow(1.2, Mathf.Max(1, stage) - 1);
        public static BigDouble BossGold(int stage) => MobGold(stage) * 20;

        public static BigDouble EstimateFarmGoldPerSecond(StatManager stats, int stage, SkillManager skills = null,
            HeroCombat combat = null)
        {
            if (stats == null || stats.TotalAtk <= 0 || stats.TotalHp <= 0) return BigDouble.Zero;
            stage = Mathf.Max(1, stage);
            // Average sword damage includes crits and one x2.2 finisher per four landed swings.
            float attackInterval = combat != null ? combat.AttackInterval : 0.5f;
            BigDouble damagePerSecond = stats.TotalAtk * (1 + stats.TotalCritRate * (stats.TotalCritMultiplier - 1))
                * 1.3 / Mathf.Max(0.1f, attackInterval);
            if (skills != null && skills.AutoCast)
            {
                BigDouble skillDamage = 0;
                float castsPerSecond = 0;
                for (int slot = 0; slot < skills.EquippedSkills.Count; slot++)
                {
                    var skill = skills.EquippedSkills[slot];
                    if (skill == null || !skills.IsSkillAutoCastEnabled(slot) || skill.preferBoss || stage < skill.unlockStage) continue;
                    float frequency = 1f / Mathf.Max(0.4f, skill.cooldown);
                    castsPerSecond += frequency;
                    skillDamage += stats.TotalAtk * skill.damageMultiplier
                        * SkillTraining.DamageMultiplier(stats.GetSkillLevel(skill.skillType)) * frequency;
                }
                damagePerSecond += skillDamage / Mathf.Max(1f, castsPerSecond * 0.4f);
            }
            foreach (var role in DamageCompanions)
                if (stats.IsCompanionDeployed(role) && stats.GetCompanionLevel(role) > 0)
                    damagePerSecond += stats.TotalAtk * Companions.Power(role, stats.GetCompanionLevel(role)) / Companions.Interval(role);

            var goblin = ExpeditionRegions.GetEnemyVariant(stage, false);
            var skeleton = ExpeditionRegions.GetEnemyVariant(stage, true);
            double goblinHealth = goblin.IsValid ? goblin.HealthMultiplier / (1 - goblin.DamageReduction) : 1;
            double skeletonHealth = skeleton.IsValid ? 1.6 * skeleton.HealthMultiplier / (1 - skeleton.DamageReduction) : 1.6;
            double healthFactor = stage >= 2 ? (goblinHealth + skeletonHealth) * 0.5 : goblinHealth;
            double goldFactor = stage >= 2 ? 1.25 : 1;
            if (stage >= 3)
            {
                // Every seventh mob is elite; a third of elites also has 35% armor.
                healthFactor *= (6 + 2.2 * (2 + 1 / 0.65) / 3) / 7;
                goldFactor *= 10.0 / 7;
            }
            BigDouble health = 60 * BigDouble.Pow(1.18, stage - 1) * healthFactor;
            BigDouble killSeconds = health / damagePerSecond;
            BigDouble incoming = 8 * BigDouble.Pow(1.12, stage - 1) * 1.15 / 1.2 * (1 - stats.DamageReduction);
            BigDouble healing = stats.TotalHp * 0.01 + damagePerSecond * stats.LifeSteal;
            if (stats.IsCompanionDeployed(CompanionRole.Priest))
                healing += stats.TotalHp * Companions.HealingFraction(stats.GetCompanionLevel(CompanionRole.Priest)) / 4;
            // Account for recovery time when a weak defensive build cannot sustain melee farming.
            BigDouble netIncoming = BigDouble.Max(0, incoming - healing);
            BigDouble recovery = netIncoming > 0 ? 1 + netIncoming * 3 / stats.TotalHp : BigDouble.One;
            return MobGold(stage) * goldFactor / (BigDouble.Max(SpawnInterval, killSeconds) * recovery);
        }
    }
}

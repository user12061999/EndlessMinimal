using System;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Skills
{
    public enum SkillType
    {
        Whirlwind,      // 360 degree spin, damages and pulls mobs inward
        ThunderStrike,  // High damage lightning bolt, stuns mobs
        GroundSlam,     // Shockwave pushing enemies away with heavy damage
        BloodRush,      // Fills 50% rage and grants temporary speed boost
        BladeStorm,     // Launches slashing waves in 8 directions
        BerserkRoar     // Massive AoE roar damaging all enemies on screen
    }

    /// <summary>
    /// ScriptableObject defining active combat skills in the 6-slot rotation.
    /// </summary>
    [CreateAssetMenu(fileName = "NewSkill", menuName = "Berserk Idle/Skill Data")]
    public class SkillDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string skillId = "sk_whirlwind";
        public string skillName = "Whirlwind";
        public SkillType skillType = SkillType.Whirlwind;
        public Sprite skillIcon;
        [Min(1)] public int unlockStage = 1;

        [Header("Combat Config")]
        public float cooldown = 6.0f;
        public float damageMultiplier = 2.5f; // Multiplier of Hero's Total ATK
        public float aoeRadius = 3.5f;
        public Color skillThemeColor = new Color(1f, 0.4f, 0.1f);

        [Header("Special Parameters")]
        public float stunDuration = 1.2f;
        public float rageInstantGrant = 40f;
        [Header("Targeting / Role")]
        [Min(1)] public int minTargetsForAutoCast = 1;
        public bool preferBoss;
        public float bloodRushDuration = 5f;
        public float bloodRushSpeedMultiplier = 1.35f;
    }
}

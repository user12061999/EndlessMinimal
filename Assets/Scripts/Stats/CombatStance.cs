namespace BerserkIdle.Stats
{
    // Keep Balanced at zero so saves made before stances retain their original stats.
    public enum CombatStance { Balanced, Assault, Guardian, Fury }

    public readonly struct CombatStanceProfile
    {
        public readonly string Name;
        public readonly string Description;
        public readonly float Attack;
        public readonly float Health;
        public readonly float Rage;
        public readonly float Reduction;

        public CombatStanceProfile(string name, string description, float attack, float health, float rage, float reduction)
        {
            Name = name;
            Description = description;
            Attack = attack;
            Health = health;
            Rage = rage;
            Reduction = reduction;
        }
    }

    public static class CombatStances
    {
        public const float SwitchCooldown = 6f;

        public static CombatStanceProfile Get(CombatStance stance)
        {
            switch (stance)
            {
                case CombatStance.Assault:
                    return new CombatStanceProfile("CÔNG PHÁ", "ATK +25% · HP -10%", 1.25f, 0.9f, 1f, 0f);
                case CombatStance.Guardian:
                    return new CombatStanceProfile("THỦ HỘ", "HP +25% · Giảm sát thương +12% · ATK -15%", 0.85f, 1.25f, 1f, 0.12f);
                case CombatStance.Fury:
                    return new CombatStanceProfile("CUỒNG CHIẾN", "Tích nộ +50% · ATK -5%", 0.95f, 1f, 1.5f, 0f);
                default:
                    return new CombatStanceProfile("CÂN BẰNG", "Giữ nguyên chỉ số", 1f, 1f, 1f, 0f);
            }
        }
    }
}

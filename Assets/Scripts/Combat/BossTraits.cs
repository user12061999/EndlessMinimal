namespace BerserkIdle.Combat
{
    public enum BossTrait { None, Bulwark, Blooddrinker, Ravager }

    public static class BossTraits
    {
        public const int UnlockStage = 6;
        public const float GuardDamageMultiplier = 0.7f;
        public const double SlamHealFraction = 0.05;
        public const float RavagerAttackSpeed = 1.25f;
        public const float RavagerRecoveryMultiplier = 0.8f;

        public static BossTrait AtStage(int stage) => stage < UnlockStage ? BossTrait.None
            : (BossTrait)(1 + (stage - UnlockStage) % 3);

        public static string Name(BossTrait trait) => trait == BossTrait.Bulwark ? "BULWARK"
            : trait == BossTrait.Blooddrinker ? "BLOODDRINKER"
            : trait == BossTrait.Ravager ? "RAVAGER" : "WARLORD";

        public static string Hint(BossTrait trait) => trait == BossTrait.Bulwark
            ? "Takes 30% less damage. Stun or land a finisher to break its guard."
            : trait == BossTrait.Blooddrinker
            ? "Ground Slam restores 5% boss HP on a hit. Dodge or interrupt it."
            : trait == BossTrait.Ravager
            ? "Attacks 25% faster; Slam recovers 20% sooner. Prepare HP and stuns."
            : "Fill the wave, train your party and defeat the boss within 30 seconds.";
    }
}

namespace BerserkIdle.Combat
{
    public enum PartySynergy { None, Crossfire, Trailguard, Spellward }

    public readonly struct PartySynergyProfile
    {
        public readonly string Name;
        public readonly string Description;
        public readonly double Attack;
        public readonly double Health;
        public readonly float Reduction;

        public PartySynergyProfile(string name, string description, double attack = 1, double health = 1, float reduction = 0)
        {
            Name = name;
            Description = description;
            Attack = attack;
            Health = health;
            Reduction = reduction;
        }
    }

    public static class PartySynergies
    {
        public static PartySynergy ForFormation(int deployedMask)
        {
            switch (deployedMask)
            {
                case 3: return PartySynergy.Crossfire;
                case 5: return PartySynergy.Trailguard;
                case 6: return PartySynergy.Spellward;
                default: return PartySynergy.None;
            }
        }

        public static PartySynergyProfile Get(PartySynergy synergy)
        {
            switch (synergy)
            {
                case PartySynergy.Crossfire:
                    return new PartySynergyProfile("CROSSFIRE", "ATK +15%\nRanger + Mage · Strengthens leader and companion attacks", attack: 1.15);
                case PartySynergy.Trailguard:
                    return new PartySynergyProfile("TRAILGUARD", "HP +15%\nRanger + Priest · More HP also strengthens Priest healing", health: 1.15);
                case PartySynergy.Spellward:
                    return new PartySynergyProfile("SPELLWARD", "Damage reduction +8%\nMage + Priest · Stacks with gear and stances up to 75%", reduction: 0.08f);
                default:
                    return new PartySynergyProfile("NONE", "Deploy two companions\nEach pair grants a different bonus to the leader");
            }
        }
    }
}

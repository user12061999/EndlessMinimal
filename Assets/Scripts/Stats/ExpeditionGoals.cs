using BerserkIdle.Core;

namespace BerserkIdle.Stats
{
    // Keep this order stable: saved progress and claimed tiers use these indices.
    public enum ExpeditionGoal { Enemies, Bosses, Training, Elites }

    public readonly struct GoalReward
    {
        public readonly BigDouble Gold;
        public readonly int Diamonds;

        public GoalReward(BigDouble gold, int diamonds)
        {
            Gold = gold;
            Diamonds = diamonds;
        }
    }

    public static class ExpeditionGoals
    {
        public const int Count = 4;
        public const int TierCount = 6;
        private static readonly int[][] Targets =
        {
            new[] { 10, 50, 150, 500, 1500, 5000 },
            new[] { 1, 3, 10, 25, 50, 100 },
            new[] { 10, 25, 75, 200, 500, 1500 },
            new[] { 1, 5, 15, 50, 150, 500 }
        };

        public static bool IsValid(ExpeditionGoal goal) => (int)goal >= 0 && (int)goal < Count;
        public static int Target(ExpeditionGoal goal, int tier) => IsValid(goal) && tier >= 0 && tier < TierCount
            ? Targets[(int)goal][tier] : 0;

        public static GoalReward Reward(ExpeditionGoal goal, int tier)
        {
            if (Target(goal, tier) == 0) return default;
            int gold = goal == ExpeditionGoal.Bosses ? 250 : goal == ExpeditionGoal.Elites ? 200
                : goal == ExpeditionGoal.Training ? 150 : 100;
            int diamonds = goal == ExpeditionGoal.Bosses || goal == ExpeditionGoal.Elites ? 10 : 5;
            return new GoalReward(gold * BigDouble.Pow(3, tier), diamonds * (tier + 1));
        }

        public static string Name(ExpeditionGoal goal) => goal == ExpeditionGoal.Enemies ? "ENEMY HUNTER"
            : goal == ExpeditionGoal.Bosses ? "BOSS SLAYER" : goal == ExpeditionGoal.Training ? "HERO TRAINING" : "ELITE HUNTER";

        public static string Description(ExpeditionGoal goal, int tier)
        {
            int target = Target(goal, tier);
            return goal == ExpeditionGoal.Enemies ? $"Defeat {target:N0} enemies in any region."
                : goal == ExpeditionGoal.Bosses ? $"Defeat {target:N0} {(target == 1 ? "boss" : "bosses")}."
                : goal == ExpeditionGoal.Training ? $"Buy {target:N0} hero training levels."
                : $"Defeat {target:N0} {(target == 1 ? "elite" : "elites")} (stage 3+).";
        }
    }
}

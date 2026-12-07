using System;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Skills;

namespace BerserkIdle.Stats
{
    public enum AdventureDestination { Combat, Training, Party, Summon, Equipment, SkillTraining, Loadouts }

    // Saved claims use these indices. Append new objectives rather than reordering them.
    public static class AdventurePath
    {
        public const int FoundationCount = 13;
        public const int Count = 22;
        public static bool IsValid(int step) => step >= 0 && step < Count;

        public static string Title(int step)
        {
            switch (step)
            {
                case 0: return "TRAIN YOUR ATTACK";
                case 1: return "BUILD YOUR DEFENSE";
                case 2: return "RECRUIT A RANGER";
                case 3: return "CLEAR THE FIRST WAVE";
                case 4: return "DEFEAT YOUR FIRST BOSS";
                case 5: return "GROW YOUR COLLECTION";
                case 6: return "STRENGTHEN THE LEADER";
                case 7: return "ENHANCE YOUR EQUIPMENT";
                case 8: return "ASSEMBLE YOUR PARTY";
                case 9: return "OPEN THE ROAD";
                case 10: return "REACH DUSK FOREST";
                case 11: return "REACH THE FROSTLANDS";
                case 12: return "COMPLETE THE EXPEDITION";
                case 13: return "TRAIN A SIGNATURE SKILL";
                case 14: return "PREPARE TWO GEAR SETS";
                case 15: return "STRENGTHEN YOUR RANGER";
                case 16: return "FORGE STRONGER EQUIPMENT";
                case 17: return "BUILD A BROADER COLLECTION";
                case 18: return "TRAIN FOR THE LONG ROAD";
                case 19: return "CONQUER STAGE 50";
                case 20: return "MASTER A SKILL";
                case 21: return "CONQUER STAGE 100";
                default: return "JOURNEY COMPLETE";
            }
        }

        public static int Target(int step)
        {
            switch (step)
            {
                case 0: case 1: case 5: case 9: return 5;
                case 2: case 4: case 7: return 1;
                case 3: return 15;
                case 6: return 25;
                case 8: return Companions.Capacity;
                case 10: return 10;
                case 11: return 20;
                case 12: return 30;
                case 13: return 3;
                case 14: return EquipmentLoadouts.Count;
                case 15: case 16: return 5;
                case 17: return 20;
                case 18: return 150;
                case 19: return 50;
                case 20: return SkillTraining.MaxLevel;
                case 21: return 100;
                default: return 0;
            }
        }

        public static int Progress(StatManager stats, int step)
        {
            if (stats == null || !IsValid(step)) return 0;
            switch (step)
            {
                case 0: return stats.AtkLevel;
                case 1: return stats.HpLevel;
                case 2: case 15: return stats.GetCompanionLevel(CompanionRole.Ranger);
                case 3: return stats.GetGoalProgress(ExpeditionGoal.Enemies);
                case 4: case 9: case 10: case 11: case 12: return stats.GetGoalProgress(ExpeditionGoal.Bosses);
                case 5: case 17:
                    int owned = 0;
                    foreach (var entry in stats.OwnedItems)
                        if (entry.Value > 0 && stats.Database != null && stats.Database.GetItemById(entry.Key) != null) owned++;
                    return owned;
                case 6: case 18: return stats.GetGoalProgress(ExpeditionGoal.Training);
                case 7: case 16:
                    int highest = 0;
                    foreach (var entry in stats.ItemEnhancements) highest = Math.Max(highest, entry.Value);
                    return highest;
                case 8: return stats.DeployedCompanionCount;
                case 13: case 20:
                    int skillLevel = 1;
                    for (int i = 0; i < SkillTraining.Count; i++) skillLevel = Math.Max(skillLevel, stats.GetSkillLevel((SkillType)i));
                    return skillLevel;
                case 14:
                    int loadouts = 0;
                    for (int i = 0; i < EquipmentLoadouts.Count; i++) if (stats.HasEquipmentLoadout(i)) loadouts++;
                    return loadouts;
                case 19: case 21: return stats.HighestClearedStage;
                default: return 0;
            }
        }

        public static string Instruction(int step)
        {
            switch (step)
            {
                case 0: return "Raise ATK to level 5 in Training.";
                case 1: return "Raise HP to level 5 to survive longer.";
                case 2: return "Recruit the Ranger in Party for extra damage.";
                case 3: return "Defeat 15 enemies; combat runs automatically.";
                case 4: return "Fill the wave, then challenge the stage boss.";
                case 5: return "Collect 5 different items through Summon.";
                case 6: return "Buy 25 ATK, HP or crit training levels in total.";
                case 7: return "Open Equipment > Details and enhance any item.";
                case 8: return "Recruit and deploy two companions in Party.";
                case 9: return "Defeat 5 bosses to advance the expedition.";
                case 10: return "Defeat 10 bosses and discover the next region.";
                case 11: return "Defeat 20 bosses and discover the frozen region.";
                case 12: return "Defeat 30 bosses with your growing party.";
                case 13: return "Raise any skill to Lv.3 in Training > Skill Training.";
                case 14: return "Save both FARM and BOSS in Equipment > Gear Sets.";
                case 15: return "Upgrade the Ranger to Lv.5 in Party.";
                case 16: return "Enhance any owned equipment to +5.";
                case 17: return "Collect 20 different equipment items.";
                case 18: return "Buy 150 ATK, HP or crit training levels in total.";
                case 19: return "Defeat the stage 50 boss for the first time.";
                case 20: return "Train any skill to its maximum level, Lv.10.";
                case 21: return "Defeat the stage 100 boss for the first time.";
                default: return "Keep training and exploring the next region.";
            }
        }

        public static AdventureDestination Destination(int step)
        {
            switch (step)
            {
                case 0: case 1: case 6: case 18: return AdventureDestination.Training;
                case 2: case 8: case 15: return AdventureDestination.Party;
                case 5: case 17: return AdventureDestination.Summon;
                case 7: case 16: return AdventureDestination.Equipment;
                case 13: case 20: return AdventureDestination.SkillTraining;
                case 14: return AdventureDestination.Loadouts;
                default: return AdventureDestination.Combat;
            }
        }

        public static GoalReward Reward(int step) => IsValid(step)
            ? new GoalReward(100 * BigDouble.Pow(1.8, step), 10 + step * 5) : default;
    }
}

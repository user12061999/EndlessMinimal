using BerserkIdle.Combat;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEngine;

namespace BerserkIdle.UI
{
    public static class AdventureNavigation
    {
        public static string Label(int step)
        {
            switch (AdventurePath.Destination(step))
            {
                case AdventureDestination.Party: return "PARTY";
                case AdventureDestination.Summon: return "SUMMON";
                case AdventureDestination.Equipment: return "EQUIPMENT";
                case AdventureDestination.SkillTraining: return "TRAIN SKILLS";
                case AdventureDestination.Loadouts: return "GEAR SETS";
                case AdventureDestination.Training: return "TRAINING";
                default: return "AUTO BOSS";
            }
        }

        public static bool Follow(int step)
        {
            if (!AdventurePath.IsValid(step) || UIManager.Instance == null) return false;
            var destination = AdventurePath.Destination(step);
            if (destination == AdventureDestination.Combat)
            {
                var stage = StageManager.Instance;
                if (stage == null) return false;
                stage.SetAutoChallengeBoss(true);
                SaveSystem.Instance.SaveGame();
            }
            var tab = destination == AdventureDestination.Party ? NavTab.Party
                : destination == AdventureDestination.Summon ? NavTab.Gacha
                : destination == AdventureDestination.Equipment || destination == AdventureDestination.Loadouts ? NavTab.Inventory : NavTab.Training;
            UIManager.Instance.SwitchTab(tab);
            if (destination == AdventureDestination.SkillTraining) Object.FindObjectOfType<TrainingTabUI>()?.ShowSkillTraining();
            else if (destination == AdventureDestination.Loadouts) Object.FindObjectOfType<InventoryTabUI>()?.ShowLoadouts();
            return true;
        }
    }
}

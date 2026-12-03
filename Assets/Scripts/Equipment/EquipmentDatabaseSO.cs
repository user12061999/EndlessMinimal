using System;
using System.Collections.Generic;
using UnityEngine;

namespace BerserkIdle.Equipment
{
    [CreateAssetMenu(fileName = "EquipmentDatabase", menuName = "Berserk Idle/Equipment Database")]
    public class EquipmentDatabaseSO : ScriptableObject
    {
        public List<EquipmentDataSO> items = new List<EquipmentDataSO>();

        public EquipmentDataSO GetItemById(string id)
        {
            if (items == null) return null;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].itemId.Equals(id, StringComparison.OrdinalIgnoreCase))
                {
                    return items[i];
                }
            }
            return null;
        }

        public List<EquipmentDataSO> GetItemsByRarity(Rarity rarity)
        {
            var list = new List<EquipmentDataSO>();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].rarity == rarity)
                {
                    list.Add(items[i]);
                }
            }
            return list;
        }

        /// <summary>
        /// Pulls a random item using Idle Gacha drop rates.
        /// </summary>
        public EquipmentDataSO PullRandom()
        {
            if (items == null || items.Count == 0) return null;

            float roll = UnityEngine.Random.value * 100f;
            Rarity targetRarity;

            if (roll < 60f) targetRarity = Rarity.Common;
            else if (roll < 85f) targetRarity = Rarity.Rare;
            else if (roll < 95f) targetRarity = Rarity.Epic;
            else if (roll < 99f) targetRarity = Rarity.Legendary;
            else targetRarity = Rarity.Mythic;

            var candidates = GetItemsByRarity(targetRarity);
            if (candidates.Count == 0)
            {
                // Respect the rolled rarity as closely as possible instead of silently
                // promoting a Common roll to the rarest item in a small database.
                int target = (int)targetRarity;
                for (int distance = 1; distance < 5 && candidates.Count == 0; distance++)
                {
                    int lower = target - distance;
                    int upper = target + distance;
                    if (lower >= 0) candidates = GetItemsByRarity((Rarity)lower);
                    if (candidates.Count == 0 && upper < 5) candidates = GetItemsByRarity((Rarity)upper);
                }
                if (candidates.Count == 0) return items[UnityEngine.Random.Range(0, items.Count)];
            }

            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }
    }
}

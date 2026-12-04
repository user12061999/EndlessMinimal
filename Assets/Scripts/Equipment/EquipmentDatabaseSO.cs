using System;
using System.Collections.Generic;
using UnityEngine;

namespace BerserkIdle.Equipment
{
    [CreateAssetMenu(fileName = "EquipmentDatabase", menuName = "Berserk Idle/Equipment Database")]
    public class EquipmentDatabaseSO : ScriptableObject
    {
        public List<EquipmentDataSO> items = new List<EquipmentDataSO>();
        private List<EquipmentDataSO> _indexedItems;
        private int _indexedCount = -1;
        private readonly Dictionary<string, EquipmentDataSO> _byId = new Dictionary<string, EquipmentDataSO>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, EquipmentDataSO[]> _families = new Dictionary<string, EquipmentDataSO[]>(StringComparer.OrdinalIgnoreCase);
        private readonly List<EquipmentDataSO>[] _byRarity = new List<EquipmentDataSO>[WeaponQuality.Count];

        private void OnEnable() => InvalidateCache();
        private void OnValidate() => InvalidateCache();
        public void InvalidateCache() { _indexedItems = null; _indexedCount = -1; }

        private void EnsureIndex()
        {
            if (ReferenceEquals(_indexedItems, items) && _indexedCount == (items?.Count ?? 0)) return;
            _byId.Clear();
            _families.Clear();
            for (int i = 0; i < _byRarity.Length; i++)
            {
                if (_byRarity[i] == null) _byRarity[i] = new List<EquipmentDataSO>();
                else _byRarity[i].Clear();
            }
            if (items != null)
                foreach (var item in items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.itemId) || _byId.ContainsKey(item.itemId)) continue;
                    _byId.Add(item.itemId, item);
                    if (WeaponQuality.IsValid(item.rarity)) _byRarity[(int)item.rarity].Add(item);
                    if (item.slot != EquipmentSlot.Weapon || !WeaponQuality.IsValid(item.rarity)) continue;
                    if (!_families.TryGetValue(item.FamilyId, out var qualities))
                    {
                        qualities = new EquipmentDataSO[WeaponQuality.Count];
                        _families.Add(item.FamilyId, qualities);
                    }
                    qualities[(int)item.rarity] = item;
                }
            _indexedItems = items;
            _indexedCount = items?.Count ?? 0;
        }

        public EquipmentDataSO GetItemById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureIndex();
            return _byId.TryGetValue(id, out var item) ? item : null;
        }

        public EquipmentDataSO GetWeaponQuality(string familyId, Rarity rarity)
        {
            if (string.IsNullOrEmpty(familyId) || !WeaponQuality.IsValid(rarity)) return null;
            EnsureIndex();
            return _families.TryGetValue(familyId, out var qualities) ? qualities[(int)rarity] : null;
        }

        public List<EquipmentDataSO> GetItemsByRarity(Rarity rarity)
        {
            EnsureIndex();
            return WeaponQuality.IsValid(rarity) ? new List<EquipmentDataSO>(_byRarity[(int)rarity]) : new List<EquipmentDataSO>();
        }

        /// <summary>
        /// Pulls a random item using Idle Gacha drop rates.
        /// </summary>
        public EquipmentDataSO PullRandom()
        {
            if (items == null || items.Count == 0) return null;
            EnsureIndex();

            float roll = UnityEngine.Random.value * 100f;
            Rarity targetRarity;

            if (roll < 60f) targetRarity = Rarity.Common;
            else if (roll < 85f) targetRarity = Rarity.Rare;
            else if (roll < 95f) targetRarity = Rarity.Epic;
            else if (roll < 99f) targetRarity = Rarity.Legendary;
            else targetRarity = Rarity.Mythic;

            var candidates = _byRarity[(int)targetRarity];
            if (candidates.Count == 0)
            {
                // Respect the rolled rarity as closely as possible instead of silently
                // promoting a Common roll to the rarest item in a small database.
                int target = (int)targetRarity;
                for (int distance = 1; distance < 5 && candidates.Count == 0; distance++)
                {
                    int lower = target - distance;
                    int upper = target + distance;
                    if (lower >= 0) candidates = _byRarity[lower];
                    if (candidates.Count == 0 && upper < WeaponQuality.Count) candidates = _byRarity[upper];
                }
                if (candidates.Count == 0) return items[UnityEngine.Random.Range(0, items.Count)];
            }

            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }
    }
}

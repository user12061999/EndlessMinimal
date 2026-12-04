using System;
using UnityEngine;
using BerserkIdle.Core;

namespace BerserkIdle.Equipment
{
    public enum EquipmentSlot
    {
        Weapon,
        Headgear,
        Outfit,
        Shield,
        Mount
    }

    public enum Rarity
    {
        Common,
        Rare,
        Epic,
        Legendary,
        Mythic
    }

    [Serializable]
    public class EquipmentVisualPart
    {
        public string rendererPath;
        public Sprite sprite;
    }

    /// <summary>
    /// ScriptableObject defining equipment items, stats, and visual representation.
    /// Supports both Equipped Bonus and Passive Owned Bonus (Idle RPG Core mechanic).
    /// </summary>
    [CreateAssetMenu(fileName = "NewEquipment", menuName = "Berserk Idle/Equipment Data")]
    public class EquipmentDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string itemId = "eq_001";
        public string itemName = "Rusty Iron Sword";
        public EquipmentSlot slot = EquipmentSlot.Weapon;
        public Rarity rarity = Rarity.Common;

        [Header("Shared Weapon Family")]
        [Tooltip("Generated quality variants reuse the original weapon's visual data.")]
        public EquipmentDataSO qualitySource;

        public bool IsQualityVariant => qualitySource != null && qualitySource != this;
        public EquipmentDataSO Family => IsQualityVariant ? qualitySource : this;
        public string FamilyId => Family.itemId;
        public Sprite DisplaySprite => Family.itemSprite;
        public string VisualRootPath => Family.visualRootPath;
        public EquipmentVisualPart[] VisualParts => Family.visualParts ?? Array.Empty<EquipmentVisualPart>();
        public string CategoryName => Family.categoryName;
        public string DisplayName => slot == EquipmentSlot.Weapon ? $"{itemName} [{rarity}]" : itemName;

        [Header("Visuals")]
        public Sprite itemSprite;
        public string categoryName;
        public string visualRootPath;
        public EquipmentVisualPart[] visualParts = Array.Empty<EquipmentVisualPart>();
        public Color trailColor = new Color(1f, 0.9f, 0.4f, 0.8f);
        public GameObject slashVfxPrefab;

        [Header("Stats When Equipped")]
        public BigDouble equipAtkBonus = 10;
        public BigDouble equipHpBonus = 50;
        public float equipCritRateBonus = 0.02f; // +2%

        [Header("Build Effects (Equipped Only)")]
        [Min(0f)] public float rageGainBonus;
        [Min(0f)] public float aoeRadiusBonus;
        [Min(0f)] public float bossDamageBonus;
        [Range(0f, 0.75f)] public float damageReduction;
        [Range(0f, 0.2f)] public float lifeSteal;

        [Header("Passive Stats Just By Owning (Cumulative)")]
        public BigDouble ownAtkBonus = 2;
        public BigDouble ownHpBonus = 10;

        public static Color GetRarityColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return new Color(0.75f, 0.75f, 0.75f);
                case Rarity.Rare: return new Color(0.2f, 0.6f, 1f);
                case Rarity.Epic: return new Color(0.7f, 0.3f, 0.95f);
                case Rarity.Legendary: return new Color(1f, 0.65f, 0.1f);
                case Rarity.Mythic: return new Color(1f, 0.15f, 0.3f);
                default: return Color.white;
            }
        }
    }
}

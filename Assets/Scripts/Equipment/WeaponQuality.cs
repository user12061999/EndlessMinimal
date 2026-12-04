using UnityEngine;

namespace BerserkIdle.Equipment
{
    public static class WeaponQuality
    {
        public const int Count = 5;
        public static bool IsValid(Rarity rarity) => rarity >= Rarity.Common && rarity <= Rarity.Mythic;
        public static string VariantId(string familyId, Rarity rarity) => familyId + "_quality_" + rarity.ToString().ToLowerInvariant();
        public static float StatPower(Rarity rarity) => 1f + Mathf.Clamp((int)rarity, 0, Count - 1) * 0.75f;

        // Keep the original quality's exact stats; derive the other qualities relative to it.
        public static void ConfigureVariant(EquipmentDataSO variant, EquipmentDataSO family, Rarity rarity)
        {
            if (variant == null || family == null || variant == family || family.IsQualityVariant
                || family.slot != EquipmentSlot.Weapon || !IsValid(rarity) || rarity == family.rarity) return;
            float stats = StatPower(rarity) / StatPower(family.rarity);
            float effects = ((int)rarity + 1f) / ((int)family.rarity + 1f);
            variant.itemId = VariantId(family.itemId, rarity);
            variant.itemName = family.itemName;
            variant.name = variant.itemId;
            variant.slot = family.slot;
            variant.rarity = rarity;
            variant.qualitySource = family;
            variant.itemSprite = null;
            variant.visualRootPath = "";
            variant.visualParts = System.Array.Empty<EquipmentVisualPart>();
            variant.categoryName = "";
            variant.slashVfxPrefab = null;
            variant.trailColor = EquipmentDataSO.GetRarityColor(rarity);
            variant.equipAtkBonus = family.equipAtkBonus * stats;
            variant.equipHpBonus = family.equipHpBonus * stats;
            variant.equipCritRateBonus = Mathf.Max(0f, family.equipCritRateBonus + ((int)rarity - (int)family.rarity) * 0.005f);
            variant.rageGainBonus = family.rageGainBonus * effects;
            variant.aoeRadiusBonus = family.aoeRadiusBonus * effects;
            variant.bossDamageBonus = family.bossDamageBonus * effects;
            variant.damageReduction = Mathf.Clamp(family.damageReduction * effects, 0f, 0.75f);
            variant.lifeSteal = Mathf.Clamp(family.lifeSteal * effects, 0f, 0.2f);
            variant.ownAtkBonus = family.ownAtkBonus * effects;
            variant.ownHpBonus = family.ownHpBonus * effects;
        }
    }
}

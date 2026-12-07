using System;
using System.Linq;
using BerserkIdle.Editor;
using BerserkIdle.Equipment;
using UnityEditor;
using UnityEngine;

public static class EquipmentSearchValidation
{
    private static int _assertions;

    public static void Run()
    {
        _assertions = 0;
        try
        {
            var database = AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
            Check(database != null && database.items.Count > 300, "Search validation uses the complete equipment catalogue");
            var item = ScriptableObject.CreateInstance<EquipmentDataSO>();
            item.itemId = "hidden_identity";
            item.itemName = "Iron Broadsword";
            item.slot = EquipmentSlot.Weapon;
            item.rarity = Rarity.Epic;
            item.categoryName = "sword";
            Check(EquipmentSearch.Terms(null).Length == 0 && EquipmentSearch.Terms("  \t\n ").Length == 0,
                "Empty and whitespace searches produce no filter terms");
            Check(!EquipmentSearch.Matches(null, EquipmentSearch.Terms("sword")) && EquipmentSearch.Matches(item, null),
                "Missing equipment never matches while absent filters match valid equipment");
            foreach (string query in new[] { "iron", "IRON", "broadsword", "weapon", "epic", "sword epic", "EPIC iron", "  iron\t epic\n" })
                Check(EquipmentSearch.Matches(item, EquipmentSearch.Terms(query)), "Search matches case-independent names, quality and category: " + query);
            foreach (string query in new[] { "mythic", "iron rare", "shield", "hidden_identity", "<b>iron</b>", ".*", "[epic.*]" })
                Check(!EquipmentSearch.Matches(item, EquipmentSearch.Terms(query)), "Every term is required and text is literal: " + query);
            Check(EquipmentSearch.Terms(new string('x', 1000))[0].Length == EquipmentSearch.MaxQueryLength,
                "Search queries have a bounded length");
            item.slot = EquipmentSlot.Outfit;
            Check(EquipmentSearch.Matches(item, EquipmentSearch.Terms("armor")) && EquipmentSearch.Matches(item, EquipmentSearch.Terms("outfit")),
                "Armor supports the visible player-facing name and native slot name");
            item.slot = EquipmentSlot.Headgear;
            Check(EquipmentSearch.Matches(item, EquipmentSearch.Terms("helmet")), "Headgear can be found by helmet");
            item.slot = EquipmentSlot.Shield;
            Check(EquipmentSearch.Matches(item, EquipmentSearch.Terms("accessory")), "Shield and accessory equipment share searchable slot aliases");
            var variant = ScriptableObject.CreateInstance<EquipmentDataSO>();
            variant.itemName = "Iron Broadsword";
            variant.rarity = Rarity.Mythic;
            variant.qualitySource = item;
            Check(EquipmentSearch.Matches(variant, EquipmentSearch.Terms("mythic sword weapon")),
                "Weapon quality variants search their shared family category and their own quality and slot");
            Check(!EquipmentSearch.Matches(variant, EquipmentSearch.Terms("epic")),
                "A quality variant cannot match its source weapon's different rarity");
            UnityEngine.Object.DestroyImmediate(variant);
            foreach (var original in database.items)
            {
                var terms = EquipmentSearch.Terms(original.DisplayName);
                Check(EquipmentSearch.Matches(original, terms), "Every catalogue item is findable by its displayed name: " + original.itemId);
            }
            var epicTerms = EquipmentSearch.Terms("epic weapon");
            var matches = database.items.Where(candidate => EquipmentSearch.Matches(candidate, epicTerms)).ToArray();
            Check(matches.Length > 0 && matches.All(candidate => candidate.rarity == Rarity.Epic && candidate.slot == EquipmentSlot.Weapon),
                "Combined search terms select exactly the requested quality and equipment slot");
            UnityEngine.Object.DestroyImmediate(item);
            Debug.Log($"EQUIPMENT SEARCH VALIDATION PASSED: {_assertions} assertions; full catalogue, multiple literal terms, names, categories, qualities, slot aliases and bounded input.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
}

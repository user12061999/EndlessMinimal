using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Editor;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using LayerLab.ArtMakerUnity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WeaponQualityValidation
{
    private static int _assertions;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var database = AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
            Check(database != null, "The weapon catalogue is loaded after resetting the validation scene");
            var families = database.items.Where(item => item.slot == EquipmentSlot.Weapon && !item.IsQualityVariant).ToArray();
            Check(families.Length >= 130, "The catalogue retains its complete set of weapon templates");
            Check(database.items.Select(item => item.itemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == database.items.Count,
                "Every generated item has a distinct stable ID");
            foreach (var family in families) ValidateFamily(database, family);
            var iron = database.GetItemById("wp_iron_sword");
            var flame = database.GetItemById("wp_flame_slayer");
            Check(iron != null && iron.rarity == Rarity.Common && iron.equipAtkBonus == 15 && iron.equipHpBonus == 50
                && flame != null && flame.rarity == Rarity.Legendary && flame.equipAtkBonus == 120,
                "Legacy starter IDs, original qualities, and hand-tuned stats remain intact");
            ValidateIdempotence(database, families);
            ValidateLookupAndGacha(database);
            ValidatePersistence(database);
            ValidateAutomaticExpansion();
            Check(EquipmentCollectionAutoBuilder.IsSourcePath(EquipmentCollectionBuilder.WeaponSourceFolder + "/sword/New.png")
                && EquipmentCollectionAutoBuilder.IsSourcePath(EquipmentCollectionBuilder.SourceCharacterPath)
                && !EquipmentCollectionAutoBuilder.IsSourcePath("Assets/Scripts/UI/Unrelated.cs"),
                "Automatic rebuild triggers are scoped to equipment sources");
            Debug.Log($"WEAPON QUALITY VALIDATION PASSED: {_assertions} assertions; {families.Length} weapon families; {database.items.Count} item definitions; shared visuals and stable asset expansion.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidateFamily(EquipmentDatabaseSO database, EquipmentDataSO family)
    {
        BigDouble lastAttack = -1;
        for (int i = 0; i < WeaponQuality.Count; i++)
        {
            var rarity = (Rarity)i;
            var variant = database.GetWeaponQuality(family.itemId, rarity);
            Check(variant != null && variant.rarity == rarity && variant.Family == family,
                "Every family has all five qualities: " + family.itemId + " / " + rarity);
            Check(variant.DisplaySprite == family.DisplaySprite && variant.VisualRootPath == family.VisualRootPath
                && ReferenceEquals(variant.VisualParts, family.VisualParts),
                "Quality variants share their icon and multipart visual array: " + variant.itemId);
            Check(variant.equipAtkBonus > lastAttack && variant.equipHpBonus > 0,
                "Higher weapon quality improves equipped stats: " + variant.itemId);
            lastAttack = variant.equipAtkBonus;
            Check(AssetDatabase.GetAssetPath(variant) == AssetDatabase.GetAssetPath(family),
                "A weapon family stores all qualities in one equipment asset file");
            if (variant != family)
                Check(variant.itemSprite == null && variant.visualParts.Length == 0 && variant.visualRootPath == ""
                    && variant.itemId == WeaponQuality.VariantId(family.itemId, rarity),
                    "Generated tiers store a source reference instead of duplicate visual data");
            else Check(variant.itemId == family.itemId, "The original weapon remains its original quality and save ID");
        }
    }

    private static void ValidateIdempotence(EquipmentDatabaseSO database, EquipmentDataSO[] families)
    {
        var files = families.Select(AssetDatabase.GetAssetPath).Distinct().ToDictionary(path => path, File.ReadAllText);
        string databaseBefore = File.ReadAllText(EquipmentCollectionBuilder.DatabasePath);
        var localIds = database.items.ToDictionary(item => item.itemId, AssetIdentity);
        Check(EquipmentCollectionBuilder.EnsureCollection() == 0, "A repeated rebuild creates no additional items or qualities");
        Check(files.All(entry => File.ReadAllText(entry.Key) == entry.Value)
            && File.ReadAllText(EquipmentCollectionBuilder.DatabasePath) == databaseBefore,
            "An unchanged rebuild does not rewrite weapon asset contents or reorder the database");
        Check(database.items.All(item => localIds[item.itemId] == AssetIdentity(item)),
            "Repeated generation preserves original GUIDs and quality subasset file IDs");
    }

    private static void ValidateLookupAndGacha(EquipmentDatabaseSO database)
    {
        foreach (var item in database.items)
            Check(database.GetItemById(item.itemId.ToUpperInvariant()) == item, "Indexed IDs are case-insensitive and return canonical definitions");
        var state = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(142709);
            var counts = new int[WeaponQuality.Count];
            const int pulls = 10000;
            for (int i = 0; i < pulls; i++)
            {
                var item = database.PullRandom();
                if (item == null || database.GetItemById(item.itemId) != item) throw new Exception("Gacha returned a non-catalogue definition.");
                counts[(int)item.rarity]++;
            }
            double[] expected = { 0.6, 0.25, 0.1, 0.04, 0.01 };
            for (int i = 0; i < counts.Length; i++)
                Check(Math.Abs(counts[i] / (double)pulls - expected[i]) < 0.02, "Expanded quality pools preserve Gacha rarity odds: " + (Rarity)i);
            var copy = database.GetItemsByRarity(Rarity.Common);
            int expectedCount = copy.Count;
            copy.Clear();
            Check(database.GetItemsByRarity(Rarity.Common).Count == expectedCount,
                "A caller cannot corrupt the cached Gacha pool by editing a returned list");
            var scratch = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
            scratch.items.Add(database.items[0]);
            Check(scratch.GetItemById(database.items[0].itemId) == database.items[0], "The index builds lazily for runtime databases");
            scratch.items.Add(database.items[1]);
            Check(scratch.GetItemById(database.items[1].itemId) == database.items[1], "Adding items refreshes the index");
            scratch.items = new List<EquipmentDataSO> { database.items[2] };
            Check(scratch.GetItemById(database.items[2].itemId) == database.items[2]
                && scratch.GetItemById(database.items[0].itemId) == null, "Replacing a catalogue refreshes cached IDs");
            scratch.items[0] = database.items[3];
            scratch.InvalidateCache();
            Check(scratch.GetItemById(database.items[3].itemId) == database.items[3], "Explicit invalidation supports same-length in-place edits");
            UnityEngine.Object.DestroyImmediate(scratch);
        }
        finally { UnityEngine.Random.state = state; }
    }

    private static void ValidatePersistence(EquipmentDatabaseSO database)
    {
        var hero = new GameObject("Quality Hero").AddComponent<HeroController>();
        Call(hero, "Awake");
        var stats = new GameObject("Quality Stats").AddComponent<StatManager>();
        Call(stats, "Awake");
        stats.SetDatabase(database);
        stats.SetHeroCombat(hero.GetComponent<HeroCombat>());
        var common = database.GetWeaponQuality("collection_crossbow_001", Rarity.Common);
        var mythic = database.GetWeaponQuality(common.FamilyId, Rarity.Mythic);
        var owned = new Dictionary<string, int> { { common.itemId, 2 }, { mythic.itemId, 3 } };
        stats.LoadFromSave(1000000, 300, 1, 1, 0, owned, new List<string> { mythic.itemId },
            itemEnhancements: new Dictionary<string, int> { { common.itemId, 1 }, { mythic.itemId, 7 } });
        var attack = stats.TotalAtk;
        bool enhanced = stats.TryEnhanceItem(common.itemId);
        Check(enhanced && stats.GetItemEnhancementLevel(common.itemId) == 2
            && stats.GetItemEnhancementLevel(mythic.itemId) == 7 && stats.TotalAtk == attack,
            $"Enhancing an unequipped quality never transfers enhancement or power to another quality: purchased={enhanced}, "
                + $"common={stats.GetItemEnhancementLevel(common.itemId)}, mythic={stats.GetItemEnhancementLevel(mythic.itemId)}, "
                + $"ATK before={attack.Mantissa}e{attack.Exponent}, after={stats.TotalAtk.Mantissa}e{stats.TotalAtk.Exponent}");
        var save = SaveSystem.Instance;
        Set(save, "_saveFileName", "quality_validation_" + Guid.NewGuid().ToString("N") + ".json");
        save.SaveGame();
        stats.LoadFromSave(1, 1, 1, 1, 0, null, null);
        Check(save.LoadGame() && stats.OwnedItems[common.itemId] == 2 && stats.OwnedItems[mythic.itemId] == 3
            && stats.GetItemEnhancementLevel(common.itemId) == 2 && stats.GetItemEnhancementLevel(mythic.itemId) == 7
            && stats.EquippedItems[EquipmentSlot.Weapon] == mythic,
            "Save roundtrip retains independent copies, enhancement, and equipped quality");
        var legacy = database.GetItemById("collection_sword_032");
        stats.LoadFromSave(1000, 300, 1, 1, 0, new Dictionary<string, int> { { legacy.itemId, 5 } },
            new List<string> { legacy.itemId }, itemEnhancements: new Dictionary<string, int> { { legacy.itemId, 12 } });
        save.SaveGame();
        EquipmentCollectionBuilder.EnsureCollection();
        Check(save.LoadGame() && stats.OwnedItems[legacy.itemId] == 5 && stats.GetItemEnhancementLevel(legacy.itemId) == 12
            && stats.EquippedItems[EquipmentSlot.Weapon] == legacy,
            "Rebuilding and expanding qualities retain old ordinal item IDs and their saved upgrades");
        save.DeleteSave();
    }

    private static void ValidateAutomaticExpansion()
    {
        string fixture = "Assets/_Project/WeaponQualityFixture_" + Guid.NewGuid().ToString("N");
        Folder(fixture + "/Sources/sword");
        Folder(fixture + "/Data/Equipment/Collection");
        try
        {
            var first = SpriteAsset(fixture + "/OriginalA.png", Color.red);
            var second = SpriteAsset(fixture + "/OriginalB.png", Color.blue);
            var character = new GameObject("Quality Fixture Character");
            var rider = new GameObject("Rider");
            rider.transform.SetParent(character.transform);
            var hand = new GameObject("HandRight");
            hand.transform.SetParent(rider.transform);
            var swordObject = new GameObject("Sword", typeof(SpriteRenderer));
            swordObject.transform.SetParent(hand.transform);
            var manager = character.AddComponent<PartsManager>();
            Set(manager, "categories", new[] { new PartsCategory { type = PartsType.Sword, displayName = "Sword",
                renderers = new[] { new PartRenderer { renderer = swordObject.GetComponent<SpriteRenderer>(), sprites = new[] { first, second } } } } });
            string characterPath = fixture + "/Character.prefab";
            PrefabUtility.SaveAsPrefabAsset(character, characterPath);
            UnityEngine.Object.DestroyImmediate(character);
            string databasePath = fixture + "/Data/Database.asset";
            var database = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
            AssetDatabase.CreateAsset(database, databasePath);
            string collection = fixture + "/Data/Equipment/Collection";
            string sources = fixture + "/Sources";
            Check(EquipmentCollectionBuilder.Rebuild(databasePath, characterPath, collection, sources) == 10
                && database.items.Count == 10, "Two new sprite templates automatically generate ten quality definitions");
            var stable = database.items.ToDictionary(item => item.itemId, AssetIdentity);
            var originalFamily = database.items.First(item => !item.IsQualityVariant && item.DisplaySprite == first);
            string stableFamilyId = originalFamily.itemId;
            var instance = PrefabUtility.LoadPrefabContents(characterPath);
            try
            {
                var parts = instance.GetComponent<PartsManager>();
                var data = new SerializedObject(parts);
                var sprites = data.FindProperty("categories").GetArrayElementAtIndex(0).FindPropertyRelative("renderers")
                    .GetArrayElementAtIndex(0).FindPropertyRelative("sprites");
                sprites.MoveArrayElement(0, 1);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(instance, characterPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(instance); }
            Check(EquipmentCollectionBuilder.Rebuild(databasePath, characterPath, collection, sources) == 0
                && database.items.All(item => stable[item.itemId] == AssetIdentity(item)),
                "Reordering source sprites cannot change item IDs, qualities, or subasset identities");
            string moveError = AssetDatabase.MoveAsset(fixture + "/OriginalA.png", fixture + "/Renamed.png");
            Check(string.IsNullOrEmpty(moveError), "A fixture image can be renamed while retaining its meta GUID");
            Check(EquipmentCollectionBuilder.Rebuild(databasePath, characterPath, collection, sources) == 0
                && database.GetItemById(stableFamilyId) == originalFamily,
                "Renaming a sprite retains its original weapon family and save identity");
            var imported = SpriteAsset(sources + "/sword/NewWeapon.png", Color.green);
            Check(EquipmentCollectionBuilder.Rebuild(databasePath, characterPath, collection, sources) == 5
                && database.items.Count == 15, "A new image in the managed source folder expands the catalogue automatically");
            var newFamily = database.items.Single(item => !item.IsQualityVariant && item.DisplaySprite == imported);
            ValidateFamily(database, newFamily);
            Check(database.items.Where(item => stable.ContainsKey(item.itemId)).All(item => stable[item.itemId] == AssetIdentity(item)),
                "Adding a new family preserves every existing item definition");
            Check(Directory.GetFiles(collection, "*.asset", SearchOption.AllDirectories).Length == 3
                && Directory.GetFiles(collection, "*.png", SearchOption.AllDirectories).Length == 0,
                "Fifteen quality definitions use three template files and zero copied textures");
            Check(EquipmentCollectionBuilder.Rebuild(databasePath, characterPath, collection, sources) == 0,
                "Automatic expansion remains idempotent after a new source image");
        }
        finally { AssetDatabase.DeleteAsset(fixture); }
    }

    private static Sprite SpriteAsset(string path, Color color)
    {
        var texture = new Texture2D(4, 4);
        texture.SetPixels(Enumerable.Repeat(color, 16).ToArray());
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static string AssetIdentity(UnityEngine.Object item)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string guid, out long localId);
        return guid + ":" + localId;
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}

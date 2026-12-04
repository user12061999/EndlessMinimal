using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BerserkIdle.Equipment;
using LayerLab.ArtMakerUnity;
using UnityEditor;
using UnityEngine;

namespace BerserkIdle.Editor
{
    /// <summary>Builds a collectible catalogue from every equipment sprite in the bundled character parts pack.</summary>
    public static class EquipmentCollectionBuilder
    {
        public const string DatabasePath = "Assets/_Project/Data/EquipmentDatabase.asset";
        public const string SourceCharacterPath = "Assets/_Project/Prefabs/CustomizableCharacter.prefab";
        public const string CollectionFolder = "Assets/_Project/Data/Equipment/Collection";
        public const string WeaponSourceFolder = "Assets/_Project/EquipmentSources/Weapons";
        public static bool IsBuilding { get; private set; }

        private sealed class PartSource
        {
            public string Path;
            public Sprite[] Sprites;
        }

        [MenuItem("Berserk Idle/Rebuild Equipment Collection")]
        private static void RebuildFromMenu()
        {
            int added = EnsureCollection();
            Debug.Log($"[Equipment] Catalogue ready: {GetCollectionItemCount()} items; {added} new definitions. Weapon qualities share their family's visuals.");
        }

        public static int EnsureCollection() => Rebuild(DatabasePath, SourceCharacterPath, CollectionFolder, WeaponSourceFolder);

        public static int Rebuild(string databasePath, string characterPath, string collectionFolder, string weaponSourceFolder)
        {
            if (IsBuilding) return 0;
            var database = AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(databasePath);
            if (database == null) throw new InvalidOperationException("Equipment database asset is missing.");
            var characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);
            if (characterPrefab == null) throw new InvalidOperationException("The character parts prefab is missing.");
            EnsureFolder(collectionFolder);
            GameObject characterInstance = PrefabUtility.LoadPrefabContents(characterPath);
            IsBuilding = true;
            try
            {
                var manager = characterInstance.GetComponentInChildren<PartsManager>(true);
                if (manager == null) throw new InvalidOperationException("The character parts prefab has no parts catalogue.");
                var rider = characterInstance.transform.Find("Rider");
                if (rider == null) throw new InvalidOperationException("The character parts prefab has no rider visual root.");
                var serialized = new SerializedObject(manager);
                var categories = serialized.FindProperty("categories");
                if (categories == null || !categories.isArray)
                    throw new InvalidOperationException("Could not read character equipment categories.");

                var items = new Dictionary<string, EquipmentDataSO>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in database.items)
                    if (item != null) AddFamily(items, item.Family);
                // Include authored equipment templates automatically, including those not yet in the database.
                string equipmentFolder = Path.GetDirectoryName(collectionFolder).Replace('\\', '/');
                foreach (string guid in AssetDatabase.FindAssets("t:EquipmentDataSO", new[] { equipmentFolder }))
                {
                    var item = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>(AssetDatabase.GUIDToAssetPath(guid));
                    if (item != null && !item.IsQualityVariant && item.DisplaySprite != null) AddFamily(items, item);
                }

                int added = 0;
                for (int categoryIndex = 0; categoryIndex < categories.arraySize; categoryIndex++)
                {
                    var category = categories.GetArrayElementAtIndex(categoryIndex);
                    int type = category.FindPropertyRelative("type").enumValueIndex;
                    if (!TryGetSlot(type, out EquipmentSlot slot)) continue;

                    string categoryName = category.FindPropertyRelative("displayName").stringValue;
                    var sources = ReadParts(category.FindPropertyRelative("renderers"), rider);
                    PartSource primary = FindPrimarySource(type, sources);
                    if (primary == null || primary.Sprites == null) continue;

                    var partsRoot = type == 7 ? "HandRight/Bow" : type == 13 ? "HandRight/Crossbow"
                        : type == 21 ? "Mount" : primary.Path;
                    string categoryKey = GetCategoryKey(type);
                    string categoryFolder = collectionFolder + "/" + categoryKey;
                    EnsureFolder(categoryFolder);
                    var existingBySprite = items.Values.Where(item => !item.IsQualityVariant && item.itemSprite != null
                        && AssetDatabase.GetAssetPath(item).StartsWith(categoryFolder + "/", StringComparison.Ordinal))
                        .GroupBy(item => SpriteKey(item.itemSprite)).ToDictionary(group => group.Key, group => group.First());

                    int uniqueIndex = 0;
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int spriteIndex = 0; spriteIndex < primary.Sprites.Length; spriteIndex++)
                    {
                        Sprite sprite = primary.Sprites[spriteIndex];
                        if (sprite == null || !seen.Add(AssetDatabase.GetAssetPath(sprite) + "#" + sprite.name)) continue;

                        added += EnsureFamily(items, existingBySprite, categoryFolder, categoryKey, categoryName,
                            slot, partsRoot, sprite, CreateVisualParts(type, sources, primary, spriteIndex),
                            slot == EquipmentSlot.Weapon ? Rarity.Common : GetRarity(uniqueIndex, primary.Sprites.Length));
                        uniqueIndex++;
                    }
                    if (slot == EquipmentSlot.Weapon)
                    {
                        foreach (var sprite in DiscoverWeaponSprites(primary, weaponSourceFolder, categoryKey))
                        {
                            if (!seen.Add(AssetDatabase.GetAssetPath(sprite) + "#" + sprite.name)) continue;
                            var parts = CreateDiscoveredParts(type, sources, primary, sprite);
                            if (parts == null) continue;
                            added += EnsureFamily(items, existingBySprite, categoryFolder, categoryKey, categoryName,
                                slot, partsRoot, sprite, parts, Rarity.Common);
                        }
                    }
                }

                // Keep legacy IDs, stats, GUIDs, and starter order. New tiers live inside each existing .asset file.
                var allItems = new List<EquipmentDataSO>();
                var includedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in database.items)
                    if (item != null && !item.IsQualityVariant && includedIds.Add(item.itemId)) allItems.Add(item);
                foreach (var item in items.Values.OrderBy(item => item.slot).ThenBy(item => item.CategoryName)
                    .ThenBy(item => item.itemName, StringComparer.Ordinal))
                    if (includedIds.Add(item.itemId)) allItems.Add(item);
                var variants = new List<EquipmentDataSO>();
                foreach (var family in allItems.Where(item => item.slot == EquipmentSlot.Weapon).ToArray())
                    added += EnsureQualities(family, variants);
                foreach (var variant in variants)
                    if (includedIds.Add(variant.itemId)) allItems.Add(variant);
                if (!database.items.SequenceEqual(allItems))
                {
                    database.items = allItems;
                    EditorUtility.SetDirty(database);
                }
                database.InvalidateCache();
                AssetDatabase.SaveAssets();
                return added;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(characterInstance);
                IsBuilding = false;
            }
        }

        private static void AddFamily(Dictionary<string, EquipmentDataSO> items, EquipmentDataSO item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.itemId)) return;
            if (items.TryGetValue(item.itemId, out var other) && other != item)
                throw new InvalidOperationException("Duplicate equipment ID on different templates: " + item.itemId);
            items[item.itemId] = item;
        }

        private static int EnsureFamily(Dictionary<string, EquipmentDataSO> items,
            Dictionary<string, EquipmentDataSO> existingBySprite, string folder, string categoryKey, string categoryName,
            EquipmentSlot slot, string rootPath, Sprite sprite, EquipmentVisualPart[] parts, Rarity initialRarity)
        {
            string key = SpriteKey(sprite);
            bool created = !existingBySprite.TryGetValue(key, out var item);
            if (created)
            {
                string id = "collection_" + categoryKey + "_" + key.Replace(':', '_');
                string path = folder + "/" + id + ".asset";
                item = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<EquipmentDataSO>();
                    item.itemId = id;
                    item.itemName = MakeDisplayName(sprite.name, categoryName, 0);
                    item.slot = slot;
                    item.rarity = initialRarity;
                    float power = WeaponQuality.StatPower(initialRarity);
                    item.equipAtkBonus = slot == EquipmentSlot.Weapon ? 10f * power : 2f * power;
                    item.equipHpBonus = slot == EquipmentSlot.Headgear || slot == EquipmentSlot.Outfit ? 50f * power : 10f * power;
                    item.equipCritRateBonus = 0.01f + (int)initialRarity * 0.005f;
                    item.ownAtkBonus = 1f + (int)initialRarity;
                    item.ownHpBonus = 5f * (1f + (int)initialRarity);
                    item.rageGainBonus = slot == EquipmentSlot.Weapon ? 0.025f * (1f + (int)initialRarity) : 0f;
                    item.aoeRadiusBonus = slot == EquipmentSlot.Weapon ? 0.02f * (1f + (int)initialRarity) : 0f;
                    item.trailColor = GetRarityColor(initialRarity);
                    AssetDatabase.CreateAsset(item, path);
                }
                existingBySprite[key] = item;
            }
            string before = EditorJsonUtility.ToJson(item);
            item.categoryName = categoryName;
            item.itemSprite = sprite;
            item.visualRootPath = rootPath;
            item.visualParts = parts;
            if (before != EditorJsonUtility.ToJson(item)) EditorUtility.SetDirty(item);
            AddFamily(items, item);
            return created ? 1 : 0;
        }

        private static int EnsureQualities(EquipmentDataSO family, List<EquipmentDataSO> output)
        {
            string path = AssetDatabase.GetAssetPath(family);
            if (string.IsNullOrEmpty(path) || !WeaponQuality.IsValid(family.rarity)) return 0;
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<EquipmentDataSO>()
                .Where(item => item.IsQualityVariant && item.qualitySource == family)
                .ToDictionary(item => item.itemId, StringComparer.OrdinalIgnoreCase);
            int added = 0;
            for (int quality = 0; quality < WeaponQuality.Count; quality++)
            {
                var rarity = (Rarity)quality;
                if (rarity == family.rarity) continue;
                string id = WeaponQuality.VariantId(family.itemId, rarity);
                if (!existing.TryGetValue(id, out var variant))
                {
                    variant = ScriptableObject.CreateInstance<EquipmentDataSO>();
                    WeaponQuality.ConfigureVariant(variant, family, rarity);
                    AssetDatabase.AddObjectToAsset(variant, family);
                    added++;
                }
                string before = EditorJsonUtility.ToJson(variant);
                WeaponQuality.ConfigureVariant(variant, family, rarity);
                if (before != EditorJsonUtility.ToJson(variant)) EditorUtility.SetDirty(variant);
                output.Add(variant);
            }
            return added;
        }

        private static IEnumerable<Sprite> DiscoverWeaponSprites(PartSource primary, string customRoot, string category)
        {
            var first = primary.Sprites.FirstOrDefault(sprite => sprite != null);
            if (first == null) yield break;
            string original = Path.GetDirectoryName(AssetDatabase.GetAssetPath(first)).Replace('\\', '/');
            string custom = string.IsNullOrEmpty(customRoot) ? null : customRoot + "/" + category;
            foreach (string folder in new[] { original, custom })
            {
                if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).OrderBy(value => value, StringComparer.Ordinal))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue;
                    foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                    {
                        if (sprite.name.EndsWith("_Down", StringComparison.OrdinalIgnoreCase)
                            || sprite.name.EndsWith("_Up", StringComparison.OrdinalIgnoreCase)
                            || sprite.name.IndexOf("_Line", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (folder == original && !sprite.name.StartsWith("FA_", StringComparison.Ordinal)) continue;
                        yield return sprite;
                    }
                }
            }
        }

        private static EquipmentVisualPart[] CreateDiscoveredParts(int type, List<PartSource> sources, PartSource primary, Sprite sprite)
        {
            Sprite lower = null;
            if (type == 13)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                string pairedPath = Path.ChangeExtension(path, null) + "_Down" + Path.GetExtension(path);
                lower = AssetDatabase.LoadAssetAtPath<Sprite>(pairedPath);
                if (lower == null)
                {
                    Debug.LogWarning("[Equipment] Crossbow requires a matching _Down sprite: " + path);
                    return null;
                }
            }
            var parts = new List<EquipmentVisualPart>();
            foreach (var source in sources)
            {
                Sprite selected = source == primary ? sprite
                    : type == 13 && source.Path.EndsWith("/Crossbow_Down", StringComparison.Ordinal) ? lower
                    : source.Sprites.FirstOrDefault(value => value != null);
                if (selected != null) parts.Add(new EquipmentVisualPart { rendererPath = source.Path, sprite = selected });
            }
            return parts.ToArray();
        }

        private static string SpriteKey(Sprite sprite)
        {
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId))
                throw new InvalidOperationException("Equipment sprite must be a persistent asset: " + sprite.name);
            return guid + ":" + localId.ToString(CultureInfo.InvariantCulture);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static int GetCollectionItemCount()
        {
            var database = AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(DatabasePath);
            return database != null ? database.items.Count : 0;
        }

        private static List<PartSource> ReadParts(SerializedProperty renderers, Transform root)
        {
            var sources = new List<PartSource>();
            if (renderers == null || !renderers.isArray) return sources;
            for (int i = 0; i < renderers.arraySize; i++)
            {
                var entry = renderers.GetArrayElementAtIndex(i);
                var renderer = entry.FindPropertyRelative("renderer").objectReferenceValue as SpriteRenderer;
                if (renderer == null) continue;
                var spriteArray = entry.FindPropertyRelative("sprites");
                var sprites = new Sprite[spriteArray.arraySize];
                for (int j = 0; j < sprites.Length; j++)
                    sprites[j] = spriteArray.GetArrayElementAtIndex(j).objectReferenceValue as Sprite;
                sources.Add(new PartSource { Path = GetRelativePath(root, renderer.transform), Sprites = sprites });
            }
            return sources;
        }

        private static PartSource FindPrimarySource(int type, List<PartSource> sources)
        {
            string expected = type == 7 ? "/Bow/Bow" : type == 13 ? "/Crossbow/Crossbow"
                : type == 21 ? "/Mount/Mount" : type == 14 ? "/HandLeft/Sub_Item"
                : type == 4 ? "/Body/Chest" : type == 2 ? "/Body/Head/Helmet"
                : type == 8 ? "/HandLeft/Shield" : null;
            if (expected == null) return sources.FirstOrDefault();
            // Paths relative to Rider may start directly at Body, HandLeft or Mount.
            expected = expected.TrimStart('/');
            return sources.FirstOrDefault(source => string.Equals(source.Path, expected, StringComparison.Ordinal)
                || source.Path.EndsWith("/" + expected, StringComparison.Ordinal));
        }

        private static EquipmentVisualPart[] CreateVisualParts(int type, List<PartSource> sources, PartSource primary, int index)
        {
            var selected = new List<EquipmentVisualPart>();
            foreach (var source in sources)
            {
                if (source.Sprites.Length == 0) continue;
                // Keep the bow/crossbow limbs, alternate facing, and mount facing in sync with their main part.
                int spriteIndex = type == 7 || type == 13 || type == 21
                    ? Mathf.Min(index, source.Sprites.Length - 1)
                    : index;
                if (spriteIndex >= source.Sprites.Length || source.Sprites[spriteIndex] == null) continue;
                selected.Add(new EquipmentVisualPart { rendererPath = source.Path, sprite = source.Sprites[spriteIndex] });
            }
            if (selected.All(part => part.rendererPath != primary.Path))
                selected.Insert(0, new EquipmentVisualPart { rendererPath = primary.Path, sprite = primary.Sprites[index] });
            return selected.ToArray();
        }

        private static string GetRelativePath(Transform root, Transform part)
        {
            var names = new Stack<string>();
            while (part != null && part != root)
            {
                names.Push(part.name);
                part = part.parent;
            }
            string path = string.Join("/", names.ToArray());
            // A few serialized character-part references point back to the source
            // prefab hierarchy instead of its loaded instance. Normalize both forms
            // to the Rider root expected by HeroEquipmentView.
            const string riderPrefix = "Rider/";
            int riderIndex = path.IndexOf(riderPrefix, StringComparison.Ordinal);
            return riderIndex >= 0 ? path.Substring(riderIndex + riderPrefix.Length) : path;
        }

        private static bool TryGetSlot(int type, out EquipmentSlot slot)
        {
            switch (type)
            {
                case 2: slot = EquipmentSlot.Headgear; return true;
                case 4: slot = EquipmentSlot.Outfit; return true;
                case 8:
                case 14: slot = EquipmentSlot.Shield; return true;
                case 21: slot = EquipmentSlot.Mount; return true;
                case 5: case 6: case 7: case 9: case 10: case 11: case 12:
                case 13: case 18: case 19: case 20: slot = EquipmentSlot.Weapon; return true;
                default: slot = default; return false;
            }
        }

        private static string GetCategoryKey(int type)
        {
            switch (type)
            {
                case 2: return "helmet";
                case 4: return "armor";
                case 5: return "sword";
                case 6: return "axe";
                case 7: return "bow";
                case 8: return "shield";
                case 9: return "wand";
                case 10: return "staff";
                case 11: return "spear";
                case 12: return "blunt";
                case 13: return "crossbow";
                case 14: return "offhand";
                case 18: return "gun";
                case 19: return "fishing";
                case 20: return "pickaxe";
                case 21: return "mount";
                default: return type.ToString(CultureInfo.InvariantCulture);
            }
        }

        private static Rarity GetRarity(int index, int count)
        {
            float position = (index + 0.5f) / Mathf.Max(1, count);
            if (position >= 0.97f) return Rarity.Mythic;
            if (position >= 0.88f) return Rarity.Legendary;
            if (position >= 0.70f) return Rarity.Epic;
            if (position >= 0.42f) return Rarity.Rare;
            return Rarity.Common;
        }

        private static Color GetRarityColor(Rarity rarity) => rarity switch
        {
            Rarity.Common => new Color(0.85f, 0.85f, 0.85f),
            Rarity.Rare => new Color(0.35f, 0.72f, 1f),
            Rarity.Epic => new Color(0.72f, 0.4f, 1f),
            Rarity.Legendary => new Color(1f, 0.68f, 0.2f),
            _ => new Color(1f, 0.24f, 0.38f)
        };

        private static string MakeDisplayName(string spriteName, string category, int index)
        {
            string name = Regex.Replace(spriteName, "^FA_(WP_Main_|WP_|HM_)?", "");
            name = Regex.Replace(name, "^Chest_", "");
            name = Regex.Replace(name, "_(\\d{3})(?=_|$)", " $1");
            name = name.Replace('_', ' ').Trim();
            name = Regex.Replace(name, "\\s+", " ");
            return string.IsNullOrEmpty(name) ? $"{category} {index + 1}" : name;
        }
    }
}

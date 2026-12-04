using System;
using System.Linq;
using BerserkIdle.Combat;
using BerserkIdle.Equipment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BerserkIdle.Editor
{
    public static class CompanionBuilder
    {
        public static void EnsurePrefabs()
        {
            const string folder = "Assets/Resources/Party";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Resources", "Party");
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Hero_Player.prefab");
            var database = AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath);
            for (int i = 0; i < Companions.Count; i++)
            {
                var role = (CompanionRole)i;
                string path = folder + "/" + role + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<CompanionController>(path) != null) continue;
                var root = new GameObject(role.ToString());
                try
                {
                    var visual = UnityEngine.Object.Instantiate(hero.transform.Find("VisualRoot").gameObject, root.transform);
                    visual.name = "VisualRoot";
                    visual.transform.localScale = Vector3.one * 0.5f;
                    root.AddComponent<SortingGroup>().sortingOrder = -2 - i;
                    root.AddComponent<HeroEquipmentView>();
                    var companion = root.AddComponent<CompanionController>();
                    var data = new SerializedObject(companion);
                    string weapon = role == CompanionRole.Ranger ? "bow" : role == CompanionRole.Mage ? "staff" : "wand";
                    data.FindProperty("_weapon").objectReferenceValue = database.GetItemById("collection_" + weapon + "_001");
                    data.FindProperty("_headgear").objectReferenceValue = database.GetItemById("collection_helmet_" + (i + 5).ToString("000"));
                    data.FindProperty("_outfit").objectReferenceValue = database.GetItemById("collection_armor_" + (i + 3).ToString("000"));
                    data.FindProperty("_animator").objectReferenceValue = root.GetComponentInChildren<Animator>();
                    data.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
        }
    }
}

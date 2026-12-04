using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BerserkIdle.Editor
{
    [InitializeOnLoad]
    public class EquipmentCollectionAutoBuilder : AssetPostprocessor
    {
        private static bool _queued;

        static EquipmentCollectionAutoBuilder() => QueueRebuild();

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(EquipmentCollectionBuilder.WeaponSourceFolder + "/", StringComparison.Ordinal)) return;
            var texture = assetImporter as TextureImporter;
            if (texture == null) return;
            texture.textureType = TextureImporterType.Sprite;
            texture.spriteImportMode = SpriteImportMode.Single;
            texture.spritePixelsPerUnit = 100;
            texture.mipmapEnabled = false;
            texture.alphaIsTransparency = true;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (EquipmentCollectionBuilder.IsBuilding) return;
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsSourcePath)) QueueRebuild();
        }

        public static bool IsSourcePath(string path) => path == EquipmentCollectionBuilder.SourceCharacterPath
            || path.StartsWith(EquipmentCollectionBuilder.WeaponSourceFolder + "/", StringComparison.Ordinal)
            || (path.StartsWith("Assets/Layer Lab/", StringComparison.Ordinal) && path.Contains("/Parts/HandRight/"))
            || (path.StartsWith("Assets/_Project/Data/Equipment/", StringComparison.Ordinal) && path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase));

        private static void QueueRebuild()
        {
            if (_queued || Application.isBatchMode) return;
            _queued = true;
            EditorApplication.delayCall += RebuildWhenReady;
        }

        private static void RebuildWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += RebuildWhenReady;
                return;
            }
            _queued = false;
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(EquipmentCollectionBuilder.DatabasePath) == null) return;
            try
            {
                int added = EquipmentCollectionBuilder.EnsureCollection();
                if (added > 0) Debug.Log($"[Equipment] Auto-expanded the catalogue with {added} new definitions.");
            }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}

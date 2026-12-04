using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using BerserkIdle.Animation;

namespace BerserkIdle.Editor
{
    /// <summary>
    /// Editor Window that bakes modular 2D Character Maker prefabs into optimized single-texture Sprite Sheets.
    /// Outputs:
    /// 1. Sliced Sprite Sheet (.png) with Multiple sprite mode.
    /// 2. SpriteAnimationData ScriptableObject.
    /// 3. Ready-to-use single-GameObject Enemy_Mob Prefab (with SpriteRenderer, BoxCollider2D, SimpleSpriteAnimator).
    /// </summary>
    public class EnemyBakerWindow : EditorWindow
    {
        [Header("Source Character")]
        [SerializeField] private GameObject _characterPrefab;
        [SerializeField] private List<AnimationClip> _animationClips = new List<AnimationClip>();

        [Header("Bake Settings")]
        [SerializeField] private string _enemyName = "Skeleton";
        [SerializeField] private string _outputFolder = "Assets/_Project/BakedEnemies";
        [SerializeField] private int _frameResolution = 128;
        [SerializeField] private float _bakeFrameRate = 12f;
        [SerializeField] private float _cameraOrthographicSize = 0.8f;
        [SerializeField] private Vector2 _cameraOffset = new Vector2(0f, 0.45f);
        [SerializeField] private Vector2 _spritePivot = new Vector2(0.5f, 0.15f);
        [SerializeField] private bool _generateMobPrefab = true;

        private Vector2 _scrollPos;

        [MenuItem("Berserk Idle/Character Sprite Sheet Baker")]
        public static void OpenWindow()
        {
            var window = GetWindow<EnemyBakerWindow>("Enemy Baker");
            window.minSize = new Vector2(380, 520);
            window.Show();
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.LabelField("2D Mob Sprite Sheet Baker", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Bake a prefab with multiple Transforms and Animators into a single sprite sheet with SimpleSpriteAnimator, optimized for 100+ enemies at 60 FPS.",
                MessageType.Info
            );

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("1. Source Setup", EditorStyles.boldLabel);
            _characterPrefab = (GameObject)EditorGUILayout.ObjectField("Character Prefab", _characterPrefab, typeof(GameObject), false);

            if (GUILayout.Button("Load Default 2D Minimal Character"))
            {
                _characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Layer Lab/2D Minimal-CharacterMaker/Common/Prefabs/Character.prefab");
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField($"Animation Clips ({_animationClips.Count})", EditorStyles.boldLabel);

            if (GUILayout.Button("Load Standard Mob Clips (Walk, Attack, Dead1, Idle)"))
            {
                LoadStandardClips();
            }

            for (int i = 0; i < _animationClips.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                _animationClips[i] = (AnimationClip)EditorGUILayout.ObjectField($"Clip {i + 1}", _animationClips[i], typeof(AnimationClip), false);
                if (GUILayout.Button("X", GUILayout.Width(24)))
                {
                    _animationClips.RemoveAt(i);
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("+ Add Clip Slot"))
            {
                _animationClips.Add(null);
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("2. Output & Dimensions", EditorStyles.boldLabel);
            _enemyName = EditorGUILayout.TextField("Enemy Name", _enemyName);
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
            _frameResolution = EditorGUILayout.IntPopup("Frame Size (px)", _frameResolution, new string[] { "64x64", "128x128", "256x256" }, new int[] { 64, 128, 256 });
            _bakeFrameRate = EditorGUILayout.Slider("Bake Frame Rate (FPS)", _bakeFrameRate, 6f, 30f);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("3. Camera Framing", EditorStyles.boldLabel);
            _cameraOrthographicSize = EditorGUILayout.Slider("Camera Size", _cameraOrthographicSize, 0.4f, 2.0f);
            _cameraOffset = EditorGUILayout.Vector2Field("Camera Center Offset", _cameraOffset);
            _spritePivot = EditorGUILayout.Vector2Field("Sprite Pivot (0..1)", _spritePivot);

            EditorGUILayout.Space(6);
            _generateMobPrefab = EditorGUILayout.Toggle("Auto Generate Mob Prefab", _generateMobPrefab);

            EditorGUILayout.Space(16);
            GUI.backgroundColor = new Color(0.3f, 0.85f, 0.3f);
            if (GUILayout.Button("Bake Sprite Sheet & Data", GUILayout.Height(36)))
            {
                Bake();
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.EndScrollView();
        }

        private void LoadStandardClips()
        {
            _animationClips.Clear();
            string[] standardClips = { "Walk", "Attack", "Dead1", "Idle" };
            foreach (var clipName in standardClips)
            {
                string path = $"Assets/Layer Lab/2D Minimal-CharacterMaker/Common/Animations/{clipName}.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip != null)
                {
                    _animationClips.Add(clip);
                }
            }
        }

        public void Bake()
        {
            if (_characterPrefab == null)
            {
                EditorUtility.DisplayDialog("Error", "Please select a character prefab.", "OK");
                return;
            }

            var validClips = _animationClips.Where(c => c != null).Distinct().ToList();
            if (validClips.Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "Please add at least one valid animation clip.", "OK");
                return;
            }

            if (!Directory.Exists(_outputFolder))
            {
                Directory.CreateDirectory(_outputFolder);
                AssetDatabase.Refresh();
            }

            try
            {
                EditorUtility.DisplayProgressBar("Baking Sprite Sheet", "Setting up the character and camera...", 0.1f);
                ExecuteBake(_characterPrefab, validClips, _enemyName, _outputFolder, _frameResolution, _bakeFrameRate, _cameraOrthographicSize, _cameraOffset, _spritePivot, _generateMobPrefab);
                EditorUtility.DisplayDialog("Success", $"Sprite sheet for {_enemyName} baked successfully to:\n{_outputFolder}", "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[EnemyBakerWindow] Bake error: {ex.Message}\n{ex.StackTrace}");
                EditorUtility.DisplayDialog("Error", $"Bake failed: {ex.Message}", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// Core Bake execution logic - callable from code / automation.
        /// </summary>
        public static string ExecuteBake(
            GameObject characterPrefab,
            List<AnimationClip> clips,
            string enemyName,
            string outputFolder,
            int frameResolution = 128,
            float fps = 12f,
            float orthoSize = 0.8f,
            Vector2 cameraOffset = default,
            Vector2 spritePivot = default,
            bool generatePrefab = true)
        {
            if (cameraOffset == default) cameraOffset = new Vector2(0f, 0.45f);
            if (spritePivot == default) spritePivot = new Vector2(0.5f, 0.15f);

            // 1. Setup offscreen location
            Vector3 spawnPos = new Vector3(2000f, 2000f, 0f);
            GameObject instance = Instantiate(characterPrefab, spawnPos, Quaternion.identity);
            instance.name = "_BakeInstance_Temp";

            // Find Animator target
            Animator anim = instance.GetComponentInChildren<Animator>();
            GameObject animTarget = anim != null ? anim.gameObject : instance;

            // 2. Setup Camera & RenderTexture
            GameObject camGo = new GameObject("_BakeCamera_Temp");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.transform.position = spawnPos + new Vector3(cameraOffset.x, cameraOffset.y, -10f);

            RenderTexture rt = RenderTexture.GetTemporary(frameResolution, frameResolution, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            var sampledFrames = new List<(string clipName, int frameIndex, Texture2D tex)>();

            try
            {
                // 3. Sample each clip
                for (int c = 0; c < clips.Count; c++)
                {
                    var clip = clips[c];
                    int frameCount = Mathf.Max(1, Mathf.RoundToInt(clip.length * fps));
                    float duration = clip.length;

                    for (int f = 0; f < frameCount; f++)
                    {
                        float sampleTime = frameCount > 1 ? (f / (float)(frameCount - 1)) * duration : 0f;
                        clip.SampleAnimation(animTarget, sampleTime);

                        RenderTexture.active = rt;
                        cam.Render();

                        Texture2D frameTex = new Texture2D(frameResolution, frameResolution, TextureFormat.RGBA32, false);
                        frameTex.ReadPixels(new Rect(0, 0, frameResolution, frameResolution), 0, 0);
                        frameTex.Apply();

                        sampledFrames.Add((clip.name, f, frameTex));
                    }
                }

                int totalFrames = sampledFrames.Count;
                int cols = Mathf.CeilToInt(Mathf.Sqrt(totalFrames));
                int rows = Mathf.CeilToInt((float)totalFrames / cols);

                int atlasWidth = cols * frameResolution;
                int atlasHeight = rows * frameResolution;

                Texture2D atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false);
                Color[] clearColors = new Color[atlasWidth * atlasHeight];
                for (int i = 0; i < clearColors.Length; i++) clearColors[i] = Color.clear;
                atlas.SetPixels(clearColors);

                var spriteMetaList = new List<SpriteMetaData>();

                for (int i = 0; i < totalFrames; i++)
                {
                    var item = sampledFrames[i];
                    int col = i % cols;
                    int row = rows - 1 - (i / cols); // Top to bottom

                    int px = col * frameResolution;
                    int py = row * frameResolution;

                    atlas.SetPixels(px, py, frameResolution, frameResolution, item.tex.GetPixels());

                    var meta = new SpriteMetaData
                    {
                        name = $"{enemyName}_{item.clipName}_{item.frameIndex}",
                        rect = new Rect(px, py, frameResolution, frameResolution),
                        alignment = (int)SpriteAlignment.Custom,
                        pivot = spritePivot
                    };
                    spriteMetaList.Add(meta);
                }

                atlas.Apply();

                // 4. Save PNG file
                string pngPath = $"{outputFolder}/{enemyName}_Sheet.png";
                File.WriteAllBytes(pngPath, atlas.EncodeToPNG());
                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);

                // 5. Configure TextureImporter
                TextureImporter importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.alphaIsTransparency = true;
#pragma warning disable 0618
                    importer.spritesheet = spriteMetaList.ToArray();
#pragma warning restore 0618
                    EditorUtility.SetDirty(importer);
                    importer.SaveAndReimport();
                }

                // 6. Generate SpriteAnimationData asset
                string animDataPath = $"{outputFolder}/{enemyName}_AnimData.asset";
                var animData = ScriptableObject.CreateInstance<SpriteAnimationData>();

                var loadedSprites = AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().ToDictionary(s => s.name);

                foreach (var clip in clips)
                {
                    var clipData = new SpriteAnimationClipData
                    {
                        clipName = clip.name,
                        frameRate = fps,
                        loop = !clip.name.ToLower().Contains("dead") && !clip.name.ToLower().Contains("die")
                    };

                    var frameSprites = new List<Sprite>();
                    int frameIndex = 0;
                    while (true)
                    {
                        string frameKey = $"{enemyName}_{clip.name}_{frameIndex}";
                        if (loadedSprites.TryGetValue(frameKey, out Sprite sp))
                        {
                            frameSprites.Add(sp);
                            frameIndex++;
                        }
                        else
                        {
                            break;
                        }
                    }

                    clipData.frames = frameSprites.ToArray();
                    animData.clips.Add(clipData);
                }

                AssetDatabase.CreateAsset(animData, animDataPath);
                EditorUtility.SetDirty(animData);
                AssetDatabase.SaveAssets();

                // 7. Generate Mob Prefab
                if (generatePrefab)
                {
                    string prefabPath = $"{outputFolder}/Enemy_{enemyName}.prefab";
                    GameObject mobGo = new GameObject($"Enemy_{enemyName}");

                    var sr = mobGo.AddComponent<SpriteRenderer>();
                    if (animData.clips.Count > 0 && animData.clips[0].frames.Length > 0)
                    {
                        sr.sprite = animData.clips[0].frames[0];
                    }

                    var col = mobGo.AddComponent<BoxCollider2D>();
                    col.isTrigger = true;
                    col.size = new Vector2(0.6f, 0.8f);
                    col.offset = new Vector2(0f, 0.4f);

                    var animator = mobGo.AddComponent<SimpleSpriteAnimator>();
                    animator.SpriteRenderer = sr;
                    animator.AnimationData = animData;
                    animator.UseCentralizedUpdate = true;

                    PrefabUtility.SaveAsPrefabAsset(mobGo, prefabPath);
                    DestroyImmediate(mobGo);
                }

                AssetDatabase.Refresh();
                return pngPath;
            }
            finally
            {
                // Clean up in-memory textures
                foreach (var item in sampledFrames)
                {
                    if (item.tex != null) DestroyImmediate(item.tex);
                }

                RenderTexture.active = null;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (camGo != null) DestroyImmediate(camGo);
                if (instance != null) DestroyImmediate(instance);
            }
        }
    }
}

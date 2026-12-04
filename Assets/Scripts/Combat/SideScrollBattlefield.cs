using System;
using System.Collections.Generic;
using UnityEngine;

namespace BerserkIdle.Combat
{
    /// <summary>A repeating side-view landscape. All scenery is reused as the army advances.</summary>
    public class SideScrollBattlefield : MonoBehaviour
    {
        [Serializable]
        private sealed class Layer
        {
            public SpriteRenderer[] Tiles;
            public float ScrollFactor;
            public float Width;
        }

        [SerializeField] private List<Layer> _layers = new List<Layer>();
        private Camera _camera;
        private StageManager _stage;

        public int LayerCount => _layers.Count;

        private void Awake()
        {
            EnsureEnvironment();
            _camera = Camera.main;
            DisableOverheadMap();
        }

        private void Start()
        {
            _stage = StageManager.Instance;
            if (_stage != null) _stage.OnStageChanged += ApplyRegion;
            ApplyRegion(_stage != null ? _stage.CurrentStage : 1);
        }

        public void ApplyRegion(int stage)
        {
            ExpeditionRegion region = ExpeditionRegions.Get(stage);
            foreach (var layer in _layers)
            {
                Sprite source = null;
                foreach (var tile in layer.Tiles)
                    if (tile != null && tile.sprite != null) { source = tile.sprite; break; }
                if (source == null) continue;
                string name = source.name;
                Sprite sprite = Resources.Load<Sprite>(region.SceneryFolder + name);
                if (sprite == null) throw new InvalidOperationException("Missing expedition scenery: " + region.SceneryFolder + name);
                Color tint = name == "Sky" ? region.Sky : name == "Mountains" ? region.Mountains
                    : name == "Forest" ? region.Forest : region.Ground;
                foreach (var tile in layer.Tiles)
                    if (tile != null)
                    {
                        tile.sprite = sprite;
                        tile.color = tint;
                    }
            }
        }

        private void OnDestroy()
        {
            if (_stage != null) _stage.OnStageChanged -= ApplyRegion;
        }

        public void EnsureEnvironment()
        {
            if (_layers.Count > 0)
            {
                foreach (var layer in _layers)
                    foreach (var tile in layer.Tiles)
                        if (tile != null)
                        {
                            float scale = layer.Width / tile.sprite.bounds.size.x;
                            tile.transform.localScale = new Vector3(scale, scale * LayerHeight(tile.sprite.name), 1f);
                        }
                return;
            }
            AddLayer("Sky", 0f, -300);
            AddLayer("Mountains", 0.15f, -290);
            AddLayer("Forest", 0.45f, -280);
            AddLayer("Ground", 1f, -100);
        }

        private void AddLayer(string name, float scrollFactor, int sortingOrder)
        {
            Sprite sprite = Resources.Load<Sprite>("SideScroll/" + name);
            if (sprite == null)
                throw new InvalidOperationException("Missing side-view scenery: " + name);

            var layer = new Layer { Tiles = new SpriteRenderer[3], ScrollFactor = scrollFactor, Width = 24f };
            for (int i = 0; i < layer.Tiles.Length; i++)
            {
                var tile = new GameObject(name + " " + i);
                tile.transform.SetParent(transform, false);
                tile.transform.position = new Vector3((i - 1) * layer.Width, BattleLane.GroundY, 0f);
                float scale = layer.Width / sprite.bounds.size.x;
                tile.transform.localScale = new Vector3(scale, scale * LayerHeight(name), 1f);
                var renderer = tile.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = sortingOrder;
                layer.Tiles[i] = renderer;
            }
            _layers.Add(layer);
        }

        private static float LayerHeight(string name) => name == "Forest" ? 0.58f : name == "Mountains" ? 0.7f : 1f;

        public void DisableOverheadMap()
        {
            foreach (var map in FindObjectsOfType<MapChunkLooper>())
                if (map.gameObject.scene == gameObject.scene) map.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera != null) UpdateLayers(_camera.transform.position.x);
        }

        public void UpdateLayers(float cameraX)
        {
            foreach (var layer in _layers)
            {
                float offset = cameraX * (1f - layer.ScrollFactor);
                float segment = Mathf.Floor((cameraX - offset) / layer.Width);
                for (int i = 0; i < layer.Tiles.Length; i++)
                    if (layer.Tiles[i] != null)
                        layer.Tiles[i].transform.position = new Vector3(offset + (segment + i - 1) * layer.Width, BattleLane.GroundY, 0f);
            }
        }
    }
}

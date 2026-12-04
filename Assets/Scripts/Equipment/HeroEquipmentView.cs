using System.Collections.Generic;
using UnityEngine;

namespace BerserkIdle.Equipment
{
    /// <summary>Applies equipment to the character's actual animated parts, including multipart weapons and mounts.</summary>
    public class HeroEquipmentView : MonoBehaviour
    {
        [Header("Renderers")]
        [SerializeField] private SpriteRenderer _weaponRenderer;
        [SerializeField] private TrailRenderer _slashTrail;
        [SerializeField] private SpriteRenderer _helmetRenderer;
        [SerializeField] private SpriteRenderer _chestRenderer;
        [SerializeField] private SpriteRenderer _shieldRenderer;
        [SerializeField] private SpriteRenderer _mountRenderer;

        public SpriteRenderer WeaponRenderer => _weaponRenderer;
        public TrailRenderer SlashTrail => _slashTrail;
        public SpriteRenderer HelmetRenderer => _helmetRenderer;
        public SpriteRenderer ChestRenderer => _chestRenderer;
        public SpriteRenderer ShieldRenderer => _shieldRenderer;
        public SpriteRenderer MountRenderer => _mountRenderer;

        private Transform _rider;
        private readonly Dictionary<EquipmentSlot, EquipmentDataSO> _equipped = new Dictionary<EquipmentSlot, EquipmentDataSO>();
        private static readonly string[] WeaponRoots =
        {
            "Sword", "Axe", "Bow", "Crossbow", "Gun", "Tool_Pick", "Tool_Fishing", "Blunt", "Spear", "Staff", "Wand"
        };

        private void Awake()
        {
            AutoResolveReferences();
            HideSlot(EquipmentSlot.Weapon);
            HideSlot(EquipmentSlot.Headgear);
            HideSlot(EquipmentSlot.Outfit);
            HideSlot(EquipmentSlot.Shield);
            HideSlot(EquipmentSlot.Mount);
        }

        private void LateUpdate()
        {
            if (!_equipped.ContainsKey(EquipmentSlot.Weapon)) HideSlot(EquipmentSlot.Weapon);
            if (!_equipped.ContainsKey(EquipmentSlot.Headgear)) HideSlot(EquipmentSlot.Headgear);
            if (!_equipped.ContainsKey(EquipmentSlot.Outfit)) HideSlot(EquipmentSlot.Outfit);
            if (!_equipped.ContainsKey(EquipmentSlot.Shield)) HideSlot(EquipmentSlot.Shield);
            if (!_equipped.ContainsKey(EquipmentSlot.Mount)) HideSlot(EquipmentSlot.Mount);
            foreach (var pair in _equipped) ApplyVisual(pair.Value);
        }

        public void AutoResolveReferences()
        {
            if (_rider == null) _rider = transform.Find("VisualRoot/Character/Rider") ?? transform;
            if (_weaponRenderer == null) _weaponRenderer = RendererAt("HandRight/Sword");
            if (_helmetRenderer == null) _helmetRenderer = RendererAt("Body/Head/Helmet");
            if (_chestRenderer == null) _chestRenderer = RendererAt("Body/Chest");
            if (_shieldRenderer == null) _shieldRenderer = RendererAt("HandLeft/Shield");
            if (_mountRenderer == null) _mountRenderer = RendererAt("Mount/Mount");
            if (_slashTrail == null)
            {
                var trail = _rider.Find("HandRight/SlashTrail");
                if (trail != null) _slashTrail = trail.GetComponentInChildren<TrailRenderer>(true);
            }
        }

        public void Equip(EquipmentDataSO item)
        {
            if (item == null) return;
            AutoResolveReferences();
            HideSlot(item.slot);
            _equipped[item.slot] = item;
            ApplyVisual(item);
        }

        private void ApplyVisual(EquipmentDataSO item)
        {
            if (item == null) return;
            string rootPath = string.IsNullOrEmpty(item.VisualRootPath) ? DefaultRoot(item.slot) : item.VisualRootPath;
            SetVisible(rootPath, true);
            if (item.slot == EquipmentSlot.Weapon)
            {
                bool bow = rootPath == "HandRight/Bow";
                bool crossbow = rootPath == "HandRight/Crossbow";
                SetVisible("HandRight/Bow/Arrow", bow);
                SetVisible("HandRight/Crossbow/Bolt", crossbow);
            }
            SpriteRenderer primary = null;
            if (item.VisualParts.Length > 0)
            {
                foreach (var part in item.VisualParts)
                {
                    var renderer = RendererAt(part.rendererPath);
                    if (renderer == null) continue;
                    SetVisible(part.rendererPath, part.sprite != null);
                    renderer.sprite = part.sprite;
                    renderer.enabled = part.sprite != null;
                    renderer.forceRenderingOff = false;
                    if (part.sprite != null && (primary == null || renderer.name == "Bow" || renderer.name == "Crossbow" || renderer.name == "Mount"))
                        primary = renderer;
                }
            }
            else
            {
                primary = RendererAt(rootPath);
                if (primary != null)
                {
                    primary.sprite = item.DisplaySprite;
                    primary.enabled = item.DisplaySprite != null;
                    primary.forceRenderingOff = false;
                }
            }

            switch (item.slot)
            {
                case EquipmentSlot.Weapon:
                    _weaponRenderer = primary;
                    if (_slashTrail != null)
                    {
                        _slashTrail.startColor = item.trailColor;
                        _slashTrail.endColor = new Color(item.trailColor.r, item.trailColor.g, item.trailColor.b, 0f);
                    }
                    break;
                case EquipmentSlot.Headgear: _helmetRenderer = primary; break;
                case EquipmentSlot.Outfit: _chestRenderer = primary; break;
                case EquipmentSlot.Shield: _shieldRenderer = primary; break;
                case EquipmentSlot.Mount: _mountRenderer = primary; break;
            }
        }

        public void Unequip(EquipmentSlot slot)
        {
            AutoResolveReferences();
            HideSlot(slot);
            _equipped.Remove(slot);
        }

        private void HideSlot(EquipmentSlot slot)
        {
            if (_rider == null) return;
            if (_equipped.TryGetValue(slot, out var previous) && !string.IsNullOrEmpty(previous.VisualRootPath))
                SetVisible(previous.VisualRootPath, false);
            if (slot == EquipmentSlot.Weapon)
            {
                foreach (string name in WeaponRoots) SetVisible("HandRight/" + name, false);
                SetVisible("HandRight/Bow/Arrow", false);
                SetVisible("HandRight/Crossbow/Bolt", false);
            }
            else if (slot == EquipmentSlot.Shield)
            {
                SetVisible("HandLeft/Shield", false);
                SetVisible("HandLeft/Sub_Item", false);
            }
            else SetVisible(DefaultRoot(slot), false);
        }

        private SpriteRenderer RendererAt(string path)
        {
            var part = _rider != null && !string.IsNullOrEmpty(path) ? _rider.Find(path) : null;
            return part != null ? part.GetComponent<SpriteRenderer>() : null;
        }

        private void SetVisible(string path, bool visible)
        {
            var part = _rider != null && !string.IsNullOrEmpty(path) ? _rider.Find(path) : null;
            if (part == null) return;
            part.gameObject.SetActive(visible);
            if (visible)
                for (Transform parent = part.parent; parent != null && parent != _rider; parent = parent.parent)
                    parent.gameObject.SetActive(true);
        }

        private static string DefaultRoot(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return "HandRight/Sword";
                case EquipmentSlot.Headgear: return "Body/Head/Helmet";
                case EquipmentSlot.Outfit: return "Body/Chest";
                case EquipmentSlot.Shield: return "HandLeft/Shield";
                case EquipmentSlot.Mount: return "Mount";
                default: return null;
            }
        }
    }
}

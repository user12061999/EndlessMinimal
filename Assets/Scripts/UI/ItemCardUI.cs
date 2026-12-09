using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Equipment;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.UI
{
    public class ItemCardUI : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Image _rarityBorder;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private TextMeshProUGUI _statText;
        [SerializeField] private TextMeshProUGUI _countText;
        [SerializeField] private GameObject _equippedBadge;
        [SerializeField] private Button _equipBtn;
        [SerializeField] private TextMeshProUGUI _btnText;

        private EquipmentDataSO _data;
        private Action<EquipmentDataSO> _onEquipCallback;
        private bool _isGachaResult;
        private Action<EquipmentDataSO> _onInspectCallback;
        private Button _detailsBtn;
        private float _lastMainCardWidth = -1f;
        private Vector2 _lastRewardCardSize = new Vector2(-1f, -1f);
        private bool _presentationApplied;

        private static string SlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return "WEAPON";
                case EquipmentSlot.Headgear: return "HEADGEAR";
                case EquipmentSlot.Outfit: return "ARMOR";
                case EquipmentSlot.Shield: return "SHIELD";
                case EquipmentSlot.Mount: return "MOUNT";
                default: return slot.ToString().ToUpperInvariant();
            }
        }

        private void Awake()
        {
            if (_equipBtn != null)
            {
                _equipBtn.onClick.AddListener(() =>
                {
                    if (_data == null) return;
                    if (_onEquipCallback != null)
                    {
                        _onEquipCallback.Invoke(_data);
                        return;
                    }
                    if (_isGachaResult && StatManager.Instance != null)
                    {
                        StatManager.Instance.EquipItem(_data);
                        BerserkIdle.Save.SaveSystem.Instance.SaveGame();
                        if (_btnText != null) _btnText.text = "EQUIPPED";
                        _equipBtn.interactable = false;
                    }
                });
            }
        }

        private void LateUpdate()
        {
            if (_isGachaResult) ConfigureGachaResultLayout();
            else ConfigureInventoryCardLayout();
        }

        public void Setup(EquipmentDataSO data, int count, bool isEquipped, Action<EquipmentDataSO> onEquip,
            Action<EquipmentDataSO> onInspect = null)
        {
            _data = data;
            _onEquipCallback = onEquip;
            _isGachaResult = onEquip == null;
            _onInspectCallback = onInspect;
            EnsureDetailsButton();

            if (data == null) return;

            if (_icon != null)
            {
                _icon.sprite = data.DisplaySprite;
                _icon.enabled = data.DisplaySprite != null;
            }

            if (_rarityBorder != null)
            {
                _rarityBorder.color = Color.Lerp(new Color(0.08f, 0.08f, 0.1f),
                    EquipmentDataSO.GetRarityColor(data.rarity), 0.15f);
            }

            if (_nameText != null)
            {
                _nameText.text = data.itemName;
                _nameText.color = EquipmentDataSO.GetRarityColor(data.rarity);
            }

            if (_statText != null)
            {
                var effects = new System.Collections.Generic.List<string>();
                var stats = StatManager.Instance;
                if (data.equipAtkBonus > 0) effects.Add($"ATK +{BigNumberFormatter.Format(stats.GetEquippedItemAttack(data))}");
                if (data.equipHpBonus > 0) effects.Add($"HP +{BigNumberFormatter.Format(stats.GetEquippedItemHealth(data))}");
                if (data.equipCritRateBonus > 0) effects.Add($"Crit rate +{data.equipCritRateBonus:P0}");
                if (data.rageGainBonus > 0) effects.Add($"Rage gain +{data.rageGainBonus:P0}");
                if (data.aoeRadiusBonus > 0) effects.Add($"Area radius +{data.aoeRadiusBonus:P0}");
                if (data.bossDamageBonus > 0) effects.Add($"Boss damage +{data.bossDamageBonus:P0}");
                if (data.damageReduction > 0) effects.Add($"Damage reduction +{data.damageReduction:P0}");
                if (data.lifeSteal > 0) effects.Add($"Life steal +{data.lifeSteal:P0}");

                string activeBonuses = string.Join(" · ", effects);
                int ownedCount = Mathf.Max(1, count);
                if (_isGachaResult && StatManager.Instance != null
                    && StatManager.Instance.OwnedItems.TryGetValue(data.itemId, out int totalOwned))
                    ownedCount = Mathf.Max(1, totalOwned);
                string ownershipBonuses = $"OWNED x{ownedCount}: ATK +{BigNumberFormatter.Format(data.ownAtkBonus * ownedCount)}% · HP +{BigNumberFormatter.Format(data.ownHpBonus * ownedCount)}%";
                if (_onEquipCallback == null)
                {
                    // Show both the amount received and the total passive collection bonus.
                    string rewardSummary = $"RECEIVED x{Mathf.Max(1, count)} · {ownershipBonuses}";
                    _statText.text = activeBonuses.Length == 0 ? rewardSummary : activeBonuses + "\n" + rewardSummary;
                }
                else
                {
                    _statText.text = $"WHEN EQUIPPED: {activeBonuses}\n{ownershipBonuses}";
                }
            }

            if (_nameText != null)
            {
                int level = StatManager.Instance.GetItemEnhancementLevel(data.itemId);
                _nameText.text = $"{SlotName(data.slot)} · {data.DisplayName}" + (level > 0 ? $" +{level}" : "");
                _nameText.alignment = TextAlignmentOptions.MidlineLeft;
                _nameText.enableAutoSizing = true;
                _nameText.fontSizeMin = _isGachaResult ? 14 : 18;
                _nameText.fontSizeMax = 24;
                _nameText.raycastTarget = false;
            }

            if (_statText != null)
            {
                _statText.alignment = TextAlignmentOptions.TopLeft;
                _statText.enableAutoSizing = true;
                _statText.fontSizeMin = 14;
                _statText.fontSizeMax = _onEquipCallback == null ? 17 : 19;
                _statText.raycastTarget = false;
                _statText.margin = new Vector4(4f, 3f, 4f, 3f);
            }

            if (_icon != null)
            {
                _icon.preserveAspect = true;
                _icon.raycastTarget = false;
            }

            if (_isGachaResult) ConfigureGachaResultLayout();
            else ConfigureInventoryCardLayout();
            ConfigureButtonTextLayout();

            if (_countText != null)
            {
                _countText.text = count > 1 ? $"x{count}" : "";
            }

            if (_equippedBadge != null)
            {
                _equippedBadge.SetActive(isEquipped);
            }

            if (_equipBtn != null) _equipBtn.interactable = _onEquipCallback != null || _isGachaResult;

            if (_btnText != null)
            {
                _btnText.text = _isGachaResult ? "EQUIP NOW" : isEquipped ? "Unequip" : "Equip";
            }
            if (!_presentationApplied && CombatPresentation.Current != null)
            {
                _presentationApplied = true;
                CasualUI.Apply(transform);
                if (_rarityBorder != null) CasualUI.SurfaceImage(_rarityBorder, true);
            }
            if (CombatPresentation.Current != null && _rarityBorder != null)
                _rarityBorder.color = Color.Lerp(Color.white, EquipmentDataSO.GetRarityColor(data.rarity), 0.24f);
        }

        private void ConfigureGachaResultLayout()
        {
            var card = transform as RectTransform;
            if (card == null || card.rect.width < 1f || card.rect.height < 1f) return;
            Vector2 size = card.rect.size;
            if ((size - _lastRewardCardSize).sqrMagnitude < 1f) return;
            _lastRewardCardSize = size;

            SetCardChildArea(_nameText != null ? _nameText.rectTransform : null,
                new Vector2(0.24f, 0.75f), new Vector2(0.96f, 0.97f));
            SetCardChildArea(_statText != null ? _statText.rectTransform : null,
                new Vector2(0.24f, 0.295f), new Vector2(0.96f, 0.725f));
            SetCardChildArea(_icon != null ? _icon.rectTransform : null,
                new Vector2(0.035f, 0.45f), new Vector2(0.225f, 0.75f));
            SetCardChildArea(_equipBtn != null ? _equipBtn.transform as RectTransform : null,
                new Vector2(0.22f, 0.035f), new Vector2(0.78f, 0.205f));
        }

        private void ConfigureInventoryCardLayout()
        {
            RectTransform card = transform as RectTransform;
            if (card == null) return;
            float width = card.rect.width;
            if (width < 1f || Mathf.Abs(width - _lastMainCardWidth) < 1f) return;
            _lastMainCardWidth = width;

            SetCardChildLayout(_nameText != null ? _nameText.rectTransform : null,
                new Vector2(0.46f, 0.88f), new Vector2(Mathf.Min(570f, width * 0.52f), 40f));
            SetCardChildLayout(_statText != null ? _statText.rectTransform : null,
                new Vector2(0.46f, 0.48f), new Vector2(Mathf.Min(570f, width * 0.52f), 132f));
            SetCardChildLayout(_icon != null ? _icon.rectTransform : null,
                new Vector2(0.09f, 0.53f), new Vector2(Mathf.Min(112f, width * 0.19f), Mathf.Min(112f, width * 0.19f)));
            SetCardChildLayout(_equipBtn != null ? _equipBtn.transform as RectTransform : null,
                new Vector2(0.86f, _detailsBtn != null && _detailsBtn.gameObject.activeSelf ? 0.65f : 0.5f),
                new Vector2(Mathf.Min(190f, width * 0.22f), 54f));
            if (_detailsBtn != null && _detailsBtn.gameObject.activeSelf)
                SetCardChildLayout(_detailsBtn.transform as RectTransform,
                    new Vector2(0.86f, 0.34f), new Vector2(Mathf.Min(190f, width * 0.22f), 54f));
        }

        private void EnsureDetailsButton()
        {
            if (_onInspectCallback != null && _detailsBtn == null && _equipBtn != null && _btnText != null)
            {
                var control = new GameObject("ItemDetails", typeof(RectTransform), typeof(Image), typeof(Button));
                control.layer = gameObject.layer;
                control.transform.SetParent(transform, false);
                var image = control.GetComponent<Image>();
                var source = _equipBtn.GetComponent<Image>();
                image.sprite = source.sprite;
                image.type = source.type;
                image.color = new Color(0.3f, 0.4f, 0.55f);
                _detailsBtn = control.GetComponent<Button>();
                _detailsBtn.targetGraphic = image;
                _detailsBtn.navigation = new Navigation { mode = Navigation.Mode.None };
                _detailsBtn.onClick.AddListener(() => { if (_data != null) _onInspectCallback?.Invoke(_data); });
                var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObject.layer = gameObject.layer;
                labelObject.transform.SetParent(control.transform, false);
                var label = labelObject.GetComponent<TextMeshProUGUI>();
                label.font = _btnText.font;
                label.text = "DETAILS";
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12;
                label.fontSizeMax = 20;
                label.color = Color.white;
                label.raycastTarget = false;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(6, 4);
                label.rectTransform.offsetMax = new Vector2(-6, -4);
                _lastMainCardWidth = -1f;
            }
            if (_detailsBtn != null) _detailsBtn.gameObject.SetActive(_onInspectCallback != null && !_isGachaResult);
        }

        private static void SetCardChildLayout(RectTransform rect, Vector2 anchor, Vector2 size)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        private static void SetCardChildArea(RectTransform rect, Vector2 min, Vector2 max)
        {
            if (rect == null) return;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void ConfigureButtonTextLayout()
        {
            if (_btnText == null) return;
            RectTransform rect = _btnText.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(-12f, -8f);
            _btnText.alignment = TextAlignmentOptions.Center;
            _btnText.enableAutoSizing = true;
            _btnText.fontSizeMin = 12f;
            _btnText.fontSizeMax = 20f;
            _btnText.raycastTarget = false;
        }
    }
}

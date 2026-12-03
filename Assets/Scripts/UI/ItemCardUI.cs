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
        private float _lastMainCardWidth = -1f;
        private Vector2 _lastRewardCardSize = new Vector2(-1f, -1f);

        private static string SlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return "VŨ KHÍ";
                case EquipmentSlot.Headgear: return "MŨ";
                case EquipmentSlot.Outfit: return "GIÁP";
                case EquipmentSlot.Shield: return "KHIÊN";
                case EquipmentSlot.Mount: return "THÚ CƯỠI";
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
                        if (_btnText != null) _btnText.text = "ĐANG DÙNG";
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

        public void Setup(EquipmentDataSO data, int count, bool isEquipped, Action<EquipmentDataSO> onEquip)
        {
            _data = data;
            _onEquipCallback = onEquip;
            _isGachaResult = onEquip == null;

            if (data == null) return;

            if (_icon != null)
            {
                _icon.sprite = data.itemSprite;
                _icon.enabled = data.itemSprite != null;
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
                if (data.equipAtkBonus > 0) effects.Add($"ATK +{BigNumberFormatter.Format(data.equipAtkBonus)}");
                if (data.equipHpBonus > 0) effects.Add($"HP +{BigNumberFormatter.Format(data.equipHpBonus)}");
                if (data.equipCritRateBonus > 0) effects.Add($"Chí mạng +{data.equipCritRateBonus:P0}");
                if (data.rageGainBonus > 0) effects.Add($"Tốc nộ +{data.rageGainBonus:P0}");
                if (data.aoeRadiusBonus > 0) effects.Add($"Phạm vi +{data.aoeRadiusBonus:P0}");
                if (data.bossDamageBonus > 0) effects.Add($"Sát thương boss +{data.bossDamageBonus:P0}");
                if (data.damageReduction > 0) effects.Add($"Giảm sát thương +{data.damageReduction:P0}");
                if (data.lifeSteal > 0) effects.Add($"Hút máu +{data.lifeSteal:P0}");

                string activeBonuses = string.Join(" · ", effects);
                int ownedCount = Mathf.Max(1, count);
                if (_isGachaResult && StatManager.Instance != null
                    && StatManager.Instance.OwnedItems.TryGetValue(data.itemId, out int totalOwned))
                    ownedCount = Mathf.Max(1, totalOwned);
                string ownershipBonuses = $"SỞ HỮU x{ownedCount}: ATK +{BigNumberFormatter.Format(data.ownAtkBonus * ownedCount)}% · HP +{BigNumberFormatter.Format(data.ownHpBonus * ownedCount)}%";
                if (_onEquipCallback == null)
                {
                    // Gacha results are informational; they are equipped from the Inventory tab.
                    string rewardSummary = $"NHẬN x{Mathf.Max(1, count)} · {ownershipBonuses}";
                    _statText.text = activeBonuses.Length == 0 ? rewardSummary : activeBonuses + "\n" + rewardSummary;
                }
                else
                {
                    _statText.text = $"KHI TRANG BỊ: {activeBonuses}\n{ownershipBonuses}";
                }
            }

            if (_nameText != null)
            {
                _nameText.text = $"{SlotName(data.slot)} · {data.itemName}";
                _nameText.alignment = TextAlignmentOptions.MidlineLeft;
                _nameText.enableAutoSizing = true;
                _nameText.fontSizeMin = 18;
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
                _btnText.text = _isGachaResult ? "DÙNG MÓN" : isEquipped ? "Gỡ" : "Trang bị";
            }
        }

        private void ConfigureGachaResultLayout()
        {
            var card = transform as RectTransform;
            if (card == null || card.rect.width < 1f || card.rect.height < 1f) return;
            Vector2 size = card.rect.size;
            if ((size - _lastRewardCardSize).sqrMagnitude < 1f) return;
            _lastRewardCardSize = size;

            SetCardChildLayout(_nameText != null ? _nameText.rectTransform : null,
                new Vector2(0.6f, 0.86f), new Vector2(size.x * 0.72f, size.y * 0.22f));
            SetCardChildLayout(_statText != null ? _statText.rectTransform : null,
                new Vector2(0.6f, 0.51f), new Vector2(size.x * 0.72f, size.y * 0.43f));
            float iconSize = Mathf.Min(76f, size.x * 0.19f);
            SetCardChildLayout(_icon != null ? _icon.rectTransform : null,
                new Vector2(0.13f, 0.6f), new Vector2(iconSize, iconSize));
            SetCardChildLayout(_equipBtn != null ? _equipBtn.transform as RectTransform : null,
                new Vector2(0.5f, 0.12f), new Vector2(Mathf.Min(190f, size.x * 0.56f), 40f));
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
                new Vector2(0.86f, 0.5f), new Vector2(Mathf.Min(190f, width * 0.22f), 54f));
        }

        private static void SetCardChildLayout(RectTransform rect, Vector2 anchor, Vector2 size)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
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

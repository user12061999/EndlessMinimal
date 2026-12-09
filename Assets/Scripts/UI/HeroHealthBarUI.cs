using UnityEngine;
using TMPro;
using BerserkIdle.Combat;
using BerserkIdle.Core;

namespace BerserkIdle.UI
{
    /// <summary>World-space vitals, created automatically so existing hero prefabs need no wiring.</summary>
    public class HeroHealthBarUI : MonoBehaviour
    {
        private HeroController _hero;
        private Transform _root;
        private Transform _fill;
        private TextMeshPro _label;
        private Sprite _sprite;
        private BerserkIdle.Equipment.HeroEquipmentView _equipment;

        public Transform LabelTransform => _label != null ? _label.transform : null;

        private void Start()
        {
            _hero = GetComponent<HeroController>();
            _equipment = GetComponent<BerserkIdle.Equipment.HeroEquipmentView>();
            _root = new GameObject("Hero Vitals").transform;
            _sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
            CreateBar("Background", new Color(0.12f, 0.12f, 0.15f), 1000);
            _fill = CreateBar("Health", new Color(0.2f, 0.85f, 0.35f), 1001);
            var label = new GameObject("Health Text");
            label.transform.SetParent(_root, false);
            label.transform.localPosition = new Vector3(0, 0.25f, 0);
            _label = label.AddComponent<TextMeshPro>();
            _label.fontSize = 1.7f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.rectTransform.sizeDelta = new Vector2(4f, 0.5f);
            _label.GetComponent<MeshRenderer>().sortingOrder = 1002;
        }

        private Transform CreateBar(string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = new Vector3(-0.65f, 0f, 0f);
            go.transform.localScale = new Vector3(1.3f, 0.09f, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = _sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (_hero == null || _root == null) return;
            var helmet = _equipment != null ? _equipment.HelmetRenderer : null;
            float top = helmet != null && helmet.enabled && helmet.gameObject.activeInHierarchy && helmet.sprite != null
                ? helmet.bounds.max.y + 0.18f : transform.position.y + 1.35f;
            _root.position = new Vector3(transform.position.x, top, transform.position.z);
            float ratio = _hero.MaxHp > 0 ? Mathf.Clamp01((float)(_hero.CurrentHp / _hero.MaxHp)) : 0;
            _fill.localScale = new Vector3(1.3f * ratio, 0.09f, 1f);
            _label.text = _hero.IsDead ? $"Respawn: {_hero.RespawnRemaining:F1}s"
                : $"{BigNumberFormatter.Format(_hero.CurrentHp)} / {BigNumberFormatter.Format(_hero.MaxHp)}";
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
            if (_sprite != null) Destroy(_sprite);
        }
    }
}

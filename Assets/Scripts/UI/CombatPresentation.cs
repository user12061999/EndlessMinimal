using TMPro;
using UnityEngine;

namespace BerserkIdle.UI
{
    public enum CombatEffect { Hit, Critical, Whirlwind, Thunder, Slam, Rush, BladeStorm, Roar, Heal, Victory, Dodge, Interrupt }

    [CreateAssetMenu(menuName = "Berserk Idle/Combat Presentation")]
    public class CombatPresentation : ScriptableObject
    {
        public Sprite panel, card, button, secondaryButton, goldButton, successButton, dangerButton, iconFrame, barBackground, barFill;
        public Sprite goldIcon, diamondIcon, attackIcon, healthIcon, critIcon, chestIcon;
        public Sprite[] navigationIcons = new Sprite[5];
        public Sprite[] skillIcons = new Sprite[6];
        public TMP_FontAsset headingFont;
        public GameObject[] effects = new GameObject[12];
        public float[] effectScales = new float[12];

        private static CombatPresentation _cached;
        public static CombatPresentation Current => _cached != null ? _cached : _cached = Resources.Load<CombatPresentation>("CombatPresentation");
    }
}

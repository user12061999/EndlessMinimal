using System.IO;
using BerserkIdle.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace BerserkIdle.Editor
{
    [InitializeOnLoad]
    public static class CombatPresentationBuilder
    {
        private const string Root = "Assets/Layer Lab/GUI Pro-CasualGame/ResourcesData/Sprite/Components/";
        public const string Path = "Assets/Resources/CombatPresentation.asset";
        static CombatPresentationBuilder() => EditorApplication.delayCall += EnsureIfMissing;
        private static void EnsureIfMissing()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(Path)
                && AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Button/Button01_Blue.Png") != null) Ensure();
        }

        [MenuItem("Berserk Idle/Rebuild Combat Presentation")]
        public static void Ensure()
        {
            var data = AssetDatabase.LoadAssetAtPath<CombatPresentation>(Path);
            if (data == null) { data = ScriptableObject.CreateInstance<CombatPresentation>(); AssetDatabase.CreateAsset(data, Path); }
            data.panel = Sprite("Frame/PanelFrame02_Round_Single_Navy.png");
            data.card = Sprite("Frame/ListFrame02_Single_Navy.png");
            data.button = Sprite("Button/Button01_Blue.Png");
            data.secondaryButton = Sprite("Button/Button01_Dark.Png");
            data.goldButton = Sprite("Button/Button01_Yellow.Png");
            data.successButton = Sprite("Button/Button01_Green.Png");
            data.dangerButton = Sprite("Button/Button01_Red.Png");
            data.iconFrame = Sprite("Frame/ItemFrame01_Single_Blue.png");
            data.barBackground = Sprite("Frame/BasicFrame_Round12.png");
            data.barFill = Sprite("Slider/Slider_Basic01_Fill_White.png");
            data.goldIcon = Item("Gold"); data.diamondIcon = Item("Gem03_Diamond_Blue");
            data.attackIcon = Item("Battle"); data.healthIcon = Item("Heart"); data.critIcon = Picto("Critical"); data.chestIcon = Item("Chest");
            data.navigationIcons = new[] { Picto("Training"), Picto("Bag"), Picto("Chest_0"), Item("Friends"), Picto("Trophy_0") };
            data.skillIcons = new[] { Picto("Blackhole"), Picto("Thunder"), Picto("Hammer"), Picto("Fire"), Picto("Battle"), Picto("Boss") };
            data.headingFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Layer Lab/GUI Pro-CasualGame/ResourcesData/Fonts/LilitaOne-Regular SDF.asset");
            string fx = "Assets/Epic Toon FX/Prefabs/";
            data.effects = new[] {
                Prefab("Assets/Epic Toon FX/Prefabs 2D/Explosions/MetalHit2D.prefab"),
                Prefab("Assets/Epic Toon FX/Prefabs 2D/Explosions/StarBurst2D.prefab"),
                Prefab(fx + "Combat/Sword/Whirlwind/SwordWhirlwindBlue.prefab"),
                Prefab(fx + "Environment/Lightning/Soft Strike/LightningStrikeBlue.prefab"),
                Prefab(fx + "Combat/Explosions (Misc)/HitDustExplosion.prefab"),
                Prefab(fx + "Interactive/Powerups/PowerupActivate/PowerupActivateRed.prefab"),
                Prefab(fx + "Combat/Sword/Spin/SwordSpinGreen.prefab"),
                Prefab(fx + "Combat/Magic/Nova/MagicNovaYellow.prefab"),
                Prefab(fx + "Interactive/Powerups/PowerupActivate/PowerupActivateGreen.prefab"),
                Prefab("Assets/Epic Toon FX/Prefabs 2D/Explosions/StarBurst2D.prefab"),
                Prefab(fx + "Combat/Sword/Slash/SwordSlashMini/SwordSlashMiniWhite.prefab"),
                Prefab(fx + "Combat/Explosions/LightningSoftExplosion/LightningSoftExplosionBlue.prefab")
            };
            data.effectScales = new[] { 0.38f, 0.55f, 0.7f, 0.6f, 0.55f, 0.55f, 0.7f, 0.65f, 0.45f, 1.1f, 0.7f, 0.5f };
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        private static Sprite Sprite(string relative) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + relative);
        private static Sprite Picto(string name) => Sprite("Icon_PictoIcons/128/Pictoicon_" + name + ".Png");
        private static Sprite Item(string name) => Sprite("Icon_ItemIcons/128/Icon_" + name + ".png");
        private static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
}

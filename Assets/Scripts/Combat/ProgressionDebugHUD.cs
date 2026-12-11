using UnityEngine;
using BerserkIdle.Core;
using BerserkIdle.Stats;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Debug-only balance overlay (toggle with F1). Shows the exact pacing numbers
    /// designers need while tuning: farm time, boss time, failures and upgrade wait.
    /// </summary>
    public class ProgressionDebugHUD : MonoBehaviour
    {
        private bool _visible;
        private GUIStyle _style;

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1)) _visible = !_visible;
#endif
        }

        private void OnGUI()
        {
            if (!_visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 6, 6) };
                _style.normal.textColor = Color.white;
            }

            BigDouble upgradeWait = ProgressionMetrics.SecondsToMeaningfulUpgrade(StatManager.Instance);
            string text =
                $"BALANCE (F1)\n" +
                $"Farm 15 mobs: {ProgressionMetrics.LastFarmSeconds:F1}s\n" +
                $"Boss fight: {ProgressionMetrics.LastBossSeconds:F1}s (stage {ProgressionMetrics.LastBossStage}, {ProgressionMetrics.LastBossEndReason})\n" +
                $"Failures: {ProgressionMetrics.BossFailures} | Retreats: {ProgressionMetrics.BossRetreats} | Deaths: {ProgressionMetrics.DeathsThisRun}\n" +
                $"Gold/s: {BigNumberFormatter.Format(ProgressionMetrics.GoldPerSecond)}\n" +
                $"Farm/s: {BigNumberFormatter.Format(ProgressionMetrics.FarmGoldPerSecond)} | Offline/s: {BigNumberFormatter.Format(BerserkIdle.Save.SaveSystem.Instance.OfflineGoldPerSecond)}\n" +
                $"Wait for +10% ATK: {(upgradeWait < 0 ? "-" : BigNumberFormatter.Format(upgradeWait) + "s")}";

            GUI.Box(new Rect(10, 10, 390, 150), text, _style);
        }
    }
}

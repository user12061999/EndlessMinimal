using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BerserkIdle.Combat;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using BerserkIdle.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BerserkIdle.Editor
{
    [InitializeOnLoad]
    public static class GUIProUICapture
    {
        private const string RunningKey = "BerserkIdle.GUIProUICapture.Running";
        private const string SaveNameKey = "BerserkIdle.GUIProUICapture.SaveName";
        private const string OutputPathKey = "BerserkIdle.GUIProUICapture.OutputPath";
        private const string CompletedKey = "BerserkIdle.GUIProUICapture.Completed";
        private const string BackgroundKey = "BerserkIdle.GUIProUICapture.Background";
        private static int _phase;
        private static int _waitUntilFrame;
        private static double _waitUntilTime;
        private static double _deadline;
        private const int ModalAnimationFrames = 4;

        static GUIProUICapture()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        [MenuItem("Berserk Idle/Capture GUI Pro Screenshots")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Stop Play Mode before capturing GUI Pro screenshots.");
                return;
            }

            EditorSceneManager.OpenScene(CombatDemoSetup.ScenePath, OpenSceneMode.Single);
            var save = UnityEngine.Object.FindObjectOfType<SaveSystem>();
            if (save == null) throw new InvalidOperationException("CombatDemo is missing SaveSystem.");

            string saveName = "gui_pro_capture_" + Guid.NewGuid().ToString("N") + ".json";
            var serializedSave = new SerializedObject(save);
            serializedSave.FindProperty("_saveFileName").stringValue = saveName;
            serializedSave.ApplyModifiedPropertiesWithoutUndo();

            string outputPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Captures",
                "GUIProUI-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(outputPath);
            SessionState.SetString(SaveNameKey, saveName);
            SessionState.SetString(OutputPathKey, outputPath);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetBool(CompletedKey, false);
            SessionState.SetBool(BackgroundKey, Application.runInBackground);
            _phase = 0;
            _waitUntilFrame = 0;
            _waitUntilTime = 0;
            _deadline = 0;
            Application.runInBackground = true;
            EditorApplication.isPlaying = true;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            DeleteTemporarySave();
            Application.runInBackground = SessionState.GetBool(BackgroundKey, false);
            bool completed = SessionState.GetBool(CompletedKey, false);
            SessionState.SetBool(RunningKey, false);
            SessionState.SetString(SaveNameKey, string.Empty);
            if (completed) Debug.Log("GUI PRO SCREENSHOTS CAPTURED: " + SessionState.GetString(OutputPathKey, string.Empty));
            else Debug.LogWarning("GUI Pro screenshot capture did not complete: " + SessionState.GetString(OutputPathKey, string.Empty));
            if (Application.isBatchMode) EditorApplication.Exit(completed ? 0 : 1);
        }

        private static void Update()
        {
            if (!SessionState.GetBool(RunningKey, false) || !EditorApplication.isPlaying) return;
            Application.runInBackground = true;
            EditorApplication.QueuePlayerLoopUpdate();

            try
            {
                if (_deadline == 0) _deadline = EditorApplication.timeSinceStartup + 120;
                if (EditorApplication.timeSinceStartup > _deadline)
                    throw new TimeoutException("GUI Pro screenshot capture exceeded two minutes.");
                if (Time.frameCount < 8 || Time.frameCount < _waitUntilFrame
                    || EditorApplication.timeSinceStartup < _waitUntilTime) return;
                if (UnityEngine.Object.FindObjectsOfType<UIPanelMotion>().Any(panel => panel.IsAnimating)) return;
                switch (_phase)
                {
                    case 0: PrepareTraining(); return;
                    case 1:
                        Capture("01-ingame-training.png");
                        PrepareBossFight();
                        return;
                    case 2:
                        Capture("02-ingame-boss-fight.png");
                        PrepareSkillTraining();
                        return;
                    case 3:
                        Capture("03-popup-skill-training.png");
                        CloseSkillTraining();
                        PrepareJournal();
                        return;
                    case 4:
                        Capture("04-popup-adventure-journal.png");
                        CloseJournal();
                        PrepareEquipmentDetails();
                        return;
                    case 5:
                        Capture("05-popup-equipment-details.png");
                        CloseEquipmentDetails();
                        PrepareGearSets();
                        return;
                    case 6:
                        Capture("06-popup-gear-sets.png");
                        CloseGearSets();
                        PrepareGachaResults();
                        return;
                    case 7:
                        Capture("07-popup-summon-results.png");
                        CloseGachaResults();
                        PrepareOfflineRewards();
                        return;
                    case 8:
                        Capture("08-popup-offline-rewards.png");
                        Finish();
                        return;
                    case 9:
                        ShowGachaResults();
                        return;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(false);
            }
        }

        private static void PrepareTraining()
        {
            Time.timeScale = 0f;
            var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
            var stats = StatManager.Instance;
            if (hero == null || stats == null) throw new InvalidOperationException("CombatDemo gameplay was not initialized.");

            var save = SaveSystem.Instance;
            if (save == null) throw new InvalidOperationException("CombatDemo SaveSystem was not initialized.");
            save.DeleteSave();

            stats.AddGold(500000, false);
            foreach (var item in stats.Database.items.Where(item => item != null).Take(4))
                stats.AddOwnedItem(item.itemId);

            SkillManager.Instance.SetAutoCast(false);
            EnemyManager.Instance.ClearEnemies();
            for (int i = 0; i < 3; i++)
            {
                var enemy = EnemyManager.Instance.SpawnEnemy(
                    new Vector2(hero.transform.position.x + 3.2f + i * 1.5f, BattleLane.GroundY));
                if (enemy != null) enemy.CentralizedUpdate(0.05f, hero.transform.position);
            }

            UIManager.Instance.SwitchTab(NavTab.Training);
            QueueNext(1, 18);
        }

        private static void PrepareBossFight()
        {
            var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
            if (hero == null) throw new InvalidOperationException("HeroController was not found.");
            hero.enabled = false;

            var stage = StageManager.Instance;
            stage.LoadProgress(6, stage.KillsRequiredForBoss, false);
            if (!stage.TryChallengeBoss() || stage.CurrentBoss == null)
                throw new InvalidOperationException("Could not start the sample boss fight.");
            stage.CurrentBoss.transform.position = hero.transform.position + Vector3.right * 1.8f;
            stage.CurrentBoss.CentralizedUpdate(0.06f, hero.transform.position);
            UIManager.Instance.SwitchTab(NavTab.Training);
            QueueNext(2, 18);
        }

        private static void PrepareSkillTraining()
        {
            UIManager.Instance.SwitchTab(NavTab.Training);
            UnityEngine.Object.FindObjectOfType<TrainingTabUI>().ShowSkillTraining();
            QueueNext(3, ModalAnimationFrames);
        }

        private static void CloseSkillTraining()
        {
            var popup = UnityEngine.Object.FindObjectOfType<SkillTrainingUI>();
            if (popup != null) popup.Close();
        }

        private static void PrepareJournal()
        {
            UIManager.Instance.SwitchTab(NavTab.Goals);
            UnityEngine.Object.FindObjectOfType<GoalsTabUI>().ShowJournal();
            QueueNext(4, ModalAnimationFrames);
        }

        private static void CloseJournal()
        {
            var popup = UnityEngine.Object.FindObjectOfType<AdventureJournalUI>();
            if (popup != null) popup.Close();
        }

        private static void PrepareEquipmentDetails()
        {
            UIManager.Instance.SwitchTab(NavTab.Inventory);
            var stats = StatManager.Instance;
            var item = stats.Database.GetItemById("wp_iron_sword") ?? stats.Database.items.FirstOrDefault(candidate => candidate != null);
            if (item == null) throw new InvalidOperationException("Equipment collection is empty.");
            stats.AddOwnedItem(item.itemId);
            UnityEngine.Object.FindObjectOfType<InventoryTabUI>().ShowItemDetails(item);
            QueueNext(5, ModalAnimationFrames);
        }

        private static void CloseEquipmentDetails()
        {
            var popup = UnityEngine.Object.FindObjectOfType<EquipmentDetailsUI>();
            if (popup != null) popup.Close();
        }

        private static void PrepareGearSets()
        {
            UIManager.Instance.SwitchTab(NavTab.Inventory);
            UnityEngine.Object.FindObjectOfType<InventoryTabUI>().ShowLoadouts();
            QueueNext(6, ModalAnimationFrames);
        }

        private static void CloseGearSets()
        {
            var popup = UnityEngine.Object.FindObjectOfType<EquipmentLoadoutsUI>();
            if (popup != null) popup.Close();
        }

        private static void PrepareGachaResults()
        {
            UIManager.Instance.SwitchTab(NavTab.Gacha);
            // Let the newly activated tab run Start before opening its results dialog.
            QueueNext(9, 2);
        }

        private static void ShowGachaResults()
        {
            var rewards = StatManager.Instance.Database.items.Where(item => item != null).Take(8).ToList();
            UnityEngine.Object.FindObjectOfType<GachaTabUI>().ShowResults(rewards);
            QueueNext(7, ModalAnimationFrames);
        }

        private static void CloseGachaResults() => UnityEngine.Object.FindObjectOfType<GachaTabUI>().CloseResultPanel();

        private static void PrepareOfflineRewards()
        {
            UIManager.Instance.SwitchTab(NavTab.Training);
            UnityEngine.Object.FindObjectOfType<OfflineRewardPopupUI>()
                .ShowPopup(TimeSpan.FromHours(3) + TimeSpan.FromMinutes(24), 12500);
            QueueNext(8, ModalAnimationFrames);
        }

        private static void Finish(bool completed = true)
        {
            Time.timeScale = 1f;
            if (SaveSystem.Instance != null) SaveSystem.Instance.DeleteSave();
            SessionState.SetBool(CompletedKey, completed);
            EditorApplication.isPlaying = false;
        }

        private static void QueueNext(int phase, int frameDelay)
        {
            _phase = phase;
            _waitUntilFrame = Time.frameCount + frameDelay;
            _waitUntilTime = EditorApplication.timeSinceStartup + 0.25;
        }

        private static void DeleteTemporarySave()
        {
            string saveName = SessionState.GetString(SaveNameKey, string.Empty);
            if (string.IsNullOrEmpty(saveName)) return;
            string path = Path.Combine(Application.persistentDataPath, saveName);
            foreach (string candidate in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(candidate)) File.Delete(candidate);
        }

        private static void Capture(string filename)
        {
            Camera camera = Camera.main;
            var ui = UIManager.Instance;
            if (camera == null || ui == null) throw new InvalidOperationException("Combat camera or HUD canvas was not found.");

            Canvas canvas = ui.GetComponent<Canvas>();

            var target = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
            var previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            RenderTexture previousActive = RenderTexture.active;
            RenderMode previousMode = canvas.renderMode;
            Camera previousCanvasCamera = canvas.worldCamera;
            float previousDistance = canvas.planeDistance;
            Texture2D texture = null;
            try
            {
                target.Create();
                camera.targetTexture = target;
                camera.aspect = 9f / 16f;
                var follow = camera.GetComponent<CameraFollow2D>();
                if (follow != null) follow.SnapToTarget();
                var battlefield = UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>();
                if (battlefield != null) battlefield.UpdateLayers(camera.transform.position.x);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 5f;
                Canvas.ForceUpdateCanvases();
                var gacha = UnityEngine.Object.FindObjectOfType<GachaTabUI>();
                if (gacha != null) gacha.RefreshResultLayout();
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                texture = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
                texture.Apply();
                string directory = SessionState.GetString(OutputPathKey, string.Empty);
                if (string.IsNullOrEmpty(directory)) throw new InvalidOperationException("Screenshot output folder is missing.");
                File.WriteAllBytes(Path.Combine(directory, filename), texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCanvasCamera;
                canvas.planeDistance = previousDistance;
                if (texture != null) UnityEngine.Object.Destroy(texture);
                target.Release();
                UnityEngine.Object.Destroy(target);
            }
        }
    }
}

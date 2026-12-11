using System;
using System.Reflection;
using BerserkIdle.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AudioSettingsValidation
{
    private static readonly string[] Keys =
    {
        "BerserkIdle.Audio.MusicVolume", "BerserkIdle.Audio.SfxVolume",
        "BerserkIdle.Audio.MusicEnabled", "BerserkIdle.Audio.SfxEnabled"
    };
    private static int _assertions;

    public static void Run()
    {
        var existing = new bool[Keys.Length];
        var oldVolumes = new float[2];
        var oldEnabled = new int[2];
        GameObject owner = null;
        for (int i = 0; i < Keys.Length; i++) existing[i] = PlayerPrefs.HasKey(Keys[i]);
        for (int i = 0; i < 2; i++)
        {
            oldVolumes[i] = PlayerPrefs.GetFloat(Keys[i]);
            oldEnabled[i] = PlayerPrefs.GetInt(Keys[i + 2]);
        }
        bool passed = false;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string key in Keys) PlayerPrefs.DeleteKey(key);
            owner = new GameObject("Audio Preference Validation");
            var audio = owner.AddComponent<AudioManager>();
            Call(audio, "Awake");
            Check(audio.MusicEnabled && audio.SfxEnabled && Near(audio.MusicVolume, 0.14f) && Near(audio.SfxVolume, 0.72f),
                "New or legacy installs receive the quiet music and normal effects defaults");
            audio.SetMusicVolume(0.33f);
            audio.SetSfxVolume(0.61f);
            audio.SetMusicEnabled(false);
            audio.SetSfxEnabled(false);
            audio.SavePreferences();
            UnityEngine.Object.DestroyImmediate(owner);
            owner = new GameObject("Restored Audio Preference Validation");
            audio = owner.AddComponent<AudioManager>();
            Call(audio, "Awake");
            Check(!audio.MusicEnabled && !audio.SfxEnabled && Near(audio.MusicVolume, 0.33f) && Near(audio.SfxVolume, 0.61f),
                "Creating the audio system again restores both toggles and independent volumes");
            audio.SetMusicVolume(-5f);
            audio.SetSfxVolume(7f);
            Check(audio.MusicVolume == 0f && audio.SfxVolume == 1f, "Out-of-range volume input is clamped");
            audio.SetMusicVolume(float.NaN);
            audio.SetSfxVolume(float.PositiveInfinity);
            Check(audio.MusicVolume == 0f && audio.SfxVolume == 1f, "Non-finite input cannot corrupt active audio preferences");
            UnityEngine.Object.DestroyImmediate(owner);
            PlayerPrefs.SetFloat(Keys[0], float.NaN);
            PlayerPrefs.SetFloat(Keys[1], float.NegativeInfinity);
            owner = new GameObject("Malformed Audio Preference Validation");
            audio = owner.AddComponent<AudioManager>();
            Call(audio, "Awake");
            Check(Near(audio.MusicVolume, 0.14f) && Near(audio.SfxVolume, 0.72f),
                "Malformed saved volumes fall back to usable defaults");

            string[] cues = { "ui_click", "hit", "skill", "dodge", "interrupt", "boss_warning", "boss_impact", "enemy_defeat", "victory", "ambient_journey" };
            foreach (string cue in cues)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + cue);
                Check(clip != null && clip.samples > 0 && clip.channels == 1 && clip.frequency == 22050,
                    "A compact mono clip ships for " + cue);
                var samples = new float[clip.samples];
                Check(clip.GetData(samples, 0), "The clip can decode playable samples: " + cue);
                float peak = 0f;
                foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                Check(peak > 0.01f && peak < 0.95f, "The sound is audible without clipped samples: " + cue);
                Check(cue == "ambient_journey" ? clip.length >= 23.9f && clip.length <= 24.1f : clip.length <= 1.01f,
                    "The ambient loop and combat cues have bounded durations: " + cue);
            }
            passed = true;
        }
        catch (Exception ex) { Debug.LogException(ex); }
        finally
        {
            if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
            for (int i = 0; i < Keys.Length; i++)
            {
                if (!existing[i]) PlayerPrefs.DeleteKey(Keys[i]);
                else if (i < 2) PlayerPrefs.SetFloat(Keys[i], oldVolumes[i]);
                else PlayerPrefs.SetInt(Keys[i], oldEnabled[i - 2]);
            }
            PlayerPrefs.Save();
        }
        if (passed) Debug.Log($"AUDIO SETTINGS VALIDATION PASSED: {_assertions} assertions; all ten real clips, decoded audio levels, bounded durations, independent preferences, reload and malformed values.");
        EditorApplication.Exit(passed ? 0 : 1);
    }

    private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.0001f;
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); _assertions++; }
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}

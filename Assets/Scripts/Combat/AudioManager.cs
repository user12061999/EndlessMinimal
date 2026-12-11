using UnityEngine;

namespace BerserkIdle.Combat
{
    public enum AudioCue
    {
        UiClick,
        Hit,
        Skill,
        Dodge,
        Interrupt,
        BossWarning,
        BossImpact,
        EnemyDefeat,
        Victory
    }

    /// <summary>Bounded combat sound pool, an ambient loop, and saved player audio preferences.</summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        private const string MusicVolumeKey = "BerserkIdle.Audio.MusicVolume";
        private const string SfxVolumeKey = "BerserkIdle.Audio.SfxVolume";
        private const string MusicEnabledKey = "BerserkIdle.Audio.MusicEnabled";
        private const string SfxEnabledKey = "BerserkIdle.Audio.SfxEnabled";
        private const int VoiceCount = 8;
        private bool _initialized;

        private static readonly string[] ClipPaths =
        {
            "Audio/ui_click", "Audio/hit", "Audio/skill", "Audio/dodge", "Audio/interrupt",
            "Audio/boss_warning", "Audio/boss_impact", "Audio/enemy_defeat", "Audio/victory"
        };

        private static readonly float[] MinimumIntervals = { 0.04f, 0.075f, 0.1f, 0.1f, 0.2f, 0.2f, 0.12f, 0.1f, 0.5f };
        private static AudioManager _instance;

        private readonly AudioSource[] _voices = new AudioSource[VoiceCount];
        private readonly AudioClip[] _clips = new AudioClip[ClipPaths.Length];
        private readonly double[] _lastPlayed = new double[ClipPaths.Length];
        private AudioSource _musicSource;
        private AudioClip _musicClip;
        private int _nextVoice;
        private float _musicVolume;
        private float _sfxVolume;
        private bool _musicEnabled;
        private bool _sfxEnabled;

        public static AudioManager Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<AudioManager>();
                return _instance;
            }
        }

        public float MusicVolume => _musicVolume;
        public float SfxVolume => _sfxVolume;
        public bool MusicEnabled => _musicEnabled;
        public bool SfxEnabled => _sfxEnabled;
        public bool HasMusic => _musicClip != null;
        public int VoiceCountCreated
        {
            get { int count = 0; for (int i = 0; i < _voices.Length; i++) if (_voices[i] != null) count++; return count; }
        }

        private void Awake()
        {
            if (_initialized) return;
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            _initialized = true;
            _musicVolume = SanitizeVolume(PlayerPrefs.GetFloat(MusicVolumeKey, 0.14f), 0.14f);
            _sfxVolume = SanitizeVolume(PlayerPrefs.GetFloat(SfxVolumeKey, 0.72f), 0.72f);
            _musicEnabled = PlayerPrefs.GetInt(MusicEnabledKey, 1) != 0;
            _sfxEnabled = PlayerPrefs.GetInt(SfxEnabledKey, 1) != 0;
            LoadClips();
            if (!Application.isPlaying) return;
            if (Camera.main != null && FindObjectsOfType<AudioListener>().Length == 0)
                Camera.main.gameObject.AddComponent<AudioListener>();

            for (int i = 0; i < _voices.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.priority = 160;
                source.volume = _sfxEnabled ? _sfxVolume : 0f;
                _voices[i] = source;
            }
            for (int i = 0; i < _lastPlayed.Length; i++) _lastPlayed[i] = double.NegativeInfinity;

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.priority = 200;
            _musicClip = Resources.Load<AudioClip>("Audio/ambient_journey");
            _musicSource.clip = _musicClip;
            RefreshMusic();
        }

        private void LoadClips()
        {
            for (int i = 0; i < _clips.Length; i++) _clips[i] = Resources.Load<AudioClip>(ClipPaths[i]);
        }

        public static void Play(AudioCue cue)
        {
            var manager = Instance;
            if (manager != null) manager.PlayCue(cue);
        }

        public void PlayCue(AudioCue cue)
        {
            int index = (int)cue;
            if (!isActiveAndEnabled || !_sfxEnabled || _sfxVolume <= 0f
                || index < 0 || index >= _clips.Length || _clips[index] == null || _voices.Length == 0) return;

            double now = Time.unscaledTimeAsDouble;
            if (now - _lastPlayed[index] < MinimumIntervals[index]) return;
            _lastPlayed[index] = now;
            var voice = _voices[_nextVoice];
            if (voice == null) return;
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.Stop();
            voice.clip = _clips[index];
            voice.Play();
        }

        private static float SanitizeVolume(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value)
            ? fallback : Mathf.Clamp01(value);

        public void SetMusicVolume(float value)
        {
            _musicVolume = SanitizeVolume(value, _musicVolume);
            RefreshMusic();
            PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
        }

        public void SetSfxVolume(float value)
        {
            _sfxVolume = SanitizeVolume(value, _sfxVolume);
            RefreshSfxVolume();
            PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
        }

        public void SetMusicEnabled(bool enabled)
        {
            _musicEnabled = enabled;
            PlayerPrefs.SetInt(MusicEnabledKey, enabled ? 1 : 0);
            RefreshMusic();
        }

        public void SetSfxEnabled(bool enabled)
        {
            _sfxEnabled = enabled;
            RefreshSfxVolume();
            PlayerPrefs.SetInt(SfxEnabledKey, enabled ? 1 : 0);
        }

        private void RefreshSfxVolume()
        {
            foreach (var voice in _voices)
                if (voice != null) voice.volume = _sfxEnabled ? _sfxVolume : 0f;
        }

        public void SavePreferences()
        {
            PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
            PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
            PlayerPrefs.SetInt(MusicEnabledKey, _musicEnabled ? 1 : 0);
            PlayerPrefs.SetInt(SfxEnabledKey, _sfxEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void RefreshMusic()
        {
            if (_musicSource == null) return;
            _musicSource.volume = _musicEnabled ? _musicVolume : 0f;
            if (_musicEnabled && _musicVolume > 0f && !_musicSource.isPlaying)
            {
                _musicSource.UnPause();
                if (!_musicSource.isPlaying) _musicSource.Play();
            }
            else if ((!_musicEnabled || _musicVolume <= 0f) && _musicSource.isPlaying) _musicSource.Pause();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SavePreferences();
        }

        private void OnApplicationQuit() => SavePreferences();

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void OnDisable()
        {
            if (_musicSource != null) _musicSource.Stop();
            foreach (var voice in _voices) if (voice != null) voice.Stop();
        }

        private void OnEnable() => RefreshMusic();
    }
}

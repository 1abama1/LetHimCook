using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

[System.Serializable]
public class SoundEntry
{
    public string key;
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
    [Range(0.8f, 1.2f)] public float pitchVariance = 1f;
}

public sealed class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("SFX")]
    [SerializeField] private List<SoundEntry> sfxList = new List<SoundEntry>();
    [SerializeField] private int poolSize = 16;

    [Header("Music")]
    [SerializeField] private AudioClip nightMusic;
    [SerializeField] private AudioClip dayMusic;
    [SerializeField] private AudioClip alleyAmbience;
    [SerializeField] [Range(0f, 1f)] private float musicVolume = 0.4f;

    public float AmbienceVolume => _ambientSource.volume;
    internal AudioClip Cue(string key) => TryGetSound(key, out var entry) ? entry.clip : null;
    public float MusicVolume => musicVolume;

    private AudioLowPassFilter _ambienceFilter;

    public void ApplyParanoia(float amount)
    {
        if (_ambienceFilter != null) _ambienceFilter.cutoffFrequency = Mathf.Lerp(22000f, 1400f, amount);
    }

    private AudioSource _musicSource;
    private AudioSource _ambientSource;
    private float _sfxVolume;
    private AudioSource[] _sfxSources;
    private float[] _baseVolumes;
    private LoopHandle[] _loops;
    private int _nextSource;
    private bool _loopsPaused;
    private bool _resumePending;
    private NightManager _boundNightManager;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private readonly HashSet<string> _missingKeys = new();
#endif

    public sealed class LoopHandle : System.IDisposable
    {
        private AudioManager _owner;
        private readonly int _slot;

        internal LoopHandle(AudioManager owner, int slot)
        {
            _owner = owner;
            _slot = slot;
        }

        public void Dispose()
        {
            if (_owner != null) _owner.EndLoop(_slot, this);
            _owner = null;
        }
    }
    private readonly Dictionary<string, SoundEntry> _sfxMap = new Dictionary<string, SoundEntry>();
    private GameManager _boundGameManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("MusicVolume", musicVolume));
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("MasterVolume", 1f));

        _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("SfxVolume", 1f));
        var ambience = new GameObject("Alley ambience");
        ambience.transform.SetParent(transform, false);
        _ambientSource = ambience.AddComponent<AudioSource>();
        _ambientSource.loop = true;
        _ambientSource.clip = alleyAmbience;
        SetAmbienceVolume(PlayerPrefs.GetFloat("AmbienceVolume", 0.6f));
        _ambienceFilter = ambience.AddComponent<AudioLowPassFilter>();
        _musicSource = gameObject.AddComponent<AudioSource>();
        _ambienceFilter.cutoffFrequency = 22000f;
        _musicSource.loop = true;
        _musicSource.volume = musicVolume;

        CreatePool();
        if (gameObject.scene.name == "Morning") gameObject.AddComponent<KitchenScore>();

        foreach (SoundEntry entry in sfxList)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.key) && !_sfxMap.ContainsKey(entry.key))
                _sfxMap[entry.key] = entry;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        RebindGameManager();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnbindGameManager();
        StopAllLoops();
        StopMusic();
        if (_ambientSource != null) _ambientSource.Stop();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RebindGameManager();
    }

    private void RebindGameManager()
    {
        UnbindGameManager();

        _boundGameManager = GameManager.Instance;

        if (_boundGameManager == null)
            return;

        _boundGameManager.onNightBegin.AddListener(OnNightStarted);
        _boundNightManager = NightManager.Instance;
        if (_boundNightManager != null) _boundNightManager.onNightEnd.AddListener(OnDayStarted);

        if (_boundGameManager.currentPhase == GamePhase.Night)
            OnNightStarted();
        else
            OnDayStarted();
    }

    private void UnbindGameManager()
    {
        if (_boundGameManager != null) _boundGameManager.onNightBegin.RemoveListener(OnNightStarted);
        if (_boundNightManager != null) _boundNightManager.onNightEnd.RemoveListener(OnDayStarted);
        _boundGameManager = null;
        _boundNightManager = null;
    }

    private void OnNightStarted()
    {
        StopAllLoops();
        if (nightMusic == null || nightMusic == alleyAmbience) StopMusic();
        else PlayMusic(nightMusic);
        if (_ambientSource.clip != null && !_ambientSource.isPlaying)
        {
            _ambientSource.Play();
            if (ModalPause.IsPaused) { _ambientSource.Pause(); _resumePending = true; }
        }
    }

    private void OnDayStarted()
    {
        if (dayMusic == null) StopMusic();
        else PlayMusic(dayMusic);
        _ambientSource.Stop();
    }

    public void SetSfxVolume(float amount)
    {
        _sfxVolume = Mathf.Clamp01(amount);
        for (int i = 0; i < _sfxSources.Length; i++)
            _sfxSources[i].volume = _baseVolumes[i] * _sfxVolume;
    }

    public void SetAmbienceVolume(float amount)
    {
        if (_ambientSource != null) _ambientSource.volume = Mathf.Clamp01(amount);
    }

    public void PlayMusic(AudioClip clip)
    {
        if (clip == null || (_musicSource.clip == clip && _musicSource.isPlaying))
            return;

        _musicSource.clip = clip;
        _musicSource.Play();
        if (ModalPause.IsPaused) { _musicSource.Pause(); _resumePending = true; }
    }

    public void StopMusic()
    {
        if (_musicSource != null)
            _musicSource.Stop();
    }

    public void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);

        if (_musicSource != null)
            _musicSource.volume = musicVolume;
    }

    private void CreatePool()
    {
        int count = Mathf.Max(1, poolSize);
        _sfxSources = new AudioSource[count];
        _baseVolumes = new float[count];
        _loops = new LoopHandle[count];
        for (int i = 0; i < count; i++)
        {
            var emitter = new GameObject($"SFX_Source_{i}");
            emitter.transform.SetParent(transform, false);
            _sfxSources[i] = emitter.AddComponent<AudioSource>();
            _sfxSources[i].playOnAwake = false;
        }
    }

    private int GetAvailableSlot()
    {
        int fallback = -1;
        for (int i = 0; i < _sfxSources.Length; i++)
        {
            int slot = (_nextSource + i) % _sfxSources.Length;
            if (_loops[slot] != null) continue;
            if (!_sfxSources[slot].isPlaying) return AdvanceSlot(slot);
            if (fallback < 0) fallback = slot;
        }
        return fallback < 0 ? -1 : AdvanceSlot(fallback);
    }

    private int AdvanceSlot(int slot)
    {
        _nextSource = (slot + 1) % _sfxSources.Length;
        return slot;
    }

    private bool TryGetSound(string key, out SoundEntry entry)
    {
        entry = null;
        if (!string.IsNullOrEmpty(key) && _sfxMap.TryGetValue(key, out entry) && entry.clip != null) return true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_missingKeys.Add(key)) Debug.LogWarning($"Missing audio cue: {key}", this);
#endif
        return false;
    }

    private static float GetRandomPitch(SoundEntry entry)
    {
        if (entry.pitchVariance <= 0f) return 1f;
        float variance = Mathf.Max(entry.pitchVariance, 1f / entry.pitchVariance);
        return Random.Range(1f / variance, variance);
    }

    private void PlaySource(int slot, AudioClip clip, float volume, float pitch, Vector3? position, bool loop)
    {
        var source = _sfxSources[slot];
        source.Stop();
        source.clip = clip;
        _baseVolumes[slot] = volume;
        source.volume = volume * _sfxVolume;
        source.pitch = pitch;
        source.loop = loop;
        source.spatialBlend = position.HasValue ? 0.8f : 0f;
        source.dopplerLevel = 0f;
        source.minDistance = 2.5f;
        source.maxDistance = 16f;
        source.transform.position = position ?? transform.position;
        source.Play();
        if (loop && ModalPause.IsPaused)
        {
            source.Pause();
            // A loop can start and the modal close before the next Update.
            _resumePending = true;
        }
    }

    public void PlayClip2D(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || !isActiveAndEnabled) return;
        int slot = GetAvailableSlot();
        if (slot >= 0) PlaySource(slot, clip, volume, pitch, null, false);
    }

    public void Play(string key)
    {
        if (TryGetSound(key, out var entry)) PlayClip2D(entry.clip, entry.volume, GetRandomPitch(entry));
    }

    public void PlayAt(string key, Vector3 position)
    {
        if (!isActiveAndEnabled || !TryGetSound(key, out var entry)) return;
        int slot = GetAvailableSlot();
        if (slot >= 0) PlaySource(slot, entry.clip, entry.volume, GetRandomPitch(entry), position, false);
    }

    public LoopHandle PlayLoop(string key, Vector3 position)
    {
        if (!isActiveAndEnabled || !TryGetSound(key, out var entry)) return null;
        int slot = GetAvailableSlot();
        if (slot < 0) return null;
        var handle = new LoopHandle(this, slot);
        _loops[slot] = handle;
        PlaySource(slot, entry.clip, entry.volume, GetRandomPitch(entry), position, true);
        return handle;
    }

    private void EndLoop(int slot, LoopHandle owner)
    {
        if (_loops[slot] != owner) return;
        var source = _sfxSources[slot];
        if (source != null)
        {
            source.Stop();
            source.loop = false;
            source.clip = null;
        }
        _loops[slot] = null;
    }

    private void StopAllLoops()
    {
        if (_loops == null) return;
        foreach (var loop in _loops) loop?.Dispose();
    }

    private void Update()
    {
        bool paused = ModalPause.IsPaused;
        if (_loopsPaused == paused && !_resumePending) return;
        _resumePending = false;
        _loopsPaused = paused;
        if (paused)
        {
            _musicSource.Pause();
            _ambientSource.Pause();
        }
        else
        {
            _musicSource.UnPause();
            _ambientSource.UnPause();
        }
        for (int i = 0; i < _loops.Length; i++)
        {
            if (_loops[i] == null) continue;
            if (paused) _sfxSources[i].Pause();
            else _sfxSources[i].UnPause();
        }
    }
}

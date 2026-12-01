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
    public bool loop = false;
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
    private int _nextSource;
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

        musicVolume = PlayerPrefs.GetFloat("MusicVolume", musicVolume);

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

        foreach (SoundEntry entry in sfxList)
        {
            if (!string.IsNullOrEmpty(entry.key) && !_sfxMap.ContainsKey(entry.key))
                _sfxMap[entry.key] = entry;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        RebindGameManager();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnbindGameManager();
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
        NightManager.Instance?.onNightEnd.AddListener(OnDayStarted);

        if (_boundGameManager.currentPhase == GamePhase.Night)
            OnNightStarted();
        else
            OnDayStarted();
    }

    private void UnbindGameManager()
    {
        if (_boundGameManager == null)
            return;

        _boundGameManager.onNightBegin.RemoveListener(OnNightStarted);
        NightManager.Instance?.onNightEnd.RemoveListener(OnDayStarted);
        _boundGameManager = null;
    }

    private void OnNightStarted()
    {
        if (nightMusic == null || nightMusic == alleyAmbience) StopMusic();
        else PlayMusic(nightMusic);
        if (_ambientSource.clip != null && !_ambientSource.isPlaying) _ambientSource.Play();
    }

    private void OnDayStarted()
    {
        if (dayMusic == null) StopMusic();
        else PlayMusic(dayMusic);
        _ambientSource.Stop();
    }

    public void SetSfxVolume(float amount) => _sfxVolume = Mathf.Clamp01(amount);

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
        _sfxSources = new AudioSource[poolSize];

        for (int i = 0; i < poolSize; i++)
        {
            GameObject go = new GameObject($"SFX_Source_{i}");
            go.transform.SetParent(transform);
            _sfxSources[i] = go.AddComponent<AudioSource>();
            _sfxSources[i].playOnAwake = false;
        }
    }

    private AudioSource GetAvailableSource(bool forLoop = false)
    {
        for (int i = 0; i < _sfxSources.Length; i++)
        {
            int idx = (_nextSource + i) % _sfxSources.Length;
            AudioSource src = _sfxSources[idx];

            if (!forLoop && src.loop && src.isPlaying)
                continue;

            if (!src.isPlaying)
            {
                _nextSource = (idx + 1) % _sfxSources.Length;
                return src;
            }
        }

        for (int i = 0; i < _sfxSources.Length; i++)
        {
            int idx = (_nextSource + i) % _sfxSources.Length;

            if (forLoop || !_sfxSources[idx].loop)
            {
                _nextSource = (idx + 1) % _sfxSources.Length;
                return _sfxSources[idx];
            }
        }

        AudioSource fallback = _sfxSources[_nextSource];
        _nextSource = (_nextSource + 1) % _sfxSources.Length;
        return fallback;
    }

    private static void ResetSource(AudioSource source)
    {
        source.Stop();
        source.clip = null;
        source.loop = false;
        source.volume = 1f;
        source.pitch = 1f;
        source.spatialBlend = 0f;
        source.dopplerLevel = 1f;
        source.minDistance = 1f;
        source.maxDistance = 500f;
        source.transform.localPosition = Vector3.zero;
    }

    private static float GetRandomPitch(SoundEntry entry)
    {
        if (entry.pitchVariance <= 0f) return 1f;
        float variance = Mathf.Max(entry.pitchVariance, 1f / entry.pitchVariance);
        return Random.Range(1f / variance, variance);
    }

    public void PlayClip2D(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null)
            return;

        AudioSource source = GetAvailableSource(false);
        ResetSource(source);

        source.clip = clip;
        source.volume = volume * _sfxVolume;
        source.pitch = pitch;
        source.spatialBlend = 0f;
        source.loop = false;
        source.Play();
    }

    public void Play(string key)
    {
        if (!_sfxMap.TryGetValue(key, out SoundEntry entry) || entry.clip == null)
            return;

        AudioSource source = GetAvailableSource(entry.loop);
        ResetSource(source);

        source.clip = entry.clip;
        source.volume = entry.volume * _sfxVolume;
        source.pitch = GetRandomPitch(entry);
        source.spatialBlend = 0f;
        source.loop = entry.loop;
        source.Play();
    }

    public void PlayAt(string key, Vector3 position)
    {
        if (!_sfxMap.TryGetValue(key, out SoundEntry entry) || entry.clip == null)
            return;

        AudioSource source = GetAvailableSource(false);
        ResetSource(source);

        source.transform.position = position;
        source.clip = entry.clip;
        source.volume = entry.volume * _sfxVolume;
        source.pitch = GetRandomPitch(entry);
        source.spatialBlend = 1f;
        source.loop = false;
        source.Play();
    }

    public AudioSource PlayLoop(string key, Vector3 position)
    {
        if (!_sfxMap.TryGetValue(key, out SoundEntry entry) || entry.clip == null)
            return null;

        AudioSource source = GetAvailableSource(true);
        ResetSource(source);

        source.transform.position = position;
        source.clip = entry.clip;
        source.volume = entry.volume * _sfxVolume;
        source.pitch = GetRandomPitch(entry);
        source.spatialBlend = 1f;
        source.loop = true;
        source.Play();
        return source;
    }

    public static void StopLoop(AudioSource source)
    {
        if (source == null)
            return;

        source.Stop();
        source.loop = false;
    }
}

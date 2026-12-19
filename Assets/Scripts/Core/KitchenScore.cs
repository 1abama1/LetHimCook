using UnityEngine;

// Persistent, phase-aligned stems blend continuously. No playback restart
// on threshold crossings, no audio objects created during a chase or order.
public sealed class KitchenScore : MonoBehaviour
{
    AudioSource strings, pulse, room;
    AudioManager owner;
    ClientSpawner queue;
    CopNPC[] officers;
    float blend;
    bool paused;

    void Start()
    {
        owner = GetComponent<AudioManager>();
        queue = FindFirstObjectByType<ClientSpawner>(FindObjectsInactive.Include);
        officers = FindObjectsByType<CopNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        double start = AudioSettings.dspTime + 0.15;
        strings = Stem("tension", start);
        pulse = Stem("critical", start);
        room = Stem("cellar", start);
    }

    AudioSource Stem(string key, double start)
    {
        var source = new GameObject(key).AddComponent<AudioSource>();
        source.transform.SetParent(transform, false);
        source.clip = owner.Cue(key);
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0;
        if (source.clip != null) source.PlayScheduled(start);
        return source;
    }

    void Update()
    {
        var game = GameManager.Instance;
        if (game == null) return;
        bool suspended = ModalPause.IsPaused || CutsceneManager.Instance?.IsPlaying == true;
        if (paused != suspended)
        {
            paused = suspended;
            Pause(strings); Pause(pulse); Pause(room);
        }
        if (paused) return;
        float fear = StoryManager.Instance != null ? StoryManager.Instance.Paranoia * 0.01f : 0;
        float pressure = queue != null && queue.WindowCustomer != null ? 1f - queue.WindowCustomer.PatiencePercent : 0;
        float audit = InspectorAI.Current != null && InspectorAI.Current.Present ? 0.27f + InspectorAI.Current.SuspicionPercent * 0.55f : 0;
        float target = fear * 0.56f + (game.Day - 1) * 0.034f + pressure * 0.65f + audit;
        if (game.Freezer != null && game.Freezer.Inside) target += 0.58f;
        foreach (var officer in officers)
            if (officer != null && officer.isActiveAndEnabled && officer.State == CopState.Chase) target = 1;
        blend = Mathf.MoveTowards(blend, Mathf.Clamp01(target), Time.deltaTime * 0.42f);
        float intensity = Mathf.Clamp01(PlayerPrefs.GetFloat("HorrorIntensity", 1));
        float volume = owner.MusicVolume * intensity;
        // Leave space for dialogue and the order bell as pressure rises.
        float duck = 1f - Mathf.InverseLerp(0.65f, 1f, blend) * 0.32f;
        strings.volume = volume * duck * 0.48f * Mathf.InverseLerp(0.16f, 0.64f, blend);
        pulse.volume = volume * 0.54f * Mathf.InverseLerp(0.63f, 1f, blend);
        pulse.pitch = 1 + blend * 0.23f;
        float roomTarget = game.currentPhase == GamePhase.Day ? owner.AmbienceVolume * intensity * 0.31f : 0f;
        room.volume = intensity == 0f ? 0f : Mathf.MoveTowards(room.volume, roomTarget, Time.deltaTime);
    }

    void Pause(AudioSource source)
    {
        if (paused) source.Pause();
        else source.UnPause();
    }
}

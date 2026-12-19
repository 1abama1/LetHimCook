using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;


public class ParanoiaPresentation : MonoBehaviour
{
    private VolumeProfile _profile;
    private Vignette _vignette;
    private ColorAdjustments _color;
    private SpriteRenderer _apparition;
    private Transform _player;
    private Volume _volume;
    private int _appearances;
    private float _next;
    private ChromaticAberration _fringe;
    public static bool CanManifest(float paranoia, float intensity) => paranoia > 60f && intensity > 0.25f;
    private float _strength;
    private Coroutine _apparitionRoutine;

    void Start()
    {
        var host = new GameObject("Paranoia volume");
        host.transform.SetParent(transform, false);
        host.layer = 0;
        var volume = _volume = host.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 25f;
        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = _profile;
        _vignette = _profile.Add<Vignette>(true);
        _vignette.color.value = new Color(0.12f, 0.035f, 0.04f);
        _vignette.smoothness.value = 0.65f;
        _fringe = _profile.Add<ChromaticAberration>(true);
        _color = _profile.Add<ColorAdjustments>();
        _color.saturation.overrideState = true;
        _color.colorFilter.overrideState = true;

        var actor = FindFirstObjectByType<PlayerController>();
        if (actor != null) _player = actor.transform;
        _apparition = new GameObject("Lorenzo at the edge of the room").AddComponent<SpriteRenderer>();
        _apparition.sprite = CampaignConfig.Active.Apparition;
        _apparition.enabled = false;
        _next = Time.time + 4f;
    }

    private static bool CanShowFigure => !ModalPause.IsPaused && GameManager.Instance?.IsWorldAvailable == true
        && CutsceneManager.Instance?.IsPlaying != true;

    private bool PlaceFigure()
    {
        var camera = Camera.main;
        if (camera == null || _player == null) return false;
        var view = camera.WorldToViewportPoint(_player.position + Vector3.up);
        if (view.z <= camera.nearClipPlane) return false;
        // Keep the figure in the room, occluded by walls and fixed in place as the player moves.
        var side = camera.transform.right;
        side.y = 0f;
        var offset = side.normalized * (_appearances % 2 == 0 ? 1f : -1f);
        for (int i = 0; i < 2; ++i)
        {
            Vector3 point = _player.position + Vector3.up * 0.95f + offset * (i == 0 ? 2.9f : -2.9f);
            Vector3 projected = camera.WorldToViewportPoint(point);
            if (projected.z < camera.nearClipPlane || projected.x < .08f || projected.x > .92f ||
                projected.y < .12f || projected.y > .88f) continue;
            var figure = _apparition.transform;
            figure.SetPositionAndRotation(point, camera.transform.rotation);
            figure.localScale = Vector3.one * (1.9f / Mathf.Max(.01f, _apparition.sprite.bounds.size.y));
            figure.position += point - _apparition.bounds.center;
            return true;
        }
        return false;
    }

    void Update()
    {
        var story = StoryManager.Instance;
        if (story == null) return;
        float visual = Mathf.Clamp01(PlayerPrefs.GetFloat("HorrorIntensity", 1f));
        float strength = Mathf.Clamp01(story.Paranoia / 100f);
        _strength = Mathf.MoveTowards(_strength, strength, 0.3f * Time.deltaTime);
        bool late = story.CurrentDay >= 6;
        bool warm = story.CurrentDay <= 2;
        float weight = warm ? 0f : late ? 0.13f : 0.06f;
        _vignette.intensity.value = (weight + _strength * 0.49f) * visual;
        _fringe.intensity.value = Mathf.InverseLerp(0.5f, 1f, _strength) * visual * 0.19f;
        _color.saturation.value = -visual * ((late ? 24 : warm ? 0 : 8) + _strength * (late ? 55 : 34));
        var tint = warm ? new Color(1f, .956f, .9f) : late ? new Color(.85f, .89f, .94f) : new Color(.88f, .98f, .94f);
        _color.colorFilter.value = Color.Lerp(Color.white, Color.Lerp(tint, new Color(.76f, .85f, .94f), _strength), visual);
        AudioManager.Instance?.ApplyParanoia(_strength * visual);
        if (Time.time >= _next && CanManifest(story.Paranoia, visual) && _apparition.sprite != null && CanShowFigure)
        {
            _next = Time.time + (story.CurrentDay >= 6 ? 28 : 50);
            if (!PlaceFigure()) { _next = Time.time + 5f; return; }
            _appearances++;
            AudioManager.Instance?.PlayAt("step_walk", _apparition.transform.position);
            string line = GameManager.Instance.Freezer != null && GameManager.Instance.Freezer.Inside
                ? "Lorenzo    You kept the key this time."
                 : GameManager.Instance.currentPhase == GamePhase.Night
                    ? "Lorenzo    Keep walking. I know the way home."
                    : story.CurrentDay >= 6 && _appearances % 2 == 0
                        ? "Lorenzo    When the debt is gone, will you tell them?"
                        : ((_appearances - 1) % 3) switch
                {
                    0 => "Lorenzo    You said you’d wait in the car.",
                    1 => "Lorenzo    How much was my share, Angelo?",
                    _ => "Lorenzo    Leave a place for me."
                };
            NotificationManager.Instance?.ShowCustom(line, new Color(0.93f,0.77f,0.65f));
            if (_apparitionRoutine != null) StopCoroutine(_apparitionRoutine);
            _apparitionRoutine = StartCoroutine(ShowApparition(visual));
        }
    }

    IEnumerator ShowApparition(float intensity)
    {
        _apparition.color = Color.clear;
        _apparition.enabled = true;
        float elapsed = 0f;
        while (elapsed < 1.5f && CanShowFigure && PlayerPrefs.GetFloat("HorrorIntensity", 1f) > .25f)
        {
            elapsed += Time.deltaTime;
            _apparition.color = new Color(0.04f, 0.035f, 0.06f,
                Mathf.Sin(Mathf.Clamp01(elapsed / 1.5f) * Mathf.PI) * intensity * 0.52f);
            yield return null;
        }
        _apparition.enabled = false;
        _apparitionRoutine = null;
    }

    void OnEnable()
    {
        if (_volume != null) _volume.enabled = true;
    }

    void OnDisable()
    {
        if (_volume != null) _volume.enabled = false;
        if (AudioManager.Instance != null) AudioManager.Instance.ApplyParanoia(0);
        if (_apparitionRoutine != null) StopCoroutine(_apparitionRoutine);
        _apparitionRoutine = null;
        if (_apparition != null) _apparition.enabled = false;
    }

    void OnDestroy()
    {
        if (_apparition != null) Destroy(_apparition.gameObject);
        if (_volume != null) Destroy(_volume.gameObject);
        if (_profile == null) return;
        foreach (var component in _profile.components) Destroy(component);
        Destroy(_profile);
    }
}

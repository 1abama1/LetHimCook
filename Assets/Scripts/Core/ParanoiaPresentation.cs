using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class ParanoiaPresentation : MonoBehaviour
{
    private VolumeProfile _profile;
    private Vignette _vignette;
    private ColorAdjustments _color;
    private GameObject _apparition;
    private Light _lamp;
    private AudioSource _step;
    private float _elapsed;
    private Transform _player;
    private Volume _volume;
    private int _appearances;
    private float _next;
    private ChromaticAberration _fringe;
    public static bool CanManifest(float paranoia, float intensity) => paranoia > 60f && intensity > 0.25f;
    private float _strength;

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
        _color.contrast.overrideState = true;
        _color.saturation.overrideState = true;
        _color.colorFilter.overrideState = true;

        var actor = FindFirstObjectByType<PlayerController>();
        if (actor != null) _player = actor.transform;
        var definition = Resources.Load<CutsceneDefinition>("Cutscenes/lorenzo_manifestation");
        if (definition != null)
        {
            foreach (var cue in definition.actorCues)
            {
                if (cue.role != CutsceneActorRole.Lorenzo || cue.model == null) continue;
                _apparition = CutsceneActorProxy.CreateStageActor(cue, transform);
                _apparition.name = "Lorenzo apparition";
                var lightHost = new GameObject("Reflected light");
                lightHost.transform.SetParent(_apparition.transform, false);
                lightHost.transform.localPosition = new Vector3(0f, 1.45f, .4f);
                _lamp = lightHost.AddComponent<Light>();
                _lamp.type = LightType.Point;
                _lamp.color = new Color(.55f, .72f, .63f);
                _lamp.range = 2f;
                _lamp.intensity = 0f;
                _step = _apparition.AddComponent<AudioSource>();
                _step.playOnAwake = false;
                _step.spatialBlend = 1f;
                _step.minDistance = 1f;
                _step.maxDistance = 8f;
                _apparition.SetActive(false);
                break;
            }
        }
        _next = Time.time + 4f;
    }

    private static bool CanShowFigure => !ModalPause.WasBlockedThisFrame && GameManager.Instance?.IsWorldAvailable == true
        && CutsceneManager.Instance?.IsPlaying != true;

    private bool PlaceFigure()
    {
        var camera = Camera.main;
        if (camera == null || _player == null) return false;
        var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        var forward = Vector3.Cross(right, Vector3.up);
        int side = _appearances % 2 == 0 ? 1 : -1;
        for (int i = 0; i < 4; i++)
        {
            float lateral = i < 2 ? 2.3f : 1.25f;
            float depth = i < 2 ? 1.35f : 2.4f;
            var probe = _player.position + Vector3.up * 1.1f + forward * depth + right * (lateral * side);
            side = -side;
            if (!Physics.Raycast(probe, Vector3.down, out var floor, 2.2f, ~0, QueryTriggerInteraction.Ignore)
                || floor.normal.y < .85f || Mathf.Abs(floor.point.y - _player.position.y) > .65f) continue;
            var feet = floor.point;
            var head = feet + Vector3.up * 1.55f;
            var viewport = camera.WorldToViewportPoint(head);
            if (viewport.z <= camera.nearClipPlane || viewport.x < .08f || viewport.x > .92f ||
                viewport.y < .12f || viewport.y > .88f) continue;
            if (Physics.CheckCapsule(feet + Vector3.up * .38f, head, .25f, ~0, QueryTriggerInteraction.Ignore)
                || Physics.Linecast(camera.transform.position, head, ~0, QueryTriggerInteraction.Ignore)) continue;
            var facing = Vector3.ProjectOnPlane(_player.position - feet, Vector3.up);
            _apparition.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(facing));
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
        bool staged = CutsceneManager.Instance?.IsPlaying == true;
        _volume.weight = staged ? 0f : visual;
        bool late = story.CurrentDay >= 6;
        bool warm = story.CurrentDay <= 2;
        float weight = warm ? 0f : late ? 0.13f : 0.06f;
        _vignette.intensity.value = weight + _strength * 0.49f;
        _fringe.intensity.value = Mathf.InverseLerp(0.5f, 1f, _strength) * 0.19f;
        _color.saturation.value = -((late ? 24 : warm ? 0 : 8) + _strength * (late ? 55 : 34));
        var tint = warm ? new Color(1f, .956f, .9f) : late ? new Color(.85f, .89f, .94f) : new Color(.88f, .98f, .94f);
        _color.colorFilter.value = Color.Lerp(tint, new Color(.76f, .85f, .94f), _strength);
        _color.contrast.value = (late ? 14f : warm ? 0f : 5f) + _strength * 8f;
        AudioManager.Instance?.ApplyParanoia(staged ? 0f : Mathf.Lerp(_strength, 1f, weight) * visual);

        if (_apparition == null) return;
        if (!CanManifest(story.Paranoia, visual) || !CanShowFigure)
        {
            HideFigure();
            return;
        }
        if (_apparition.activeSelf)
        {
            _elapsed += Time.deltaTime;
            if (_elapsed >= 2.1f) HideFigure();
            else _lamp.intensity = visual * .6f * Mathf.Sin(Mathf.PI * _elapsed / 2.1f);
            return;
        }
        if (Time.time >= _next)
        {
            if (!PlaceFigure())
            {
                _next = Time.time + 5f;
                return;
            }
            _next = Time.time + (late ? 28f : 50f);
            _appearances++;
            _elapsed = 0f;
            _apparition.SetActive(true);
            _step.clip = AudioManager.Instance?.Cue("step_walk");
            _step.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("SfxVolume", 1f)) * visual * .27f;
            if (_step.clip != null) _step.Play();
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
            NotificationManager.Instance?.ShowCustom(line, new Color(0.93f, 0.77f, 0.65f));
        }
    }

    private void HideFigure()
    {
        if (_apparition == null || !_apparition.activeSelf) return;
        _step.Stop();
        _lamp.intensity = 0f;
        _apparition.SetActive(false);
    }

    void OnEnable()
    {
        if (_volume != null) _volume.enabled = true;
    }

    void OnDisable()
    {
        if (_volume != null) _volume.enabled = false;
        if (AudioManager.Instance != null) AudioManager.Instance.ApplyParanoia(0);
        HideFigure();
    }

    void OnDestroy()
    {
        if (_apparition != null) Destroy(_apparition);
        if (_volume != null) Destroy(_volume.gameObject);
        if (_profile == null) return;
        foreach (var component in _profile.components) Destroy(component);
        Destroy(_profile);
    }
}

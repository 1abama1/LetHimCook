using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class ParanoiaPresentation : MonoBehaviour
{
    private VolumeProfile _profile;
    private Vignette _vignette;
    private ColorAdjustments _color;
    private Image _apparition;
    private Canvas _overlay;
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
        var volume = host.AddComponent<Volume>();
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

        var overlay = new GameObject("Alley apparition", typeof(Canvas));
        overlay.transform.SetParent(null, false);
        _overlay = overlay.GetComponent<Canvas>();
        _overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        _overlay.sortingOrder = 5;
        var silhouette = new GameObject("Silhouette", typeof(RectTransform), typeof(Image));
        silhouette.transform.SetParent(overlay.transform, false);
        _apparition = silhouette.GetComponent<Image>();
        _apparition.sprite = CampaignConfig.Active.Apparition;
        _apparition.preserveAspect = true;
        _apparition.raycastTarget = false;
        _apparition.rectTransform.anchorMin = _apparition.rectTransform.anchorMax = new Vector2(0.76f, 0.47f);
        _apparition.rectTransform.sizeDelta = new Vector2(140f, 240f);
        _overlay.enabled = false;
    }

    void Update()
    {
        var story = StoryManager.Instance;
        if (story == null || ModalPause.IsPaused) return;
        float visual = Mathf.Clamp01(PlayerPrefs.GetFloat("HorrorIntensity", 1f));
        float strength = story.Paranoia / 100f;
        _strength = Mathf.MoveTowards(_strength, strength, 0.3f * Time.deltaTime);
        _vignette.intensity.value = _strength * visual * 0.62f;
        _fringe.intensity.value = Mathf.InverseLerp(0.5f, 1f, _strength) * visual * 0.26f;
        _color.saturation.value = -_strength * visual * (story.CurrentDay >= 6 ? 79f : 42f);
        _color.colorFilter.value = Color.Lerp(Color.white, new Color(0.75f, 0.85f, 1f), _strength * visual);
        AudioManager.Instance?.ApplyParanoia(_strength * visual);
        if (Time.time >= _next && CanManifest(story.Paranoia, visual) && _apparition.sprite != null && GameManager.Instance?.IsWorldAvailable == true)
        {
            _next = Time.time + (story.CurrentDay >= 6 ? 28 : 50);
            if (CutsceneManager.Instance != null && !CutsceneManager.Instance.HasPlayed("lorenzo_manifestation")
                && !CutsceneManager.Instance.IsPlaying)
            {
                StartCoroutine(CutsceneManager.Instance.Play("lorenzo_manifestation"));
                return;
            }
            var corner = new Vector2(_appearances % 2 == 0 ? 0.77f : 0.23f, 0.48f);
            _apparition.rectTransform.anchorMin = _apparition.rectTransform.anchorMax = corner;
            string line = GameManager.Instance.Freezer != null && GameManager.Instance.Freezer.Inside
                ? "Lorenzo    You kept the key this time."
                : (_appearances++ % 3) switch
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
        _overlay.enabled = true;
        float elapsed = 0f;
        while (elapsed < 1.5f)
        {
            elapsed += Time.deltaTime;
            _apparition.color = new Color(0.04f, 0.035f, 0.06f,
                Mathf.Sin(Mathf.Clamp01(elapsed / 1.5f) * Mathf.PI) * intensity * 0.52f);
            yield return null;
        }
        _overlay.enabled = false;
    }

    void OnDestroy()
    {
        if (_overlay != null) Destroy(_overlay.gameObject);
        if (_profile == null) return;
        foreach (var component in _profile.components) Destroy(component);
        Destroy(_profile);
    }
}

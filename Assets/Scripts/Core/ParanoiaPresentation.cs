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
    private bool _shown;
    private float _strength;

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
        _color = _profile.Add<ColorAdjustments>();
        _color.saturation.overrideState = true;
        _color.colorFilter.overrideState = true;

        var overlay = new GameObject("Alley apparition", typeof(Canvas));
        overlay.transform.SetParent(transform, false);
        _overlay = overlay.GetComponent<Canvas>();
        _overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        _overlay.sortingOrder = -5;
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
        _color.saturation.value = -_strength * visual * 42f;
        _color.colorFilter.value = Color.Lerp(Color.white, new Color(0.75f, 0.85f, 1f), _strength * visual);
        AudioManager.Instance?.ApplyParanoia(_strength);
        if (!_shown && story.AlleyIncidentOccurred && strength >= 0.5f && visual > 0.25f && _apparition.sprite != null)
        {
            _shown = true;
            StartCoroutine(ShowApparition(visual));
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
        if (_profile == null) return;
        foreach (var component in _profile.components) Destroy(component);
        Destroy(_profile);
    }
}
